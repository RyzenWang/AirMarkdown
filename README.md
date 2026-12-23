<div align="center">

# AirMarkdown

**English** | [中文](README.zh-CN.md)

[![CI](https://img.shields.io/github/actions/workflow/status/RyzenWang/AirMarkdown/build.yml?branch=main&label=CI)](https://github.com/RyzenWang/AirMarkdown/actions/workflows/build.yml)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com/)
[![Avalonia 12.2](https://img.shields.io/badge/Avalonia-12.2-8B5CF6)](https://avaloniaui.net/)
[![License: MIT](https://img.shields.io/badge/license-MIT-3DA639)](LICENSE)
[![Platform: Windows x64](https://img.shields.io/badge/platform-Windows%20x64-E05D44)](https://github.com/RyzenWang/AirMarkdown/releases/latest)

Open a folder, write one `.md`, save it where it was.

</div>

Source and preview sit side by side. There is no WYSIWYG. Remote images referenced by a document are downloaded over HTTPS; the app does not check for updates, phone home, or require an account.

![AirMarkdown split view](docs/images/mainwindow.png)

![AirMarkdown dark theme](docs/images/mainwindow-dark.png)

This is 0.4.2, an early build for daily trial. It does not try to out-feature Typora; it tries to win on startup, package size, remote-image preview and clean Markdown source.

## Run it

The current version is 0.4.2. Its Windows x64 portable zip is:

```text
AirMarkdown-0.4.2-win-x64.zip
```

0.4.2 corresponds to the `v0.4.2` tag; from an x64 Visual Studio Build Tools environment, build the zip locally with `pwsh packaging/scripts/pack.ps1 -Rid win-x64`, which also writes `SHA256SUMS.txt` under `artifacts/`. The previous release is [v0.4.1](https://github.com/RyzenWang/AirMarkdown/releases/tag/v0.4.1), which ships 0.4.1.

Unzip it and run `AirMarkdown.exe`. The portable build does not register file associations and does not take over `.md` files. Local validation packs only this zip; MSIX is built only for Microsoft Store submission (`store.yml`), not by the local pack script.

The package is unsigned. Windows SmartScreen will warn on first launch; choose “More info → Run anyway” only if you trust the download.

macOS, Linux and Windows arm64 builds have not been built or launched locally, so they are not in a release.

## What 0.4.2 does

- Opens `.md` / `.markdown` / `.mdown` / `.mkd` from the command line, drag and drop, a file picker, and a 10-item recent list.
- Folder sidebar: Markdown files and subfolders only, natural order (`ch2` before `ch10`), refreshed automatically for changes anywhere in the subtree; `F5` forces it. Subfolder expansion is remembered, the current file's folder chain opens automatically, and filtering searches hidden descendants while keeping their ancestor folders. The arrow beside the folder name, the empty-folder button, `Alt+Up` and the command palette all return to the parent folder.
- Editor: Markdown highlighting, soft wrap, 4-space indent, undo/redo, find and replace, optional compact line numbers, font size.
- Preview: headings, paragraphs, emphasis, strikethrough, inline code, fenced and indented code, quotes, nested lists, task lists, tables, links, local images, autolinks, rules.
- Markdown extras: YAML front matter as a collapsible metadata card, footnotes (multi-paragraph and lists included, with backlinks), definition lists with nested blocks, GitHub alerts (`> [!NOTE]`), heading anchors with `#link` jumps, and `Ctrl+Shift+T` to insert or update a table of contents.
- Math and Mermaid: inline `$...$`, standalone `$$...$$`, and `math` / `latex` / `tex` fences are typeset offline by CSharpMath; `mermaid` fences are rendered to SVG by Mermaider, covering 24 major diagram types such as flowcharts, sequence/class/state/ER diagrams, Gantt and pie charts. Failed renders fall back to source.
- Inline extras: `==highlight==`, `^superscript^`, `~subscript~`, `++inserted++` and `:smile:` emoji shortcodes.
- Task list checkboxes are clickable and keyboard operable: the preview writes `[ ]` / `[x]` back into the source.
- Images may use relative paths, absolute paths or `file://`; `{width=… height=… align=…}` sets the size (pixels or percent), and an image wrapped in a link opens that link.
- `Ctrl+Shift+A` copies the anchor of the heading under the caret.
- A format bar above the editor covers bold/italic/strikethrough, inline code, links, headings, lists, quotes, tasks, tables, images and rules; pressing Enter in a list continues it.
- The sidebar creates, renames and deletes files in the open folder; F2 and Delete work on the selection.
- YAML front matter opens a key/value editor; a generated table of contents updates itself when headings change; an image title (`![alt](src "caption")`) becomes the visible caption.
- Inline `<mark>`, `<sub>`, `<sup>`, `<kbd>`, `<u>` and `<s>` render in preview and export; other inline HTML still shows as source.
- Tabs: each tab keeps its own undo history, caret and scroll position. Opening a file that is already open switches to it.
- Edit / split / preview, cycled with `Ctrl+E`; the splitter clamps to 25%–75% and double-click resets it.
- `Ctrl+V` with an image on the clipboard writes `assets/pasted-<timestamp>.png` beside the document and links it; dropped image files are linked the same way.
- Save: atomic write, original encoding and newline preserved, external-change prompt, unsaved prompt, a draft every 5 seconds, crash-draft recovery.
- A file changed outside the editor reloads itself while the buffer is clean; unsaved edits are kept.
- Single-file HTML export: inline CSS, small images as base64 (or every image with the setting), semantic nested lists, footnotes with backlinks, definition lists, alerts, heading ids, image sizes, light/dark math and Mermaid images, no scripts.
- Grid tables with multi-line cells; `Alt+Enter` / `Alt+Backspace` add/remove rows, `Alt+Right` / `Alt+Left` add/remove columns, `Alt+A` cycles alignment.
- Pasting HTML from a browser converts headings, emphasis, links, code blocks and lists to Markdown.
- Heading generic attributes `{#custom-id .class}`, abbreviations (`*[HTML]: ...`), citations (`""...""`), figures (`^^^` blocks), smart punctuation (quotes, dashes, ellipses).
- `Ctrl+P` opens a print/PDF view in the default browser.
- Code highlighting covers 26 languages, including YAML, TOML, Rust, Go, Java, Kotlin, Swift, PHP, Ruby, C/C++, PowerShell and diff.
- Chinese and English at runtime; light / dark.
- Preview links open on left-click: http/https/mailto go to the system browser, relative Markdown files open inside the app, other relative files go to the system application, and `#anchors` scroll.
- A second launch forwards its file path to the running window.
- Clear Air visual refresh: blue gradient accents, floating sidebar and main cards, a centred command trigger, and quieter hierarchy throughout.
- The top bar is reduced to the sidebar toggle, view switcher and More; the More menu groups icon-led actions with shortcuts, lets Language and Theme expand to show their current value, and scrolls in the minimum-height window.
- Command palette (`Ctrl+Shift+P`) covers files, recent files and commands; folder search (`Ctrl+Shift+F`) shows matches across Markdown files and jumps to the line.
- Sidebar tabs for Files / Outline / Recent / Search: collapse or drag it wider, filter files, expand/collapse subfolders, create/rename/delete files and folders, and drag a file onto a folder to move it. New folder is also available from the command palette.
- The format bar is grouped into paragraph style, text and insert menus; selecting text shows a compact format toolbar; typing `/` at the start of a line opens the insert menu.
- Find bar supports match case, whole word, regular expressions, selection-only scope, replace, replace all and match counts.
- Tabs can be dragged to reorder, closed with the middle mouse button or via “close others”; the next launch restores open tabs with their caret and scroll positions.
- Focus writing (`F11`) hides chrome, centres the caret and highlights the current paragraph; `Esc` exits. Reading progress appears in the preview header, images click to zoom, and code blocks already copy with one click.
- Local history keeps up to 20 snapshots per file, labels saved / before-save / before-external-overwrite revisions, shows a line diff against the current text, and opens a snapshot in a new tab instead of replacing the current buffer; auto-save is optional; the status chip shows the saved time.
- Preview text can be selected across paragraphs, headings, list items and code blocks; `Ctrl+C` copies the selection in reading order. Code blocks can optionally wrap long lines in Settings.
- Settings uses a 760×720 borderless window with a left rail for Appearance / Editor / Behavior and one focused page on the right. Appearance holds theme, interface language, high contrast, reduced motion, custom shortcuts and an instant-apply note; Editor has −/+ steppers for font size and line height, a live preview, and the editor/preview switches; Behavior covers autosave, session restore, HTML image embedding and local drafts. The shortcut editor records, resets and clears core command shortcuts with conflict checks; formatting and table keys stay reserved. Every visible shortcut hint follows the current binding.
- The start page combines drag/drop, open actions, recent files and shortcut hints.

## Shortcuts

| Key | Action |
| --- | --- |
| `Ctrl+O` / `Ctrl+Shift+O` | Open file / folder |
| `Alt+Up` | Open parent folder |
| `Ctrl+T` / `Ctrl+N` | New tab |
| `Ctrl+Tab` / `Ctrl+Shift+Tab` | Next / previous tab |
| `Ctrl+S` / `Ctrl+Shift+S` | Save / save as |
| `Ctrl+W` | Close tab |
| `Ctrl+F` / `Ctrl+H` | Find / replace |
| `Ctrl+Shift+F` | Search in folder |
| `Ctrl+Shift+P` | Command palette |
| `Ctrl+P` | Print / PDF view in the browser |
| `F3` / `Shift+F3` | Next / previous match |
| `Ctrl+E` | Edit, split, preview |
| `Ctrl+B` / `Ctrl+I` | Bold / italic |
| `Ctrl+K` / `Ctrl+Shift+K` | Link / code block |
| `Tab` / `Shift+Tab` | Indent / outdent |
| `Ctrl+=` / `Ctrl+-` / `Ctrl+0` | Editor font size |
| `Ctrl+Shift+L` | Switch language |
| `Ctrl+Shift+T` | Insert or update table of contents |
| `Ctrl+Shift+A` | Copy heading anchor |
| `Ctrl+1` … `Ctrl+6` | Heading level |
| `Ctrl+Shift+8` / `Ctrl+Shift+7` | Bullet / numbered list |
| `Ctrl+Shift+Q` | Blockquote |
| `Ctrl+Shift+X` | Task list |
| `Ctrl+Shift+H` | Horizontal rule |
| `Ctrl+Shift+C` | Inline code |
| `Ctrl+Shift+I` | Insert image |
| `Ctrl+Shift+M` | Insert table |
| `F5` | Refresh sidebar |
| `F11` / `Esc` | Focus preview / leave it |
| `F1` | Shortcut list |

Core commands in this table can be remapped in Settings → Customize shortcuts…. Formatting, table editing and text editing shortcuts are fixed and reserved.

## Build

Requires .NET SDK 10.0.404 or newer 10.0.x. The repo pins `10.0.404` with `rollForward: latestFeature`, because earlier 10.0.x SDKs resolve a NativeAOT compiler with a known vulnerability (NU1903).

```powershell
dotnet restore
dotnet build -c Release
dotnet test -c Release
dotnet run --project src/AirMarkdown.App/AirMarkdown.App.csproj
```

### NativeAOT

On Windows, enter the x64 Visual Studio Build Tools environment, then publish:

```powershell
cmd /c "call ""C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat"" && dotnet publish src/AirMarkdown.App/AirMarkdown.App.csproj -c Release -r win-x64 --self-contained true -p:PublishAot=true -p:StripSymbols=true -o artifacts/publish/win-x64"
```

Measure with:

```powershell
pwsh tools/bench.ps1 -Runs 5 -Mode startup
pwsh tools/bench.ps1 -Runs 5 -Mode open -File path/to/large.md
```

`tools/snap.ps1` runs the headless render tests and writes screenshots to `artifacts/screenshots/`; `-Update` refreshes baselines.

## Command line

```text
AirMarkdown.exe [file]
AirMarkdown.exe --version
AirMarkdown.exe --help
AirMarkdown.exe --bench=startup [file]
AirMarkdown.exe --bench=open [file]
AirMarkdown.exe --bench=render [file]
```

`--` ends option parsing. The first existing file or folder wins; other path arguments are ignored. `--help` opens the shortcut list in a window, not the console. Benchmarks write `key=value` lines and exit 0; a failure writes `error=...` and exits 1.

## Performance

Windows 10 19045, Intel Xeon E5-2697 v4 (8 cores), 32 GB RAM, NativeAOT, 0.4.2 local build. Full method and raw runs: [docs/performance.md](docs/performance.md).

| Metric | Measured | Budget | Result |
| --- | ---: | ---: | --- |
| Cold start to first window (empty, median of 5) | 430 ms | ≤ 300 ms | miss |
| Showcase sample first screen (`--bench=startup`, 104 blocks, median of 5) | 570 ms | ≤ 250 ms (≤ 50 blocks) | see note |
| Stress document open (`--bench=open`, 1.66 MB, 40,000 blocks) | 768 ms parse | parse ≤ 200 ms | miss |
| Empty peak working set | 138 MB | ≤ 150 MB | pass |
| win-x64 portable zip | 24.05 MiB | ≤ 25 MiB | pass |
| Typing to preview P95 | not measured | ≤ 80 ms | not measured |
| 1 MB scroll | not measured | ≥ 55 fps | not measured |

Measured after the 0.4.2 work on the same Xeon machine used for the 0.1 rows in `docs/performance.md`; the 0.2 rows came from a faster Ryzen machine and stay in that document for comparison. The 250 ms first-screen budget was written for documents with 50 blocks or fewer; the sample has 104 and the stress document 40,000, so those first-screen numbers are reported rather than graded as regressions.

These are numbers from one machine, not promises. Unmeasured cells say “not measured” instead of carrying an estimate.

## Crash log

Unhandled exceptions, and exceptions observed on abandoned tasks, are appended to `%APPDATA%\AirMarkdown\error.log` with a timestamp and managed stack trace. The file is never uploaded. Attach it to a bug report instead of only describing the crash.

## Known limitations

- No WYSIWYG. Source and preview are separate by design.
- Math is typeset by CSharpMath, which covers common TeX but not every LaTeX command. Mermaid uses Mermaider's pure .NET SVG renderer, covering 24 common diagram types rather than every Mermaid syntax feature. Failed formulas and diagrams fall back to source.
- Inline HTML outside the supported subset (`mark`, `sub`, `sup`, `kbd`, `u`, `s` / `del`) is shown as text; HTML comments are hidden.
- Tabs are a single group: tabs cannot be moved into separate editor groups; they can be reordered by dragging and the last session is restored.
- The sidebar can be collapsed and resized, but cannot be docked to the right.
- No built-in PDF export (`Ctrl+P` opens the browser print view); no cloud sync, accounts, collaboration, telemetry, crash reporting, update checks, plugins, mobile or web version.
- Remote images are downloaded over HTTPS. A GitHub raw URL is first resolved to a local checkout when the repository sits next to the document (offline mirror); otherwise it is fetched. On failure the preview keeps the URL in a placeholder. HTML export does not fetch remote images and keeps a placeholder for them.
- Files over 10 MB open read-only.
- Documents over 1 MB can get slow; see the table above.
- The IME preedit client and underline overlay are implemented; the full six-item manual IME matrix (Windows / Linux / macOS) has not been run. Please include platform, IME and steps in a report.
- The portable Windows build is unsigned and has no file associations.
- Local images may use relative paths, absolute paths or `file://`; `http/https` images are downloaded.
- High contrast is an option layered over light and dark, not a separate palette.

## Data and privacy

- Remote images are the only network feature. There is no telemetry, no update check, no account, no background sync and no registry write. The app writes settings, drafts, exports and a local `error.log` only when a crash is caught.
- Settings: `%APPDATA%\AirMarkdown\settings.json`
- Drafts: `%LOCALAPPDATA%\AirMarkdown\drafts\`
- Exports: wherever you choose.
- `AIRMARKDOWN_SETTINGS_DIR` / `AIRMARKDOWN_DRAFTS_DIR` override the folders for tests and portable runs.

## Documentation

- [Architecture](docs/architecture.md)
- [Markdown support](docs/markdown-support.md)
- [Sample document](tests/Assets/sample.md) — every supported Markdown element in one file; open it to check rendering
- [Performance](docs/performance.md)
- [Packaging and shipping](docs/shipping.md)

## License

MIT. Third-party components and fonts: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
