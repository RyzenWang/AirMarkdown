using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.MarkupExtensions;

namespace AirMarkdown.App.Services;

/// <summary>
/// Runtime English / Chinese strings. Controls built in code bind to keys with
/// <see cref="Bind"/>, which uses a DynamicResource so switching the merged dictionary
/// updates every window without a restart.
/// </summary>
public sealed class LocalizationService : IDisposable
{
    public const string English = "en";
    public const string ChineseSimplified = "zh-CN";

    private static readonly IReadOnlyDictionary<string, (string En, string Zh)> Catalog =
        new Dictionary<string, (string En, string Zh)>(StringComparer.Ordinal)
        {
            ["L.AppName"] = ("AirMarkdown", "AirMarkdown"),
            ["L.WindowTitleFormat"] = ("{0} — AirMarkdown", "{0} — AirMarkdown"),
            ["L.Untitled"] = ("Untitled", "未命名"),

            ["L.EmptyTitle"] = ("Drop a .md file, or press Ctrl+O.", "把 .md 拖进来，或者按 Ctrl+O。"),
            ["L.EmptyHint"] = ("Open a file, or open a folder to start writing.", "打开一个文件，或打开一个文件夹开始写作。"),
            ["L.OpenFile"] = ("Open file", "打开文件"),
            ["L.OpenFolder"] = ("Open folder", "打开文件夹"),
            ["L.OpenParentFolder"] = ("Open parent folder", "返回上级文件夹"),
            ["L.NewDocument"] = ("New", "新建"),
            ["L.DropHint"] = ("Drop to open", "松开以打开"),
            ["L.NoDocument"] = ("No document open", "还没有打开文档"),

            ["L.Save"] = ("Save", "保存"),
            ["L.SaveAs"] = ("Save as", "另存为"),
            ["L.ExportHtml"] = ("Export HTML", "导出 HTML"),
            ["L.Settings"] = ("Settings", "设置"),
            ["L.About"] = ("About", "关于"),
            ["L.Shortcuts"] = ("Keyboard shortcuts", "快捷键"),
            ["L.Close"] = ("Close", "关闭"),
            ["L.Minimize"] = ("Minimize", "最小化"),
            ["L.Maximize"] = ("Maximize", "最大化"),
            ["L.RestoreWindow"] = ("Restore", "还原"),
            ["L.Menu"] = ("Menu", "菜单"),

            ["L.Theme"] = ("Theme", "主题"),
            ["L.ThemeLight"] = ("Light", "浅色"),
            ["L.ThemeDark"] = ("Dark", "深色"),
            ["L.Language"] = ("Language", "语言"),
            ["L.LanguageChinese"] = ("Chinese (Simplified)", "简体中文"),
            ["L.LanguageEnglish"] = ("English", "English"),
            ["L.SwitchLanguage"] = ("Switch language (Ctrl+Shift+L)", "切换语言（Ctrl+Shift+L）"),

            ["L.Folder"] = ("Folder", "文件夹"),
            ["L.NoFolder"] = ("No folder open", "未打开文件夹"),
            ["L.NoFile"] = ("No file open", "未打开文件"),
            ["L.RecentFiles"] = ("Recent files", "最近文件"),
            ["L.NoRecent"] = ("No recent files", "没有最近打开的文件"),
            ["L.Refresh"] = ("Refresh (F5)", "刷新（F5）"),
            ["L.FolderEmpty"] = ("No .md files in this folder.", "这个文件夹里没有 .md 文件。"),
            ["L.FilterNoMatches"] = ("No matching Markdown files.", "没有匹配的 Markdown 文件。"),
            ["L.FolderError"] = ("Could not read this folder.", "无法读取这个文件夹。"),

            ["L.PasteNeedsSave"] = ("Save the document first: pasted images are stored next to it.", "先保存文档：粘贴的图片会存到文件旁边。"),
            ["L.WrapOffForLargeFile"] = ("Word wrap is off above 1 MB so the editor stays responsive.", "超过 1 MB 的文档已关闭自动换行，以保持编辑流畅。"),
            ["L.ImagePasted"] = ("Image pasted", "图片已插入"),
            ["L.InsertImage"] = ("Insert image", "插入图片"),
            ["L.ImageInserted"] = ("Image inserted", "图片已插入"),
            ["L.PasteFailed"] = ("Could not paste", "粘贴失败"),
            ["L.PastedImageAlt"] = ("image", "图片"),

            ["L.Edit"] = ("Edit", "编辑"),
            ["L.Split"] = ("Split", "双栏"),
            ["L.Preview"] = ("Preview", "预览"),
            ["L.CycleView"] = ("Cycle view (Ctrl+E)", "切换视图（Ctrl+E）"),
            ["L.FocusMode"] = ("Focus mode (F11)", "专注模式（F11）"),
            ["L.FocusModePlain"] = ("Focus mode", "专注模式"),
            ["L.ExitFocus"] = ("Exit focus (Esc)", "退出专注（Esc）"),
            ["L.Find"] = ("Find", "查找"),
            ["L.Replace"] = ("Replace", "替换"),
            ["L.Outline"] = ("Outline", "大纲"),
            ["L.NoOutline"] = ("No headings yet", "还没有标题"),
            ["L.NoHeadingsForToc"] = ("Add a heading before inserting a table of contents", "先写一个标题再插入目录"),
            ["L.TocUpdated"] = ("Table of contents updated", "目录已更新"),
            ["L.NoHeadingForAnchor"] = ("Put the caret under a heading first", "先把光标放到某个标题下面"),
            ["L.AnchorCopied"] = ("Copied {0}", "已复制 {0}"),
            ["L.EmptyPreview"] = ("The preview appears here.", "预览会显示在这里。"),
            ["L.Files"] = ("Files", "文件"),
            ["L.OutlineTab"] = ("Outline", "大纲"),

            ["L.Saved"] = ("Saved", "已保存"),
            ["L.Unsaved"] = ("Unsaved", "未保存"),
            ["L.ReadOnly"] = ("Read-only", "只读"),
            ["L.Ready"] = ("Ready", "就绪"),
            ["L.LineColumn"] = ("Ln {0}, Col {1}", "行 {0}，列 {1}"),
            ["L.Words"] = ("{0} words", "{0} 词"),
            ["L.Characters"] = ("{0} characters", "{0} 字符"),
            ["L.Encoding"] = ("Encoding", "编码"),
            ["L.LineEnding"] = ("Line endings", "换行"),
            ["L.View"] = ("View", "视图"),
            ["L.PlainText"] = ("Plain text", "纯文本"),

            ["L.UnsavedTitle"] = ("There are unsaved changes.", "还有没保存的修改。"),
            ["L.UnsavedBody"] = ("Save them before continuing?", "先保存再继续吗？"),
            ["L.SaveBeforeClose"] = ("Save before closing?", "关闭前保存吗？"),
            ["L.Discard"] = ("Discard", "丢弃"),
            ["L.Cancel"] = ("Cancel", "取消"),
            ["L.Reload"] = ("Reload", "重新加载"),
            ["L.Overwrite"] = ("Overwrite", "覆盖"),
            ["L.ExternalTitle"] = ("The file changed outside the app.", "文件在应用外被改过。"),
            ["L.ExternalBody"] = ("Reload it, overwrite it, or save your copy somewhere else.", "选择重新加载、覆盖，或另存为。"),
            ["L.DraftTitle"] = ("An unsaved draft was found.", "发现未保存的草稿。"),
            ["L.DraftBody"] = ("AirMarkdown closed before this text was saved.", "上次退出前有一份没有保存的内容。"),
            ["L.RestoreDraft"] = ("Restore draft", "恢复草稿"),
            ["L.DiscardDraft"] = ("Discard draft", "丢弃草稿"),
            ["L.DraftSavedAt"] = ("Saved {0}", "保存于 {0}"),
            ["L.DraftNote"] = ("Drafts are written every 5 seconds to your local app data folder.", "草稿每 5 秒写入本地应用数据目录。"),

            ["L.OpenFailed"] = ("Could not open the file.", "无法打开这个文件。"),
            ["L.SaveFailed"] = ("Could not save the file.", "无法保存这个文件。"),
            ["L.ExportFailed"] = ("Could not export HTML.", "无法导出 HTML。"),
            ["L.FileTooLarge"] = ("This file is larger than 10 MB, so it is open read-only.", "文件超过 10 MB，已按只读打开。"),
            ["L.FileReadOnly"] = ("This file is read-only. Saving will ask for another name.", "这个文件是只读的。保存时会改为另存为。"),
            ["L.FileMissing"] = ("File not found: {0}", "文件不存在：{0}"),
            ["L.RecentMissing"] = ("That file no longer exists; it was removed from the list.", "文件不存在，已从最近列表移除。"),

            ["L.ImageMissing"] = ("Image not found: {0}.", "找不到图片：{0}。"),
            ["L.RemoteImage"] = ("Remote images are not loaded: {0}", "远程图片不加载：{0}"),
            ["L.InlineHtml"] = ("Inline HTML is shown as text, not rendered.", "内联 HTML 未渲染，按文本显示。"),
            ["L.CopyCode"] = ("Copy code", "复制代码"),
            ["L.Copied"] = ("Copied", "已复制"),

            ["L.ExportDone"] = ("Exported to {0}.", "已导出到 {0}。"),
            ["L.ExportRelativeImages"] = ("Images total more than 5 MB; the HTML references them by relative path.", "图片总大小超过 5 MB，改用相对路径。"),
            ["L.OpenFolderLocation"] = ("Open containing folder", "打开所在文件夹"),
            ["L.ExportTitle"] = ("Export HTML", "导出 HTML"),
            ["L.HtmlFileType"] = ("HTML file", "HTML 文件"),

            ["L.AboutBody"] = ("A small offline Markdown editor. Open a folder, write a .md, save it where it was.", "一个离线的 Markdown 编辑器。打开一个文件夹，写一个 .md，存回原处。"),
            ["L.AboutPrivacy"] = ("No network, no telemetry, no registry writes.", "不联网、不收集数据、不写注册表。"),
            ["L.License"] = ("MIT license", "MIT 许可证"),
            ["L.ThirdParty"] = ("Third-party notices", "第三方组件"),
            ["L.GitHub"] = ("GitHub", "GitHub"),
            ["L.Version"] = ("Version {0}", "版本 {0}"),
            ["L.AboutTitle"] = ("About AirMarkdown", "关于 AirMarkdown"),
            ["L.HelpTitle"] = ("Keyboard shortcuts", "快捷键"),
            ["L.Error"] = ("Error", "错误"),
            ["L.Ok"] = ("OK", "好的"),
            ["L.SettingsTitle"] = ("Settings", "设置"),
            ["L.Appearance"] = ("Appearance", "外观"),
            ["L.Editor"] = ("Editor", "编辑器"),
            ["L.Behavior"] = ("Behavior", "行为"),
            ["L.WordWrap"] = ("Word wrap", "自动换行"),
            ["L.WrapCodeBlocks"] = ("Wrap long lines in preview code blocks", "预览代码块自动换行"),
            ["L.LineNumbers"] = ("Line numbers", "行号"),
            ["L.FontSize"] = ("Font size", "字号"),
            ["L.RestoreLastFile"] = ("Restore the last file on startup", "启动时恢复上次文件"),
            ["L.CloseSettings"] = ("Done", "完成"),
            ["L.SettingsRailSubtitle"] = ("Changes apply instantly", "修改立即生效"),
            ["L.SettingsRailSaved"] = ("Changes are saved automatically", "更改会立即保存"),
            ["L.SettingsNavAppearanceDesc"] = ("Theme, language and readability", "主题、语言与可读性"),
            ["L.SettingsNavEditorDesc"] = ("Typography, preview and writing aids", "排版、预览与写作辅助"),
            ["L.SettingsNavBehaviorDesc"] = ("Save, restore and export", "保存、恢复与导出"),
            ["L.SettingsAppearanceDesc"] = ("Keep the interface quiet and clear, and let it work the way you read.", "让界面保持安静、清晰，并按你的阅读习惯工作。"),
            ["L.SettingsEditorDesc"] = ("Control the rhythm of editing and previewing.", "控制源码编辑和预览的阅读节奏。"),
            ["L.SettingsBehaviorDesc"] = ("Choose how documents are saved, restored and exported.", "控制文档的保存、恢复与导出方式。"),
            ["L.SettingsThemeDesc"] = ("Pick light or dark for the current lighting.", "跟随光线选择浅色或深色界面"),
            ["L.SettingsInterfaceLanguage"] = ("Interface language", "界面语言"),
            ["L.SettingsInterfaceLanguageDesc"] = ("Also affects menus, hints and shortcut descriptions.", "同时影响菜单、提示和快捷键说明"),
            ["L.SettingsHighContrastDesc"] = ("Strengthen text, border and selection contrast.", "增强文字、边框和选中态的对比"),
            ["L.SettingsReduceMotionDesc"] = ("Turn off command palette and scrim fades.", "关闭命令面板和遮罩的淡入"),
            ["L.SettingsCustomShortcuts"] = ("Custom shortcuts", "自定义快捷键"),
            ["L.SettingsCustomShortcutDesc"] = ("Record, reset or clear core command bindings; conflicts are reported immediately.", "录制、重置或清除核心命令的绑定，冲突会即时提示"),
            ["L.SettingsShortcutsCaption"] = ("Shortcuts", "快捷键"),
            ["L.SettingsApplyNowTitle"] = ("Changes apply instantly", "切换会立即生效"),
            ["L.SettingsApplyNowDesc"] = ("Theme and language change without closing the window or pressing Save.", "主题和语言不需要关闭窗口，也不需要额外点击保存。"),
            ["L.SettingsAllSaved"] = ("All settings are saved automatically", "所有设置自动保存"),
            ["L.SettingsTypographyCaption"] = ("Typography", "文字与布局"),
            ["L.SettingsLivePreview"] = ("Live preview", "实时预览"),
            ["L.SettingsFontSizeDesc"] = ("Editor text size, 9–36 px", "编辑器文字大小，9–36 px"),
            ["L.SettingsLineHeightDesc"] = ("Line spacing, 1.20–2.00", "文字行距，1.20–2.00"),
            ["L.SettingsEditorOptionsCaption"] = ("Editor and preview", "编辑器与预览"),
            ["L.SettingsLineNumbersDesc"] = ("Show line numbers in a compact gutter", "在紧凑的左侧行号栏中显示行号"),
            ["L.SettingsWordWrapDesc"] = ("Wrap long lines to fit the editor width", "长行按编辑器宽度自动换行"),
            ["L.SettingsWrapCodeBlocksDesc"] = ("Wrap long lines inside preview code blocks", "预览里的代码块长行自动换行"),
            ["L.SettingsContextToolbarDesc"] = ("Show a compact format toolbar when text is selected", "选中文字时浮出紧凑格式工具条"),
            ["L.SettingsTypewriterDesc"] = ("Keep the caret line centered in focus mode", "专注写作时让光标行保持在视口中央"),
            ["L.SettingsReadingProgressDesc"] = ("Show reading progress in the preview header", "在预览页头显示阅读进度"),
            ["L.SettingsAutoSaveDesc"] = ("Save shortly after you stop typing", "停止输入片刻后自动保存"),
            ["L.SettingsRestoreSessionDesc"] = ("Reopen tabs with their caret and scroll position", "重新打开上次的标签，并恢复光标与滚动位置"),
            ["L.SettingsEmbedImagesDesc"] = ("Include every local image in exported HTML", "导出 HTML 时内嵌全部本地图片"),
            ["L.SettingsDraftTitle"] = ("Drafts stay on this device", "草稿只保存在本机"),

            ["L.HelpKeyboard"] = ("Keys", "按键"),
            ["L.HelpAction"] = ("Action", "动作"),
            ["L.ShortcutOpen"] = ("Open file / folder", "打开文件 / 文件夹"),
            ["L.ShortcutSave"] = ("Save / save as", "保存 / 另存为"),
            ["L.ShortcutFind"] = ("Find / replace", "查找 / 替换"),
            ["L.ShortcutView"] = ("Edit, split, preview", "编辑、双栏、预览"),
            ["L.ShortcutFormat"] = ("Bold / italic / link / code block", "粗体 / 斜体 / 链接 / 代码块"),
            ["L.NewFile"] = ("New file", "新建文件"),
            ["L.NewFolder"] = ("New folder", "新建文件夹"),
            ["L.FolderCreated"] = ("Folder created", "文件夹已创建"),
            ["L.RenameFile"] = ("Rename", "重命名"),
            ["L.DeleteFile"] = ("Delete", "删除"),
            ["L.Delete"] = ("Delete", "删除"),
            ["L.DeleteFileConfirm"] = ("Delete {0}? This cannot be undone.", "删除 {0}？此操作无法撤销。"),
            ["L.CloseFileFirst"] = ("Close the tab for this file before deleting it", "删除前请先关闭这个文件所在的标签"),
            ["L.FileExists"] = ("A file with that name already exists", "同名文件已存在"),
            ["L.InvalidFileName"] = ("That file name is not valid", "文件名不合法"),
            ["L.Renamed"] = ("Renamed", "已重命名"),
            ["L.Deleted"] = ("Deleted", "已删除"),
            ["L.FrontMatterAddField"] = ("Add field", "添加字段"),
            ["L.FrontMatterKey"] = ("Key", "字段名"),
            ["L.FrontMatterValue"] = ("Value", "值"),
            ["L.FrontMatterEmptyKey"] = ("A field needs a name", "字段名不能为空"),
            ["L.FrontMatterDuplicateKey"] = ("Duplicate field: {0}", "字段重复：{0}"),
            ["L.FrontMatterUnsupported"] = ("Only flat key: value front matter can be edited", "只支持扁平 key: value 形式的前置元数据"),
            ["L.FormatItalic"] = ("Italic", "斜体"),
            ["L.FormatBold"] = ("Bold", "加粗"),
            ["L.FormatHeading3"] = ("Heading 3", "三级标题"),
            ["L.FormatStrikethrough"] = ("Strikethrough", "删除线"),
            ["L.FormatCode"] = ("Inline code", "行内代码"),
            ["L.FormatLink"] = ("Insert link", "插入链接"),
            ["L.FormatHeading1"] = ("Heading 1", "一级标题"),
            ["L.FormatHeading2"] = ("Heading 2", "二级标题"),
            ["L.FormatBulletList"] = ("Bullet list", "无序列表"),
            ["L.FormatOrderedList"] = ("Numbered list", "有序列表"),
            ["L.FormatQuote"] = ("Quote", "引用"),
            ["L.FormatTask"] = ("Task list", "任务列表"),
            ["L.FormatTable"] = ("Insert table", "插入表格"),
            ["L.FormatImage"] = ("Insert image", "插入图片"),
            ["L.FormatRule"] = ("Horizontal rule", "分隔线"),
            ["L.EmbedExportImages"] = ("Embed all images in HTML export", "HTML 导出内嵌所有图片"),
            ["L.Print"] = ("Print / PDF", "打印 / PDF"),
            ["L.PrintOpened"] = ("Opened the print view in the browser", "已在浏览器打开打印视图"),
            ["L.ShortcutTableRow"] = ("Add / remove table row", "增加 / 删除表格行"),
            ["L.ShortcutTableColumn"] = ("Add / remove table column", "增加 / 删除表格列"),
            ["L.ShortcutTableAlign"] = ("Cycle table column alignment", "切换表格列对齐"),
            ["L.ShortcutToc"] = ("Insert or update table of contents", "插入或更新目录"),
            ["L.ShortcutAnchor"] = ("Copy heading anchor", "复制标题锚点"),
            ["L.ShortcutHeading"] = ("Heading 1–6", "一级到六级标题"),
            ["L.ShortcutLists"] = ("Bullet / numbered list", "无序 / 有序列表"),
            ["L.ShortcutQuote"] = ("Blockquote", "引用"),
            ["L.ShortcutTask"] = ("Task list", "任务列表"),
            ["L.ShortcutRule"] = ("Horizontal rule", "分隔线"),
            ["L.ShortcutInlineCode"] = ("Inline code", "行内代码"),
            ["L.ShortcutImage"] = ("Insert image", "插入图片"),
            ["L.ShortcutTable"] = ("Insert table", "插入表格"),
            ["L.ShortcutRefresh"] = ("Refresh sidebar", "刷新侧栏"),
            ["L.ShortcutFocus"] = ("Focus mode / exit", "专注模式 / 退出"),
            ["L.ShortcutClose"] = ("Close document", "关闭文档"),
            ["L.ShortcutShortcuts"] = ("This list", "这个列表"),
            ["L.ShortcutCommand"] = ("Command palette", "命令面板"),
            ["L.ShortcutFolderSearch"] = ("Search in folder", "在文件夹中搜索"),
            ["L.ShortcutZoom"] = ("Editor font size", "编辑器字号"),
            ["L.ShortcutNew"] = ("New tab", "新建标签"),
            ["L.ShortcutTab"] = ("Indent / outdent", "缩进 / 反缩进"),
            ["L.ShortcutNextTab"] = ("Next / previous tab", "下一个 / 上一个标签"),
            ["L.NewTab"] = ("New tab (Ctrl+T)", "新建标签（Ctrl+T）"),
            ["L.NewTabPlain"] = ("New tab", "新建标签"),
            ["L.NextTab"] = ("Next tab (Ctrl+Tab)", "下一个标签（Ctrl+Tab）"),
            ["L.PreviousTab"] = ("Previous tab (Ctrl+Shift+Tab)", "上一个标签（Ctrl+Shift+Tab）"),

            ["L.CommandPlaceholder"] = ("Search files or run a command…", "搜索文件或运行命令…"),
            ["L.CommandPalette"] = ("Command palette", "命令面板"),
            ["L.CommandNoResults"] = ("No matching commands", "没有匹配的命令"),
            ["L.CommandFiles"] = ("Files", "文件"),
            ["L.CommandCommands"] = ("Commands", "命令"),
            ["L.More"] = ("More", "更多"),
            ["L.MoreSubtitle"] = ("Tools & preferences", "工具与偏好"),
            ["L.ToggleSidebar"] = ("Toggle sidebar", "折叠 / 展开侧栏"),
            ["L.LiveSync"] = ("Live", "实时同步"),
            ["L.RecentTab"] = ("Recent", "最近"),
            ["L.SearchTab"] = ("Search", "搜索"),
            ["L.SearchPlaceholder"] = ("Search in folder…", "在文件夹中搜索…"),
            ["L.SearchMatchCase"] = ("Match case", "区分大小写"),
            ["L.SearchWholeWord"] = ("Whole word", "全词匹配"),
            ["L.SearchRegex"] = ("Regular expression", "正则表达式"),
            ["L.Searching"] = ("Searching…", "正在搜索…"),
            ["L.SearchNoResults"] = ("No results", "没有结果"),
            ["L.SearchResults"] = ("{0} matches", "{0} 处匹配"),
            ["L.FileFilter"] = ("Filter files…", "筛选文件…"),
            ["L.StartTitle"] = ("Start with a page.", "从一页纸开始。"),
            ["L.StartHint"] = ("Open a file or folder, or drop a .md here.", "打开文件或文件夹，或把 .md 拖到这里。"),
            ["L.Paragraph"] = ("Paragraph", "正文"),
            ["L.Heading1"] = ("Heading 1", "一级标题"),
            ["L.Heading2"] = ("Heading 2", "二级标题"),
            ["L.Heading3"] = ("Heading 3", "三级标题"),
            ["L.Heading4"] = ("Heading 4", "四级标题"),
            ["L.Heading5"] = ("Heading 5", "五级标题"),
            ["L.Heading6"] = ("Heading 6", "六级标题"),
            ["L.InsertMenu"] = ("Insert", "插入"),
            ["L.InsertCodeBlock"] = ("Code block", "代码块"),
            ["L.LocalHistory"] = ("Local history", "本地历史"),
            ["L.HistoryTitle"] = ("Local snapshots", "本地快照"),
            ["L.HistoryEmpty"] = ("No snapshots for this file yet.", "这个文件还没有本地快照。"),
            ["L.HistoryHint"] = ("Snapshots stay on this device.", "快照只保存在本机。"),
            ["L.RestoreVersion"] = ("Restore this version", "恢复此版本"),
            ["L.RestoreVersionConfirm"] = ("Open this snapshot in a new tab? The current tab stays untouched.", "在新标签中打开这个快照？当前标签保持不变。"),
            ["L.SnapshotRestored"] = ("Snapshot opened in a new tab; save it as a copy to keep it.", "已在新标签中打开快照；请另存为以保留内容。"),
            ["L.HistorySavedAt"] = ("Saved {0}", "保存于 {0}"),
            ["L.HistoryDiffSummary"] = ("Current → snapshot · {0} removed, {1} added", "当前 → 快照 · 删除 {0} 行，新增 {1} 行"),
            ["L.HistoryDiffOmitted"] = ("… {0} more lines omitted", "… 还有 {0} 行未显示"),
            ["L.HistorySourceSave"] = ("Saved", "保存"),
            ["L.HistorySourceBeforeSave"] = ("Before save", "保存前"),
            ["L.HistorySourceExternal"] = ("Before external overwrite", "外部修改前"),
            ["L.FindPlaceholder"] = ("Find…", "查找…"),
            ["L.ReplacePlaceholder"] = ("Replace with…", "替换为…"),
            ["L.FindNext"] = ("Next match", "下一个匹配"),
            ["L.FindPrevious"] = ("Previous match", "上一个匹配"),
            ["L.ReplaceOne"] = ("Replace", "替换"),
            ["L.ReplaceAll"] = ("Replace all", "全部替换"),
            ["L.FindMatchCase"] = ("Match case", "区分大小写"),
            ["L.FindWholeWord"] = ("Whole word", "全词匹配"),
            ["L.FindRegex"] = ("Regular expression", "正则表达式"),
            ["L.FindSelectionOnly"] = ("Selection only", "仅选区"),
            ["L.FindNoMatches"] = ("No matches", "没有匹配"),
            ["L.FindMatches"] = ("{0} matches", "{0} 处匹配"),
            ["L.FindInvalid"] = ("Invalid expression", "表达式无效"),
            ["L.CloseSearch"] = ("Close find", "关闭查找"),
            ["L.EditorLineHeight"] = ("Line height", "行高"),
            ["L.ContextToolbar"] = ("Show selection toolbar", "选中时显示格式工具条"),
            ["L.TypewriterScroll"] = ("Center the caret line in focus mode", "专注模式下居中光标行"),
            ["L.AutoSave"] = ("Auto-save after a pause", "停顿后自动保存"),
            ["L.HighContrast"] = ("High contrast", "高对比度"),
            ["L.ReduceMotion"] = ("Reduce motion", "减少动效"),
            ["L.ReadingProgress"] = ("Show reading progress", "显示阅读进度"),
            ["L.SettingsNote"] = ("Changes apply immediately.", "修改立即生效。"),
            ["L.EditShortcuts"] = ("Customize shortcuts…", "自定义快捷键…"),
            ["L.ShortcutsTitle"] = ("Custom shortcuts", "自定义快捷键"),
            ["L.ShortcutsHint"] = ("Click a shortcut, then press the new combination. Esc cancels recording; Backspace clears the binding.", "点击快捷键后按下新的组合键。Esc 取消录制，Backspace 清除绑定。"),
            ["L.ShortcutChange"] = ("Change shortcut", "更改快捷键"),
            ["L.ShortcutReset"] = ("Reset", "恢复默认"),
            ["L.ShortcutResetAll"] = ("Reset all", "全部恢复默认"),
            ["L.ShortcutRecording"] = ("Press keys…", "请按下按键…"),
            ["L.ShortcutUnbound"] = ("Not set", "未设置"),
            ["L.ShortcutConflict"] = ("Already used by {0}.", "已被“{0}”使用。"),
            ["L.ShortcutReserved"] = ("This gesture is reserved for editing or a fixed command.", "该组合键被编辑操作或固定快捷键占用。"),
            ["L.ShortcutNeedsModifier"] = ("Use Ctrl, Alt or Shift with the key (or a function key).", "请搭配 Ctrl、Alt 或 Shift，或使用功能键。"),
            ["L.ShortcutCleared"] = ("Shortcut cleared.", "已清除快捷键。"),
            ["L.ShortcutSaved"] = ("Shortcut saved.", "快捷键已保存。"),
            ["L.HelpCustomize"] = ("Core commands can be customized in Settings.", "核心命令可在设置中自定义快捷键。"),
            ["L.ShortcutLanguage"] = ("Switch language", "切换语言"),
            ["L.FrontMatterEdit"] = ("Edit front matter", "编辑前置元数据"),
            ["L.Saving"] = ("Saving…", "正在保存…"),
            ["L.AutoSaved"] = ("Auto-saved", "已自动保存"),
            ["L.SavedAt"] = ("Saved {0}", "保存于 {0}"),
            ["L.CloseOthers"] = ("Close other tabs", "关闭其他标签"),
            ["L.CloseTab"] = ("Close tab", "关闭标签"),
            ["L.DeleteFolderConfirm"] = ("Delete folder {0} and everything inside? This cannot be undone.", "删除文件夹 {0} 及其中的全部内容？此操作无法撤销。"),
            ["L.DeleteSelectedConfirm"] = ("Delete {0} selected items? This cannot be undone.", "删除选中的 {0} 个项目？此操作无法撤销。"),
            ["L.DeleteFolder"] = ("Delete folder", "删除文件夹"),
            ["L.RenameFolder"] = ("Rename folder", "重命名文件夹"),
            ["L.MoveFailed"] = ("Could not move the file.", "无法移动文件。"),
            ["L.RestoreSession"] = ("Restore open tabs on startup", "启动时恢复上次打开的标签"),
            ["L.ReadingProgressFormat"] = ("{0}%", "{0}%")
        };

