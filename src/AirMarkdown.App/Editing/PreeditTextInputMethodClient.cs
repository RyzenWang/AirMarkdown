using Avalonia;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using AvaloniaEdit.Editing;

namespace AirMarkdown.App.Editing;

/// <summary>
/// AvaloniaEdit 12 exposes a text input method client with <c>SupportsPreedit = false</c>,
/// so composition text never reaches the screen. This wrapper keeps the inner client's
/// caret and selection behaviour and adds preedit state; the window draws the string
/// with an underline at the caret.
/// </summary>
public sealed class PreeditTextInputMethodClient : TextInputMethodClient
{
    private readonly TextInputMethodClient _inner;
    private readonly TextArea _textArea;
    private string _preeditText = string.Empty;

    public PreeditTextInputMethodClient(TextInputMethodClient inner, TextArea textArea)
    {
        _inner = inner;
        _textArea = textArea;
    }

    public string PreeditText => _preeditText;

    /// <summary>Where the base caret is, before the preedit is shifted for the IME window.</summary>
    public Rect BaseCursorRectangle => _inner.CursorRectangle;

    public event EventHandler? PreeditChanged;

    public override Visual TextViewVisual => _inner.TextViewVisual;

    public override bool SupportsPreedit => true;

    public override bool SupportsSurroundingText => _inner.SupportsSurroundingText;

    public override string SurroundingText => _inner.SurroundingText;

    public override Rect CursorRectangle
    {
        get
        {
            var rect = _inner.CursorRectangle;
            if (_preeditText.Length == 0)
            {
                return rect;
            }

            // The candidate window should follow the composition cursor. A precise
            // measurement needs the editor's shaped text; an estimate is enough to keep
            // the window at the end of the preedit instead of the base caret.
            var width = EstimateWidth(_preeditText, _textArea.FontSize);
            return new Rect(rect.X + width, rect.Y, rect.Width, rect.Height);
        }
    }

    public override TextSelection Selection
    {
        get => _inner.Selection;
        set => _inner.Selection = value;
    }

    public override void SetPreeditText(string? preeditText) => SetPreeditText(preeditText, null);

    public override void SetPreeditText(string? preeditText, int? cursorPos)
    {
        var next = preeditText ?? string.Empty;
        if (string.Equals(next, _preeditText, StringComparison.Ordinal))
        {
            return;
        }

        _preeditText = next;
        PreeditChanged?.Invoke(this, EventArgs.Empty);
        RaiseCursorRectangleChanged();
    }

    public void Clear() => SetPreeditText(string.Empty, null);

    private static double EstimateWidth(string text, double fontSize)
    {
        var width = 0.0;
        foreach (var character in text)
        {
            width += character >= 0x2E80 ? fontSize : fontSize * 0.58;
        }

        return width;
    }
}

/// <summary>
/// Installs the preedit wrapper on a TextArea when Avalonia asks for a text input
/// method client. The TextArea class handler runs first and supplies the inner client.
/// </summary>
public sealed class PreeditController : IDisposable
{
    private readonly TextArea _textArea;
    private PreeditTextInputMethodClient? _client;
    private bool _attached;

    public PreeditController(TextArea textArea, Action<string> onPreeditChanged)
    {
        _textArea = textArea;
        OnPreeditChanged = onPreeditChanged;
    }

    private Action<string> OnPreeditChanged { get; }

    public PreeditTextInputMethodClient? Client => _client;

    public void Attach()
    {
        if (_attached)
        {
            return;
        }

        _attached = true;
        _textArea.AddHandler(
            InputElement.TextInputMethodClientRequestedEvent,
            OnClientRequested,
            Avalonia.Interactivity.RoutingStrategies.Bubble,
            handledEventsToo: true);
    }

    public void Clear() => _client?.Clear();

    private void OnClientRequested(object? sender, TextInputMethodClientRequestedEventArgs e)
    {
        if (e.Client is null || e.Client is PreeditTextInputMethodClient)
        {
            return;
        }

        _client = new PreeditTextInputMethodClient(e.Client, _textArea);
        _client.PreeditChanged += (_, _) => OnPreeditChanged(_client.PreeditText);
        e.Client = _client;
    }

    public void Dispose()
    {
        if (_attached)
        {
            _textArea.RemoveHandler(InputElement.TextInputMethodClientRequestedEvent, OnClientRequested);
            _attached = false;
        }
    }
}
