using WinterLine.Assets;

namespace WinterLine.Tests;

public class TextureLoadTests
{
    [Theory]
    [InlineData(2048, 2048, 12)]
    [InlineData(1, 1, 1)]
    [InlineData(2, 1, 2)]
    [InlineData(300, 17, 9)]
    [InlineData(1024, 4096, 13)]
    public void Mip_chain_goes_down_to_one_pixel(int width, int height, int levels)
    {
        Assert.Equal(levels, TextureLoad.MipLevelCount(width, height));
    }

    [Fact]
    public void Missing_file_is_named_in_the_error()
    {
        var path = Path.Combine(Path.GetTempPath(), $"winterline-missing-{Guid.NewGuid():N}.jpg");
        var e = Assert.Throws<FileNotFoundException>(() => TextureLoad.Decode(path));
        Assert.Contains(path, e.Message);
    }

    [Fact]
    public void Damaged_file_is_named_in_the_error()
    {
        var path = Path.Combine(Path.GetTempPath(), $"winterline-damaged-{Guid.NewGuid():N}.jpg");
        File.WriteAllBytes(path, [0xFF, 0xD8, 0xFF, 0x00, 0x12, 0x34, 0x56]);
        try
        {
            var e = Assert.Throws<InvalidDataException>(() => TextureLoad.Decode(path));
            Assert.Contains(path, e.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Empty_file_is_named_in_the_error()
    {
        var path = Path.Combine(Path.GetTempPath(), $"winterline-empty-{Guid.NewGuid():N}.png");
        File.WriteAllBytes(path, []);
        try
        {
            var e = Assert.Throws<InvalidDataException>(() => TextureLoad.Decode(path));
            Assert.Contains(path, e.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Decodes_a_png_to_rgba_top_row_first()
    {
        var path = Path.Combine(Path.GetTempPath(), $"winterline-2x2-{Guid.NewGuid():N}.png");
        byte[] pixels = [255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 10, 20, 30, 255];
        Gfx.PngWriter.Save(path, 2, 2, pixels);
        try
        {
            var image = TextureLoad.Decode(path);
            Assert.Equal(2, image.Width);
            Assert.Equal(2, image.Height);
            Assert.Equal(pixels, image.Rgba);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
