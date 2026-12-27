using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GammaNut.Core;
using Xunit;

public class StateAndSwitchingTests
{
    private sealed class FakeDriver : IDisplayDriver
    {
        public readonly List<DisplayInfo> Displays = new List<DisplayInfo>
        {
            new DisplayInfo { Id = "left", DeviceName = "1", FriendlyName = "Left" },
            new DisplayInfo { Id = "right", DeviceName = "2", FriendlyName = "Right" }
        };
        public readonly Dictionary<string, ColorSettings> Screen = new Dictionary<string, ColorSettings>();

        public IList<DisplayInfo> GetDisplays() { return Displays; }

        public ApplyProblems Apply(DisplayInfo display, ColorSettings settings)
        {
            Screen[display.Id] = settings;
            return ApplyProblems.None;
        }

        public bool IsApplied(DisplayInfo display, ColorSettings settings)
        {
            return Screen.TryGetValue(display.Id, out ColorSettings shown) && shown.Equals(settings);
        }
    }

    private readonly FakeDriver driver = new FakeDriver();
    private readonly AppState state = new AppState();
    private readonly ProfileSwitcher switcher;

    public StateAndSwitchingTests()
    {
        switcher = new ProfileSwitcher(driver, state);
    }

    private ColorSettings Add(int slot, int vibrance, params string[] displays)
    {
        ColorSettings settings = new ColorSettings(ChannelSettings.Default, ChannelSettings.Default, ChannelSettings.Default, vibrance, 0);
        state.Put(new Profile { Slot = slot, Name = "P" + slot, DisplayIds = displays, Settings = settings });
        return settings;
    }

    [Fact]
    public void OnlySetUpSlotsAreListed()
    {
        Assert.Empty(state.Configured);
        Assert.Equal(10, state.FreeSlots);
        Add(2, 60);
        Add(7, 70);
        Assert.Equal(new[] { 2, 7 }, state.Configured.Select(p => p.Slot));
        Assert.Equal(1, state.FirstFreeSlot);
    }

    [Fact]
    public void SwitchBackAlternatesBetweenTwoProfiles()
    {
        ColorSettings one = Add(1, 60), two = Add(2, 90);
        switcher.Activate(1);
        switcher.Activate(2);
        switcher.SwitchBack();
        Assert.Equal(one, driver.Screen["left"]);
        switcher.SwitchBack();
        Assert.Equal(two, driver.Screen["left"]);
    }

    [Fact]
    public void SwitchBackTurnsASingleProfileOffAndOn()
    {
        ColorSettings one = Add(1, 60);
        switcher.Activate(1);
        switcher.SwitchBack();
        Assert.Equal(ColorSettings.Default, driver.Screen["left"]);
        Assert.Equal(0, state.ActiveSlot);
        switcher.SwitchBack();
        Assert.Equal(one, driver.Screen["left"]);
    }

    [Fact]
    public void NextGoesRoundAndSkipsEmptySlots()
    {
        Add(2, 60); Add(5, 70);
        switcher.ActivateNext();
        Assert.Equal(2, state.ActiveSlot);
        switcher.ActivateNext();
        Assert.Equal(5, state.ActiveSlot);
        switcher.ActivateNext();
        Assert.Equal(2, state.ActiveSlot);
    }

    [Fact]
    public void AProfileForOneMonitorLeavesTheOtherAlone()
    {
        Add(1, 90, "right");
        switcher.Activate(1);
        Assert.False(driver.Screen.ContainsKey("left"));
        switcher.ApplyDefaults();
        Assert.False(driver.Screen.ContainsKey("left"));
        Assert.Equal(ColorSettings.Default, driver.Screen["right"]);
    }

    [Fact]
    public void AProfileCanCoverSeveralMonitorsButNotAll()
    {
        driver.Displays.Add(new DisplayInfo { Id = "chat", DeviceName = "3", FriendlyName = "Chat" });
        ColorSettings game = Add(1, 90, "left", "right");
        switcher.Activate(1);
        Assert.Equal(game, driver.Screen["left"]);
        Assert.Equal(game, driver.Screen["right"]);
        Assert.False(driver.Screen.ContainsKey("chat"));
    }

    [Fact]
    public void SwitchBackUndoesTheLastSwitchOnTheMonitorItChanged()
    {
        ColorSettings game = Add(1, 90, "left"), chat = Add(2, 60, "right");
        switcher.Activate(1);
        switcher.Activate(2);
        switcher.SwitchBack();
        Assert.Equal(game, driver.Screen["left"]);
        Assert.Equal(ColorSettings.Default, driver.Screen["right"]);
        switcher.SwitchBack();
        Assert.Equal(game, driver.Screen["left"]);
        Assert.Equal(chat, driver.Screen["right"]);
    }

    [Fact]
    public void EditingDoesNotLoseThePlaceToSwitchBackTo()
    {
        ColorSettings one = Add(1, 60);
        Add(2, 90);
        switcher.Activate(1);
        switcher.Activate(2);
        state.Get(2).Settings = ColorSettings.Default;
        switcher.Activate(2);
        switcher.Activate(2);
        switcher.SwitchBack();
        Assert.Equal(one, driver.Screen["left"]);
    }

    [Fact]
    public void AMonitorThatComesBackGetsItsProfileAgain()
    {
        ColorSettings game = Add(1, 90, "right");
        switcher.Activate(1);
        DisplayInfo right = driver.Displays[1];
        driver.Displays.RemoveAt(1);
        driver.Screen.Clear();
        switcher.Reapply();
        Assert.Empty(driver.Screen);
        right.DeviceName = "7";
        driver.Displays.Insert(0, right);
        switcher.Reapply();
        Assert.Equal(game, driver.Screen["right"]);
        Assert.False(driver.Screen.ContainsKey("left"));
    }

