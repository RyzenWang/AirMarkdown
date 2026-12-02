namespace AirMarkdown.Core.Documents;

/// <summary>Token categories the preview and the HTML exporter both understand.</summary>
public enum CodeTokenKind
{
    Plain,
    Keyword,
    String,
    Number,
    Comment,
    Tag,
    Attribute,
    Operator,
    Punctuation,
    Function,
    Heading,
    Emphasis,
    Link,
    Code
}

public readonly record struct CodeToken(string Text, CodeTokenKind Kind);

/// <summary>
/// A small, dependency-free highlighter for the languages AirMarkdown claims to support.
/// It is intentionally lexical: no parser, no grammar files, no reflection. Unknown
/// languages fall back to plain text.
/// </summary>
public static class CodeHighlighter
{
    private static readonly LanguageProfile Plain = new("plain", [], [], lineComment: null, supportsXml: false);

    private static readonly LanguageProfile CSharp = new(
        "csharp",
        [
            "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
            "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
            "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
            "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
            "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
            "private", "protected", "public", "readonly", "record", "ref", "return", "sbyte",
            "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch",
            "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe",
            "ushort", "using", "var", "virtual", "void", "volatile", "while", "async", "await",
            "yield", "get", "set", "init", "required", "file", "global", "partial"
        ],
        ["//"],
        lineComment: "//",
        supportsXml: false,
        blockCommentStart: "/*",
        blockCommentEnd: "*/");

    private static readonly LanguageProfile JavaScript = new(
        "javascript",
        [
            "break", "case", "catch", "class", "const", "continue", "debugger", "default", "delete",
            "do", "else", "export", "extends", "finally", "for", "function", "if", "import", "in",
            "instanceof", "let", "new", "return", "super", "switch", "this", "throw", "try",
            "typeof", "var", "void", "while", "with", "yield", "async", "await", "static", "get",
            "set", "of", "as", "from", "interface", "type", "enum", "implements", "private",
            "public", "protected", "readonly", "declare", "namespace", "abstract", "true", "false",
            "null", "undefined"
        ],
        ["//"],
        lineComment: "//",
        supportsXml: false,
        blockCommentStart: "/*",
        blockCommentEnd: "*/");

    private static readonly LanguageProfile Json = new(
        "json",
        ["true", "false", "null"],
        [],
        lineComment: null,
        supportsXml: false);

    private static readonly LanguageProfile Css = new(
        "css",
        ["important", "media", "supports", "font-face", "keyframes", "import", "charset", "root", "from", "to"],
        [],
        lineComment: null,
        supportsXml: false,
        blockCommentStart: "/*",
        blockCommentEnd: "*/",
        numbers: true);

    private static readonly LanguageProfile Bash = new(
        "bash",
        [
            "if", "then", "else", "elif", "fi", "for", "while", "do", "done", "case", "esac",
            "function", "in", "select", "until", "time", "coproc", "return", "exit", "export",
            "local", "readonly", "declare", "typeset", "unset", "shift", "source", "alias", "echo",
            "printf", "cd", "pwd", "test", "set", "trap", "wait", "read", "true", "false"
        ],
        [],
        lineComment: "#",
        supportsXml: false);

    private static readonly LanguageProfile Python = new(
        "python",
        [
            "False", "None", "True", "and", "as", "assert", "async", "await", "break", "class",
            "continue", "def", "del", "elif", "else", "except", "finally", "for", "from", "global",
            "if", "import", "in", "is", "lambda", "nonlocal", "not", "or", "pass", "raise",
            "return", "try", "while", "with", "yield", "match", "case", "self"
        ],
        [],
        lineComment: "#",
        supportsXml: false);

