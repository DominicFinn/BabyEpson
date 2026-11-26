using System.Xml;
using System.Xml.Linq;

namespace BabyEpson;

/// <summary>What one input source (glass or feeder) can do. Sizes are in 1/300 inch, the eSCL unit.</summary>
sealed class InputCaps
{
    public int MaxWidth { get; init; }
    public int MaxHeight { get; init; }
    public List<int> Resolutions { get; } = new();
    public int RangeMin { get; set; }
    public int RangeMax { get; set; }
    public List<string> ColourModes { get; } = new();
    public List<string> Formats { get; } = new();
}

sealed class Capabilities
{
    public string Version { get; private init; } = "2.0";
    public string? MakeAndModel { get; private init; }
    public InputCaps? Platen { get; private set; }
    public InputCaps? Adf { get; private set; }
    public InputCaps? AdfDuplex { get; private set; }

    /// <summary>Newer printers list formats as DocumentFormatExt and expect it back in the scan request.</summary>
    public bool UsesFormatExt { get; private init; }

    public static Capabilities Parse(string xml)
    {
        var root = XDocument.Parse(xml).Root;
        if (root is null || root.Name.LocalName != "ScannerCapabilities")
            throw new XmlException("response is not an eSCL ScannerCapabilities document");

        var caps = new Capabilities
        {
            Version = Xml.Text(root, "Version") ?? "2.0",
            MakeAndModel = Xml.Text(root, "MakeAndModel"),
            UsesFormatExt = Xml.Descendants(root, "DocumentFormatExt").Any(),
        };

        var platen = Xml.Child(Xml.Child(root, "Platen"), "PlatenInputCaps");
        if (platen is not null) caps.Platen = ParseInput(platen);

        var adf = Xml.Child(root, "Adf");
        var simplex = Xml.Child(adf, "AdfSimplexInputCaps");
        var duplex = Xml.Child(adf, "AdfDuplexInputCaps");
        if (simplex is not null) caps.Adf = ParseInput(simplex);
        if (duplex is not null) caps.AdfDuplex = ParseInput(duplex);
        caps.Adf ??= caps.AdfDuplex;

        return caps;
    }

    static InputCaps ParseInput(XElement e)
    {
        var ic = new InputCaps
        {
            MaxWidth = Xml.Int(Xml.Text(e, "MaxWidth")),
            MaxHeight = Xml.Int(Xml.Text(e, "MaxHeight")),
        };

        foreach (var r in Xml.Descendants(e, "DiscreteResolution"))
        {
            int x = Xml.Int(Xml.Text(r, "XResolution"));
            if (x > 0 && !ic.Resolutions.Contains(x)) ic.Resolutions.Add(x);
        }
        ic.Resolutions.Sort();

        var range = Xml.Descendants(e, "XResolutionRange").FirstOrDefault();
        if (range is not null)
        {
            ic.RangeMin = Xml.Int(Xml.Text(range, "Min"));
            ic.RangeMax = Xml.Int(Xml.Text(range, "Max"));
        }

        foreach (var m in Xml.Descendants(e, "ColorMode"))
        {
            var v = m.Value.Trim();
            if (v.Length > 0 && !ic.ColourModes.Contains(v)) ic.ColourModes.Add(v);
        }

        foreach (var f in Xml.Descendants(e, "DocumentFormat").Concat(Xml.Descendants(e, "DocumentFormatExt")))
        {
            var v = f.Value.Trim();
            if (v.Length > 0 && !ic.Formats.Contains(v, StringComparer.OrdinalIgnoreCase)) ic.Formats.Add(v);
        }

        return ic;
    }
}

/// <summary>A scan job the printer lists in its status. Uri is usually just a path, like /eSCL/ScanJobs/123.</summary>
sealed record JobInfo(string Uri, string? State)
{
    public bool Active => State is "Processing" or "Pending";
}

sealed record ScannerStatus(string? State, string? AdfState, IReadOnlyList<JobInfo> Jobs)
{
    public static ScannerStatus Unknown { get; } = new(null, null, []);

    public static ScannerStatus Parse(string xml)
    {
        var root = XDocument.Parse(xml).Root;
        if (root is null) return Unknown;

        var jobs = Xml.Descendants(root, "JobInfo")
            .Select(j => new JobInfo(Xml.Text(j, "JobUri") ?? "", Xml.Text(j, "JobState")))
            .Where(j => j.Uri.Length > 0)
            .ToList();
        return new ScannerStatus(Xml.Text(root, "State"), Xml.Descendants(root, "AdfState").FirstOrDefault()?.Value.Trim(), jobs);
    }

    public bool AdfLoaded => AdfState == "ScannerAdfLoaded";

    public string AdfProblem => AdfState switch
    {
        "ScannerAdfEmpty" => "the document feeder is empty",
        "ScannerAdfJam" => "there's a paper jam in the document feeder",
        "ScannerAdfDoorOpen" => "the document feeder cover is open",
        _ => $"the document feeder isn't ready ({AdfState})",
    };
}

/// <summary>Namespace-agnostic helpers: printers vary in which prefixes they use, so match on local names.</summary>
static class Xml
{
    public static XElement? Child(XElement? e, string localName) =>
        e?.Elements().FirstOrDefault(x => x.Name.LocalName == localName);

    public static IEnumerable<XElement> Descendants(XElement e, string localName) =>
        e.Descendants().Where(x => x.Name.LocalName == localName);

    public static string? Text(XElement e, string localName) => Child(e, localName)?.Value.Trim();

    public static int Int(string? s) => int.TryParse(s, out var v) ? v : 0;
}