    [Fact]
    public void MovingAProfileResetsTheMonitorItLeaves()
    {
        ColorSettings one = Add(1, 90);
        switcher.Activate(1);
        switcher.MoveToDisplays(1, new[] { "right" });
        Assert.Equal(ColorSettings.Default, driver.Screen["left"]);
        Assert.Equal(one, driver.Screen["right"]);
    }

    [Fact]
    public void AMissingMonitorIsReportedAndChangesNothing()
    {
        Add(1, 90, "gone");
        Assert.Equal(ApplyProblems.NoDisplay, switcher.Activate(1));
        Assert.Equal(0, state.ActiveSlot);
    }

    [Fact]
    public void ReapplyRestoresEachMonitorsOwnProfile()
    {
        ColorSettings left = Add(1, 60, "left"), right = Add(2, 90, "right");
        switcher.Activate(1);
        switcher.Activate(2);
        driver.Screen.Clear();
        switcher.Reapply();
        Assert.Equal(left, driver.Screen["left"]);
        Assert.Equal(right, driver.Screen["right"]);
    }

    [Fact]
    public void RepairTouchesOnlyWhatChanged()
    {
        Add(1, 60);
        switcher.Activate(1);
        Assert.Equal(0, switcher.RepairIfChanged());
        driver.Screen["right"] = ColorSettings.Default;
        Assert.Equal(1, switcher.RepairIfChanged());
    }

    [Fact]
    public void RepairGivesWayToAProgramThatKeepsChangingTheColors()
    {
        Add(1, 60);
        switcher.Activate(1);
        for (int i = 0; i < ProfileSwitcher.MaxRepairsInARow; i++)
        {
            driver.Screen["right"] = ColorSettings.Default;
            Assert.Equal(1, switcher.RepairIfChanged());
        }
        driver.Screen["right"] = ColorSettings.Default;
        Assert.Equal(0, switcher.RepairIfChanged());
        Assert.Equal(ColorSettings.Default, driver.Screen["right"]);

        switcher.Activate(1);
        driver.Screen["right"] = ColorSettings.Default;
        Assert.Equal(1, switcher.RepairIfChanged());
    }

    [Fact]
    public void DeletingTheActiveProfileReturnsToDefaults()
    {
        Add(1, 90);
        switcher.Activate(1);
        switcher.Delete(1);
        Assert.Equal(ColorSettings.Default, driver.Screen["left"]);
        Assert.Empty(state.Configured);
        Assert.Equal(0, state.Previous.ActiveSlot);
    }

    [Fact]
    public void ImportFillsFreeSlotsAndNeverOverwrites()
    {
        for (int slot = 1; slot <= 9; slot++) if (slot != 4) Add(slot, 60);
        int added = state.AddToFreeSlots(new[] { new Profile { Name = "A" }, new Profile { Name = "B" }, new Profile { Name = "C" } });
        Assert.Equal(2, added);
        Assert.Equal("A", state.Get(4).Name);
        Assert.Equal("B", state.Get(10).Name);
        Assert.Equal("P1", state.Get(1).Name);
        Assert.Equal("Ctrl+Alt+0", state.Get(10).Hotkey.ToString());
    }

    [Fact]
    public void StateSurvivesSavingAndLoading()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            Add(1, 60);
            state.Put(new Profile
            {
                Slot = 10, Name = "Nuit été", Hotkey = Hotkey.Parse("F13"), DisplayIds = new[] { @"\\?\DISPLAY#GSM5B7F#5&1&0&UID4352#{e6f07b5f}", "right" },
                Settings = new ColorSettings(new ChannelSettings(1, 2, 33), new ChannelSettings(4, 5, 66), new ChannelSettings(7, 8, 99), 10, 11)
            });
            state.KeepApplied = true;
            state.OnMinimize = WindowAction.Exit;
            state.NextHotkey = Hotkey.Parse("F24");
            state.Current.Slots["left"] = 1;
            state.Current.Slots[@"\\?\DISPLAY#GSM5B7F#5&1&0&UID4352#{e6f07b5f}"] = 10;
            state.Current.ActiveSlot = 1;
            state.Previous.ActiveSlot = 10;
            ProfileStore store = new ProfileStore(Path.Combine(folder, "settings.txt"));
            store.Save(state);
            store.Save(state);
            AppState loaded = store.Load();
            Assert.Equal(state.ToText(), loaded.ToText());
            Assert.Equal(WindowAction.Exit, loaded.OnMinimize);
            Assert.Equal(2, loaded.Get(10).DisplayIds.Count);
            Assert.Equal(2, loaded.Current.Slots.Count);
            Assert.Equal(10, loaded.Previous.ActiveSlot);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void ADamagedSettingsFileIsKeptAside()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "settings.txt");
            File.WriteAllBytes(path, new byte[] { 0, 1, 2, 255 });
            ProfileStore store = new ProfileStore(path);
            Assert.Empty(store.Load().Configured);
            Assert.True(File.Exists(store.DamagedCopy));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void OneBadLineCostsOnlyThatSetting()
    {
        Add(1, 60);
        Add(2, 70);
        AppState loaded = AppState.FromText(state.ToText().Replace("Vibrance = 60", "Vibrance = lots"));
        Assert.Equal(50, loaded.Get(1).Settings.Vibrance);
        Assert.Equal(70, loaded.Get(2).Settings.Vibrance);
    }
}
