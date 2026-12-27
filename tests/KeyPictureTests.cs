using System;
using System.Linq;
using GammaNut.Core;
using Xunit;

public class KeyPictureTests
{
    private static byte[] Png(int width, int height)
    {
        byte[] file = new byte[64];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52 }.CopyTo(file, 0);
        BitConverter.GetBytes(width).Reverse().ToArray().CopyTo(file, 16);
        BitConverter.GetBytes(height).Reverse().ToArray().CopyTo(file, 20);
        return file;
    }

    private static byte[] Jpeg(int width, int height)
    {
        byte[] start = { 0xFF, 0xD8, 0xFF, 0xE0, 0, 4, 0, 0, 0xFF, 0xFF, 0xC2, 0, 17, 8 };
        return start.Concat(new[] { (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, (byte)3, (byte)0 }).ToArray();
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(144, 144, true)]
    [InlineData(6000, 4000, true)]
    [InlineData(0, 10, false)]
    [InlineData(8193, 10, false)]
    [InlineData(8000, 8000, false)]
    public void OnlySensibleSizesPass(int width, int height, bool passes)
    {
        Assert.Equal(passes, PictureHeader.IsAcceptable(Png(width, height)));
        Assert.Equal(passes, PictureHeader.IsAcceptable(Jpeg(width, height)));
    }

    [Fact]
    public void AnEnormousPngSizeDoesNotWrapAround()
    {
        Assert.False(PictureHeader.IsAcceptable(Png(0x10064, 100)));
        Assert.False(PictureHeader.IsAcceptable(Png(-1, 100)));
    }

    [Fact]
    public void OtherFormatsAreRefused()
    {
        foreach (string start in new[] { "GIF89a", "BM", "II*\0", "\u00D7\u00CD\u00C6\u009A", "<svg", "MZ", "" })
        {
            byte[] file = new byte[100];
            for (int i = 0; i < start.Length; i++) file[i] = (byte)start[i];
            Assert.False(PictureHeader.IsAcceptable(file));
        }
    }

    [Fact]
    public void DamagedFilesNeverThrow()
    {
        Random random = new Random(7);
        for (int i = 0; i < 100000; i++)
        {
            byte[] file = i % 2 == 0 ? Png(100, 100) : Jpeg(100, 100);
            for (int n = random.Next(1, 4); n > 0; n--) file[random.Next(file.Length)] = (byte)random.Next(256);
            Array.Resize(ref file, random.Next(file.Length + 1));
            PictureHeader.IsAcceptable(file);
        }
    }

    [Theory]
    [InlineData("Moon", "Moon")]
    [InlineData("moon", "Curve")]
    [InlineData("Picture-00112233445566778899aabbccddeeff", "Picture-00112233445566778899aabbccddeeff")]
    [InlineData("Picture-../../../../../../evil.png......", "Curve")]
    [InlineData("Picture-", "Curve")]
    [InlineData(@"C:\evil.png", "Curve")]
    [InlineData("", "Curve")]
    public void AnIconNameCanNeverBeAPath(string text, string expected)
    {
        Assert.Equal(expected, KeyIcons.Clean(text));
    }
}
