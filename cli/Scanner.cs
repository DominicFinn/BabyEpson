using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace BabyEpson;

static class Scanner
{
    // Page sizes in 1/300 inch.
    static readonly (int W, int H) A4 = (2480, 3508);
    static readonly (int W, int H) Letter = (2550, 3300);

    public static async Task<int> ScanAsync(EsclClient client, Options o, CancellationToken ct)
    {
        var caps = client.Capabilities;
        var status = await client.GetStatusAsync(ct);

        var (src, inputSource, duplex) = PickSource(caps, status, o.Source);
        if (inputSource == "Feeder" && status.AdfState is not null && !status.AdfLoaded)
            throw new EsclException($"{status.AdfProblem}. Load the pages, or use --source flatbed.");

        var format = PickFormat(src, o.Format);
        var colour = PickColour(src, o.Colour);
        var dpi = PickDpi(src, o.Dpi);
        var (width, height) = PickRegion(src, o.Size);

        var where = inputSource == "Platen" ? "the glass" : duplex ? "the feeder (both sides)" : "the feeder";
        Console.WriteLine($"Scanning from {where} at {dpi} dpi, {ColourLabel(colour)}, {FormatLabel(format)}...");

        var settings = BuildSettings(caps, inputSource, duplex, colour, dpi, format, width, height);
        if (o.Debug) Console.Error.WriteLine($"[debug] scan settings\n{settings}\n");

        var stem = OutputStem(o.Output);
        var job = await client.CreateJobAsync(settings, ct);
        var saved = new List<string>();

        try
        {
            int emptyRetries = 0;
            while (true)
            {
                var doc = await client.NextDocumentAsync(job, ct);
                if (doc is null)
                {
                    // A few printers answer 404 for a moment before the first page is ready.
                    if (saved.Count == 0 && emptyRetries++ < 5)
                    {
                        await Task.Delay(1000, ct);
                        continue;
                    }
                    break;
                }

                var path = UniquePath($"{stem}-{saved.Count + 1:000}{Extension(doc.ContentType, format)}");
                await File.WriteAllBytesAsync(path, doc.Data, ct);
                saved.Add(path);
                Console.WriteLine($"  page {saved.Count} ({doc.Data.Length / 1024:N0} KB)");

                // The glass holds one page; asking again would just start another wait.
                if (inputSource == "Platen") break;
            }
        }
        finally
        {
            // Done, failed or cancelled, the printer needs telling, or the next scan finds it busy.
            await client.EndJobAsync(job);
        }

        if (saved.Count == 0)
        {
            var after = await client.GetStatusAsync(CancellationToken.None);
            throw new EsclException(inputSource == "Feeder" && after.AdfState is not null && !after.AdfLoaded && after.AdfState != "ScannerAdfEmpty"
                ? $"no pages came back: {after.AdfProblem}"
                : "the scanner finished without sending any pages");
        }

        // One page: drop the -001 suffix.
        if (saved.Count == 1)
        {
            var single = UniquePath(stem + Path.GetExtension(saved[0]));
            File.Move(saved[0], single);
            saved[0] = single;
        }

        Console.WriteLine(saved.Count == 1
            ? $"Saved {Tilde(saved[0])}"
            : $"Saved {saved.Count} pages: {string.Join(", ", saved.Select(Tilde))}");
        if (o.Open) await OpenInPreviewAsync(saved);
        return 0;
    }

    static async Task OpenInPreviewAsync(List<string> files)
    {
        if (!OperatingSystem.IsMacOS()) return;
        try
        {
            using var open = Process.Start(new ProcessStartInfo("open", ["-a", "Preview", .. files]));
            if (open is null) return;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await open.WaitForExitAsync(timeout.Token);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or OperationCanceledException)
        {
            Console.Error.WriteLine($"Couldn't open Preview ({ex.Message})");
        }
    }

    static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    static string Tilde(string path)
    {
        var full = Path.GetFullPath(path);
        return Home.Length > 0 && full.StartsWith(Home + "/") ? "~" + full[Home.Length..] : full;
    }

    static (InputCaps Caps, string InputSource, bool Duplex) PickSource(Capabilities caps, ScannerStatus status, SourceChoice choice)
    {
        switch (choice)
        {
            case SourceChoice.Flatbed:
                return (caps.Platen ?? throw new EsclException("this scanner has no flatbed"), "Platen", false);
            case SourceChoice.Feeder:
                return (caps.Adf ?? throw new EsclException("this scanner has no document feeder"), "Feeder", false);
            case SourceChoice.Duplex:
                return (caps.AdfDuplex ?? throw new EsclException("this scanner's feeder can't scan both sides"), "Feeder", true);
            default:
                if (caps.Adf is not null && status.AdfLoaded) return (caps.Adf, "Feeder", false);
                if (caps.Platen is not null) return (caps.Platen, "Platen", false);
                if (caps.Adf is not null) return (caps.Adf, "Feeder", false);
                throw new EsclException("the scanner didn't report any input sources");
        }
    }

    static string PickFormat(InputCaps src, FormatChoice want)
    {
        var mime = want == FormatChoice.Pdf ? "application/pdf" : "image/jpeg";
        if (src.Formats.Count == 0 || Has(src.Formats, mime)) return mime;

        if (want == FormatChoice.Pdf && Has(src.Formats, "image/jpeg"))
        {
            Console.WriteLine("This scanner doesn't offer PDF, so saving JPEG instead.");
            return "image/jpeg";
        }
        throw new EsclException($"the scanner doesn't offer {mime}. It offers: {string.Join(", ", src.Formats)}");
    }

