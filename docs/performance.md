# Performance Measurements

**English** | [中文](performance.zh-CN.md)

Only measured values appear here. Rows that have not been measured say "not measured". Raw data comes from `tools/bench.ps1`; the program writes the key=value output.

## 0.4.2 Measurements (2026-12-17, local machine)

Machine: Windows 10 19045, Intel Xeon E5-2697 v4 (8 cores), 32 GB RAM. .NET SDK 10.0.405, runtime 10.0.16. NativeAOT, Speed, StripSymbols. Five runs per row; each run gets a fresh settings/draft directory. The 0.4.1 baseline is the local `pack.ps1` build from tag `v0.4.1` (`af936bb`); 0.4.2 is the local NativeAOT build of the changes in this release.

`tools/bench.ps1 -Runs 5 -Mode startup`, empty state:

| Metric | Median | p95 | Min | Max |
| --- | ---: | ---: | ---: | ---: |
| first_window_ms | 430.5 | 572.0 | 418.9 | 572.0 |
| first_screen_ms | 483.8 | 617.1 | 471.6 | 617.1 |
| peak_ws_mb | 137.8 | 137.8 | 137.3 | 137.8 |

`tools/bench.ps1 -Runs 5 -Mode startup -File tests/Assets/sample.md` (4,362 bytes, 104 blocks):

| Metric | Median | p95 | Min | Max |
| --- | ---: | ---: | ---: | ---: |
| first_window_ms | 417.1 | 433.9 | 410.9 | 433.9 |
| first_screen_ms | 570.1 | 586.2 | 562.5 | 586.2 |
| parse_ms | 23.4 | 33.7 | 21.9 | 33.7 |
| blocks | 104 | 104 | 104 | 104 |
| peak_ws_mb | 171.1 | 171.1 | 170.7 | 171.1 |

`tools/bench.ps1 -Runs 5 -Mode open -File artifacts/verify/big.md` (a locally generated, Git-ignored stress document; 1,657,358 bytes, 40,000 blocks):

| Metric | Median | p95 | Min | Max |
| --- | ---: | ---: | ---: | ---: |
| open_ms | 10.4 | 195.3 | 9.9 | 195.3 |
| parse_ms | 767.6 | 782.0 | 748.8 | 782.0 |
| blocks | 40,000 | 40,000 | 40,000 | 40,000 |
| peak_ws_mb | 123.2 | 123.2 | 123.2 | 123.2 |

`tools/bench.ps1 -Runs 5 -Mode startup -File artifacts/verify/big.md` (same stress document):

| Metric | Median | p95 | Min | Max |
| --- | ---: | ---: | ---: | ---: |
| first_window_ms | 414.0 | 464.1 | 411.5 | 464.1 |
| first_screen_ms | 1,496.3 | 1,527.0 | 1,460.0 | 1,527.0 |
| parse_ms | 807.5 | 855.8 | 795.3 | 855.8 |
| blocks | 40,000 | 40,000 | 40,000 | 40,000 |
| peak_ws_mb | 279.7 | 280.7 | 279.1 | 280.7 |

0.4.1 → 0.4.2 on the same machine and inputs (medians):

| Scenario / metric | 0.4.1 | 0.4.2 | Change |
| --- | ---: | ---: | ---: |
| Empty: first_window_ms | 433.0 | 430.5 | −0.6% |
| Empty: first_screen_ms | 500.5 | 483.8 | −3.3% |
| Empty: peak_ws_mb | 137.7 | 137.8 | +0.1 MB |
| Sample: first_window_ms | 420.8 | 417.1 | −0.9% |
| Sample: first_screen_ms | 575.3 | 570.1 | −0.9% |
| Sample: parse_ms | 21.8 | 23.4 | +1.6 ms |
| Sample: peak_ws_mb | 170.9 | 171.1 | +0.2 MB |

The differences are within run-to-run noise; this release adds UI features (cross-block selection, code-block wrapping, fuller history) to paths that do not run during empty startup. The noticeable jitter in empty-state p95 values appears in both versions on this machine and is not a regression unique to 0.4.2. The large document is a 40,000-block stress sample, not the smaller 1.2 MB / 6,600-block sample from the 0.2 section, so its numbers are not directly comparable to that row.