    private static readonly LanguageProfile Sql = new(
        "sql",
        [
            "select", "from", "where", "insert", "into", "values", "update", "set", "delete",
            "create", "table", "drop", "alter", "add", "primary", "key", "foreign", "references",
            "join", "inner", "left", "right", "outer", "on", "group", "by", "order", "having",
            "limit", "offset", "union", "all", "distinct", "as", "and", "or", "not", "null", "is",
            "in", "like", "between", "case", "when", "then", "else", "end", "exists", "index",
            "view", "database", "default", "constraint", "unique", "check", "asc", "desc", "count",
            "sum", "avg", "min", "max"
        ],
        [],
        lineComment: "--",
        supportsXml: false,
        caseInsensitiveKeywords: true);

    private static readonly LanguageProfile Yaml = new(
        "yaml",
        ["true", "false", "null", "yes", "no", "on", "off"],
        [],
        lineComment: "#",
        supportsXml: false,
        caseInsensitiveKeywords: true);

    private static readonly LanguageProfile Toml = new(
        "toml",
        ["true", "false", "inf", "nan"],
        [],
        lineComment: "#",
        supportsXml: false);

    private static readonly LanguageProfile Rust = new(
        "rust",
        [
            "as", "async", "await", "break", "const", "continue", "crate", "dyn", "else", "enum",
            "extern", "false", "fn", "for", "if", "impl", "in", "let", "loop", "match", "mod",
            "move", "mut", "pub", "ref", "return", "self", "Self", "static", "struct", "super",
            "trait", "true", "type", "unsafe", "use", "where", "while", "yield", "union",
            "macro_rules"
        ],
        ["//"],
        lineComment: "//",
        supportsXml: false,
        blockCommentStart: "/*",
        blockCommentEnd: "*/");

    private static readonly LanguageProfile Go = new(
        "go",
        [
            "break", "case", "chan", "const", "continue", "default", "defer", "else", "fallthrough",
            "for", "func", "go", "goto", "if", "import", "interface", "map", "package", "range",
            "return", "select", "struct", "switch", "type", "var", "nil", "true", "false", "iota"
        ],
        ["//"],
        lineComment: "//",
        supportsXml: false,
        blockCommentStart: "/*",
        blockCommentEnd: "*/");

    private static readonly LanguageProfile Java = new(
        "java",
        [
            "abstract", "assert", "boolean", "break", "byte", "case", "catch", "char", "class",
            "const", "continue", "default", "do", "double", "else", "enum", "extends", "final",
            "finally", "float", "for", "goto", "if", "implements", "import", "instanceof", "int",
            "interface", "long", "native", "new", "package", "private", "protected", "public",
            "return", "short", "static", "strictfp", "super", "switch", "synchronized", "this",
            "throw", "throws", "transient", "try", "void", "volatile", "while", "true", "false",
            "null", "var", "record", "sealed", "permits", "yield"
        ],
        ["//"],
        lineComment: "//",
        supportsXml: false,
        blockCommentStart: "/*",
        blockCommentEnd: "*/");

    private static readonly LanguageProfile Kotlin = new(
        "kotlin",
        [
            "abstract", "actual", "annotation", "as", "break", "by", "catch", "class", "companion",
            "const", "constructor", "continue", "crossinline", "data", "delegate", "do", "dynamic",
            "else", "enum", "expect", "external", "false", "field", "file", "final", "finally",
            "for", "fun", "get", "if", "import", "in", "infix", "init", "inline", "inner",
            "interface", "internal", "is", "lateinit", "noinline", "null", "object", "open",
            "operator", "out", "override", "package", "param", "private", "property", "protected",
            "public", "receiver", "reified", "return", "sealed", "set", "setparam", "super",
            "suspend", "tailrec", "this", "throw", "true", "try", "typealias", "typeof", "val",
            "value", "var", "vararg", "when", "where", "while"
        ],
        ["//"],
        lineComment: "//",
        supportsXml: false,
        blockCommentStart: "/*",
        blockCommentEnd: "*/");

