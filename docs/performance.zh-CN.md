# 性能测量

[English](performance.md) | **中文**

这里只写实测值。没有测过的行写「未测量」。原始数据来自 `tools/bench.ps1`，key=value 由程序输出。

## 0.4.2 实测（2026-12-17，本机）

机器：Windows 10 19045，Intel Xeon E5-2697 v4（8 核），32 GB。.NET SDK 10.0.405，运行时 10.0.16。NativeAOT，Speed，StripSymbols。每项 5 次，每次独立设置/草稿目录。0.4.1 基线是 `v0.4.1` 标签（`af936bb`）的本机 `pack.ps1` 包；0.4.2 是本次发布改动的本机 NativeAOT 构建。

`tools/bench.ps1 -Runs 5 -Mode startup`，空状态：

| 指标 | 中位数 | p95 | 最小 | 最大 |
| --- | ---: | ---: | ---: | ---: |
| first_window_ms | 430.5 | 572.0 | 418.9 | 572.0 |
| first_screen_ms | 483.8 | 617.1 | 471.6 | 617.1 |
| peak_ws_mb | 137.8 | 137.8 | 137.3 | 137.8 |

`tools/bench.ps1 -Runs 5 -Mode startup -File tests/Assets/sample.md`（4,362 字节，104 块）：

| 指标 | 中位数 | p95 | 最小 | 最大 |
| --- | ---: | ---: | ---: | ---: |
| first_window_ms | 417.1 | 433.9 | 410.9 | 433.9 |
| first_screen_ms | 570.1 | 586.2 | 562.5 | 586.2 |
| parse_ms | 23.4 | 33.7 | 21.9 | 33.7 |
| blocks | 104 | 104 | 104 | 104 |
| peak_ws_mb | 171.1 | 171.1 | 170.7 | 171.1 |

`tools/bench.ps1 -Runs 5 -Mode open -File artifacts/verify/big.md`（本地生成、被 Git 忽略的压力文档；1,657,358 字节，40,000 块）：

| 指标 | 中位数 | p95 | 最小 | 最大 |
| --- | ---: | ---: | ---: | ---: |
| open_ms | 10.4 | 195.3 | 9.9 | 195.3 |
| parse_ms | 767.6 | 782.0 | 748.8 | 782.0 |
| blocks | 40,000 | 40,000 | 40,000 | 40,000 |
| peak_ws_mb | 123.2 | 123.2 | 123.2 | 123.2 |

`tools/bench.ps1 -Runs 5 -Mode startup -File artifacts/verify/big.md`（同一压力文档）：

| 指标 | 中位数 | p95 | 最小 | 最大 |
| --- | ---: | ---: | ---: | ---: |
| first_window_ms | 414.0 | 464.1 | 411.5 | 464.1 |
| first_screen_ms | 1,496.3 | 1,527.0 | 1,460.0 | 1,527.0 |
| parse_ms | 807.5 | 855.8 | 795.3 | 855.8 |
| blocks | 40,000 | 40,000 | 40,000 | 40,000 |
| peak_ws_mb | 279.7 | 280.7 | 279.1 | 280.7 |

同一台机器、同一输入下 0.4.1 → 0.4.2（中位数）：

| 场景 / 指标 | 0.4.1 | 0.4.2 | 变化 |
| --- | ---: | ---: | ---: |
| 空状态：first_window_ms | 433.0 | 430.5 | −0.6% |
| 空状态：first_screen_ms | 500.5 | 483.8 | −3.3% |
| 空状态：peak_ws_mb | 137.7 | 137.8 | +0.1 MB |
| 示例：first_window_ms | 420.8 | 417.1 | −0.9% |
| 示例：first_screen_ms | 575.3 | 570.1 | −0.9% |
| 示例：parse_ms | 21.8 | 23.4 | +1.6 ms |
| 示例：peak_ws_mb | 170.9 | 171.1 | +0.2 MB |

差异在运行噪声范围内；本次新增的是跨块选择、代码块换行、历史面板等界面能力，不在空状态启动路径上。本机两版的空状态 p95 抖动都较明显，不是 0.4.2 独有的回归。大文档是本地忽略的 40,000 块压力样本，不是 0.2 节的 1.2 MB / 6,600 块样本，不能直接与那一行对比。

## 0.2.0 实测（2026-12-01，本机）