    private ResourceDictionary? _current;
    private string _language = English;
    private static readonly List<BindingEntry> Bindings = [];

    public static LocalizationService? CurrentInstance { get; private set; }

    public LocalizationService()
    {
        CurrentInstance = this;
    }

    public string Language => _language;

    public event EventHandler? LanguageChanged;

    public void Apply(string? language)
    {
        var normalized = Normalize(language);
        if (normalized == _language && _current is not null)
        {
            return;
        }

        _language = normalized;
        var dictionary = new ResourceDictionary();
        foreach (var (key, value) in Catalog)
        {
            dictionary[key] = normalized == ChineseSimplified ? value.Zh : value.En;
        }

        if (Application.Current is { } application)
        {
            if (_current is not null)
            {
                application.Resources.MergedDictionaries.Remove(_current);
            }

            application.Resources.MergedDictionaries.Add(dictionary);
        }

        _current = dictionary;
        RefreshBindings();
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshBindings()
    {
        for (var index = Bindings.Count - 1; index >= 0; index--)
        {
            var entry = Bindings[index];
            if (!entry.Target.TryGetTarget(out var target))
            {
                Bindings.RemoveAt(index);
                continue;
            }

            target.SetValue(entry.Property, T(entry.Key));
        }
    }

    public string T(string key)
    {
        if (Catalog.TryGetValue(key, out var value))
        {
            return _language == ChineseSimplified ? value.Zh : value.En;
        }

        return key;
    }

    public string Format(string key, params object?[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, T(key), arguments);

    public static string Normalize(string? language) =>
        !string.IsNullOrWhiteSpace(language) &&
        (language.Equals(ChineseSimplified, StringComparison.OrdinalIgnoreCase) ||
         language.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            ? ChineseSimplified
            : English;

    public static void Bind(AvaloniaObject target, AvaloniaProperty property, string key)
    {
        Bindings.Add(new BindingEntry(target, property, key));
        var text = CurrentInstance?.T(key) ?? key;
        target.SetValue(property, text);
    }

    public static void BindText(TextBlock target, string key) =>
        Bind(target, TextBlock.TextProperty, key);

    public static void BindContent(ContentControl target, string key) =>
        Bind(target, ContentControl.ContentProperty, key);

    public void Dispose()
    {
        if (_current is not null && Application.Current is { } application)
        {
            application.Resources.MergedDictionaries.Remove(_current);
        }

        _current = null;
        Bindings.Clear();
        if (ReferenceEquals(CurrentInstance, this))
        {
            CurrentInstance = null;
        }
    }

    private sealed class BindingEntry
    {
        private readonly WeakReference<AvaloniaObject> _target;

        public BindingEntry(AvaloniaObject target, AvaloniaProperty property, string key)
        {
            _target = new WeakReference<AvaloniaObject>(target);
            Property = property;
            Key = key;
        }

        public WeakReference<AvaloniaObject> Target => _target;

        public AvaloniaProperty Property { get; }

        public string Key { get; }
    }
}