    private static readonly LanguageProfile Swift = new(
        "swift",
        [
            "actor", "any", "as", "associatedtype", "async", "await", "break", "case", "catch",
            "class", "continue", "default", "defer", "deinit", "do", "else", "enum", "extension",
            "fallthrough", "false", "fileprivate", "for", "func", "guard", "if", "import", "in",
            "init", "inout", "internal", "is", "let", "nil", "open", "operator", "private",
            "protocol", "public", "repeat", "rethrows", "return", "self", "Self", "some", "static",
            "struct", "subscript", "super", "switch", "throw", "throws", "true", "try", "typealias",
            "var", "where", "while"
        ],
        ["//"],
        lineComment: "//",
        supportsXml: false,
        blockCommentStart: "/*",
        blockCommentEnd: "*/");

    private static readonly LanguageProfile Php = new(
        "php",
        [
            "abstract", "and", "array", "as", "break", "callable", "case", "catch", "class", "clone",
            "const", "continue", "declare", "default", "do", "echo", "else", "elseif", "empty",
            "enddeclare", "endfor", "endforeach", "endif", "endswitch", "endwhile", "enum",
            "extends", "false", "final", "finally", "fn", "for", "foreach", "function", "global",
            "goto", "if", "implements", "include", "include_once", "instanceof", "insteadof",
            "interface", "isset", "list", "match", "namespace", "new", "null", "or", "parent",
            "print", "private", "protected", "public", "readonly", "require", "require_once",
            "return", "self", "static", "switch", "this", "throw", "trait", "true", "try", "unset",
            "use", "var", "while", "xor", "yield"
        ],
        ["//"],
        lineComment: "//",
        supportsXml: false,
        blockCommentStart: "/*",
        blockCommentEnd: "*/",
        caseInsensitiveKeywords: true);

    private static readonly LanguageProfile Ruby = new(
        "ruby",
        [
            "BEGIN", "END", "alias", "and", "begin", "break", "case", "class", "def", "defined",
            "do", "else", "elsif", "end", "ensure", "false", "for", "if", "in", "module", "next",
            "nil", "not", "or", "redo", "rescue", "retry", "return", "self", "super", "then",
            "true", "undef", "unless", "until", "when", "while", "yield", "require",
            "attr_accessor", "attr_reader", "attr_writer", "puts"
        ],
        [],
        lineComment: "#",
        supportsXml: false);

    private static readonly LanguageProfile C = new(
        "c",
        [
            "_Bool", "_Complex", "_Imaginary", "NULL", "auto", "break", "case", "char", "const",
            "continue", "default", "do", "double", "else", "enum", "extern", "false", "float",
            "for", "goto", "if", "inline", "int", "long", "register", "restrict", "return",
            "short", "signed", "sizeof", "static", "struct", "switch", "true", "typedef", "union",
            "unsigned", "void", "volatile", "while"
        ],
        ["//"],
        lineComment: "//",
        supportsXml: false,
        blockCommentStart: "/*",
        blockCommentEnd: "*/");

    private static readonly LanguageProfile Cpp = new(
        "cpp",
        [
            "alignas", "alignof", "and", "and_eq", "asm", "auto", "bitand", "bitor", "bool",
            "break", "case", "catch", "char", "char8_t", "char16_t", "char32_t", "class",
            "co_await", "co_return", "co_yield", "compl", "concept", "const", "consteval",
            "constexpr", "constinit", "const_cast", "continue", "decltype", "default", "delete",
            "do", "double", "dynamic_cast", "else", "enum", "explicit", "export", "extern", "false",
            "final", "float", "for", "friend", "goto", "if", "import", "inline", "int", "long",
            "module", "mutable", "namespace", "new", "noexcept", "not", "not_eq", "nullptr",
            "operator", "or", "or_eq", "override", "private", "protected", "public", "register",
            "reinterpret_cast", "requires", "return", "short", "signed", "sizeof", "static",
            "static_assert", "static_cast", "struct", "switch", "template", "this", "thread_local",
            "throw", "true", "try", "typedef", "typeid", "typename", "union", "unsigned", "using",
            "virtual", "void", "volatile", "wchar_t", "while", "xor", "xor_eq"
        ],
        ["//"],
        lineComment: "//",
        supportsXml: false,
        blockCommentStart: "/*",
        blockCommentEnd: "*/");

