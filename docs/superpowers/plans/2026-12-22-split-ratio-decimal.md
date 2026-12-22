# Split Ratio Decimal Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `stable/splits` and `stable/splits-calendar` read any ratio FMP sends, instead of throwing away the whole response when a side does not fit `int`.

**Architecture:** `StockSplit.Numerator` and `StockSplit.Denominator` go from `int?` to `decimal?`. The source-generated `FmpJsonContext` picks the type up by itself: no converter and no endpoint change. The rest is tests, the docs that argue for `int`, and a breaking changelog entry.

**Tech Stack:** .NET 10, System.Text.Json source generation, xUnit, DocFX.

**Spec:** `docs/superpowers/specs/2026-12-22-split-ratio-decimal-design.md`

## Global Constraints

- **No FMP calls.** Run every test command with `env -u FMP_API_KEY`, so the live tests skip themselves.
- Out of scope: any other model or endpoint; rounding, dividing or validating the ratio; anything in trader.
- **`VersionPrefix` stays `0.11.0`.** 0.10.0 is the last release, so `0.11.0` is already the minor bump the repo's pre-1.0 rule asks of a breaking change. The next prerelease is `0.11.0-ci.N`.
- **What is known about the failure, and no more:** on 2026-12-22 a 60-day `stable/splits-calendar` call failed at `$[468].numerator`. The value was not recorded, and it may have been fractional or out of range. No doc, comment or changelog line may state the value or say which it was.
- The README coverage table and the smoke baseline do not change: neither records a property's type.
- The dated files under `docs/superpowers/` from 2026-08-28 are records. Leave them as they are.
- Commit prefix `fix!:`, because a public member changes type.

## Review Focus

Each line is pinned by a row of the theory in Task 1, Step 2.

