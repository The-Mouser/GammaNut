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

        public IList<DisplayInfo> GetOtherDisplays() { return new DisplayInfo[0]; }

        public void ForgetDisplays() { }

        public string Describe() { return ""; }

        public readonly List<string> Calls = new List<string>();
        public bool RefusesCurves;

        public ApplyProblems Apply(DisplayInfo display, ColorSettings settings, bool withCurve)
        {
            Calls.Add(display.Id + (withCurve ? " with curve" : ""));
            Screen[display.Id] = settings;
            return withCurve && RefusesCurves ? ApplyProblems.CurveRefused : ApplyProblems.None;
        }

        public bool HasCurve(DisplayInfo display, ColorSettings settings)
        {
            return Screen.TryGetValue(display.Id, out ColorSettings shown) && shown.HasSameCurve(settings);
        }
    }

    private readonly FakeDriver driver = new FakeDriver();
    private readonly AppState state = new AppState();
    private readonly ProfileSwitcher switcher;

    public StateAndSwitchingTests()
    {
        switcher = new ProfileSwitcher(driver, state);
    }

    /// <summary>What the monitors show once every waiting change has gone out.</summary>
    private Dictionary<string, ColorSettings> Shown
    {
        get
        {
            switcher.Flush();
            return driver.Screen;
        }
    }

    private static ColorSettings Brighter(int brightness)
    {
        ChannelSettings channel = new ChannelSettings(brightness, 50, 100);
        return new ColorSettings(channel, channel, channel, 50, 0);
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
        Assert.Equal(one, Shown["left"]);
        switcher.SwitchBack();
        Assert.Equal(two, Shown["left"]);
    }

    [Fact]
    public void SwitchBackTurnsASingleProfileOffAndOn()
    {
        ColorSettings one = Add(1, 60);
        switcher.Activate(1);
        switcher.SwitchBack();
        Assert.Equal(ColorSettings.Default, Shown["left"]);
        Assert.Equal(0, state.ActiveSlot);
        switcher.SwitchBack();
        Assert.Equal(one, Shown["left"]);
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
        Assert.False(Shown.ContainsKey("left"));
        switcher.ApplyDefaults();
        Assert.False(Shown.ContainsKey("left"));
        Assert.Equal(ColorSettings.Default, Shown["right"]);
    }

    [Fact]
    public void AProfileCanCoverSeveralMonitorsButNotAll()
    {
        driver.Displays.Add(new DisplayInfo { Id = "chat", DeviceName = "3", FriendlyName = "Chat" });
        ColorSettings game = Add(1, 90, "left", "right");
        switcher.Activate(1);
        Assert.Equal(game, Shown["left"]);
        Assert.Equal(game, Shown["right"]);
        Assert.False(Shown.ContainsKey("chat"));
    }

    [Fact]
    public void SwitchBackUndoesTheLastSwitchOnTheMonitorItChanged()
    {
        ColorSettings game = Add(1, 90, "left"), chat = Add(2, 60, "right");
        switcher.Activate(1);
        switcher.Activate(2);
        switcher.SwitchBack();
        Assert.Equal(game, Shown["left"]);
        Assert.Equal(ColorSettings.Default, Shown["right"]);
        switcher.SwitchBack();
        Assert.Equal(game, Shown["left"]);
        Assert.Equal(chat, Shown["right"]);
    }

    [Fact]
    public void EditingDoesNotLoseThePlaceToSwitchBackTo()
    {
        ColorSettings one = Add(1, 60);
        Add(2, 90);
        switcher.Activate(1);
        switcher.Activate(2);
        switcher.Preview(ColorSettings.Default);
        switcher.Preview(Brighter(60));
        switcher.Activate(2);
        switcher.SwitchBack();
        Assert.Equal(one, Shown["left"]);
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
        Assert.Empty(Shown);
        right.DeviceName = "7";
        driver.Displays.Insert(0, right);
        switcher.Reapply();
        Assert.Equal(game, Shown["right"]);
        Assert.False(Shown.ContainsKey("left"));
    }

    [Fact]
    public void MovingAProfileResetsTheMonitorItLeaves()
    {
        ColorSettings one = Add(1, 90);
        switcher.Activate(1);
        switcher.MoveToDisplays(1, new[] { "right" });
        Assert.Equal(ColorSettings.Default, Shown["left"]);
        Assert.Equal(one, Shown["right"]);
    }

    [Fact]
    public void AMissingMonitorIsReportedAndChangesNothing()
    {
        Add(1, 90, "gone");
        Assert.False(switcher.Activate(1));
        Assert.False(switcher.HasWork);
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
        Assert.Equal(left, Shown["left"]);
        Assert.Equal(right, Shown["right"]);
    }

    [Fact]
    public void RepairTouchesOnlyWhatChanged()
    {
        Add(1, 60);
        state.Get(1).Settings = Brighter(70);
        switcher.Activate(1);
        switcher.Flush();
        Assert.Equal(0, switcher.RepairIfChanged());
        Assert.False(switcher.HasWork);
        driver.Screen["right"] = ColorSettings.Default;
        driver.Calls.Clear();
        Assert.Equal(1, switcher.RepairIfChanged());
        switcher.Flush();
        Assert.Equal(new[] { "right with curve" }, driver.Calls);
    }

    [Fact]
    public void RepairGivesWayToAProgramThatKeepsChangingTheColors()
    {
        Add(1, 60);
        state.Get(1).Settings = Brighter(70);
        switcher.Activate(1);
        switcher.Flush();
        for (int i = 0; i < ProfileSwitcher.MaxRepairsInARow; i++)
        {
            driver.Screen["right"] = ColorSettings.Default;
            Assert.Equal(1, switcher.RepairIfChanged());
            switcher.Flush();
        }
        driver.Screen["right"] = ColorSettings.Default;
        Assert.Equal(0, switcher.RepairIfChanged());
        Assert.False(switcher.HasWork);

        switcher.Activate(1);
        switcher.Flush();
        driver.Screen["right"] = ColorSettings.Default;
        Assert.Equal(1, switcher.RepairIfChanged());
    }

    [Fact]
    public void AChangeShowsAtOnceButIsKeptOnlyOnApply()
    {
        ColorSettings saved = Add(1, 60);
        switcher.Activate(1);
        switcher.Preview(Brighter(70));
        Assert.Equal(Brighter(70), Shown["left"]);
        Assert.Equal(saved, state.Get(1).Settings);
        Assert.Equal(saved, AppState.FromText(state.ToText()).Get(1).Shown);
        Assert.Equal(saved, ProfileShare.Import(ProfileShare.Export(state.Configured))[0].Shown);

        state.Get(1).ApplyPreview();
        Assert.Equal(Brighter(70), AppState.FromText(state.ToText()).Get(1).Settings);
        Assert.Null(state.Get(1).Preview);
    }

    [Fact]
    public void CancelPutsTheAppliedSettingsBack()
    {
        ColorSettings saved = Add(1, 60);
        switcher.Activate(1);
        switcher.Preview(Brighter(70));
        switcher.Flush();
        switcher.DropPreview(1);
        Assert.Equal(saved, Shown["left"]);
        Assert.Null(state.Get(1).Preview);
    }

    [Fact]
    public void MovingASliderBackLeavesNothingToApply()
    {
        ColorSettings saved = Add(1, 60);
        switcher.Activate(1);
        switcher.Preview(Brighter(70));
        switcher.Preview(saved);
        Assert.Null(state.Get(1).Preview);
        Assert.Equal(saved, Shown["left"]);
    }

    [Fact]
    public void EachProfileKeepsItsOwnPreviewWhileComparing()
    {
        Add(1, 60);
        ColorSettings two = Add(2, 90);
        switcher.Activate(1);
        switcher.Preview(Brighter(70));
        switcher.Activate(2);
        Assert.Equal(two, Shown["left"]);
        switcher.SwitchBack();
        Assert.Equal(Brighter(70), Shown["left"]);
    }

    [Fact]
    public void ManySwitchesInARowCostTheDriverOneUpdate()
    {
        Add(1, 60);
        ColorSettings two = Add(2, 90);
        for (int i = 0; i < 300; i++) switcher.Activate(1 + i % 2);
        Assert.Empty(driver.Calls);
        switcher.Flush();
        Assert.Equal(new[] { "left with curve", "right with curve" }, driver.Calls);
        Assert.Equal(two, driver.Screen["left"]);
        switcher.Flush();
        Assert.Equal(2, driver.Calls.Count);
    }

    [Fact]
    public void PressesThatWaitStillCountOneByOne()
    {
        ColorSettings one = Add(1, 60);
        Add(2, 90);
        switcher.ActivateNext();
        switcher.ActivateNext();
        switcher.SwitchBack();
        Assert.Equal(1, state.ActiveSlot);
        Assert.Equal(one, Shown["left"]);
    }

    [Fact]
    public void TheCurveIsLeftAloneWhenOnlyVibranceChanges()
    {
        Add(1, 60, "left");
        switcher.Activate(1);
        switcher.Flush();
        driver.Calls.Clear();
        switcher.Preview(new ColorSettings(ChannelSettings.Default, ChannelSettings.Default, ChannelSettings.Default, 80, 0));
        switcher.Flush();
        switcher.Preview(Brighter(60));
        switcher.Preview(new ColorSettings(Brighter(60).Red, Brighter(60).Red, Brighter(60).Red, 10, 0));
        switcher.Flush();
        Assert.Equal(new[] { "left", "left with curve" }, driver.Calls);
    }

    [Fact]
    public void ARefusedCurveStaysReportedWhileVibranceMoves()
    {
        Add(1, 60);
        driver.RefusesCurves = true;
        switcher.Activate(1);
        Assert.Equal(ApplyProblems.CurveRefused, switcher.Flush());
        switcher.Preview(new ColorSettings(ChannelSettings.Default, ChannelSettings.Default, ChannelSettings.Default, 80, 0));
        Assert.Equal(ApplyProblems.CurveRefused, switcher.Flush());
        driver.RefusesCurves = false;
        switcher.Preview(Brighter(60));
        Assert.Equal(ApplyProblems.None, switcher.Flush());
    }

    [Fact]
    public void DeletingTheActiveProfileReturnsToDefaults()
    {
        Add(1, 90);
        switcher.Activate(1);
        switcher.Delete(1);
        Assert.Equal(ColorSettings.Default, Shown["left"]);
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
    public void ALockedSettingsFileIsNeitherFatalNorOverwritten()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "settings.txt");
            Add(1, 60);
            Assert.True(new ProfileStore(path).Save(state));
            string saved = File.ReadAllText(path);

            ProfileStore store = new ProfileStore(path);
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.Empty(store.Load().Configured);
                Assert.NotNull(store.Problem);
            }
            Assert.False(store.CanSave);
            Assert.False(store.Save(new AppState()));
            Assert.Equal(saved, File.ReadAllText(path));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void AnAbruptEndIsNoticedUntilARunGoesWell()
    {
        InTemporaryFolder(delegate(string path)
        {
            List<ColorSettings> colors = new List<ColorSettings> { Brighter(70) };
            StartGuard first = new StartGuard(path);
            Assert.False(first.LastRunBroke);
            Assert.True(first.Watch(colors));

            // The user has not answered the question about it yet, or the next start crashes as well.
            Assert.True(new StartGuard(path).LastRunBroke);
            StartGuard third = new StartGuard(path);
            Assert.True(third.LastRunBroke);
            third.BeginStart();
            third.Survived();

            StartGuard fourth = new StartGuard(path);
            Assert.False(fourth.LastRunBroke);
            fourth.Watch(colors);
            fourth.End();
            Assert.False(new StartGuard(path).LastRunBroke);
        });
    }

    [Fact]
    public void TheFirstUseOfTheDriverIsGuarded()
    {
        InTemporaryFolder(delegate(string path)
        {
            StartGuard guard = new StartGuard(path);
            guard.BeginStart();
            Assert.True(new StartGuard(path).LastRunBroke);

            // The driver was not ready, which is not a crash.
            guard.CancelStart();
            Assert.False(File.Exists(path));

            // But that does not make an earlier crash good.
            guard.BeginStart();
            StartGuard next = new StartGuard(path);
            next.BeginStart();
            next.CancelStart();
            Assert.True(new StartGuard(path).LastRunBroke);
        });
    }

    [Fact]
    public void ColorsAreGuardedUntilTheyHaveLasted()
    {
        InTemporaryFolder(delegate(string path)
        {
            List<ColorSettings> one = new List<ColorSettings> { Brighter(60) }, two = new List<ColorSettings> { Brighter(70) };
            StartGuard guard = new StartGuard(path);
            Assert.False(guard.Watch(new List<ColorSettings> { ColorSettings.Default }));
            Assert.False(File.Exists(path));

            Assert.True(guard.Watch(one));
            guard.Survived();
            Assert.False(File.Exists(path));
            Assert.False(guard.Watch(one));

            // Later in the same run, a profile that is new on screen is guarded again.
            Assert.True(guard.Watch(two));
            Assert.True(File.Exists(path));
            // Going back in time proves nothing about it.
            Assert.False(guard.Watch(one));
            Assert.True(File.Exists(path));
            guard.Survived();
            Assert.True(guard.Watch(two));
        });
    }

    private static void InTemporaryFolder(Action<string> test)
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try { test(Path.Combine(folder, "starting.txt")); }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact]
    public void TheKeyIconAndTextSurviveSaving()
    {
        Add(1, 60);
        Add(2, 60);
        Add(3, 60);
        state.Get(1).KeyIcon = "Moon";
        state.Get(1).KeyText = "Caves";
        state.Get(2).KeyIcon = KeyIcons.NameFor(new byte[] { 1, 2, 3 });
        state.Get(2).KeyText = "";
        AppState loaded = AppState.FromText(state.ToText());
        Assert.Equal("Moon", loaded.Get(1).KeyIcon);
        Assert.Equal("Caves", loaded.Get(1).KeyText);
        Assert.Equal(state.Get(2).KeyIcon, loaded.Get(2).KeyIcon);
        Assert.Equal("", loaded.Get(2).KeyText);
        Assert.Equal(KeyIcons.Curve, loaded.Get(3).KeyIcon);
        Assert.Null(loaded.Get(3).KeyText);
        Assert.DoesNotContain("Key", ProfileShare.Export(state.Configured));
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
