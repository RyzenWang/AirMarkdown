# Performance Measurements

**English** | [中文](performance.zh-CN.md)

Only measured values appear here. Rows that have not been measured say "not measured". Raw data comes from `tools/bench.ps1`; the program writes the key=value output.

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
| `AirMarkdown-0.3.1-win-x64.zip` (local `pack.ps1`, unreleased) | 18.93 MiB |

0.3.0 is published with SDK 10.0.404 (NativeAOT). The zip on GitHub Release `v0.3` is 20,468,459 bytes with SHA-256 `6430ae7720af5a4c02dd409b8a87fc95f51c7677d7d355f1c1d5f989058a78d1`; the one built locally by `pack.ps1` is 19,731,730 bytes with SHA-256 `c9fb55b91061512a284ac481bab61418240fa0a5e39e7f24fb2d00bafd8dd9d5`, and `--version` prints `AirMarkdown 0.3.0`. The size difference comes from different compression implementations; repacking also yields a different SHA (the NativeAOT output and zip timestamps are not byte-reproducible), and the size can differ by a few bytes.

The unreleased 0.3.1 local package is 19,851,704 bytes with SHA-256 `cfcbdbf43031421ad1dd1a945df1abc84e31d4648f3f9764d01e09b4e39f9d3c`; `--version` prints `AirMarkdown 0.3.1`. It opens the 104-block showcase sample with a 3-run median first window of 415 ms, first screen 531 ms, parse 21.2 ms and peak working set 164 MB; the empty state is 453 ms first window / 486 ms first screen with a 152 MB peak. Empty-state memory is about 20 MB higher than the previous 0.3.1 package, from the format bar/sidebar controls and the extra Markdig extensions; sample memory is unchanged within noise.

0.2.0 is published with SDK 10.0.404 (NativeAOT, Speed, StripSymbols). The zip on the GitHub Release is 20,353,644 bytes with SHA-256 `d572016e5e1cc7c7f52a24951c7e4b7e22dfd224e1083e7349c7dc9d4a0398d0`; the one built locally with Windows PowerShell `Compress-Archive` is 19,619,323 bytes with SHA-256 `3598882d7824d6ec825e0d25a32b8acaa222a9fe6da0e2992a4750deaf25f7a7`. The different compression implementations explain the size difference; both unzip to the same four files, and `--version` reports `AirMarkdown 0.2.0` on both.

The zip budget is 25 MiB; met. The zip contains four files: exe, SkiaSharp, HarfBuzz, ANGLE; the raw AOT publish directory is about 44 MB.

## Not measured

- P95 latency from keystroke to preview.
- Sustained scroll frame rate on a 1 MB document.
- Layout performance at 100% / 150% / 200% zoom.
- Cold-cache cold start numbers with the file system cache cleared.
- macOS / Linux / Windows arm64 performance.

## Conclusion

- Met: package size, empty-state memory, 1.38 MB parse.
- Missed: cold-start first window 391 ms (target 300 ms), first screen for the 1.38 MB document 644 ms (target 250 ms).
- Untested items are not recorded as passing.
