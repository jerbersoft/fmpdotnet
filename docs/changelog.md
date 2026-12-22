# Changelog

Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versioning is described in
**[Releases and Versioning](guides/releases-and-versioning.md)**.

> **History before 0.9.0 is reconstructed from the commit log**, grouped into the slices the work was actually
> built as, because the project ran for three months without a tag. Entries carry their issue numbers; dates are
> commit dates. From 0.9.0 on, changes are added under **Unreleased** as they land, and move into a version
> section when one is cut.

---

## [Unreleased]

Work that lands on `master` appears here, and in the latest prerelease — the version being prepared, with
`-ci.<CI run number>` on the end.

### A split's ratio is two decimals, not two integers

⚠️ **This can break a caller at compile time**: code that puts either side of the ratio in an `int` needs a cast or
a `decimal`. Code that divides one side by the other still compiles, and now gets a decimal quotient where it got
integer division.

**Changed**
- ⚠️ **breaking** `StockSplit.Numerator` and `StockSplit.Denominator` are `decimal?`, and were `int?`. They serve both
  `stable/splits` and `stable/splits-calendar`. The SDK still reports the two numbers FMP sent and computes nothing
  from them.

**Fixed**
- `GetSplitsCalendarAsync` threw a `JsonException` over any range holding a ratio `int` could not read, and the caller
  lost every row. On 2026-12-22 a 60-day window failed at `$[468].numerator`. The value itself was not recorded, so
  whether it was fractional, out of range, or a whole number printed as `20.0` is not known. `int` had rested on
  961 of 961 whole rows on 2026-08-28, which was a sample and not a property of a ratio. Only a numerator has been
  seen to fail; the denominator is widened with it because a reverse split such as 6.6-for-1 puts its fraction there.
- The contributing guide allowed `int` for a field measured without fractions, which is how the ratio came to be one.
  It now gives the same rule as `CONTRIBUTING.md`: the type follows the nature of the quantity, not a sample.

### A key provider for a key that changes while the host runs — #91

**Added**
- `FmpOptions.ApiKeyProvider`, an optional `Func<string>` the transport asks for the key on every request, in
  place of `ApiKey`. A long-lived host can now follow a rotated key without rebuilding its clients. It is read
  once per request, above the retry, so every attempt of one request carries the same key; the bulk transport
  inherits it. Its answer is held to `ApiKey`'s rule — not validated, null or empty sent as an empty header for
  FMP to refuse as it refuses an unset `ApiKey`, and no fallback to `ApiKey`. Pacing does not follow it:
  `FmpBucketRegistry` still picks a registration's buckets by `ApiKey`. Without a provider nothing changes.

**Fixed**
- The configuration guide said the key travels as a query parameter. It is a header, and has been since the
  transport moved it there.

### The statement-symbol list stops calling itself exhaustive — #89

**Fixed**
- `GetFinancialStatementSymbolsAsync` and `FinancialStatementSymbol` said the `stock-list` difference was
  "exactly the set FMP lists but has no fundamentals for". The subset half still holds — 0 of 68,264 outside
  93,776 on 2026-09-24 — but the exhaustive half does not: that day `stable/income-statement` served populated
  statements for 3 of a random 600 drawn from the 25,512-symbol difference, and for seven more found in a US
  roster. Nine of the ten are secondary lines — notes, preferreds, SPAC rights and units — answered with their
  issuer's statements row for row, and one, `WSIND.BO`, is an ordinary listing. The sentence invited the one
  thing it should not: intersecting a universe with the list, which drops real fundamentals with no error and
  no empty response to notice. The docs now call the list a strong prior for who files rather than a gate, and
  date both measurements. **Nothing about the code changed.**

### `publish.yml` refuses a `workflow_run` it did not start itself

Nothing published from this repository is affected and it has never had a fork. This closes a path rather than
repairing damage.

