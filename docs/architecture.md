# Architecture

**English** | [中文](architecture.zh-CN.md)

AirMarkdown 0.4.2 has a small goal: open a folder, write one `.md`, save it back where it was. Every design decision serves that path rather than building a Markdown IDE.

## Layering

```text
AirMarkdown.sln
├─ src/AirMarkdown.Core        Markdown parsing, block model, file IO, settings, drafts, HTML export
├─ src/AirMarkdown.App         Avalonia window, editor, preview, icons, theme, commands
├─ tests/AirMarkdown.Core.Tests
└─ tests/AirMarkdown.App.Tests
```

`Core` does not reference Avalonia and can be tested independently. `App` only handles UI and interaction.

## Document pipeline

1. After `TextEditor.Text` changes, debounce for 100 ms.
2. `MarkdownParser` parses with Markdig and flattens the document block by block into `MarkdownBlock` / `InlineRun`.
3. `BlockDiff` uses prefix/suffix hashing to find the changed blocks.
4. `ListBox` updates only the changed blocks, with `VirtualizingStackPanel` virtualization.
5. `PreviewFactory` instantiates blocks as Avalonia controls.

The block model stores fields such as `Start` / `Length` / `Hash`, heading level, blockquote depth, list depth and table cells. The preview does not copy the Markdown text; the editor remains the only source of truth.

### Flattening Markdown extensions

- front matter: Markdig's `YamlFrontMatterBlock` becomes a `FrontMatter` block; the preview draws it as a metadata card, and export skips it and uses `title:` as the HTML title.
- Footnotes: each `Footnote` in a `FootnoteGroup` becomes a `FootnoteDefinition` block (number, body), and a `FootnoteLink` in the body becomes an inline `FootnoteRef`; backlinks are ignored.
- Definition lists: `DefinitionList` is flattened into a `DefinitionTerm` and several `DefinitionItem` blocks, then wrapped back into `<dl>` on export.
- GitHub alerts: `AlertBlock` is a typed blockquote; flattening writes `AlertKind` onto every block inside it and marks the first and last with `AlertStart` / `AlertEnd`, so the preview draws the label and left border only once.
- Anchors: after parsing, headings are uniformly converted to GitHub-style slugs, with a number appended for duplicates; `Outline` stores the anchors as well, for the table of contents and export.
- HTML comments: block-level and inline comments are dropped outright and never enter the block model.
- Inline extensions: superscript / subscript / highlight / insert are flattened directly into boolean flags on `InlineRun`; Emoji shortcodes are converted to ordinary characters by Markdig.
- Math: Markdig's `MathInline` / `MathBlock` and `math` / `latex` / `tex` fences become `InlineKind.Math` / `BlockKind.MathBlock`; CSharpMath typesets them offline to 2x PNG for preview and export, and a standalone `$$...$$` paragraph becomes a block formula.
- Mermaid: `mermaid` fences become `BlockKind.MermaidBlock`; Mermaider produces theme-resolved SVG in Core, Svg.Skia rasterizes it for preview, and export embeds light/dark SVG data URIs.
- Image attributes: a `{width=… height=… align=…}` immediately after an image is pulled out of the text during flattening and attached to the image run / block.
- Nested fidelity: extra paragraphs and lists inside footnotes, and lists under definition items, stay in their original container as `FootnoteContinuation` / `DefinitionContinuation` blocks instead of falling to the top level.
- Export: `HtmlWriter` maintains the open/closed state of lists, definition lists, footnotes and alerts in block order, and emits semantic nested `<ul>` / `<ol>`, cross-block `<li>` / `<dd>` and footnote backlinks.

## File saving

- `DocumentFile` detects BOM, UTF-8 / UTF-16, and CRLF / LF.
- Saving first writes a temporary file in the same directory, then replaces atomically; on failure it writes in place and keeps a `.bak`.
- Files over 10 MB open read-only to avoid unpredictable stalls.
- `DraftStore` saves uncommitted drafts every 5 seconds so they can be recovered after a crash.
- Settings files use the same atomic write; if corrupted, `.bak` is tried.

## Remote images

1. Relative paths resolve against the document's directory.
2. For GitHub raw / blob URLs, `LocalImageMirror` first looks for a local copy in a same-named repository near the document.
3. Other `http/https` images are downloaded over HTTPS by `RemoteImageLoader` and cached in memory by URL.
4. On failure the placeholder and URL are kept; requests are cancellable, with a 20-second timeout and a 24 MB maximum.

All images go into a 380 px-high display stage; asynchronous decoding only replaces the content without changing block height, avoiding layout jumps while scrolling.

## Multiple tabs

- Each tab holds its own `TextDocument`; undo stack, caret and scroll position survive switches.
- Window fields (`_path`, `_dirty`, encoding…) mirror the active tab; `CaptureActiveTab()` writes them back before a switch.
- Opening the same file again switches to its existing tab; an empty unnamed buffer is reused by a new file.
- `Ctrl+T` creates a tab, `Ctrl+W` closes one, `Ctrl+Tab` cycles; closing the last tab leaves one empty tab.