机器：Windows 11 26300，AMD Ryzen 9 5900X（12 核），32 GB。SDK 10.0.404，运行时 10.0.15。发布同下（NativeAOT，Speed，StripSymbols）。

`tools/bench.ps1 -Runs 5 -Mode startup`，空状态：

| 指标 | 中位数 | p95 | 最小 | 最大 |
| --- | ---: | ---: | ---: | ---: |
| first_window_ms | 162.4 | 220.2 | 154.4 | 220.2 |
| first_screen_ms | 184.5 | 247.2 | 170.6 | 247.2 |
| peak_ws_mb | 146.4 | 146.5 | 145.8 | 146.5 |

`tools/bench.ps1 -Runs 5 -Mode startup -File <1.2 MB, 6600 blocks>`：

| 指标 | 中位数 | p95 | 最小 | 最大 |
| --- | ---: | ---: | ---: | ---: |
| first_window_ms | 162.5 | 168.1 | 156.2 | 168.1 |
| first_screen_ms | 277.4 | 286.5 | 268.8 | 286.5 |
| parse_ms | 63.9 | 67.0 | 56.3 | 67.0 |
| blocks | 6600 | 6600 | 6600 | 6600 |
| peak_ws_mb | 180.9 | 184.7 | 180.7 | 184.7 |

同一台机器上 0.2 优化前后对比（同一份 1.2 MB 文档）：

| 指标 | 优化前 | 优化后 | 变化 |
| --- | ---: | ---: | ---: |
| first_window_ms | 173.1 | 162.5 | −6% |
| first_screen_ms | 342.2 | 277.4 | −19% |
| peak_ws_mb | 186.1 | 180.9 | −3% |

优化内容：打开文档时防抖计时器会再解析一遍并取消第一次解析（已修）；1 MB 以上文档不自动换行（自动换行是编辑器首次布局里最贵的部分）；`AIRMARKDOWN_PROFILE=1` 可复现分阶段耗时。

## 0.1.0 实测（旧机器，保留作对照）

## 机器

- Windows 10 19045，Intel Xeon E5-2697 v4，8 核，32 GB。
- .NET SDK 10.0.403，运行时 10.0.14。
- 发布：NativeAOT，`PublishAot=true`，`IlcOptimizationPreference=Speed`，`StripSymbols=true`。
- 每次运行使用独立的设置/草稿目录。

## 冷启动（空状态，10 次）

| 指标 | 中位数 | p95 | 最小 | 最大 |
| --- | ---: | ---: | ---: | ---: |
| first_window_ms | 390.6 | 396.3 | 386.1 | 396.3 |
| first_screen_ms | 431.3 | 453.7 | 423.7 | 453.7 |
| peak_ws_mb | 132.0 | 132.1 | 131.4 | 132.1 |

预算 300 ms；实测 391 ms，未达标。虚拟机环境有启动抖动；中位数仍高于预算。

## 打开 1.38 MB 文档（`--bench=open`，5 次）

文档：1,397,538 字节，6,633 块，603 个 H1。

| 指标 | 中位数 | p95 | 最小 | 最大 |
| --- | ---: | ---: | ---: | ---: |
| open_ms | 4.8 | 5.4 | 4.1 | 5.4 |
| parse_ms | 98.2 | 99.3 | 96.9 | 99.3 |
| blocks | 6,633 | 6,633 | 6,633 | 6,633 |
| peak_ws_mb | 46.7 | 47.1 | 46.1 | 47.1 |

解析预算 200 ms，达标。

## 启动打开同一份 1.38 MB 文档（3 次）

| 指标 | 中位数 | 最小 | 最大 |
| --- | ---: | ---: | ---: |
| first_window_ms | 376.2 | 371.8 | 381.0 |
| first_screen_ms | 644.0 | 638.2 | 651.7 |
| parse_ms | 123.7 | — | — |
| peak_ws_mb | 191.3 | — | 201.2 |

首屏预算 250 ms 只适用于 50 块以内；这份文档 6,633 块，不能套用该预算。**首屏 644 ms 未达标**。

## 病态长文档（10 万行级）

- 34,056 块。
- 打开解析 531.3 ms；启动打开解析 783.6 ms。
- 首屏 1,465.1 ms；峰值 256.9 MB。

## 包大小