**Fixed**
- The publish job runs on `workflow_run` only when the triggering CI run was a **push to this repository**. It
  previously checked that run's conclusion and nothing else, which left the `branches: [master]` trigger filter
  as the only barrier — and that filter matches `head_branch`, which for a pull request from a fork is the
  branch name the contributor chose in their own fork. A fork's default branch is called `master`. The job holds
  `id-token: write`, exchanges it for a live nuget.org credential, and checks out the ref of the triggering run,
  so `dotnet pack` would have executed that fork's MSBuild files. GitHub's documentation states plainly that a
  workflow started by `workflow_run` "is able to access secrets and write tokens, even if the previous workflow
  was not".

**Changed**
- Re-running **CI** on `master` by hand no longer produces a prerelease, because the trigger is now a push.
  Dispatch **Publish** itself for that — it asks for a suffix.

### The live smoke suite runs on dispatch, not on a schedule

**Removed**
- The Monday 06:17 UTC cron from `smoke.yml`. The workflow is dispatch-only now — **Actions → Live smoke → Run
  workflow**, with the same optional *"also probe bulk"* checkbox. Run it before cutting a release, and whenever
  FMP looks like it has changed something.

  The cadence was retired because it paid a real price for a signal nobody received. Every run spent a live key's
  standing with FMP, and a scheduled failure is only ever emailed to whoever last touched the cron — so when
  `FMP_API_KEY` began being rejected on 2026-08-31, the suite reported eighty endpoints "changing shape" and it
  went unnoticed for a fortnight. Drift in FMP's responses does not arrive on a weekly clock either.

  One thing this does not fix, recorded in `smoke.yml` and in the guide: the key guard checks that `FMP_API_KEY`
  is *present*, not that FMP *accepts* it, so a rejected key still surfaces as eighty endpoints apparently
  changing shape at once. If the workflow ever goes back on a schedule, that guard has to become a one-request
  pre-flight first.

---

## [0.10.0] — 2026-09-05

The whole shares-float universe streams, and two documentation claims that had stopped being true are gone.

⚠️ **One change can break a caller**: `GetAllSharesFloatAsync` now rejects a `limit` above 5,000 rather than
letting FMP silently clamp it. A caller who passed a larger one was reading a fraction of the universe with
HTTP 200 throughout, so the throw is the first honest signal that code has ever had — but it is a throw where
there was none. Details under **Changed**.

### `shares-float-all` streams the universe — #76

`stable/shares-float-all` was the last whole-universe surface that made the caller page for itself. It now
streams, like every other one.

**Added**
- `CompanyEndpoints.StreamAllSharesFloatAsync` — walks from page 0 and yields the whole universe as one
  sequence: 85,821 rows over 18 requests, measured 2026-09-05. It asks for `MaxSharesFloatPageSize` on every page
  and stops at the first short page, the same terminator as `DirectoryEndpoints.StreamCikListAsync`. A 402 or 403
  throws out of the sequence rather than ending it, so a caller degrading to the per-symbol path can tell
  "refused" from "the universe is empty".
- `CompanyEndpoints.MaxSharesFloatPageSize` — 5,000, measured rather than documented. `limit=2000` and
  `limit=4999` are honoured exactly; `limit=5001`, `6000`, `10001` and `100000` all answer exactly 5,000 rows in a
  byte-identical 836,819-byte body, with nothing in the response to say the request was trimmed.

**Changed**
- ⚠️ **breaking** `GetAllSharesFloatAsync` rejects a `limit` above `MaxSharesFloatPageSize` instead of passing
  it on to be clamped — the treatment `GetDelistedAsync` and `GetCikListAsync` already give their own caps.
  Against the 85,821-row universe, a caller who asked for 10,000, received 5,000 and advanced the page index by
  10,000 collected 45,000 rows and terminated cleanly on an empty page, having skipped every second block of
  5,000 symbols with HTTP 200 throughout. **This can break a caller** that passed a larger `limit` and appeared
  to work; what it was doing was reading half the universe.
- `GetAllSharesFloatAsync` now documents FMP's **page ceiling**: the offset resolves as `min(page, 1000) × limit`,
  so `page=1001`, `1500` and `5000` re-serve page 1000's rows rather than answering empty — measured at `limit`
  1, 2, 10 and 50 on 2026-09-05. It is an FMP-wide ceiling rather than a fact about this endpoint
  (`stable/cik-list` saturates identically), which is why it is documented rather than rejected. At `limit=50` it
  would leave 35,821 rows unreachable and a walk-until-empty loop that never terminates; at the 5,000 cap it sits
  at row 5,000,000 and cannot be reached, which is why the stream sends the cap.

