# 性能测量

[English](performance.md) | **中文**

这里只写实测值。没有测过的行写「未测量」。原始数据来自 `tools/bench.ps1`，key=value 由程序输出。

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
| `AirMarkdown-0.3.1-win-x64.zip`（本机 `pack.ps1`，未发布） | 18.93 MiB |

0.3.0 用 SDK 10.0.404 发布（NativeAOT）。GitHub Release `v0.3` 上的 zip 是 20,468,459 字节，SHA-256 `6430ae7720af5a4c02dd409b8a87fc95f51c7677d7d355f1c1d5f989058a78d1`；本机 `pack.ps1` 打出来是 19,731,730 字节，SHA-256 `c9fb55b91061512a284ac481bab61418240fa0a5e39e7f24fb2d00bafd8dd9d5`，`--version` 输出 `AirMarkdown 0.3.0`。两边压缩实现不同导致体积差异；重新打包也会得到不同的 SHA（NativeAOT 产物和 zip 时间戳不是字节可复现的），大小可能相差几个字节。

未发布的 0.3.1 本机包是 19,851,704 字节，SHA-256 `cfcbdbf43031421ad1dd1a945df1abc84e31d4648f3f9764d01e09b4e39f9d3c`，`--version` 输出 `AirMarkdown 0.3.1`。打开 104 块的示例文档，3 次中位数：首窗 415 ms、首屏 531 ms、解析 21.2 ms、峰值工作集 164 MB；空状态首窗 453 ms、首屏 486 ms、峰值 152 MB。空状态内存比上一版 0.3.1 包高约 20 MB，来自格式工具栏/侧栏控件和新增的 Markdig 扩展；示例文档内存仍在噪声范围内。

0.2.0 用 SDK 10.0.404 发布（NativeAOT、Speed、StripSymbols）。GitHub Release 上的 zip 是 20,353,644 字节，SHA-256 `d572016e5e1cc7c7f52a24951c7e4b7e22dfd224e1083e7349c7dc9d4a0398d0`；本机用 Windows PowerShell 的 `Compress-Archive` 打出来是 19,619,323 字节，SHA-256 `3598882d7824d6ec825e0d25a32b8acaa222a9fe6da0e2992a4750deaf25f7a7`。压缩实现不同导致体积差异，两边解压后都是同样四个文件，`--version` 都是 `AirMarkdown 0.2.0`。

zip 预算 25 MiB，达标。zip 包含 exe、SkiaSharp、HarfBuzz、ANGLE 四个文件；AOT 原始发布目录约 44 MB。

## 未测量

- 键入到预览的 P95 延迟。
- 1 MB 文档持续滚动帧率。
- 100% / 150% / 200% 缩放的布局性能。
- 冷启动文件系统缓存清空后的冷缓存数据。
- macOS / Linux / Windows arm64 性能。

## 结论

- 达标：包大小、空状态内存、1.38 MB 解析。
- 未达标：冷启动首窗 391 ms（目标 300 ms）、1.38 MB 文档首屏 644 ms（目标 250 ms）。
- 不把未测项目写成通过。
