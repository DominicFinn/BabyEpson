using System.Xml;

namespace BabyEpson.Tests;

public class CapabilitiesTests
{
    static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    [Fact]
    public void ReadsTheGlassAndFeederOfAWf2950()
    {
        var caps = Capabilities.Parse(Fixture("wf2950-capabilities.xml"));

        Assert.Equal("2.9", caps.Version);
        Assert.Equal("EPSON WF-2950 Series", caps.MakeAndModel);
        Assert.True(caps.UsesFormatExt);

        var glass = Assert.IsType<InputCaps>(caps.Platen);
        Assert.Equal(2550, glass.MaxWidth);
        Assert.Equal(3510, glass.MaxHeight);
        Assert.Equal([100, 200, 300, 600, 1200], glass.Resolutions);
        Assert.Equal(["BlackAndWhite1", "Grayscale8", "RGB24"], glass.ColourModes);
        Assert.Equal(["application/pdf", "image/jpeg"], glass.Formats);

        var feeder = Assert.IsType<InputCaps>(caps.Adf);
        Assert.Equal(4200, feeder.MaxHeight);
        Assert.Equal([100, 200, 300, 600], feeder.Resolutions);
        Assert.Null(caps.AdfDuplex);
    }

    [Fact]
    public void RejectsAnythingThatIsNotEscl()
    {
        Assert.Throws<XmlException>(() => Capabilities.Parse("<html><body>Printer setup</body></html>"));
    }

    [Fact]
    public void FindsTheJobLeftOpenOnAStuckScanner()
    {
        var status = ScannerStatus.Parse(Fixture("wf2950-status-stuck.xml"));

        Assert.Equal("Processing", status.State);
        Assert.Equal(2, status.Jobs.Count);
        var open = Assert.Single(status.Jobs, j => j.Active);
        Assert.Equal("/eSCL/ScanJobs/09477d19-e165-48be-820e-75d351e46c61", open.Uri);
    }

    [Theory]
    [InlineData("ScannerAdfLoaded", true, null)]
    [InlineData("ScannerAdfEmpty", false, "the document feeder is empty")]
    [InlineData("ScannerAdfJam", false, "there's a paper jam in the document feeder")]
    public void DescribesTheFeeder(string adfState, bool loaded, string? problem)
    {
        var status = new ScannerStatus("Idle", adfState, []);

        Assert.Equal(loaded, status.AdfLoaded);
        if (problem is not null) Assert.Equal(problem, status.AdfProblem);
    }
}