    static string PickColour(InputCaps src, ColourChoice want)
    {
        string[] preference = want switch
        {
            ColourChoice.BlackAndWhite => ["BlackAndWhite1", "Grayscale8", "RGB24"],
            ColourChoice.Grey => ["Grayscale8", "RGB24"],
            _ => ["RGB24", "Grayscale8"],
        };
        if (src.ColourModes.Count == 0) return preference[0];

        var pick = preference.FirstOrDefault(src.ColourModes.Contains)
            ?? src.ColourModes.FirstOrDefault(m => m.StartsWith("RGB"))
            ?? src.ColourModes[0];
        if (pick != preference[0]) Console.WriteLine($"{ColourLabel(preference[0])} isn't available here, using {ColourLabel(pick)}.");
        return pick;
    }

    static int PickDpi(InputCaps src, int want)
    {
        if (src.Resolutions.Count == 0)
        {
            if (src.RangeMax > 0) return Math.Clamp(want, Math.Max(src.RangeMin, 1), src.RangeMax);
            return want;
        }
        if (src.Resolutions.Contains(want)) return want;

        var pick = src.Resolutions.OrderBy(r => Math.Abs(r - want)).ThenByDescending(r => r).First();
        Console.WriteLine($"{want} dpi isn't offered, using {pick} dpi (available: {string.Join(", ", src.Resolutions)}).");
        return pick;
    }

    static (int W, int H) PickRegion(InputCaps src, SizeChoice size)
    {
        var (w, h) = size switch
        {
            SizeChoice.Letter => Letter,
            SizeChoice.Max => (src.MaxWidth > 0 ? src.MaxWidth : Letter.W, src.MaxHeight > 0 ? src.MaxHeight : A4.H),
            _ => A4,
        };
        if (src.MaxWidth > 0) w = Math.Min(w, src.MaxWidth);
        if (src.MaxHeight > 0) h = Math.Min(h, src.MaxHeight);
        return (w, h);
    }

    static string BuildSettings(Capabilities caps, string inputSource, bool duplex, string colour, int dpi, string format, int width, int height)
    {
        XNamespace scan = "http://schemas.hp.com/imaging/escl/2011/05/03";
        XNamespace pwg = "http://www.pwg.org/schemas/2010/12/sm";

        var root = new XElement(scan + "ScanSettings",
            new XAttribute(XNamespace.Xmlns + "scan", scan),
            new XAttribute(XNamespace.Xmlns + "pwg", pwg),
            new XElement(pwg + "Version", caps.Version),
            new XElement(scan + "Intent", format == "application/pdf" ? "Document" : "Photo"),
            new XElement(pwg + "ScanRegions",
                new XElement(pwg + "ScanRegion",
                    new XElement(pwg + "ContentRegionUnits", "escl:ThreeHundredthsOfInches"),
                    new XElement(pwg + "XOffset", 0),
                    new XElement(pwg + "YOffset", 0),
                    new XElement(pwg + "Width", width),
                    new XElement(pwg + "Height", height))),
            new XElement(pwg + "InputSource", inputSource),
            inputSource == "Feeder" ? new XElement(scan + "Duplex", duplex ? "true" : "false") : null,
            new XElement(pwg + "DocumentFormat", format),
            caps.UsesFormatExt ? new XElement(scan + "DocumentFormatExt", format) : null,
            new XElement(scan + "ColorMode", colour),
            new XElement(scan + "XResolution", dpi),
            new XElement(scan + "YResolution", dpi));

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true };
        using var ms = new MemoryStream();
        using (var w = XmlWriter.Create(ms, settings)) new XDocument(root).Save(w);
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    static string OutputStem(string? requested)
    {
        if (string.IsNullOrWhiteSpace(requested))
            requested = Path.Combine(Home, "Downloads", $"scan-{DateTime.Now:yyyyMMdd-HHmmss}");
        else if (requested == "~" || requested.StartsWith("~/"))
            requested = Home + requested[1..];

        var ext = Path.GetExtension(requested).ToLowerInvariant();
        var stem = ext is ".pdf" or ".jpg" or ".jpeg" or ".png" or ".tif" or ".tiff"
            ? requested[..^ext.Length]
            : requested;

        var dir = Path.GetDirectoryName(Path.GetFullPath(stem));
        if (dir is not null) Directory.CreateDirectory(dir);
        return stem;
    }

    static string UniquePath(string path)
    {
        if (!File.Exists(path)) return path;
        var ext = Path.GetExtension(path);
        var stem = path[..^ext.Length];
        for (int n = 2; ; n++)
        {
            var candidate = $"{stem} ({n}){ext}";
            if (!File.Exists(candidate)) return candidate;
        }
    }

    static string Extension(string? contentType, string requested) => (contentType ?? requested).ToLowerInvariant() switch
    {
        "application/pdf" => ".pdf",
        "image/jpeg" or "image/jpg" => ".jpg",
        "image/png" => ".png",
        "image/tiff" => ".tif",
        _ => requested == "application/pdf" ? ".pdf" : ".jpg",
    };

    static bool Has(List<string> list, string value) => list.Contains(value, StringComparer.OrdinalIgnoreCase);

    public static string ColourLabel(string mode) => mode switch
    {
        "RGB24" or "RGB48" => "colour",
        "Grayscale8" or "Grayscale16" => "greyscale",
        "BlackAndWhite1" => "black and white",
        _ => mode,
    };

    public static string FormatLabel(string mime) => mime switch
    {
        "application/pdf" => "PDF",
        "image/jpeg" => "JPEG",
        _ => mime,
    };
}
