using System.Text;

namespace AirMarkdown.Core.Files;

public enum TextEncodingKind
{
    Utf8,
    Utf8Bom,
    Utf16Le,
    Utf16Be
}

public static class TextEncodingKinds
{
    public static string ToDisplayName(this TextEncodingKind kind) => kind switch
    {
        TextEncodingKind.Utf8 => "UTF-8",
        TextEncodingKind.Utf8Bom => "UTF-8 BOM",
        TextEncodingKind.Utf16Le => "UTF-16 LE",
        TextEncodingKind.Utf16Be => "UTF-16 BE",
        _ => "UTF-8"
    };

    public static Encoding ToEncoding(this TextEncodingKind kind) => kind switch
    {
        TextEncodingKind.Utf8 => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        TextEncodingKind.Utf8Bom => new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
        TextEncodingKind.Utf16Le => new UnicodeEncoding(bigEndian: false, byteOrderMark: true),
        TextEncodingKind.Utf16Be => new UnicodeEncoding(bigEndian: true, byteOrderMark: true),
        _ => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
    };

    public static bool IsUtf8(this TextEncodingKind kind) =>
        kind is TextEncodingKind.Utf8 or TextEncodingKind.Utf8Bom;
}

public static class NewlineText
{
    public const string Lf = "\n";
    public const string CrLf = "\r\n";

    public static string Normalize(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');

    public static string Apply(string text, string newline)
    {
        var normalized = Normalize(text);
        return newline == CrLf ? normalized.Replace("\n", CrLf, StringComparison.Ordinal) : normalized;
    }

    public static string Detect(string text)
    {
        var crlf = text.IndexOf("\r\n", StringComparison.Ordinal);
        var firstLf = text.IndexOf('\n');
        if (crlf < 0 || firstLf < 0)
        {
            return Lf;
        }

        // Preserve CRLF only when the first line ending is CRLF. A lone LF before it
        // means the file is mixed; LF is the safer normalized choice.
        return firstLf == crlf + 1 ? CrLf : Lf;
    }
}
