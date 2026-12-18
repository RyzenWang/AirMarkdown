# Packaging and Shipping

**English** | [中文](shipping.zh-CN.md)

## Current state (0.2.0)

What was actually done:

- Release build with 0 warnings.
- `dotnet test -c Release` passes: 71 in Core, 22 in App, 93 total.
- Windows x64 NativeAOT publish succeeded and launched.
- `AirMarkdown-0.2.0-win-x64.zip` produced: 18.71 MiB on this machine, 19.41 MiB on the GitHub Release (packaged by CI); after extraction `--version` outputs `AirMarkdown 0.2.0`, and launching it with a file shows the correct window title.
- GitHub Release `v0.2.0` has been published, with assets `AirMarkdown-0.2.0-win-x64.zip` and `SHA256SUMS.txt`; the checksum matches the file, and running `--version` after downloading and extracting is correct.
- Local verification only produces the portable zip; MSIX is not part of the local packaging flow.
- Single-instance forwarding, path launch, version output and bench output were verified manually.
- Verified on Windows: theme switching, recent files, opening a file, canceling and reopening the folder picker.

What was not done:

- No MSIX was generated locally; MSIX is built only when `store.yml` is triggered manually.
- WACK was not run, and the MSIX was not installed, launched or submitted to Partner Center.
- No launch verification on macOS / Linux / Windows arm64; CI only compiles and tests, and does not package installers for these platforms.
- No signing or notarization; the portable build is an unsigned binary.
- No file association registration (the portable build does not change system associations; the MSIX manifest declares associations, but this was not verified by installation).
- No full acceptance run on real Store certification machines, at 150% / 200% scaling, or with input methods on all three platforms.

## Artifact naming

```text
AirMarkdown-0.2.0-win-x64.zip
AirMarkdown-0.2.0-win-arm64.zip
AirMarkdown-0.2.0-osx-arm64.zip
AirMarkdown-0.2.0-osx-x64.zip
AirMarkdown-0.2.0-linux-x64.zip
AirMarkdown-0.2.0-linux-arm64.zip
```

Currently only the win-x64 portable zip is published. MSIX is generated only in the Partner Center flow and is not attached to GitHub Releases.

## Release flow (GitHub Actions)

Workflow responsibilities:

- `build.yml`: restore / build / test on Windows + Linux, runs on every push and PR; Windows also runs the self-driven real-process lifecycle smoke (`tools/smoke-lifecycle.ps1 -SelfDriven`), covering plain close, palette-open close and dirty-document Discard; it is the pre-release signal.
- `macos.yml`: macOS has its own workflow, best effort. When Apple Silicon host runner capacity is insufficient, the job queues for about 15 minutes and is then canceled (no runner, 0 steps, no logs); this is a GitHub infrastructure issue, not a build failure. It affects neither `build` nor releases; just rerun this workflow when a runner is available.
- `release.yml`: triggered by `v*` tags, runs tests and the self-driven lifecycle smoke (`-SelfDriven`), builds only win-x64, then creates a GitHub Release. Its title is the tag name, its body comes from the matching `CHANGELOG.md` section (via `packaging/scripts/release-notes.ps1`), and it uploads the zip and `SHA256SUMS.txt`.
- `store.yml`: manual trigger, builds the MSIX (not attached to a Release).

To manually re-run a release for an existing tag:

```powershell
gh workflow run release.yml --ref main -f tag=v0.2.0
```

When triggered manually, the workflow definition comes from `main`, but both `checkout` and the Release use the tag pointed to by the `tag` input, so artifacts and tag stay consistent. The Release job fails outright when the win-x64 package is missing, so it never publishes an empty or incomplete Release.

## Local packaging (Windows x64)

```powershell
pwsh packaging/scripts/pack.ps1 -Rid win-x64
```

Run the close/lifecycle smoke against a built app executable:

```powershell
pwsh tools/smoke-lifecycle.ps1 -Exe "src/AirMarkdown.App/bin/Release/net10.0/AirMarkdown.exe"
```

In an interactive desktop session the default run uses UI Automation for the inner gestures and covers plain close, closing with the command palette open, and dirty-document Discard. On a non-interactive CI runner add `-SelfDriven`: the app performs the inner gesture through `AIRMARKDOWN_SMOKE_SCENARIO`, while the script still owns the real process launch/close and verifies the file stayed untouched. `-PlainOnly` remains as a fast launch/close subset.

Preview the release notes generated for a tag without touching GitHub:

```powershell
pwsh packaging/scripts/release-notes.ps1 -Tag v0.4.2 -Output release-notes.md
```

The script does three things:

1. `dotnet publish` with `PublishAot=true` and `StripSymbols=true`.
2. Compresses `artifacts\publish\win-x64` into a zip.
3. Writes `artifacts\SHA256SUMS.txt`.

Packaging requires:

- .NET SDK 10.
- MSVC and the Windows SDK from Visual Studio 2022 Build Tools.
- Adding the VC/SDK bin directories to PATH after `vcvars64.bat`; verified with the local script.

Consequence of not signing the local package: Windows SmartScreen blocks it once on first run.

## Folder picker

On Windows, Avalonia's `StorageProvider.OpenFolderPickerAsync` is not used; `WindowsFolderPicker` (the shell's `SHBrowseForFolder`) is used instead. The reason is that under NativeAOT, canceling the folder dialog and reopening it once triggered `InvalidCastException`; after switching to the shell dialog, repeated cancel/reopen cycles have been verified on real hardware.

macOS / Linux still use Avalonia's `StorageProvider`.

## MSIX (Store only)

The template is at `packaging/msix/AppxManifest.xml`:

- `runFullTrust`
- `internetClient`: only for downloading remote images in previews; there is no telemetry, update check or account
- File associations: `.md` / `.markdown` / `.mdown` / `.mkd`, registered only, not claiming the default

Command:

```powershell
pwsh packaging/scripts/build-msix.ps1 -Version 1.0.0.0
```

- The MSIX version is independent of the app version: `1.0.0.0` the first time, then the last segment is incremented by 1 for each submission.
- 0.2 local verification does not build the MSIX. The template follows Store requirements but has not been validated by WACK, installation or certification; run `store.yml` only when preparing to submit to the Store.
- `internetClient` in the manifest is needed for remote images; the MSIX has not been verified by installation.

`.github/workflows/store.yml`: manual trigger, Windows x64 MSIX + WACK; Partner Center submission is still manual.

## Network check

```powershell
rg -n "HttpClient|WebRequest|WebClient|Socket|Dns\." src tests
```

Expected: `HttpClient` appears only in `RemoteImageLoader`; there is no telemetry, update check or background sync.

Manual check: open a document containing remote images and confirm the images are downloaded and displayed; with the network disconnected, a failure placeholder is shown; exporting to HTML does not silently request images. Remote images are the only network behavior.

## Crash log

```text
%APPDATA%\AirMarkdown\error.log
```

Records unhandled exceptions, unobserved Task exceptions and UI thread exceptions. Stack trace name generation is enabled for AOT; logs are not uploaded.

## Known risks

- MSIX is unsigned, not WACK-verified and not installed.
- macOS / Linux only compile and test, with no launch verification and no installer packages; Windows arm64 is not built.
- The Windows portable build is unsigned.
- Measured on this machine for 0.2: 162 ms for the first window in the empty state, 277 ms to first screen for a 1.2 MB document (0.1 was 391 ms / 644 ms on an older Xeon machine).
- 644 ms to first screen for a 1.38 MB document, missing the 250 ms target (that target originally applied only to documents with up to 50 blocks).
