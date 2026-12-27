using System.Linq;
using GammaNut.Core;
using Xunit;

public class PluginProtocolTests
{
    [Theory]
    [InlineData("SWITCH 0", PluginCommand.Switch, 0)]
    [InlineData("SWITCH 10", PluginCommand.Switch, 10)]
    [InlineData("BACK", PluginCommand.Back, 0)]
    [InlineData("NEXT", PluginCommand.Next, 0)]
    public void TheThreeCommandsAreUnderstood(string line, PluginCommand expected, int expectedSlot)
    {
        Assert.True(PluginProtocol.TryRead(line, out PluginCommand command, out int slot));
        Assert.Equal(expected, command);
        Assert.Equal(expectedSlot, slot);
    }

    [Theory]
    [InlineData("")]
    [InlineData("SWITCH")]
    [InlineData("SWITCH 11")]
    [InlineData("SWITCH -1")]
    [InlineData("SWITCH 1 2")]
    [InlineData("switch 1")]
    [InlineData("DELETE 1")]
    [InlineData("BACK ")]
    public void NothingElseIs(string line)
    {
        Assert.False(PluginProtocol.TryRead(line, out _, out _));
    }

    [Fact]
    public void StateListsOnlySetUpProfiles()
    {
        AppState state = new AppState();
        state.Current.ActiveSlot = 4;
        state.Put(new Profile { Slot = 1, Name = "Day" });
        state.Put(new Profile
        {
            Slot = 4, Name = "Night",
            Settings = new ColorSettings(ChannelSettings.Default, ChannelSettings.Default, new ChannelSettings(50, 50, 200), 50, 0)
        });
        string[] fields = PluginProtocol.Describe(state).TrimEnd('\n').Split('\t');
        Assert.Equal(new[] { "STATE", "1", "4", "1", "Day" }, fields.Take(5));
        string[] curve = fields[5].Split(',');
        Assert.Equal(17, curve.Length);
        Assert.Equal("0", curve.First());
        Assert.Equal("100", curve.Last());
        Assert.Equal(new[] { "4", "Night" }, fields.Skip(6).Take(2));
        Assert.Equal(3, fields[8].Split('/').Length);
        Assert.Equal(9, fields.Length);
    }
}
