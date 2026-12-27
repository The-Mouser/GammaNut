using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GammaNut.Core;
using Xunit;

public class ProfileShareTests
{
    private const string Good =
        "[GammaNut profiles]\nVersion = 1\n\n[Profile]\nName = Dark games\nBrightness = 50\nContrast = 52\n"
        + "Gamma = 1.30\nVibrance = 65\nHue = 0\n";

    private static Profile Sample(string name)
    {
        return new Profile
        {
            Slot = 3,
            Name = name,
            Hotkey = Hotkey.Parse("Ctrl+Alt+3"),
            DisplayIds = new[] { @"\\?\DISPLAY#SECRET" },
            Settings = new ColorSettings(new ChannelSettings(40, 55, 130), new ChannelSettings(50, 55, 130),
                new ChannelSettings(60, 55, 95), 80, 12)
        };
    }

    [Fact]
    public void ExportAndImportKeepNameAndColors()
    {
        Profile original = Sample("Nuit été 夜 #2");
        Profile copy = ProfileShare.Import(ProfileShare.Export(new[] { original })).Single();
        Assert.Equal(original.Name, copy.Name);
        Assert.Equal(original.Settings, copy.Settings);
    }

    [Fact]
    public void ExportHoldsNoHotkeyOrMonitor()
    {
        string text = ProfileShare.Export(new[] { Sample("Mine") });
        Assert.DoesNotContain("Ctrl", text);
        Assert.DoesNotContain("SECRET", text);
    }

    [Fact]
    public void AHandWrittenFileWorks()
    {
        Profile profile = ProfileShare.Import(Good).Single();
        Assert.Equal("Dark games", profile.Name);
        Assert.Equal(130, profile.Settings.Red.GammaHundredths);
        Assert.Equal(0, profile.Slot);
        Assert.True(profile.Hotkey.IsEmpty);
    }

    [Theory]
    [InlineData("Name = Dark games", "Name = <script>alert(1)</script>")]
    [InlineData("Name = Dark games", "Name = $(calc.exe)")]
    [InlineData("Name = Dark games", "Name = %COMSPEC%")]
    [InlineData("Name = Dark games", "Name = C:\\Windows\\System32\\calc.exe")]
    [InlineData("Name = Dark games", "Name = https://example.com")]
    [InlineData("Name = Dark games", "Name = abc\u202Etxt.exe")]
    [InlineData("Name = Dark games", "Name = ")]
    [InlineData("Name = Dark games", "Name = This name is much longer than thirty-two characters")]
    [InlineData("Name = Dark games", "Name = One\nName = Two")]
    [InlineData("Brightness = 50", "Brightness = 101")]
    [InlineData("Brightness = 50", "Brightness = -1")]
    [InlineData("Brightness = 50", "Brightness = 1e1")]
    [InlineData("Brightness = 50", "Brightness = 0x32")]
    [InlineData("Brightness = 50", "Brightness = 50, 50")]
    [InlineData("Brightness = 50", "Brightness = 99999999999999999999")]
    [InlineData("Gamma = 1.30", "Gamma = NaN")]
    [InlineData("Gamma = 1.30", "Gamma = 1.305")]
    [InlineData("Gamma = 1.30", "Gamma = 9.99")]
    [InlineData("Hue = 0", "Hue = 360")]
    [InlineData("Hue = 0\n", "")]
    [InlineData("Hue = 0", "Hue = 0\nRun = calc.exe")]
    [InlineData("Hue = 0", "Hue = 0\nHotkey = Ctrl+C")]
    [InlineData("[Profile]", "[Script]")]
    [InlineData("Version = 1", "Version = 2")]
    [InlineData("[GammaNut profiles]", "[Something else]")]
    [InlineData("Hue = 0", "Hue = 0\0")]
    public void AnythingUnexpectedRejectsTheWholeFile(string find, string replacement)
    {
        Assert.Contains(find, Good);
        Assert.Throws<ProfileFormatException>(() => ProfileShare.Import(Good.Replace(find, replacement)));
    }

    [Fact]
    public void MoreThanTenProfilesAreRejected()
    {
        string text = ProfileShare.Export(Enumerable.Range(1, 11).Select(i => Sample("Profile " + i)));
        Assert.Throws<ProfileFormatException>(() => ProfileShare.Import(text));
    }

    [Fact]
    public void OversizedAndBinaryFilesAreRejected()
    {
        Assert.Throws<ProfileFormatException>(() => SectionedText.ReadLimited(new MemoryStream(new byte[SectionedText.MaxBytes + 1])));
        byte[] program = { 0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00 };
        Assert.Throws<ProfileFormatException>(() => ProfileShare.Import(SectionedText.ReadLimited(new MemoryStream(program))));
    }

    /// <summary>
    /// Damages valid files at random 200,000 times. Each result must be either a clean rejection or profiles
    /// that are fully within limits. Any other exception fails the test.
    /// </summary>
    [Fact]
    public void RandomDamageIsRejectedOrHarmless()
    {
        Random random = new Random(20261227);
        byte[] seed = Encoding.UTF8.GetBytes(ProfileShare.Export(new[] { Sample("Dark games"), Sample("Vivid 2") }));
        string[] fragments = { "=", "[", "]", "[Profile]", "\n", "\r", ",", ".", "-", "9999999", "Name = ", "\u202E", "<", "\\", "\0", "#", "é" };
        int accepted = 0;
        for (int round = 0; round < 200000; round++)
        {
            List<byte> bytes = new List<byte>(seed);
            int edits = random.Next(1, 5);
            for (int i = 0; i < edits; i++)
            {
                int at = random.Next(bytes.Count);
                switch (random.Next(4))
                {
                    case 0: bytes[at] = (byte)random.Next(256); break;
                    case 1: bytes.RemoveRange(at, Math.Min(random.Next(1, 40), bytes.Count - at)); break;
                    case 2: bytes.InsertRange(at, Encoding.UTF8.GetBytes(fragments[random.Next(fragments.Length)])); break;
                    default: bytes.InsertRange(at, bytes.GetRange(at, Math.Min(random.Next(1, 80), bytes.Count - at))); break;
                }
            }
            List<Profile> profiles;
            try { profiles = ProfileShare.Import(SectionedText.ReadLimited(new MemoryStream(bytes.ToArray()))); }
            catch (ProfileFormatException) { continue; }

            accepted++;
            Assert.InRange(profiles.Count, 1, ProfileStore.SlotCount);
            foreach (Profile p in profiles)
            {
                Assert.InRange(p.Name.Length, 1, Profile.MaxNameLength);
                Assert.Equal(Profile.CleanName(p.Name), p.Name);
                Assert.InRange(p.Settings.Vibrance, 0, 100);
                Assert.InRange(p.Settings.Hue, 0, 359);
                Assert.InRange(p.Settings.Red.GammaHundredths, 30, 280);
                Assert.True(p.Hotkey.IsEmpty && p.DisplayIds.Count == 0 && p.Slot == 0);
            }
        }
        Assert.True(accepted > 0, "The damage never left a valid file, so the limits were not exercised.");
    }
}
