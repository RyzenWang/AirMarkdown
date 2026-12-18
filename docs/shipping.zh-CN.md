# 打包与发布

[English](shipping.md) | **中文**

## 当前状态（0.2.0）

实际做过的：

- Release 构建 0 警告。
- `dotnet test -c Release` 通过：Core 71 个、App 22 个，共 93 个。
- Windows x64 NativeAOT 发布成功并启动。
- `AirMarkdown-0.2.0-win-x64.zip` 生成：本机 18.71 MiB，GitHub Release（CI 打包）19.41 MiB；解压后 `--version` 输出 `AirMarkdown 0.2.0`，带文件启动窗口标题正确。
- GitHub Release `v0.2.0` 已发布，资产为 `AirMarkdown-0.2.0-win-x64.zip` 与 `SHA256SUMS.txt`；校验和与文件一致，下载后解压运行 `--version` 正确。
- 本地验证只打便携 zip；MSIX 不在本地打包流程里。
- 单实例转发、路径启动、版本输出、bench 输出手工验证。
- Windows 上验证：主题切换、最近文件、打开文件、打开文件夹取消/重开。

没有做的：

- 没有在本地生成 MSIX；MSIX 只在 `store.yml` 手动触发时构建。
- 没有跑 WACK，也没有安装、启动或 Partner Center 提交 MSIX。
- 没有在 macOS / Linux / Windows arm64 上启动验证；CI 只做编译与测试，不为这些平台打安装包。
- 没有签名、公证；便携版是未签名二进制。
- 没有文件关联注册（便携版不会改系统关联；MSIX 清单声明了关联，但未安装验证）。
- 没有在真实 Store 认证机、150% / 200% 缩放、三平台输入法上跑完整验收。

## 产物命名

```text
AirMarkdown-0.2.0-win-x64.zip
AirMarkdown-0.2.0-win-arm64.zip
AirMarkdown-0.2.0-osx-arm64.zip
AirMarkdown-0.2.0-osx-x64.zip
AirMarkdown-0.2.0-linux-x64.zip
AirMarkdown-0.2.0-linux-arm64.zip
```

当前只发布 win-x64 portable zip。MSIX 只在 Partner Center 流程中生成，不挂 GitHub Release。

## 发布流程（GitHub Actions）

工作流分工：

- `build.yml`：Windows + Linux 的 restore / build / test，每次 push 和 PR 都跑，是发版前的信号；Windows 还会运行自驱动的真实进程生命周期冒烟（`tools/smoke-lifecycle.ps1 -SelfDriven`），覆盖普通关闭、命令面板打开时关闭、未保存点击丢弃。
- `macos.yml`：macOS 单独一个工作流，best effort。宿主 Apple Silicon runner 容量不足时，作业会排队约 15 分钟后被取消（没有 runner、0 个步骤、没有日志），这是 GitHub 基础设施问题，不是构建失败。它既不影响 `build`，也不影响发版；runner 可用时重跑这个工作流即可。
- `release.yml`：`v*` 标签触发，先跑测试和自驱动的生命周期冒烟（`-SelfDriven`），再只构建 win-x64，然后创建 GitHub Release。标题使用标签名，正文从对应标签的 `CHANGELOG.md` 段落生成（`packaging/scripts/release-notes.ps1`），并上传 zip 与 `SHA256SUMS.txt`。
- `store.yml`：手动触发，构建 MSIX（不挂 Release）。

手动补发一个已经存在的标签：

```powershell
gh workflow run release.yml --ref main -f tag=v0.2.0
```

手动触发时，工作流定义取自 `main`，但 `checkout` 和 Release 都用 `tag` 输入指向的标签，所以产物和标签保持一致。Release 作业在缺少 win-x64 包时直接失败，不会发布空的或不完整的 Release。

## 本地打包（Windows x64）

```powershell
pwsh packaging/scripts/pack.ps1 -Rid win-x64
```

对构建出的应用执行关闭 / 生命周期冒烟：