    private static readonly LanguageProfile Powershell = new(
        "powershell",
        [
            "begin", "break", "catch", "class", "configuration", "continue", "data", "do",
            "dynamicparam", "else", "elseif", "end", "enum", "exit", "false", "filter", "finally",
            "for", "foreach", "from", "function", "hidden", "if", "in", "null", "parallel", "param",
            "process", "return", "sequence", "static", "switch", "throw", "trap", "true", "try",
            "until", "using", "while", "workflow"
        ],
        [],
        lineComment: "#",
        supportsXml: false,
        caseInsensitiveKeywords: true);

    private static readonly LanguageProfile Dockerfile = new(
        "dockerfile",
        [
            "ADD", "ARG", "AS", "CMD", "COPY", "ENTRYPOINT", "ENV", "EXPOSE", "FROM",
            "HEALTHCHECK", "LABEL", "MAINTAINER", "ONBUILD", "RUN", "SHELL", "STOPSIGNAL", "USER",
            "VOLUME", "WORKDIR"
        ],
        [],
        lineComment: "#",
        supportsXml: false);

    private static readonly LanguageProfile Ini = new(
        "ini",
        [],
        [],
        lineComment: ";",
        supportsXml: false);

    private static readonly LanguageProfile Diff = new("diff", [], [], lineComment: null, supportsXml: false)
    {
        Mode = ProfileMode.Diff
    };

    private static readonly LanguageProfile Markdown = new("markdown", [], [], lineComment: null, supportsXml: false)
    {
        Mode = ProfileMode.Markdown
    };

    private static readonly LanguageProfile Xml = new("xml", [], [], lineComment: null, supportsXml: true)
    {
        Mode = ProfileMode.Xml
    };

    public static IReadOnlyList<CodeToken> Highlight(string? code, string? language)
    {
        if (string.IsNullOrEmpty(code))
        {
            return [];
        }

        var profile = ProfileFor(language);
        var tokens = new List<CodeToken>(Math.Min(256, code.Length / 4 + 8));
        switch (profile.Mode)
        {
            case ProfileMode.Markdown:
                TokenizeMarkdown(code, tokens);
                break;
            case ProfileMode.Xml:
                TokenizeXml(code, tokens);
                break;
            case ProfileMode.Diff:
                TokenizeDiff(code, tokens);
                break;
            default:
                TokenizeGeneric(code, profile, tokens);
                break;
        }

        return tokens;
    }

    public static string NormalizeLanguage(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return string.Empty;
        }