**Fixed**
- `GetAllSharesFloatAsync`'s summary promised the nullable plan-refusal return that #73 removed — the first
  sentence an IDE surfaces, contradicted three times further down the same comment and by the
  `Task<IReadOnlyList<SharesFloat>>` signature itself (#77). A caller who trusted it wrote an unreachable
  `if (page is null)` fallback, and the 402 or 403 that fallback existed for then escaped unhandled. The refusal
  behaviour was already documented correctly further down, so the straggling clause is simply gone.

### `tradeSize` stopped arriving, and the model still claimed a measurement — #79

**Fixed**
- `AftermarketTrade.TradeSize` asserted "Measured at `16` for AAPL", which no longer reproduces. On 2026-09-05
  FMP sent the field explicitly null on both `stable/aftermarket-trade` and `stable/batch-aftermarket-trade`,
  while the row carried Friday's genuine close-of-session print at a plausible price and
  `stable/aftermarket-quote` populated its own size fields at the same moment — so "sizes go null while the
  market is closed" does not explain it. XML documentation ships inside the package, so the unsupported claim
  was reaching consumers in IntelliSense. The property now dates both measurements and says the cause is
  unsettled rather than picking one, and tells a reader to treat the field as absent rather than zero.
  **Nothing about the type changed** — it was already `long?`, so nothing ever threw; a consumer reading size
  was losing data silently. #79 stays open for a probe during a trading session.

---

## [0.9.0] — 2026-09-03

The first release, and the first version on nuget.org. Everything below it shipped in it.

### The first release — #73 · 2026-09-03

Both packages on **nuget.org**, installable with one command and no credential. The design is at
`docs/superpowers/specs/2026-09-03-nuget-release-design.md`.

**Added**
- `.github/workflows/publish.yml` — the only path to nuget.org, and the entry workflow on each of its triggers: a
  published GitHub Release packs a stable version, a passing CI run on `master` packs a prerelease, and a manual
  dispatch must supply a suffix. The credential is a one-hour OIDC key from nuget.org's Trusted Publishing, so no
  API key is stored in this repository.
- Six guards between `dotnet pack` and a published version: the version is read off what was packed, a release's
  tag must match it, the `PACKAGES` list must account for every packed file and every listed id, packages are
  pushed by name in dependency order, `--skip-duplicate` makes a re-run finish rather than abort, and the run
  polls the public feed until both versions are live.
- `PublishWorkflowTests` — every packable project under `src/` is named in `PACKAGES`, and nothing a reader
  follows still hands them the retired feed's source URL.
- The `.snupkg` symbol packages now reach nuget.org's symbol server, so stepping into the SDK needs nothing from
  this repository.
- NuGet version badges on the README.

**Changed**
- `VersionPrefix` is `0.9.0`, and it now means *the version being prepared* rather than the last one released:
  cutting a release is two steps, tag it then bump it, because NuGet orders every prerelease below the release of
  the same version.
- Installing is `dotnet add package FmpDotNet.Extensions.DependencyInjection` — no source, no token, no
  `nuget.config`. Getting Started, the FAQ, Troubleshooting, the README, the landing page, Development and
  `SECURITY.md` all say so.

**Removed**
- The `Publish to GitHub Packages` job, its `packages: write` permission and its 90-day symbol artifact. That feed
  is frozen at `0.1.0-ci.89`, not deleted: anything already pinned to it keeps restoring.

### The documentation site — #71 · 2026-09-03

The wiki's pages, the README and the API reference on one site:
[jerbersoft.github.io/fmpdotnet](https://jerbersoft.github.io/fmpdotnet/). The design is at
`docs/superpowers/specs/2026-09-03-docfx-site-design.md`.

**Added**
- A DocFX site built from `docs/` on every push by `docs.yml` with `--warningsAsErrors`, and deployed from `master`:
  the guides, the README rendered as Reference from the same file, an API reference generated from the doc
  comments of both packages, and this changelog. A guide's link to a README section is validated by the build.
- `DocsSiteTests` — every project under `src/` is in the API reference, and every guide is in the sidebar.
- `PackageProjectUrl` is the site, so a package page's "Project website" lands on the documentation.

**Changed**
- The fourteen wiki pages moved into `docs/guides/` and `docs/changelog.md`, prose unchanged; the wiki is being retired,
  and once disabled its URLs redirect to the repository. `CONTRIBUTING.md` and `SECURITY.md` link to the site.

### Host registration — #65 · 2026-09-02 → 2026-09-03

Four ways to register the SDK, one wiring path. The design is at
`docs/superpowers/specs/2026-09-01-host-registration-design.md`; the README gained a "Registering the SDK" section.

**Added**
- `FmpClientFactory.Create` — a client with no host container. It builds a private container through `AddFmp`,
  validates in `Create`, and owns what it built: `Dispose` disposes the container and both `HttpClient`s, and a
  disposed client refuses to send.
- `AddFmp` on `IHostApplicationBuilder`, binding `Fmp` or `Fmp:{name}` off the builder's configuration.
- **Named registrations** — `AddFmp("research", …)` — resolved with `[FromKeyedServices("research")]`, bound from
  `Fmp:research`, validated under the name, on `HttpClient`s named `fmp:research` and `fmp-bulk:research`.
- `IFmpBuilder` — `ConfigureStandardClient`, `ConfigureBulkClient`, `ConfigureAllClients`, `UseBucketRegistry`.
  Consumer handlers sit **outermost**: entered once per logical call while the SDK's retry runs beneath them, so a
  second retry policy stacked on top multiplies with the SDK's own.
- `FmpBucketRegistry` in the core's `Http/`: one reservoir pair per API key within a container, keyed on a SHA-256
  of the key. First writer wins on caps, with a warning naming both registrations once per disagreement. Shared
  between a host and a factory-built client, it joins their reservoirs.
- `Microsoft.Extensions.Hosting.Abstractions` on the extensions package, and on the core's forbidden list.

**Fixed**
- A second `AddFmp` for the same registration appended a second handler chain — measured at **nine sends** for a
  three-attempt call. It now re-configures the options and wires nothing twice, and throws if the later call
  carries an `IFmpBuilder` callback that could no longer take effect.

**Changed**
- ⚠️ **breaking** `FmpClient` is a composition of two transports — `FmpClient(FmpTransport, FmpBulkTransport)` —
  and the 25-argument constructor is gone. It had no caller.
- ⚠️ **breaking** `FmpClient` is `IDisposable`. A container tracks a resolved client until its scope ends, so
  resolve it inside a scope or hold one instance.
- ⚠️ **breaking** The seven handler types are constructed inside the chain rather than registered as services;
  `GetRequiredService<FmpRetryHandler>()` and the like now throw.
- The default registration uses keyed services under the name `""`; the unkeyed `FmpTransport`,
  `FmpBulkTransport` and `FmpBuckets` still resolve for it.

### The registration package — #61 · 2026-09-02

`AddFmp` moved out of the core into **`FmpDotNet.Extensions.DependencyInjection`**, published beside it.

**Added**
- The `FmpDotNet.Extensions.DependencyInjection` package, carrying `Microsoft.Extensions.Http` and
  `Microsoft.Extensions.Configuration.Abstractions` with a project reference to the core.
- `PackageBoundaryTests` reads the core assembly's compiled references, so a container, HTTP-factory or
  configuration dependency creeping back into the core fails the build.

**Changed**
- ⚠️ **breaking** The namespace is `FmpDotNet.Extensions.DependencyInjection`, not `FmpDotNet.DependencyInjection`.
- The core references `Microsoft.Extensions.Options`, `Microsoft.Extensions.Logging.Abstractions` and NodaTime
  only. A consumer with a container of its own can reference the core alone.
- Both packages are versioned and published together; a consumer referencing both pins them to the same version.

### Company coverage — #29 · 2026-08-27 → 2026-08-28

Thirteen Company paths modelled, taking generated coverage to **114 of FMP's 243 unique `stable/` paths**.

**Added**
- The three market-capitalization paths — `market-capitalization`, `market-capitalization-batch`,
  `historical-market-capitalization`.
- `stock-peers`.
- Both employee-count paths — `employee-count` and `historical-employee-count` — mapped onto one dataset.
- `key-executives`.
- Executive compensation and its industry benchmark — `governance-executive-compensation`,
  `executive-compensation-benchmark`.
- `company-notes`.
- The two mergers-and-acquisitions paths — `mergers-acquisitions-latest`, `mergers-acquisitions-search`.

**Fixed**
- **Market cap is fractional on `stable/profile`, so it cannot be a `long`.** Reading it as an integer throws and
  aborts the whole response rather than the field.

**Changed**
- The live smoke baseline records the shapes of all thirteen new endpoints.
- Four documentation claims a whole-branch review found **false** were corrected, and `Quote.MarketCap` no longer
  claims the profile endpoint is integral.

### Statements coverage — #28 · 2026-08-27

Nineteen Statements paths, twenty methods. Coverage reached 101 of 243 before Company landed.

**Added**
- The three rolling-twelve-month statements — income, balance sheet, cash flow TTM.
- The three growth paths and the two TTM metric snapshots (`key-metrics-ttm`, `ratios-ttm`).
- The four as-reported paths and both revenue segmentations (geographic and product).
- Owner earnings — **including its 50-row ceiling, which the endpoint does not report**.
- Financial report dates, the rendered JSON report, and the XLSX workbook.
- The market-wide recency feed `latest-financial-statements`, and its page ceiling — with both a paged
  `GetLatestStatementsAsync` and a walking `StreamLatestStatementsAsync`.
- `FmpTransport` learned to read a **JSON object** and a **binary body**, which the report and workbook paths need.
- The five CSV-built statement models learned to bind JSON as well, so one model serves both pipelines.

**Changed**
- **`FiscalPeriod` widened from five members to six**, and an explicit full-history limit is now sent. The
  previous default-limit truncation already affected the eight endpoints that had shipped.

**Fixed**
- `company-screener` volume modelled as `decimal`, not `long`.
- The claim that owner-earnings `maintenanceCapex` is always negative was removed — it is not.

### Endpoint inventory — #25 · 2026-08-27

**Changed**
- FMP's endpoint inventory enumerated and cross-checked against two independent sources. **The denominator was
  corrected from 230 to 243** unique `stable/` paths — the asset-class sections re-document existing paths rather
  than adding endpoints.
- Documented that the `PerMinuteCap` default of 660 is calibrated to **Premium's 750/min**, and that Ultimate
  allows 3,000.

### Directory and Search coverage — #25 · 2026-08-27

Seventeen paths, eighteen methods — the sweep grew from 49 endpoints to 67.

**Added**
- The country list and the ETF list.
- The four asset-class symbol lists — commodities, cryptocurrency, forex, index.
- Exchanges, financial-statement symbols, and earnings-transcript symbols.
- The symbol-change archive, **asked for in full rather than at its hidden default**.
- The SEC registrant index — `cik-list` — one page at a time (`GetCikListAsync`) or all of it
  (`StreamCikListAsync`).
- Symbol, name, CIK, CUSIP and ISIN lookup.
- Exchange variants, **and the v3 profile shape hiding behind a `stable/` path**.

**Fixed**
- The search limit guard's `ParamName` was wrong; it is now correct, documented and tested.
- Two unmeasured ordering and type claims were removed from the Directory documentation, and blank input is now
  proven rejected on all five search methods.

### Quote and Chart coverage — #24 · 2026-08-27

**Added**
- The Quote and Chart groups — **26 endpoints**. Quotes full and short, aftermarket trade and quote, price change,
  and the per-asset-class batches; end-of-day history in four adjustment variants, and six intraday intervals
  behind one method and a `ChartInterval` enum.

This is the slice that made asset-class breadth largely free: one `GetQuoteAsync` was measured serving equities,
ETFs, indices, commodities, forex and crypto alike.

### Live smoke suite — #26 · 2026-08-27

**Added**
- A second test project that calls the **real** FMP API weekly and records **which fields carried a value**, not
  merely that a call succeeded — because a rename does not fail a nullable model. One line per property, so a
  rename is a one-line diff. Runs Mondays at 06:17 UTC; the `*-bulk` sweep is opt-in because FMP restricts keys
  that call those endpoints often.

See **[Live Smoke Suite](guides/live-smoke-suite.md)**.

**Changed**
- The bulk-streaming memory test was isolated into its own non-parallel collection — a memory measurement is
  meaningless while other tests allocate alongside it.

### Packaging, publishing and generated docs — #10, #21, #23 · 2026-08-26

**Added**
- Publishing to this repository's **GitHub Packages** NuGet feed, so a consumer can restore a pinned version.
- Licence, symbol package and **Source Link**, making the package properly consumable — a debugger steps into the
  SDK's source at the exact commit the binary was built from.
- The README's **endpoint coverage table is now generated from the code**. Adding, renaming or deleting an
  endpoint without regenerating fails the build.

### Breaking: one error channel — 2026-08-26

**Removed** ⚠️ **breaking**
- **Every failure now throws. Nothing returns `null` to signal one.** The previous nullable-return imitation of
  `TryX` put two error channels on one signature and gave `null` a meaning the signature could not carry.
  (`refactor!: one error channel`)
- **Members that existed only to serve other members were deleted.**
  (`refactor!: delete the members that only existed to serve other members`)

`null` now always means an answer FMP genuinely gave. See **[Error Handling](guides/error-handling.md)**.

**Fixed**
- **A rejected key is no longer reported as a billing problem.** 402 and 403 are both
  `FmpPlanRestrictedException` but are worded differently and expose `IsPlanLimitation` / `IsRejectedCredential`,
  because a 403 points at the credential at least as often as at the plan.

### Bulk coverage — #11 – #16 · 2026-08-26

**Added**
- The `*-bulk` surface: the statement family and the TTM downloads; price targets, analyst consensus and earnings
  surprises; ratings, DCF, scores, peers and ETF holdings.
- **A developer disk cache for the bulk endpoints** — replay a downloaded response from disk while iterating on a
  CSV mapper. Off by default, bulk-only, and it logs a warning the first time it serves anything. It is
  deliberately *not* a caching layer. See **[Rate Limits and Bulk Data](guides/rate-limits-and-bulk-data.md)**.

### Universe, delistings and the screener — #17 – #20 · 2026-08-26

**Added**
- The symbol universe (`stock-list`, `actively-trading-list`) and the delisting archive — the latter enforcing
  FMP's **undocumented 100-row `limit` cap** at the call site rather than letting the clamp happen silently.
- The company screener, **behind a typed `ScreenerCriteria` object**, so a misspelled filter will not compile —
  FMP silently ignores unrecognised parameter names and widens the query.

### First endpoints — #1 – #9 · 2026-08-26

**Added**
- The seven period-shaped fundamentals endpoints (#4).
- Shares float and shares outstanding (#1).
- `available-sectors` and `available-industries` as a Directory group (#2).
- Altman Z and Piotroski F scores (#5).
- The economic calendar as an Economics group (#9).
- Analyst estimates as an Analyst group (#7).
- Earnings and the earnings calendar as a Calendar group (#6, #8) — including the
  **silent 4000-row truncation** signal.
- `profile-bulk` and `shares-float-all`, the whole-universe fast paths (#3).
- Calendar, Analyst and Economics wired onto `FmpClient`.

**Fixed**
- **The API key is kept out of the timeout exception message.**

### Foundations — 2026-08-26

**Added**
- The .NET 10 solution scaffold.
- `FmpTransport`, the throttling, and the first endpoint on each pipeline.
- CI on GitHub Actions (#22) — later given a `master` ruleset requiring a PR and the named check.

**Changed**
- The root namespace and assembly were renamed to **`FmpDotNet`** — a package called `FinancialModelingPrep` would
  read as something FMP publishes and supports, and this is an independent client.

---

## Conventions used here

- ⚠️ **breaking** marks a change that removed or altered a public member. Commits carry `!` — `refactor!:`.
- Until 1.0, **treat a minor bump as potentially breaking**. The surface is still being shaped by what the live
  API turns out to do, and the breaking changes so far *removed* members after measurement or use showed they were
  the wrong shape.
- Issue numbers link the slice to its tracking issue.