## Image pasting and file watching

- `Ctrl+V`: when the clipboard has an image, write it to `assets/pasted-<timestamp>.png` beside the document and insert a relative link; text follows the existing paste path. The naming rule lives in `Core/Files/PastedImage` and is unit-testable.
- `FileChangeWatcher` (Core): `FileSystemWatcher` plus a 400 ms debounce, merging the multiple events produced by an atomic save; the window silently reloads when the buffer is clean and keeps edits when there is unsaved content; it ignores its own events for 1.5 s after a save.

## Editor and preview

- AvaloniaEdit handles text editing, Markdown XSHD highlighting, and find and replace.
- The file name is centered in the window; the sidebar order is fixed as open file / open folder / refresh.
- Recent files use a custom-drawn `Popup`, avoiding the Avalonia 12 + NativeAOT `MenuFlyout` crash.
- Scroll sync listens only to editor scroll events; when the user interacts with the preview, sync pauses and no longer takes the scroll position back.
- Preview blocks bind their context through `PreviewBlockView`; theme switches rebuild the entire preview, avoiding dynamic resource type problems.

## Visuals and icons

- App icon A · `M↓`, 512 PNG + multi-size ICO.
- Icons uniformly use a 24 viewBox and 1.6 stroke; title bar actions 17 px, sidebar/view 16 px, window 14 px.
- Theme tokens are in `Styles/Tokens.axaml`; dark/light only swaps tokens.
- `InkTertiary` is `#6F665A` in light and `#9A9288` in dark, improving small-text readability.
- For the visual specification, see [design/ui-v0.2-spec.md (Chinese)](design/ui-v0.2-spec.md).

## Platform

- Windows: custom title bar, `WindowDecorations.BorderOnly`; folder selection goes through the shell's `SHBrowseForFolder`.
- macOS / Linux: still use Avalonia `StorageProvider`.
- Fonts: the UI font prefers `Inter` / system CJK; the code font embeds JetBrains Mono.
- File associations are declared only by the installer; the portable build does not write the registry.

## Stability and logging

- Theme switching, ToolTip, recent files and folder selection have all been verified on real machines under NativeAOT.
- Avalonia `ToolTip` throws `InvalidCastException` when it opens a Popup under NativeAOT (reproducible by hovering the tab close button), so all hover tips now use an in-window `Canvas` bubble, `HoverTip`, and `ToolTip` is no longer called.
- Unhandled exceptions, unobserved Task exceptions and UI thread exceptions are written to `%APPDATA%\AirMarkdown\error.log`, including the method name.
- No telemetry, no update checks, no background service; remote images are the only network request.

## Performance and tradeoffs

- AOT + Trim; the win-x64 portable package is 18.7 MiB.
- Cold start to the first window in the empty state is 162 ms, and the first screen of a 1.2 MB document is 277 ms (see [performance.md](performance.md) for details).
- Full WYSIWYG and native PDF export are not implemented; math and Mermaid use the offline pure-.NET renderers above and never execute scripts or request the network.

## Testing

- Core 193 tests: parsing; syntax extensions (front matter, footnotes, definition lists, alerts, anchors, generic heading attributes, abbreviations, citations, figures, comments, inline styles, image attributes, caption titles, inline HTML subset, smart punctuation, grid tables, math and Mermaid); sample document coverage; file I/O; settings/drafts/shortcut overrides/expanded folders; text/folder search and recursive subtree scans; line diff; local history snapshots and deduplicated safety records; HTML export (nested lists, footnote backlinks, embedded math/Mermaid and fallbacks); remote image mirroring; natural sort; pasted image naming; HTML paste conversion; recursive file watching; code highlighting.
- App 74 tests: headless rendering, theme switching (light/dark only), scrolling, recent files, narrow windows, settings/help/about, centered title, multiple tabs, extension block rendering, table of contents insertion/update and auto-refresh, anchors, table editing, task checkbox write-back and keyboard focus, link click handling, front matter field parsing, list continuation and heading commands, hover tips, stale-parse invalidation, multi-tab drafts, local/remote image cache limits, window-level shortcut dispatch, remapping and visible hint consistency, palette scrim dismissal, reduced-motion transitions, discard-on-close, persistent expandable folder-tree scanning, recursive filtering and parent-folder navigation, history snapshot new-tab restore, cross-block preview selection and copying, code-block wrapping, code-block contrast, settings concept-A sidebar/numeric steppers, compact line-number geometry, math/Mermaid preview with theme rebuild, the More menu's replaced top-bar buttons, grouped icon rows, theme/language submenus and compact-height scrolling, and transparent popup chrome.
- 267 xUnit tests in total.
- Render-test screenshots are written to `artifacts/screenshots/`; a normal `dotnet test` does not modify the workspace. To refresh `docs/images/mainwindow.png`, set `AIRMARKDOWN_UPDATE_DOCS=1` before running the App tests, then review the image before committing.
