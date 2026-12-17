using Avalonia.Input;
using AirMarkdown.App.Services;
using AirMarkdown.Core.Settings;
using Xunit;

namespace AirMarkdown.App.Tests;

public sealed class ShortcutCatalogTests
{
    [Fact]
    public void EveryDefaultGestureParsesAndRoundTrips()
    {
        foreach (var action in ShortcutCatalog.Actions)
        {
            foreach (var gesture in action.DefaultGestures)
            {
                Assert.True(ShortcutCatalog.TryParse(gesture, out var parsed), $"{action.Id}: {gesture}");
                Assert.Equal(gesture, parsed!.ToString());
            }
        }
    }

    [Fact]
    public void CustomShortcutOverridesDefaultAndShowsConflict()
    {
        var settings = new AppSettings();
        var palette = ShortcutCatalog.Actions.First(action => action.Id == "commandPalette");
        Assert.Equal("Ctrl+Shift+P", ShortcutCatalog.EffectiveGesture(settings, palette));

        settings.ShortcutOverrides[palette.Id] = "Ctrl+Alt+P";
        Assert.True(ShortcutCatalog.IsOverridden(settings, palette.Id));
        Assert.Equal("Ctrl+Alt+P", ShortcutCatalog.EffectiveGesture(settings, palette));

        var save = ShortcutCatalog.Actions.First(action => action.Id == "save");
        Assert.Equal(save, ShortcutCatalog.FindConflict(settings, palette, "Ctrl+S"));
        Assert.True(ShortcutCatalog.IsReserved("Ctrl+B"));
        Assert.False(ShortcutCatalog.IsReserved("Ctrl+Alt+P"));
    }

    [Fact]
    public void RecordableGesturesNeedAModifierOrFunctionKey()
    {
        Assert.False(ShortcutCatalog.IsRecordableGesture(new KeyGesture(Key.P, KeyModifiers.None)));
        Assert.True(ShortcutCatalog.IsRecordableGesture(new KeyGesture(Key.P, KeyModifiers.Control)));
        Assert.True(ShortcutCatalog.IsRecordableGesture(new KeyGesture(Key.F11, KeyModifiers.None)));
    }
}
