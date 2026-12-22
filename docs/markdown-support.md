# Markdown Support Matrix (0.4.2)

**English** | [中文](markdown-support.zh-CN.md)

The supported scope is "enough for everyday writing", not a complete CommonMark/GFM implementation.

Parsing uses Markdig, with these extensions enabled: `EmphasisExtras` (strikethrough / superscript / subscript / highlight / insert), `EmojiAndSmiley`, `PipeTables`, `TaskLists`, `AutoLinks`, `AlertBlocks`, `Footnotes`, `DefinitionLists`, `YamlFrontMatter`, `Mathematics`. Preview and export consume the same flat block model, so "Yes" in the table below means both implement it; "Text" means shown as plain text without dedicated rendering.

`tests/Assets/sample.md` covers every element listed below (and a test ensures none are missing), so you can open it in the app for comparison; update it when you change the syntax.

![Markdown extension rendering](images/markdown-extensions.png)

## Blocks

| Syntax | Preview | Notes |
| --- | --- | --- |
| ATX headings `#`–`######` | Yes | Levels 1–6; anchors are generated automatically and used by the sidebar outline and table of contents |
| Setext headings | Yes | `===` / `---` |
| Paragraphs | Yes | Soft line breaks are preserved; hard line breaks (two trailing spaces or `\`) become `<br>` in export |
| Blockquotes | Yes | Nestable, with a vertical bar on the left |
| GitHub alerts `> [!NOTE]` | Yes | Five kinds: NOTE / TIP / IMPORTANT / WARNING / CAUTION; in preview they are callout boxes with colors and labels, in export they are `<div class="alert">`; a blockquote nested inside an alert keeps only one level of label |
| Unordered / ordered lists | Yes | Nestable; start numbers are preserved; tight / loose lists are distinguished; Enter continues the list |
| Task lists | Yes (clickable) | Clicking the checkbox in preview directly changes `[ ]` / `[x]` in the source |
| Fenced code blocks | Yes | Language lexer highlighting; copy button on hover |
| Indented code blocks | Yes | Plain-text code blocks |
| Tables (pipe tables) | Yes | Header row, left / center / right alignment, inline styles, `<br>` in cells; `Alt+Enter` / `Alt+Backspace` add/remove rows, `Alt+Right` / `Alt+Left` add/remove columns, `Alt+A` cycles alignment |
| Grid tables | Yes | Multi-line cells and per-column alignment; no column spans |
| Figures `^^^` | Yes | The image and its caption are kept; the caption is exported as `<figcaption>` |
| Horizontal rules | Yes | `---` / `***` / `___` |
| Images (a paragraph with only one image) | Yes | 380 px display stage; supports `{width=… height=… align=…}` (width in pixels or a percentage), wrapping in a link, and an image title as the caption (`![alt](src "caption")`) |
| Images (inline in a paragraph) | Yes | Inline thumbnail (max 24 px high by default, width/height can be set); falls back to the `▧ alt` placeholder when the file is not found |
| Remote images | Yes (network) | See "Image rules" |
| YAML front matter | Yes | A leading `---` block renders as a collapsible metadata card with a key/value editor; ignored on export, `title:` is used as the HTML title |
| Footnotes `[^1]` | Yes | A clickable superscript in the body, defined in the "Footnotes" section at the end of the document; definitions can contain multiple paragraphs and lists, and both preview and export add a backlink at the end of each definition |
| Definition lists | Yes | Term in bold, definition indented; lists can be nested under a definition; exported as `<dl>` / `<dt>` / `<dd>` |
| Inline HTML | Subset | `<mark>`, `<sub>`, `<sup>`, `<kbd>`, `<u>` and `<s>` / `<del>` render as styles and export as the matching tags; `<br>` is a line break; other tags still show as source with the hint |
| HTML blocks | Text | Not rendered; shown as source |
| HTML comments `<!-- -->` | Hidden | Neither block-level nor inline comments are displayed |
| Math formulas (`$$...$$`, `math` / `latex` / `tex` fences) | Yes | Inline `$...$` and block formulas are typeset offline by CSharpMath; preview and export use 2x PNG and fall back to TeX source on failure |
| Mermaid `mermaid` fences | Yes | Mermaider renders SVG in pure .NET, covering 24 types including flowcharts, sequence/class/state/ER diagrams, Gantt, pie and mind maps; preview rasterizes with theme colors and export embeds light/dark SVG |

## Inline

Supported:

- Bold, italic, strikethrough, inline code, links, reference-style links `[text][id]`, images, autolinks (`https://...` and `<https://...>`), footnote references, abbreviations (`*[HTML]: ...`), citations (`""...""`), smart punctuation, escapes (`\*`, `\[`), HTML entities.
- Superscript `^x^`, subscript `~x~`, highlight `==x==`, insert `++x++`.
- Emoji shortcodes such as `:smile:`, `:rocket:` (converted to the corresponding characters).
- Inline math `$...$`, typeset offline by CSharpMath.
- Link titles are parsed and shown as hover tooltips, and written to `<a title="…">` on export.
- The boundaries of a single `*` / `_` follow Markdig rules.
- Hard and soft line breaks: both break the line in preview; on export a soft break is a plain newline and a hard break is `<br>`.

## Math and Mermaid

- Math is typeset by CSharpMath, which is not a complete LaTeX implementation; uncommon macros or environments may fail and fall back to TeX source.
- Mermaid uses Mermaider's pure .NET parser, layout engine and SVG renderer. It covers 24 common diagram types and is not a full Mermaid.js implementation; failed or unsupported syntax shows the source.
- Neither executes scripts or needs a browser or network. Preview uses 2x PNG; HTML export embeds math PNG and Mermaid SVG with a `<picture>` that switches light/dark variants via `prefers-color-scheme`.

## Code highlighting

Supported:

`csharp / json / javascript / typescript / html / xml / css / bash / python / sql / markdown / yaml / toml / rust / go / java / kotlin / swift / php / ruby / c / cpp / powershell / dockerfile / ini / diff`

Other languages are shown as plain text. Highlighting is a simple per-language lexical scan (keywords, strings, numbers, comments, tags, attributes), not full syntax parsing. `diff` is colored by leading `+` / `-` / `@@` / file headers.

## Image rules

- Relative paths resolve against the document's directory; absolute paths and `file://` URIs can also be read (only local files are read).
- An image alone in a paragraph renders as an image block; an image inside a paragraph is shown as an inline thumbnail.
- `{width=240 height=120 align=center}` written after the image controls size and alignment; width can be pixels or a percentage (`width=50%`), and `align` accepts left / center / right.
- `[![alt](x.png)](https://example.com)` clicking the image opens the outer link; both preview and export keep the link.
- `Ctrl+V` pastes an image from the clipboard: it is written to `assets/pasted-<timestamp>.png` next to the document and a relative link is inserted.
- Dragging an image file onto the window inserts a link relative to the document.
- `http://` / `https://` images: the local mirror is checked first, and the image is downloaded when no local copy exists.
- GitHub raw / blob URLs look for a local mirror first: if the same path exists in the document's directory, its parent directory, or a nearby repository with the same name, the local file is read. This is an offline read, not a network request.
- Remote images with no local mirror are downloaded; on failure a "Failed to load remote image" placeholder and the URL are shown.
- Single-file HTML export does not download remote images; remote images are output as placeholders. Preview does download them.

## Link rules

- `http://`, `https://`, `mailto:`: handed to the system shell; the app itself makes no request.
- Left-clicking a link in preview opens http/https/mailto links in the system browser; relative Markdown files and `#anchors` keep the behavior below.
- `#heading-anchor`: scrolls to the corresponding heading or footnote in preview and moves the editor caret to that block.
- A relative path whose target is a Markdown file: opened inside the app (going through the unsaved-changes confirmation); other relative paths (PDF, images, Office files) are handed to the system's default application.
- Protocols other than http/https/mailto, such as `javascript:`: ignored entirely.

## Table of contents and anchors

- Every heading gets a GitHub-style anchor: lowercased, punctuation removed, spaces turned into `-`, and duplicates suffixed with `-2`, `-3`.
- `Ctrl+Shift+T` inserts a nested table-of-contents list at the caret; a generated list carries a hidden `<!-- toc -->` marker and is rewritten automatically when headings change. Pressing `Ctrl+Shift+T` also updates it immediately. The links point to these anchors.
- `Ctrl+Shift+A` copies the anchor (`#slug`) of the heading at the caret.
- Exported HTML writes an `id` for every heading, so table-of-contents links work in the exported file as well.

## Editing commands

| Shortcut | Action |
| --- | --- |
| `Ctrl+1` … `Ctrl+6` | Set heading level 1 to 6 |
| `Ctrl+Shift+8` / `Ctrl+Shift+7` | Unordered / ordered list |
| `Ctrl+Shift+Q` | Blockquote |
| `Ctrl+Shift+X` | Task list |
| `Ctrl+Shift+H` | Horizontal rule |
| `Ctrl+Shift+C` | Inline code |
| `Ctrl+Shift+I` | Insert image (choose a file) |
| `Ctrl+Shift+M` | Insert table |
| `Alt+Enter` / `Alt+Backspace` | Add / remove table row |
| `Alt+Right` / `Alt+Left` | Add / remove table column |
| `Alt+A` | Cycle table alignment |
| `Ctrl+P` | Print / PDF view in the browser |
| `Ctrl+Shift+T` | Insert or update table of contents |
| `Ctrl+Shift+A` | Copy heading anchor |

Pressing Enter in a list item continues the same marker; pressing Enter on an empty list item ends the list.

## Export

- Single-file HTML: inline CSS, no external fonts, no scripts.
- Local images under 5 MB are embedded as base64; larger images keep their relative path.
- Lists are exported as semantic nested `<ul>` / `<ol>` (ordered lists keep `start`), no longer as CSS indentation.
- Tables, code tokens, blockquotes, and task lists are output as block-level structures.
- Front matter does not go into the body; `title:` is used as `<title>`.
- Footnotes are output as a `<section class="footnotes">` at the end of the document, definitions carry `id="fn1"`, and a `↩` at the end links back to the reference in the body.
- Definition lists are output as semantic `<dl>` / `<dt>` / `<dd>`, and nested lists inside a definition stay inside `<dd>` as well.
- Inline styles are output as `<mark>` / `<sup>` / `<sub>` / `<ins>`; images output `width` / `height` and an alignment class.
- Math exports as embedded PNG (light and dark variants); Mermaid exports as embedded SVG data URIs. Failed renders output source and a hint.
- The export target is "readable offline", not "an HTML template for a documentation site".

## 0.4.2 changes

0.4.2 adds offline rendering for math (inline `$...$`, block `$$...$$`, and `math` / `latex` / `tex` fences) and Mermaid (`mermaid` fences), with theme-aware preview and light/dark HTML export, and source fallback on failure.

## 0.4.0 changes

0.4.0 adds the format bar, sidebar file creation/rename/delete (`F2` / `Delete`), key/value front matter editing, automatic table-of-contents refresh, image titles as captions, the inline HTML subset, automatic opening of non-Markdown relative links, table editing and grid tables, HTML paste conversion, heading `{#id .class}`, smart punctuation, browser print/PDF and the embed-all-images export option, and light/dark-only theme switching.

0.3 rolled all the work since v0.2 into one release: front matter, footnotes (multi-paragraph/list fidelity + backlinks), definition lists (nested blocks), GitHub alerts, heading anchors and table of contents (updatable), copying heading anchors, images inside paragraphs, absolute path / `file://` images, image size and alignment (pixels/percentage), link-wrapped images, inline superscript/subscript/highlight/insert, Emoji shortcodes, task checkbox clicking and keyboard operation, hidden HTML comments, `<br>` in table cells, semantic nested list export, editing commands, dragged images, list continuation, and 26 code-highlighting languages.

0.2 added tabs, image pasting, and file watching; 0.1 was the first runnable version.

## Explicitly not supported

- WYSIWYG editing.
- Full inline HTML rendering, scripts (`<br>` and the subset above excepted).
- Grid-table column spans.
- Native PDF generation and in-app printing (the browser print view is available via `Ctrl+P`).

## Future candidates (unscheduled)

Candidates only, not commitments:

- Broader math macro / LaTeX environment coverage and more Mermaid diagram types.
- Full inline HTML rendering (Avalonia has no HTML renderer).
- Native PDF export (the browser print view is available via `Ctrl+P`).