        var value = language.Trim().ToLowerInvariant();
        return value switch
        {
            "c#" or "cs" or "csharp" => "csharp",
            "js" or "javascript" or "jsx" or "mjs" => "javascript",
            "ts" or "typescript" or "tsx" => "typescript",
            "html" or "htm" or "xml" or "xaml" or "svg" => value is "html" or "htm" ? "html" : "xml",
            "sh" or "shell" or "bash" or "zsh" => "bash",
            "py" or "python" => "python",
            "md" or "markdown" => "markdown",
            "json" or "jsonc" => "json",
            "css" or "scss" or "less" => "css",
            "sql" => "sql",
            "yaml" or "yml" => "yaml",
            "toml" => "toml",
            "rust" or "rs" => "rust",
            "go" or "golang" => "go",
            "java" => "java",
            "kotlin" or "kt" or "kts" => "kotlin",
            "swift" => "swift",
            "php" => "php",
            "ruby" or "rb" => "ruby",
            "c" => "c",
            "cpp" or "c++" or "cc" or "h" or "hpp" => "cpp",
            "powershell" or "ps1" or "pwsh" => "powershell",
            "dockerfile" or "docker" => "dockerfile",
            "ini" or "cfg" or "conf" => "ini",
            "diff" or "patch" => "diff",
            _ => value
        };
    }

    private static LanguageProfile ProfileFor(string? language) => NormalizeLanguage(language) switch
    {
        "csharp" => CSharp,
        "javascript" or "typescript" => JavaScript,
        "json" => Json,
        "css" => Css,
        "bash" => Bash,
        "python" => Python,
        "sql" => Sql,
        "yaml" => Yaml,
        "toml" => Toml,
        "rust" => Rust,
        "go" => Go,
        "java" => Java,
        "kotlin" => Kotlin,
        "swift" => Swift,
        "php" => Php,
        "ruby" => Ruby,
        "c" => C,
        "cpp" => Cpp,
        "powershell" => Powershell,
        "dockerfile" => Dockerfile,
        "ini" => Ini,
        "diff" => Diff,
        "markdown" => Markdown,
        "html" or "xml" => Xml,
        _ => Plain
    };

    private static void TokenizeGeneric(string code, LanguageProfile profile, List<CodeToken> tokens)
    {
        var index = 0;
        var plainStart = 0;
        while (index < code.Length)
        {
            var character = code[index];
            var matched = false;

            if (profile.BlockCommentStart is { } blockStart &&
                MatchesAt(code, index, blockStart))
            {
                FlushPlain(index);
                var end = code.IndexOf(profile.BlockCommentEnd!, index + blockStart.Length, StringComparison.Ordinal);
                end = end < 0 ? code.Length : end + profile.BlockCommentEnd!.Length;
                tokens.Add(new CodeToken(code[index..end], CodeTokenKind.Comment));
                index = end;
                plainStart = index;
                continue;
            }

            if (profile.LineComment is { Length: > 0 } lineComment &&
                MatchesAt(code, index, lineComment) &&
                IsLineCommentStart(code, index, lineComment))
            {
                FlushPlain(index);
                var end = code.IndexOf('\n', index);
                end = end < 0 ? code.Length : end;
                tokens.Add(new CodeToken(code[index..end], CodeTokenKind.Comment));
                index = end;
                plainStart = index;
                continue;
            }

            if (character is '"' or '\'' or '`')
            {
                FlushPlain(index);
                var end = ScanString(code, index, character, profile);
                tokens.Add(new CodeToken(code[index..end], CodeTokenKind.String));
                index = end;
                plainStart = index;
                continue;
            }

            if (profile.Numbers && char.IsDigit(character) &&
                (index == 0 || (!char.IsLetterOrDigit(code[index - 1]) && code[index - 1] != '_')))
            {
                FlushPlain(index);
                var end = index + 1;
                while (end < code.Length &&
                       (char.IsLetterOrDigit(code[end]) || code[end] is '.' or '_' || code[end] == '+' && code[end - 1] is 'e' or 'E'))
                {
                    end++;
                }

                tokens.Add(new CodeToken(code[index..end], CodeTokenKind.Number));
                index = end;
                plainStart = index;
                continue;
            }

            if (IsIdentifierStart(character))
            {
                var end = index + 1;
                while (end < code.Length && IsIdentifierPart(code[end]))
                {
                    end++;
                }

                var word = code[index..end];
                if (profile.IsKeyword(word))
                {
                    FlushPlain(index);
                    tokens.Add(new CodeToken(word, CodeTokenKind.Keyword));
                    index = end;
                    plainStart = index;
                    continue;
                }

                if (profile.Functions && NextNonSpace(code, end) is '(')
                {
                    FlushPlain(index);
                    tokens.Add(new CodeToken(word, CodeTokenKind.Function));
                    index = end;
                    plainStart = index;
                    continue;
                }

                matched = true;
            }

            if (!matched && character is '+' or '-' or '*' or '/' or '%' or '=' or '!' or '<' or '>' or '&' or '|' or '^' or '~' or '?')
            {
                FlushPlain(index);
                var end = index + 1;
                while (end < code.Length && code[end] is '+' or '-' or '*' or '/' or '%' or '=' or '!' or '<' or '>' or '&' or '|' or '^' or '~' or '?')
                {
                    end++;
                }

                tokens.Add(new CodeToken(code[index..end], CodeTokenKind.Operator));
                index = end;
                plainStart = index;
                continue;
            }

            index++;
        }

        FlushPlain(code.Length);

        void FlushPlain(int end)
        {
            if (end > plainStart)
            {
                AddPlain(tokens, code[plainStart..end]);
            }
        }
    }

    private static void TokenizeXml(string code, List<CodeToken> tokens)
    {
        var index = 0;
        var plainStart = 0;
        while (index < code.Length)
        {
            if (MatchesAt(code, index, "<!--"))
            {
                FlushPlain(index);
                var end = code.IndexOf("-->", index + 4, StringComparison.Ordinal);
                end = end < 0 ? code.Length : end + 3;
                tokens.Add(new CodeToken(code[index..end], CodeTokenKind.Comment));
                index = end;
                plainStart = index;
                continue;
            }

            if (code[index] == '<')
            {
                FlushPlain(index);
                var tagEnd = ScanXmlTag(code, index, tokens);
                index = tagEnd;
                plainStart = index;
                continue;
            }

            if (code[index] == '&')
            {
                var end = code.IndexOf(';', index);
                if (end > index && end - index <= 12)
                {
                    FlushPlain(index);
                    tokens.Add(new CodeToken(code[index..(end + 1)], CodeTokenKind.Keyword));
                    index = end + 1;
                    plainStart = index;
                    continue;
                }
            }

            index++;
        }

        FlushPlain(code.Length);

        void FlushPlain(int end)
        {
            if (end > plainStart)
            {
                AddPlain(tokens, code[plainStart..end]);
            }
        }
    }

    private static int ScanXmlTag(string code, int start, List<CodeToken> tokens)
    {
        var index = start;
        var prefixLength = 1;
        if (index + 1 < code.Length && code[index + 1] == '/')
        {
            prefixLength = 2;
        }
        else if (index + 1 < code.Length && code[index + 1] is '?' or '!')
        {
            prefixLength = 2;
        }

        tokens.Add(new CodeToken(code.Substring(index, prefixLength), CodeTokenKind.Punctuation));
        index += prefixLength;

        var nameStart = index;
        while (index < code.Length && (char.IsLetterOrDigit(code[index]) || code[index] is '-' or ':' or '_' or '.'))
        {
            index++;
        }

        if (index > nameStart)
        {
            tokens.Add(new CodeToken(code[nameStart..index], CodeTokenKind.Tag));
        }

        while (index < code.Length)
        {
            var character = code[index];
            if (character == '>')
            {
                tokens.Add(new CodeToken(">", CodeTokenKind.Punctuation));
                return index + 1;
            }

            if (character == '/' && index + 1 < code.Length && code[index + 1] == '>')
            {
                tokens.Add(new CodeToken("/>", CodeTokenKind.Punctuation));
                return index + 2;
            }

            if (character is '"' or '\'')
            {
                var end = ScanString(code, index, character, Plain);
                tokens.Add(new CodeToken(code[index..end], CodeTokenKind.String));
                index = end;
                continue;
            }

            if (character == '=')
            {
                tokens.Add(new CodeToken("=", CodeTokenKind.Operator));
                index++;
                continue;
            }

            if (char.IsWhiteSpace(character))
            {
                var end = index + 1;
                while (end < code.Length && char.IsWhiteSpace(code[end]))
                {
                    end++;
                }

                AddPlain(tokens, code[index..end]);
                index = end;
                continue;
            }

            var attributeStart = index;
            while (index < code.Length &&
                   (char.IsLetterOrDigit(code[index]) || code[index] is '-' or ':' or '_' or '.'))
            {
                index++;
            }

            if (index > attributeStart)
            {
                tokens.Add(new CodeToken(code[attributeStart..index], CodeTokenKind.Attribute));
                continue;
            }

            tokens.Add(new CodeToken(code[index].ToString(), CodeTokenKind.Punctuation));
            index++;
        }

        return index;
    }

    /// <summary>
    /// Diff output is line oriented, so line prefixes rather than keywords decide the colour.
    /// There are no diff-specific token kinds, so added lines reuse Keyword, removed lines reuse
    /// Comment, hunk headers reuse Number and file headers reuse Tag.
    /// </summary>
    private static void TokenizeDiff(string code, List<CodeToken> tokens)
    {
        var index = 0;
        while (index < code.Length)
        {
            var lineEnd = code.IndexOf('\n', index);
            if (lineEnd < 0)
            {
                lineEnd = code.Length;
            }

            var line = code[index..lineEnd];
            if (line.Length > 0)
            {
                tokens.Add(new CodeToken(line, ClassifyDiffLine(line)));
            }

            if (lineEnd < code.Length)
            {
                AddPlain(tokens, "\n");
            }

            index = lineEnd + 1;
        }
    }

    private static CodeTokenKind ClassifyDiffLine(string line)
    {
        if (line.StartsWith("@@", StringComparison.Ordinal))
        {
            return CodeTokenKind.Number;
        }

        if (line.StartsWith("diff ", StringComparison.Ordinal) ||
            line.StartsWith("index ", StringComparison.Ordinal) ||
            line.StartsWith("+++", StringComparison.Ordinal) ||
            line.StartsWith("---", StringComparison.Ordinal))
        {
            return CodeTokenKind.Tag;
        }

        if (line.StartsWith('+'))
        {
            return CodeTokenKind.Keyword;
        }

        return line.StartsWith('-') ? CodeTokenKind.Comment : CodeTokenKind.Plain;
    }

    private static void TokenizeMarkdown(string code, List<CodeToken> tokens)
    {
        var index = 0;
        while (index < code.Length)
        {
            var lineEnd = code.IndexOf('\n', index);
            if (lineEnd < 0)
            {
                lineEnd = code.Length;
            }

            var line = code[index..lineEnd];
            var trimmed = line.TrimStart();
            if (trimmed.StartsWith('#') && trimmed.TakeWhile(static c => c == '#').Count() is >= 1 and <= 6)
            {
                tokens.Add(new CodeToken(line, CodeTokenKind.Heading));
            }
            else if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
            {
                tokens.Add(new CodeToken(line, CodeTokenKind.Keyword));
            }
            else if (trimmed.StartsWith('>'))
            {
                var markerLength = line.Length - trimmed.Length + 1;
                AddPlain(tokens, line[..markerLength]);
                TokenizeMarkdownInline(line[markerLength..], tokens);
            }
            else
            {
                TokenizeMarkdownInline(line, tokens);
            }

            if (lineEnd < code.Length)
            {
                AddPlain(tokens, "\n");
            }

            index = lineEnd + 1;
        }
    }

    private static void TokenizeMarkdownInline(string line, List<CodeToken> tokens)
    {
        var index = 0;
        var plainStart = 0;
        while (index < line.Length)
        {
            if (line[index] == '`')
            {
                var end = line.IndexOf('`', index + 1);
                if (end > index)
                {
                    FlushPlain(index);
                    tokens.Add(new CodeToken(line[index..(end + 1)], CodeTokenKind.Code));
                    index = end + 1;
                    plainStart = index;
                    continue;
                }
            }

            if (line[index] == '[')
            {
                var close = line.IndexOf(']', index + 1);
                if (close > index && close + 1 < line.Length && line[close + 1] == '(')
                {
                    var paren = line.IndexOf(')', close + 2);
                    if (paren > close)
                    {
                        FlushPlain(index);
                        tokens.Add(new CodeToken(line[index..(paren + 1)], CodeTokenKind.Link));
                        index = paren + 1;
                        plainStart = index;
                        continue;
                    }
                }
            }

            if ((line[index] == '*' || line[index] == '~') &&
                index + 1 < line.Length && line[index + 1] == line[index])
            {
                var marker = new string(line[index], 2);
                var end = line.IndexOf(marker, index + 2, StringComparison.Ordinal);
                if (end > index)
                {
                    FlushPlain(index);
                    tokens.Add(new CodeToken(line[index..(end + 2)], CodeTokenKind.Emphasis));
                    index = end + 2;
                    plainStart = index;
                    continue;
                }
            }

            index++;
        }

        FlushPlain(line.Length);

        void FlushPlain(int end)
        {
            if (end > plainStart)
            {
                AddPlain(tokens, line[plainStart..end]);
            }
        }
    }

    private static int ScanString(string code, int start, char quote, LanguageProfile profile)
    {
        var index = start + 1;
        while (index < code.Length)
        {
            var character = code[index];
            if (character == '\\' && profile.Escapes && index + 1 < code.Length)
            {
                index += 2;
                continue;
            }

            if (character == quote)
            {
                if (profile.DoubledQuoteEscape && index + 1 < code.Length && code[index + 1] == quote)
                {
                    index += 2;
                    continue;
                }

                return index + 1;
            }

            if (character == '\n' && quote != '`')
            {
                return index;
            }

            index++;
        }

        return code.Length;
    }

    private static bool IsLineCommentStart(string code, int index, string prefix)
    {
        if (prefix == "#" && index > 0)
        {
            var previous = code[index - 1];
            // Bash uses $# and ${#var}; do not treat those as comments.
            if (previous == '$' || previous == '{')
            {
                return false;
            }
        }

        return true;
    }

    private static bool MatchesAt(string code, int index, string value) =>
        index + value.Length <= code.Length &&
        string.CompareOrdinal(code, index, value, 0, value.Length) == 0;

    private static bool IsIdentifierStart(char character) =>
        char.IsLetter(character) || character is '_' or '$';

    private static bool IsIdentifierPart(char character) =>
        char.IsLetterOrDigit(character) || character is '_' or '$';

    private static char? NextNonSpace(string code, int index)
    {
        while (index < code.Length && char.IsWhiteSpace(code[index]))
        {
            index++;
        }

        return index < code.Length ? code[index] : null;
    }

    private static void AddPlain(List<CodeToken> tokens, string text)
    {
        if (text.Length == 0)
        {
            return;
        }

        if (tokens.Count > 0 && tokens[^1].Kind == CodeTokenKind.Plain)
        {
            tokens[^1] = tokens[^1] with { Text = string.Concat(tokens[^1].Text, text) };
        }
        else
        {
            tokens.Add(new CodeToken(text, CodeTokenKind.Plain));
        }
    }

    private enum ProfileMode
    {
        Generic,
        Markdown,
        Xml,
        Diff
    }

    private sealed class LanguageProfile
    {
        private readonly HashSet<string> _keywords;
        private readonly List<string> _lineComments;

        public LanguageProfile(
            string name,
            string[] keywords,
            string[] unused,
            string? lineComment,
            bool supportsXml,
            string? blockCommentStart = null,
            string? blockCommentEnd = null,
            bool caseInsensitiveKeywords = false,
            bool numbers = true,
            bool functions = true)
        {
            Name = name;
            _keywords = new HashSet<string>(keywords, caseInsensitiveKeywords ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            _lineComments = lineComment is null ? [] : [lineComment];
            LineComment = lineComment;
            BlockCommentStart = blockCommentStart;
            BlockCommentEnd = blockCommentEnd;
            Numbers = numbers;
            Functions = functions;
        }

        public string Name { get; }

        public string? LineComment { get; }

        public string? BlockCommentStart { get; }

        public string? BlockCommentEnd { get; }

        public bool Numbers { get; }

        public bool Functions { get; }

        public bool Escapes => true;

        public bool DoubledQuoteEscape => Name == "sql";

        public ProfileMode Mode { get; init; }

        public bool IsKeyword(string word) => _keywords.Contains(word);
    }
}
