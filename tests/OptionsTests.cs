namespace BabyEpson.Tests;

public class OptionsTests
{
    [Fact]
    public void DefaultsToAnA4ColourPdfAt300DpiOpenedInPreview()
    {
        var o = Options.Parse([]);

        Assert.Null(o.Host);
        Assert.Null(o.Output);
        Assert.Equal(SourceChoice.Auto, o.Source);
        Assert.Equal(ColourChoice.Colour, o.Colour);
        Assert.Equal(FormatChoice.Pdf, o.Format);
        Assert.Equal(SizeChoice.A4, o.Size);
        Assert.Equal(300, o.Dpi);
        Assert.True(o.Open);
    }

    [Fact]
    public void ReadsTheOptionsTheAppPasses()
    {
        var o = Options.Parse(["--host", "https://192.168.1.50/eSCL", "--source", "flatbed", "--colour", "grey",
            "--dpi", "600", "--format", "jpeg", "--no-open"]);

        Assert.Equal("https://192.168.1.50/eSCL", o.Host);
        Assert.Equal(SourceChoice.Flatbed, o.Source);
        Assert.Equal(ColourChoice.Grey, o.Colour);
        Assert.Equal(600, o.Dpi);
        Assert.Equal(FormatChoice.Jpeg, o.Format);
        Assert.False(o.Open);
    }

    [Fact]
    public void TakesTheHostWithoutAFlag()
    {
        Assert.Equal("EPSON0E31D7.local", Options.Parse(["EPSON0E31D7.local"]).Host);
    }

    [Theory]
    [InlineData("--dpi", "0")]
    [InlineData("--dpi", "high")]
    [InlineData("--source", "tray")]
    [InlineData("--colour", "sepia")]
    [InlineData("--wibble")]
    [InlineData("--out")]
    public void RejectsBadOptions(params string[] args)
    {
        Assert.Throws<ArgumentException>(() => Options.Parse(args));
    }
}