| 产物 | 大小 |
| --- | ---: |
| `AirMarkdown-0.1.0-win-x64.zip` | 18.7 MiB |
| `AirMarkdown-0.2.0-win-x64.zip`（GitHub Release，CI 打包） | 19.41 MiB |
| `AirMarkdown-0.2.0-win-x64.zip`（本机 `pack.ps1`） | 18.71 MiB |
| `AirMarkdown-0.3.0-win-x64.zip`（GitHub Release，CI 打包） | 19.52 MiB |
| `AirMarkdown-0.3.0-win-x64.zip`（本机 `pack.ps1`） | 18.82 MiB |
| `AirMarkdown-0.3.1-win-x64.zip`（本机 `pack.ps1`，未发布） | 19.67 MiB |
| `AirMarkdown-0.4.2-win-x64.zip`（本机 `pack.ps1`，含数学与 Mermaid） | 24.05 MiB |

0.3.0 用 SDK 10.0.404 发布（NativeAOT）。GitHub Release `v0.3` 上的 zip 是 20,468,459 字节，SHA-256 `6430ae7720af5a4c02dd409b8a87fc95f51c7677d7d355f1c1d5f989058a78d1`；本机 `pack.ps1` 打出来是 19,731,730 字节，SHA-256 `c9fb55b91061512a284ac481bab61418240fa0a5e39e7f24fb2d00bafd8dd9d5`，`--version` 输出 `AirMarkdown 0.3.0`。两边压缩实现不同导致体积差异；重新打包也会得到不同的 SHA（NativeAOT 产物和 zip 时间戳不是字节可复现的），大小可能相差几个字节。

未发布的 0.3.1 本机包由 `1dfd03e` 构建，大小 20,627,185 字节，SHA-256 `a6711b2b27eee9855a79b4ca3f7cebf641b2015beba83ccaa73c0f95315e1b3c`，`--version` 输出 `AirMarkdown 0.3.1`。打开 104 块的示例文档，3 次中位数：首窗 384 ms、首屏 478 ms、解析 23.4 ms、峰值工作集 163 MB；空状态首窗 378 ms、首屏 407 ms、峰值 151 MB。空状态内存与上一个本机包大致相同，首窗和首屏更快；示例文档内存的变化在噪声范围内。

0.4.2 的本机 `pack.ps1` 包（含数学与 Mermaid 渲染器）为 24.05 MiB。`pack.ps1` 从 0.4.2 起改用 deflate 最高级别（`CompressionLevel.SmallestSize`）；默认 `Optimal` 级别会略高于 25 MiB 预算。

0.2.0 用 SDK 10.0.404 发布（NativeAOT、Speed、StripSymbols）。GitHub Release 上的 zip 是 20,353,644 字节，SHA-256 `d572016e5e1cc7c7f52a24951c7e4b7e22dfd224e1083e7349c7dc9d4a0398d0`；本机用 Windows PowerShell 的 `Compress-Archive` 打出来是 19,619,323 字节，SHA-256 `3598882d7824d6ec825e0d25a32b8acaa222a9fe6da0e2992a4750deaf25f7a7`。压缩实现不同导致体积差异，两边解压后都是同样四个文件，`--version` 都是 `AirMarkdown 0.2.0`。

zip 预算 25 MiB，达标。zip 包含 exe、SkiaSharp、HarfBuzz、ANGLE 四个文件；0.4.2 的 AOT 原始发布目录约 61 MB。

## 未测量

- 键入到预览的 P95 延迟。
- 1 MB 文档持续滚动帧率。
- 100% / 150% / 200% 缩放的布局性能。
- 冷启动文件系统缓存清空后的冷缓存数据。
- macOS / Linux / Windows arm64 性能。

## 结论

- 0.4.2：包大小和空状态内存达标；本机冷启动首窗中位数 430.5 ms 未达到 300 ms 预算；1.66 MB / 40,000 块压力文档解析 767.6 ms，未达到 200 ms 的解析预算；示例与压力文档的首屏都没有达到 250 ms，该预算原本只针对 ≤50 块，因此这两行只报告而不按回归判定。
- 更早版本：包大小、空状态内存和 1.38 MB 文档解析达标；冷启动首窗 391 ms、首屏 644 ms 未达标（见上文记录）。
- 不把未测项目写成通过。