1. A whole number printed as `20.0` or `1e2`: reads as 20 and 100.
2. A quoted fraction, `"3.75"`: reads as 3.75, through the context's `AllowReadingFromString`.
3. A null numerator beside a real denominator: stays null, and the row survives.
4. A fractional row in the middle of a page: the rows after it still arrive (Step 1's fixture test).
5. The per-symbol path, `GetSplitsAsync`, on the same rows: reads them too (Step 1's fixture test).

---

### Task 1: Widen the split ratio to `decimal?`

**Files:**
- Create: `tests/FmpDotNet.Tests/Fixtures/splits-calendar.ratios.json`
- Modify: `tests/FmpDotNet.Tests/FmpDotNet.Tests.csproj:23-32` (the fixture-provenance comment)
- Modify: `tests/FmpDotNet.Tests/StockSplitTests.cs:52-53,106-119`
- Modify: `src/FmpDotNet/Models/StockSplit.cs:11-15,33-46`
- Modify: `src/FmpDotNet/Models/Ipo.cs:203-206`
- Modify: `docs/guides/contributing.md:127-128` (the `decimal` rule; added by the orchestrator's ruling of 2026-12-22)
- Modify: `docs/changelog.md` (top of `## [Unreleased]`)

**Interfaces:**
- Produces: `public decimal? StockSplit.Numerator { get; init; }` and `public decimal? StockSplit.Denominator { get; init; }`, with JSON names unchanged.

- [x] **Step 1: Add the fixture, mark it hand-made, and write the fixture test**

`splits-calendar.ratios.json`. The first row is copied from `splits-calendar.head.json`; the other four are hand-made:

```json
[
 {"symbol": "8011.T", "date": "2026-08-28", "numerator": 3, "denominator": 1, "splitType": "stock-split"},
 {"symbol": "HANDMADE-FRACTIONAL-NUMERATOR", "date": "2026-08-28", "numerator": 84.9, "denominator": 1, "splitType": "stock-split"},
 {"symbol": "HANDMADE-FRACTIONAL-DENOMINATOR", "date": "2026-08-28", "numerator": 1, "denominator": 6.6, "splitType": "stock-split"},
 {"symbol": "HANDMADE-ABOVE-INT", "date": "2026-08-28", "numerator": 2147483648, "denominator": 1, "splitType": "stock-split"},
 {"symbol": "HANDMADE-MEASURED-MAXIMA", "date": "2026-08-28", "numerator": 1011977, "denominator": 1000000, "splitType": "stock-split"}
]
```

JSON has no comments, so this repo records a constructed row in the csproj comment above the `Fixtures` item group. Extend that comment: `splits-calendar.ratios.json` carries four hand-made `HANDMADE-*` rows. The ratios are not FMP captures. They stand in for the value FMP sent on 2026-12-22, which was not recorded. `HANDMADE-MEASURED-MAXIMA` pairs the two largest values measured on 2026-08-28.

In `StockSplitTests.cs`, under `binding`:

```csharp
[Theory]
[InlineData(false)]
[InlineData(true)]
public async Task A_ratio_int_cannot_hold_costs_neither_its_own_row_nor_the_rows_after_it(bool calendar)
{
    var (endpoints, _) = Build(Binding.Fixture("splits-calendar.ratios.json"));

    var rows = calendar
        ? await endpoints.GetSplitsCalendarAsync(Day(2026, 8, 28), Day(2026, 8, 28))
        : await endpoints.GetSplitsAsync("AAPL");

    Assert.Equal(
        new (decimal?, decimal?)[]
            { (3m, 1m), (84.9m, 1m), (1m, 6.6m), (2_147_483_648m, 1m), (1_011_977m, 1_000_000m) },
        rows.Select<StockSplit, (decimal?, decimal?)>(r => (r.Numerator, r.Denominator)));
}
```

- [x] **Step 2: Replace `The_split_ratio_stays_int_because_the_measured_maxima_fit`**

The fixture test stops at its first bad row, so this theory shows each input failing by itself:

```csharp
[Theory]
[InlineData("84.9", "1", "84.9", "1")]
[InlineData("1", "6.6", "1", "6.6")]
[InlineData("2147483648", "1", "2147483648", "1")]
[InlineData("20.0", "1e2", "20", "100")]
[InlineData("\"3.75\"", "\"1.0\"", "3.75", "1")]
[InlineData("null", "1", null, "1")]
[InlineData("1011977", "1000000", "1011977", "1000000")]
public void Each_side_of_the_ratio_reads_the_number_FMP_printed(
    string numerator, string denominator, string? expectedNumerator, string? expectedDenominator)
{
    static decimal? Number(string? text) => text is null
        ? null
        : decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    var row = JsonSerializer.Deserialize(
        $$"""[{"numerator":{{numerator}},"denominator":{{denominator}}}]""",
        FmpJsonContext.Default.ListStockSplit)![0];

    Assert.Equal(Number(expectedNumerator), row.Numerator);
    Assert.Equal(Number(expectedDenominator), row.Denominator);
}
```

Give it a comment saying why it replaced the `int` ruling: 961 of 961 whole on 2026-08-28 was a sample, and FMP sent a value on 2026-12-22 that `int` could not hold.

- [x] **Step 3: See the tests fail on `int?`**

Run: `env -u FMP_API_KEY dotnet test tests/FmpDotNet.Tests --filter "FullyQualifiedName~StockSplitTests"`

Expected: it compiles, and exactly 7 cases fail with `JsonException`: both cases of the fixture test at `$[1].numerator`, and the first five rows of the theory. The `6.6` row fails at `$[0].denominator` and the others at `$[0].numerator`. The `null` and `1011977` rows pass, since `int?` already reads them.

- [x] **Step 4: Widen both properties to `decimal?` in `StockSplit.cs`**

- [x] **Step 5: See the tests pass**

Run the Step 3 command again. Expected: 0 failed.

- [x] **Step 6: Correct the comments that argue for `int`**

- `StockSplit` summary: "the two integers FMP sent" becomes "the two numbers FMP sent". Keep the rest.
- `Numerator`: replace the second paragraph. It must say:
  - it is `decimal` because a ratio is not whole by its own nature;
  - all 961 rows measured on 2026-08-28 were whole, the largest 1,011,977, and that sample was once the argument for `int`;
  - on 2026-12-22 `stable/splits-calendar` sent a numerator that `int` could not hold, which cost the caller the whole response. The value was not recorded.
- `Denominator`: keep "Largest measured value 1,000,000" and date it 2026-08-28. Add that it is `decimal` for the same reason as `Numerator`, that no failing denominator has been observed, and that a reverse split such as 6.6-for-1 puts its fraction on this side.
- `Ipo.cs`, `DiscountsAndCommissionsTotal`: end the sentence at "also takes `decimal`?", dropping "the opposite of `StockSplit.Numerator`, which fits and stays `int`?".
- `StockSplitTests.cs`, the comment in the reverse-split test: "two integers" becomes "two numbers".
- `docs/guides/contributing.md`, the `decimal` over `long`/`int` bullet: it allows `int` where "you have measured that it cannot be fractional", which is the reasoning that caused this bug. Replace the bullet with the root `CONTRIBUTING.md` rule:

  ```markdown
  * **`decimal` over `long`/`int`** for anything numeric from the wire, unless the quantity is whole by its own
    nature — a count, a year, a quarter. Measuring that no fractional *value* has appeared is not grounds for `int`.
  ```

Then run `grep -rniE "two integers|stays.{0,30}int" src tests README.md docs/guides`. Expected: nothing about splits. No guide or README text states the split type, so no other guide needs an edit.

- [x] **Step 7: Add the changelog entry, first under `## [Unreleased]`**

```markdown
### A split's ratio is two decimals, not two integers

⚠️ **This can break a caller at compile time**: code that puts either side of the ratio in an `int` needs a cast or
a `decimal`.

**Changed**
- ⚠️ **breaking** `StockSplit.Numerator` and `StockSplit.Denominator` are `decimal?`, and were `int?`. They serve both
  `stable/splits` and `stable/splits-calendar`. The SDK still reports the two numbers FMP sent and computes nothing
  from them.

**Fixed**
- `GetSplitsCalendarAsync` threw a `JsonException` over any range holding a ratio `int` could not read, and the caller
  lost every row. On 2026-12-22 a 60-day window failed at `$[468].numerator`. The value itself was not recorded, so
  whether it was fractional or out of range is not known. `int` had rested on 961 of 961 whole rows on 2026-08-28,
  which was a sample and not a property of a ratio. Only a numerator has been seen to fail; the denominator is widened
  with it because a reverse split such as 6.6-for-1 puts its fraction there.
- The contributing guide allowed `int` for a field measured without fractions, which is how the ratio came to be one.
  It now gives the same rule as `CONTRIBUTING.md`: the type follows the nature of the quantity, not a sample.
```

- [x] **Step 8: Run everything CI runs, offline**

Build first, then run the three test projects and the docs build side by side:

```bash
dotnet tool restore && dotnet build FmpDotNet.slnx
L=$(mktemp -d); pids=()
for p in FmpDotNet.Tests FmpDotNet.Extensions.DependencyInjection.Tests FmpDotNet.SmokeTests; do
  env -u FMP_API_KEY dotnet test tests/$p --no-build -- RunConfiguration.TreatNoTestsAsError=true >"$L/$p.log" 2>&1 & pids+=($!)
done
dotnet docfx docs/docfx.json --warningsAsErrors >"$L/docs.log" 2>&1 & pids+=($!)
for p in "${pids[@]}"; do wait "$p" || echo "FAILED: $p"; done; tail -n 4 "$L"/*.log; git status --short
```

Expected: 0 build warnings, no `FAILED` line, 0 failed tests, 5 smoke tests skipped, 0 DocFX warnings. `git status` shows only the files listed above, so `README.md` and `baseline-ordinary.txt` are unchanged.

- [x] **Step 9: Commit**

Stage the seven files by name, then:

```bash
git commit -m "fix!: a split ratio is not whole by nature, so neither side can be an int"
```
