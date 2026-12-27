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
