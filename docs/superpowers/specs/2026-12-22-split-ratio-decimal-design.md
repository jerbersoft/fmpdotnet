# FmpDotNet: a split's numerator and denominator are decimals (design)

## Why

Trader's new share-count check (TRD-1858) reads FMP's split calendar through FmpDotNet. Its proof run failed: on
2026-12-22, `stable/splits-calendar` for a 60-day window returned a row the SDK cannot read. The deserializer stopped
at `$[468].numerator` with a `JsonException` because the value would not convert to `Int32`, since
`StockSplit.Numerator` is `int?`. The value itself was not printed and is not known here. It is a fractional or an
out-of-range number.

Until this is fixed, every call to `stable/splits-calendar` over that window throws, for trader and for anyone else
using the SDK. Trader's new daily job would fail every day.

## What to build

1. **Widen both ratio fields to `decimal?`.** That means `StockSplit.Numerator` and `StockSplit.Denominator`, which serve
   both `stable/splits` and `stable/splits-calendar`.
   - Only the numerator is proven to fail. The parser stops at the first bad value, so nothing is known about later
     rows.
   - A reverse split such as 6.6-for-1 puts its fraction in the denominator. Trader's own split data (from Massive) holds
     37 of 443 splits in the same window with fractional ratios, for example 84.9:1, 3.75:1 and 1.05.
   - Widen both so that the next real call doesn't fail on the denominator.
2. **Tests first,** offline, against fixtures, with no API key. The fixture test covers:
   - a fractional numerator;
   - a fractional denominator;
   - a numerator above 2,147,483,647;
   - the existing whole-number rows, which still read exactly, including 1,011,977 for 1,000,000 (the largest measured on
     2026-08-28).

   Write each failing test first and see it fail on the current `int?` type.
   - A hand-made fixture row is fine. Don't make a live call to capture a new one. The owner allowed no FMP call for
     this item.
   - Mark the row in the fixture as hand-made, as the repo's fixture conventions require.
3. **Correct the docs that argue for `int`:**
   - the XML comments on `StockSplit.Numerator` and `Denominator`. They say the type is `int` because 961 rows measured on
     2026-08-28 were whole. Say instead that FMP sent a value on 2026-12-22 that `int` could not hold, and that the
     ratio's nature is not integral;
   - the comment in `Models/Ipo.cs` (around line 205) that contrasts itself with `StockSplit.Numerator`;
   - any guide or README text that states the type.
4. **Changelog:** this is a source-breaking type change for callers (`int?` to `decimal?`), so it gets an entry in
   `docs/changelog.md` under the next version, marked as breaking.
   - Follow CONTRIBUTING.md and the guides on what else a model change needs, such as the README endpoint table or the
     offline test that enforces documentation.
   - Version: follow the repo's rules for a breaking change while the version is under 1.0. If it says to bump
     `VersionPrefix`, do so. Trader floats on `0.*-*`, so a new minor or patch prerelease still resolves.

## Out of scope

- Any other model or endpoint.
- Rounding, dividing or validating the ratio. The SDK reports the two numbers FMP sent, as it does now.
- Any change in trader. The trader worker for TRD-1858 adds its own adapter test once the package is published.

## Rules

- **No FMP calls,** live tests or smoke tests that need `FMP_API_KEY`. The offline suite must pass.
- **Landing:** follow CONTRIBUTING.md:
  - branch `fix/split-ratio-decimal`;
  - open a PR, and wait for both named checks to go green;
  - report the PR to the orchestrator.
- **The merge is the orchestrator's,** under the owner's go of 2026-12-22.
  - After the merge, the publish workflow pushes a `0.x.y-ci.N` prerelease to nuget.org.
  - The orchestrator confirms the published version and passes it to the TRD-1858 worker.
- Don't touch trader, Linear or Notion from this item. The orchestrator handles them.
