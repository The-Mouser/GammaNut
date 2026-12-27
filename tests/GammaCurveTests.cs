using System;
using System.Linq;
using GammaNut.Core;
using GammaNut.Driver;
using Xunit;

public class GammaCurveTests
{
    [Fact]
    public void DefaultsGiveTheStraightLine()
    {
        ushort[] curve = GammaCurve.Build(ChannelSettings.Default);
        Assert.Equal(Enumerable.Range(0, 256).Select(i => (ushort)(i * 257)), curve);
    }

    [Fact]
    public void EverySettingGivesARisingCurve()
    {
        for (int b = 0; b <= 100; b += 10)
        for (int c = 0; c <= 100; c += 10)
        for (int g = ChannelSettings.MinGamma; g <= ChannelSettings.MaxGamma; g += 10)
        {
            ushort[] curve = GammaCurve.Build(new ChannelSettings(b, c, g));
            for (int i = 1; i < curve.Length; i++) Assert.True(curve[i] >= curve[i - 1], $"{b} {c} {g} at {i}");
            Assert.True(curve[255] - curve[0] > ushort.MaxValue / 4, $"{b} {c} {g} leaves too little contrast to read the screen");
        }
    }

    [Theory]
    [InlineData(50, 50, 100)]
    [InlineData(50, 55, 180)] // The top of this curve is flat, so lowering only the last entry would make it fall.
    [InlineData(100, 100, 280)]
    [InlineData(0, 0, 30)]
    public void LoweringTheEndsKeepsTheCurveRising(int brightness, int contrast, int gamma)
    {
        ushort[] curve = GammaCurve.Build(new ChannelSettings(brightness, contrast, gamma));
        ushort[] ramp = curve.Concat(curve).Concat(curve).ToArray();
        for (int amount = 0; amount < 5; amount++)
        {
            ushort[] lowered = GammaCurve.LowerEnds(ramp, amount);
            Assert.Equal(curve[255] - amount, lowered[767]);
            Assert.True(GammaCurve.RoughlyEqual(ramp, lowered, amount));
            for (int i = 0; i < lowered.Length; i++) Assert.True(i % 256 == 0 || lowered[i] >= lowered[i - 1], $"falls at {i}");
        }
    }

    [Fact]
    public void SlidersMoveTheMiddleTheWayTheirNamesSay()
    {
        int normal = GammaCurve.Build(ChannelSettings.Default)[128];
        Assert.True(GammaCurve.Build(new ChannelSettings(70, 50, 100))[128] > normal);
        Assert.True(GammaCurve.Build(new ChannelSettings(50, 50, 150))[128] > normal);
        ushort[] punchy = GammaCurve.Build(new ChannelSettings(50, 80, 100));
        Assert.True(punchy[64] < 64 * 257 && punchy[192] > 192 * 257);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(100, 0.508)]
    [InlineData(1000, 0.752)]
    [InlineData(10000, 1)]
    public void PqMatchesThePublishedValues(double nits, double signal)
    {
        Assert.Equal(signal, GammaCurve.NitsToPq(nits), 3);
        Assert.Equal(nits, GammaCurve.PqToNits(GammaCurve.NitsToPq(nits)), 3);
    }

    [Fact]
    public void HdrDefaultsChangeNothing()
    {
        Assert.Equal(Enumerable.Range(0, 256).Select(i => (ushort)(i * 257)), GammaCurve.BuildHdr(ChannelSettings.Default, 200));
    }

    [Theory]
    [InlineData(50, 50, 150)]
    [InlineData(60, 55, 120)]
    [InlineData(40, 45, 80)]
    public void HdrLooksLikeSdrUpToWhite(int brightness, int contrast, int gamma)
    {
        const double white = 200;
        ChannelSettings channel = new ChannelSettings(brightness, contrast, gamma);
        ushort[] sdr = GammaCurve.Build(channel), hdr = GammaCurve.BuildHdr(channel, white);
        for (int level = 32; level < 256; level += 32)
        {
            double nits = Math.Pow(level / 255.0, 2.2) * white;
            double wanted = Math.Pow(sdr[level] / 65535.0, 2.2) * white;
            double position = GammaCurve.NitsToPq(nits) * 255;
            int below = (int)position;
            double entry = hdr[below] + (hdr[below + 1] - hdr[below]) * (position - below);
            Assert.InRange(GammaCurve.PqToNits(entry / 65535), wanted * 0.97 - 0.05, wanted * 1.03 + 0.05);
        }
    }

    [Fact]
    public void EveryHdrSettingRisesAndKeepsHighlights()
    {
        for (int b = 0; b <= 100; b += 10)
        for (int c = 0; c <= 100; c += 10)
        for (int g = ChannelSettings.MinGamma; g <= ChannelSettings.MaxGamma; g += 25)
        {
            ushort[] curve = GammaCurve.BuildHdr(new ChannelSettings(b, c, g), 200);
            for (int i = 1; i < curve.Length; i++) Assert.True(curve[i] >= curve[i - 1], $"{b} {c} {g} at {i}");
            Assert.True(curve[255] > curve[160], $"{b} {c} {g} flattens the highlights");
        }
    }

    [Theory]
    [InlineData(0, 0, 63, 0, 50, 0)]
    [InlineData(0, 0, 63, 0, 100, 63)]
    [InlineData(0, -63, 63, 0, 0, -63)]
    [InlineData(0, -63, 63, 0, 75, 32)]
    [InlineData(50, 0, 100, 50, 80, 80)]
    [InlineData(50, 0, 100, 50, 0, 0)]
    public void VibranceFitsEachDriverRange(int current, int min, int max, int normal, int percent, int expected)
    {
        Assert.Equal(expected, new VibranceLevel(current, min, max, normal, true).FromPercent(percent));
    }
}