```powershell
pwsh tools/smoke-lifecycle.ps1 -Exe "src/AirMarkdown.App/bin/Release/net10.0/AirMarkdown.exe"
```

在交互式桌面会话中默认用 UI Automation 完成内部操作，覆盖普通关闭、命令面板打开时关闭和未保存点击丢弃。在无交互桌面的 CI runner 上加 `-SelfDriven`：应用通过 `AIRMARKDOWN_SMOKE_SCENARIO` 自驱动打开命令面板或选择丢弃，脚本仍负责真实进程的启动/关闭并验证磁盘文件未变。`-PlainOnly` 保留为只测启动/关闭的快速子集。

只预览某个标签将生成的 Release notes（不操作 GitHub）：

```powershell
pwsh packaging/scripts/release-notes.ps1 -Tag v0.4.2 -Output release-notes.md
```

脚本做三件事：

1. `dotnet publish`，`PublishAot=true`、`StripSymbols=true`。
2. 把 `artifacts\publish\win-x64` 压缩成 zip。
3. 写 `artifacts\SHA256SUMS.txt`。

打包需要：

- .NET SDK 10。
- Visual Studio 2022 Build Tools 的 MSVC 和 Windows SDK。
- 在 `vcvars64.bat` 之后把 VC/SDK 的 bin 放进 PATH；本机脚本已验证。

本地包不签名的后果：Windows SmartScreen 首次运行会拦一次。

## 文件夹选择

Windows 上不使用 Avalonia `StorageProvider.OpenFolderPickerAsync`，而是走 `WindowsFolderPicker`（shell `SHBrowseForFolder`）。原因是在 NativeAOT 下，取消文件夹对话框后重开曾触发 `InvalidCastException`；换成 shell 对话框后连续取消/重开已实机验证。

macOS / Linux 仍走 Avalonia `StorageProvider`。

## MSIX（仅 Store）

模板在 `packaging/msix/AppxManifest.xml`：

- `runFullTrust`
- `internetClient`：只为预览里的远程图片下载；没有遥测、更新检查或账号
- 文件关联：`.md` / `.markdown` / `.mdown` / `.mkd`，只注册，不抢默认

命令：

```powershell
pwsh packaging/scripts/build-msix.ps1 -Version 1.0.0.0
```

- MSIX 版本独立于应用版本：首次 `1.0.0.0`，之后每次提交最后一段 +1。
- 0.2 本地验证不构建 MSIX。模板按 Store 要求写，但未经 WACK、安装或认证验证；只有准备提交 Store 时才运行 `store.yml`。
- 清单里的 `internetClient` 是远程图片需要的；MSIX 未安装验证。

`.github/workflows/store.yml`：手动触发，Windows x64 MSIX + WACK；Partner Center 仍手动提交。

## 网络检查

```powershell
rg -n "HttpClient|WebRequest|WebClient|Socket|Dns\." src tests
```

期望：`HttpClient` 只出现在 `RemoteImageLoader`；没有遥测、更新检查或后台同步。

手工检查：打开含远程图片的文档，确认图片下载后显示；断网时显示失败占位符；导出 HTML 不静默请求图片。远程图片是唯一的网络行为。

## 崩溃日志

```text
%APPDATA%\AirMarkdown\error.log
```

记录未处理异常、未观察 Task 异常和 UI 线程异常。AOT 已打开堆栈名称生成；日志不上传。

## 已知风险

- MSIX 未签名、未 WACK、未安装。
- macOS / Linux 只做编译与测试，没有启动验证，也没有打安装包；Windows arm64 没有构建。
- Windows 便携版未签名。
- 0.2 在本机实测：空状态首窗 162 ms、1.2 MB 文档首屏 277 ms（0.1 在旧 Xeon 机器上是 391 ms / 644 ms）。
- 1.38 MB 文档首屏 644 ms，未达到 250 ms 目标（该目标原本只适用于 50 块内的文档）。