## 0.2.0 Measurements (2026-12-01, local machine)

Machine: Windows 11 26300, AMD Ryzen 9 5900X (12 cores), 32 GB. SDK 10.0.404, runtime 10.0.15. Publish settings as below (NativeAOT, Speed, StripSymbols).

`tools/bench.ps1 -Runs 5 -Mode startup`, empty state:

| Metric | Median | p95 | Min | Max |
| --- | ---: | ---: | ---: | ---: |
| first_window_ms | 162.4 | 220.2 | 154.4 | 220.2 |
| first_screen_ms | 184.5 | 247.2 | 170.6 | 247.2 |
| peak_ws_mb | 146.4 | 146.5 | 145.8 | 146.5 |

`tools/bench.ps1 -Runs 5 -Mode startup -File <1.2 MB, 6600 blocks>`:

| Metric | Median | p95 | Min | Max |
| --- | ---: | ---: | ---: | ---: |
| first_window_ms | 162.5 | 168.1 | 156.2 | 168.1 |
| first_screen_ms | 277.4 | 286.5 | 268.8 | 286.5 |
| parse_ms | 63.9 | 67.0 | 56.3 | 67.0 |
| blocks | 6600 | 6600 | 6600 | 6600 |
| peak_ws_mb | 180.9 | 184.7 | 180.7 | 184.7 |

Before/after the 0.2 optimizations on the same machine (same 1.2 MB document):

| Metric | Before | After | Change |
| --- | ---: | ---: | ---: |
| first_window_ms | 173.1 | 162.5 | −6% |
| first_screen_ms | 342.2 | 277.4 | −19% |
| peak_ws_mb | 186.1 | 180.9 | −3% |

