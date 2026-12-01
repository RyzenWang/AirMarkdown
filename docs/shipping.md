# 打包与发布

## 当前状态（0.2.0）

实际做过的：

- Release 构建 0 警告。
- `dotnet test -c Release` 通过：Core 71 个、App 22 个，共 93 个。
- Windows x64 NativeAOT 发布成功并启动。
- `AirMarkdown-0.2.0-win-x64.zip` 生成，18.71 MiB；解压后 `--version` 输出 `AirMarkdown 0.2.0`，带文件启动窗口标题正确。
- 本地验证只打便携 zip；MSIX 不在本地打包流程里。
- 单实例转发、路径启动、版本输出、bench 输出手工验证。
- Windows 上验证：主题切换、最近文件、打开文件、打开文件夹取消/重开。

没有做的：

- 没有在本地生成 MSIX；MSIX 只在 `store.yml` 手动触发时构建。
- 没有跑 WACK，也没有安装、启动或 Partner Center 提交 MSIX。
- 没有 macOS / Linux / Windows arm64 构建与启动验证。
- 没有签名、公证；便携版是未签名二进制。
- 没有文件关联注册（便携版不会改系统关联；MSIX 清单声明了关联，但未安装验证）。
- 没有在真实 Store 认证机、150% / 200% 缩放、三平台输入法上跑完整验收。

## 产物命名

```text
AirMarkdown-0.1.0-win-x64.zip
AirMarkdown-0.1.0-win-arm64.zip
AirMarkdown-0.1.0-osx-arm64.zip
AirMarkdown-0.1.0-osx-x64.zip
AirMarkdown-0.1.0-linux-x64.zip
AirMarkdown-0.1.0-linux-arm64.zip
```

当前只发布 win-x64 portable zip。MSIX 只在 Partner Center 流程中生成，不挂 GitHub Release。

## 本地打包（Windows x64）

```powershell
pwsh packaging/scripts/pack.ps1 -Rid win-x64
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
- 0.1 本地验证不构建 MSIX。模板按 Store 要求写，但未经 WACK、安装或认证验证；只有准备提交 Store 时才运行 `store.yml`。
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
- macOS / Linux / arm64 未构建。
- Windows 便携版未签名。
- 0.2 在本机实测：空状态首窗 162 ms、1.2 MB 文档首屏 277 ms（0.1 在旧 Xeon 机器上是 391 ms / 644 ms）。
- 1.38 MB 文档首屏 644 ms，未达到 250 ms 目标（该目标原本只适用于 50 块内的文档）。
