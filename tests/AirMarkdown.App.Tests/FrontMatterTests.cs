using AirMarkdown.App.Views;
using Xunit;

namespace AirMarkdown.App.Tests;

public sealed class FrontMatterTests
{
    [Fact]
    public void FlatKeyValueFrontMatterParses()
    {
        var method = typeof(MainWindow).GetMethod(
            "ParseFrontMatterFields",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var fields = (List<(string Key, string Value)>)method.Invoke(
            null,
            ["title: Demo\ntags: [demo, markdown]\nempty:"])!;

        Assert.Equal(("title", "Demo"), fields[0]);
        Assert.Equal(("tags", "[demo, markdown]"), fields[1]);
        Assert.Equal(("empty", string.Empty), fields[2]);
    }

    [Fact]
    public void NestedFrontMatterIsRejectedForTheFlatEditor()
    {
        var method = typeof(MainWindow).GetMethod(
            "ParseFrontMatterFields",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var fields = method.Invoke(null, ["title: Demo\nauthor:\n  name: Ada"]);

        Assert.Null(fields);
    }
}