What changed: when a document was opened, the debounce timer parsed it a second time and cancelled the first parse (fixed); documents above 1 MB no longer wrap automatically (word wrap is the most expensive part of the editor's first layout); `AIRMARKDOWN_PROFILE=1` reproduces the per-stage timings.

## 0.1.0 Measurements (older machine, kept for reference)

## Machine

- Windows 10 19045, Intel Xeon E5-2697 v4, 8 cores, 32 GB.
- .NET SDK 10.0.403, runtime 10.0.14.
- Publish: NativeAOT, `PublishAot=true`, `IlcOptimizationPreference=Speed`, `StripSymbols=true`.
- Each run uses a separate settings/draft directory.

## Cold start (empty state, 10 runs)

| Metric | Median | p95 | Min | Max |
| --- | ---: | ---: | ---: | ---: |
| first_window_ms | 390.6 | 396.3 | 386.1 | 396.3 |
| first_screen_ms | 431.3 | 453.7 | 423.7 | 453.7 |
| peak_ws_mb | 132.0 | 132.1 | 131.4 | 132.1 |

Budget 300 ms; measured 391 ms, misses the target. The virtual machine environment has startup jitter; the median is still above budget.

## Opening a 1.38 MB document (`--bench=open`, 5 runs)

Document: 1,397,538 bytes, 6,633 blocks, 603 H1 headings.

| Metric | Median | p95 | Min | Max |
| --- | ---: | ---: | ---: | ---: |
| open_ms | 4.8 | 5.4 | 4.1 | 5.4 |
| parse_ms | 98.2 | 99.3 | 96.9 | 99.3 |
| blocks | 6,633 | 6,633 | 6,633 | 6,633 |
| peak_ws_mb | 46.7 | 47.1 | 46.1 | 47.1 |

Parse budget 200 ms; met.

## Opening the same 1.38 MB document at startup (3 runs)

| Metric | Median | Min | Max |
| --- | ---: | ---: | ---: |
| first_window_ms | 376.2 | 371.8 | 381.0 |
| first_screen_ms | 644.0 | 638.2 | 651.7 |
| parse_ms | 123.7 | — | — |
| peak_ws_mb | 191.3 | — | 201.2 |

The 250 ms first-screen budget applies only to documents of up to 50 blocks; this document has 6,633 blocks, so that budget does not apply. **First screen 644 ms misses the target**.

## Pathological long document (100,000-line scale)

- 34,056 blocks.
- Parse on open 531.3 ms; parse on startup open 783.6 ms.
- First screen 1,465.1 ms; peak 256.9 MB.

## Package size

| Artifact | Size |
| --- | ---: |
| `AirMarkdown-0.1.0-win-x64.zip` | 18.7 MiB |
| `AirMarkdown-0.2.0-win-x64.zip` (GitHub Release, CI-built) | 19.41 MiB |
| `AirMarkdown-0.2.0-win-x64.zip` (local `pack.ps1`) | 18.71 MiB |
| `AirMarkdown-0.3.0-win-x64.zip` (GitHub Release, CI-built) | 19.52 MiB |
| `AirMarkdown-0.3.0-win-x64.zip` (local `pack.ps1`) | 18.82 MiB |
| `AirMarkdown-0.3.1-win-x64.zip` (local `pack.ps1`, unreleased) | 19.67 MiB |
| `AirMarkdown-0.4.2-win-x64.zip` (local `pack.ps1`, with math and Mermaid) | 24.05 MiB |

0.3.0 is published with SDK 10.0.404 (NativeAOT). The zip on GitHub Release `v0.3` is 20,468,459 bytes with SHA-256 `6430ae7720af5a4c02dd409b8a87fc95f51c7677d7d355f1c1d5f989058a78d1`; the one built locally by `pack.ps1` is 19,731,730 bytes with SHA-256 `c9fb55b91061512a284ac481bab61418240fa0a5e39e7f24fb2d00bafd8dd9d5`, and `--version` prints `AirMarkdown 0.3.0`. The size difference comes from different compression implementations; repacking also yields a different SHA (the NativeAOT output and zip timestamps are not byte-reproducible), and the size can differ by a few bytes.

The unreleased 0.3.1 local package built from `1dfd03e` is 20,627,185 bytes with SHA-256 `a6711b2b27eee9855a79b4ca3f7cebf641b2015beba83ccaa73c0f95315e1b3c`; `--version` prints `AirMarkdown 0.3.1`. It opens the 104-block showcase sample with a 3-run median first window of 384 ms, first screen 478 ms, parse 23.4 ms and peak working set 163 MB; the empty state is 378 ms first window / 407 ms first screen with a 151 MB peak. Empty-state memory is about the same as the previous local package, while the first window and first screen are faster; sample memory is unchanged within noise.

The 0.4.2 local `pack.ps1` package (with the math and Mermaid renderers) is 24.05 MiB. Since 0.4.2, `pack.ps1` uses the highest deflate level (`CompressionLevel.SmallestSize`); the default `Optimal` level is slightly over the 25 MiB budget.

0.2.0 is published with SDK 10.0.404 (NativeAOT, Speed, StripSymbols). The zip on the GitHub Release is 20,353,644 bytes with SHA-256 `d572016e5e1cc7c7f52a24951c7e4b7e22dfd224e1083e7349c7dc9d4a0398d0`; the one built locally with Windows PowerShell `Compress-Archive` is 19,619,323 bytes with SHA-256 `3598882d7824d6ec825e0d25a32b8acaa222a9fe6da0e2992a4750deaf25f7a7`. The different compression implementations explain the size difference; both unzip to the same four files, and `--version` reports `AirMarkdown 0.2.0` on both.

The zip budget is 25 MiB; met. The zip contains four files: exe, SkiaSharp, HarfBuzz, ANGLE; the 0.4.2 raw AOT publish directory is about 61 MB.

## Not measured

- P95 latency from keystroke to preview.
- Sustained scroll frame rate on a 1 MB document.
- Layout performance at 100% / 150% / 200% zoom.
- Cold-cache cold start numbers with the file system cache cleared.
- macOS / Linux / Windows arm64 performance.

## Conclusion

- 0.4.2: met package size and empty-state memory; missed the 300 ms first-window budget (430.5 ms local median) and the 200 ms parse budget on the 1.66 MB / 40,000-block stress document (767.6 ms). The 250 ms first-screen budget target is not met by the measured sample or stress rows; that budget is written for ≤ 50 blocks, so those rows are reported rather than graded as regressions.
- Earlier releases: met package size, empty-state memory and 1.38 MB parse; missed cold-start first window 391 ms and first-screen 644 ms as recorded above.
- Untested items are not recorded as passing.
