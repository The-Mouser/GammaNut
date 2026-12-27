using GammaNut.Core;
using Xunit;

public class HotkeyTests
{
    [Theory]
    [InlineData("Ctrl+Alt+1")]
    [InlineData("F13")]
    [InlineData("F24")]
    [InlineData("Shift+F14")]
    [InlineData("Win+Ctrl+Alt+Shift+F20")]
    [InlineData("Num5")]
    [InlineData("PageUp")]
    [InlineData("Ctrl+Backquote")]
    [InlineData("Win+Alt+K")]
    public void AllowedKeysSurviveARoundTrip(string text)
    {
        Assert.Equal(text, Hotkey.Parse(text).ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("Shift+A")]
    [InlineData("Space")]
    [InlineData("Enter")]
    [InlineData("F12")]
    [InlineData("Ctrl+Alt+Delete")]
    [InlineData("Ctrl+")]
    [InlineData("Hyper+K")]
    [InlineData("Ctrl+Nonsense")]
    public void OthersBecomeNoHotkey(string text)
    {
        Assert.True(Hotkey.Parse(text).IsEmpty);
    }
}
