namespace BabyEpson;

enum SourceChoice { Auto, Flatbed, Feeder, Duplex }
enum ColourChoice { Colour, Grey, BlackAndWhite }
enum FormatChoice { Pdf, Jpeg }
enum SizeChoice { A4, Letter, Max }

sealed class Options
{
    public bool Help { get; private set; }
    public bool Discover { get; private set; }
    public bool ShowCaps { get; private set; }
    public bool ForceHttp { get; private set; }
    public bool Debug { get; private set; }
    public bool Open { get; private set; } = true;
    public string? Host { get; private set; }
    public string? Output { get; private set; }
    public string? ResourcePath { get; private set; }
    public SourceChoice Source { get; private set; } = SourceChoice.Auto;
    public ColourChoice Colour { get; private set; } = ColourChoice.Colour;
    public FormatChoice Format { get; private set; } = FormatChoice.Pdf;
    public SizeChoice Size { get; private set; } = SizeChoice.A4;
    public int Dpi { get; private set; } = 300;

    public static Options Parse(string[] args)
    {
        var o = new Options();
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            string Value() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{arg} needs a value");

            switch (arg)
            {
                case "-h":
                case "--help":
                    o.Help = true;
                    break;
                case "--discover":
                    o.Discover = true;
                    break;
                case "--caps":
                    o.ShowCaps = true;
                    break;
                case "--http":
                    o.ForceHttp = true;
                    break;
                case "--debug":
                    o.Debug = true;
                    break;
                case "--no-open":
                    o.Open = false;
                    break;
                case "--host":
                    o.Host = Value();
                    break;
                case "-o":
                case "--out":
                    o.Output = Value();
                    break;
                case "--path":
                    o.ResourcePath = Value();
                    break;
                case "--dpi":
                    o.Dpi = int.TryParse(Value(), out var dpi) && dpi > 0
                        ? dpi
                        : throw new ArgumentException("--dpi must be a positive whole number");
                    break;
                case "--source":
                    o.Source = Value().ToLowerInvariant() switch
                    {
                        "auto" => SourceChoice.Auto,
                        "flatbed" or "glass" or "platen" => SourceChoice.Flatbed,
                        "feeder" or "adf" => SourceChoice.Feeder,
                        "duplex" => SourceChoice.Duplex,
                        var v => throw new ArgumentException($"unknown source '{v}' (use auto, flatbed, feeder or duplex)"),
                    };
                    break;
                case "--colour":
                case "--color":
                    o.Colour = Value().ToLowerInvariant() switch
                    {
                        "colour" or "color" => ColourChoice.Colour,
                        "grey" or "gray" or "greyscale" or "grayscale" => ColourChoice.Grey,
                        "bw" or "mono" => ColourChoice.BlackAndWhite,
                        var v => throw new ArgumentException($"unknown colour mode '{v}' (use colour, grey or bw)"),
                    };
                    break;
                case "--format":
                    o.Format = Value().ToLowerInvariant() switch
                    {
                        "pdf" => FormatChoice.Pdf,
                        "jpeg" or "jpg" => FormatChoice.Jpeg,
                        var v => throw new ArgumentException($"unknown format '{v}' (use pdf or jpeg)"),
                    };
                    break;
                case "--size":
                    o.Size = Value().ToLowerInvariant() switch
                    {
                        "a4" => SizeChoice.A4,
                        "letter" => SizeChoice.Letter,
                        "max" => SizeChoice.Max,
                        var v => throw new ArgumentException($"unknown size '{v}' (use a4, letter or max)"),
                    };
                    break;
                default:
                    if (!arg.StartsWith('-') && o.Host is null)
                    {
                        o.Host = arg;
                        break;
                    }
                    throw new ArgumentException($"unknown option '{arg}'");
            }
        }
        return o;
    }

    public static void PrintUsage(TextWriter w)
    {
        w.WriteLine("""
            BabyEpson: Epson Scan without the awful bloatware.
            Part of the League Against Awful Printer Software (LAAPS).

            Scans from a network printer over eSCL (AirScan / Mopria Scan), saves the scan
            to your Downloads folder and opens it in Preview.

            Usage:
              babyepson [host] [options]

            With no host, it looks for a scanner on the network and uses it if there's only one.
            Paper in the document feeder is scanned from there; otherwise it scans the glass.

            Options:
              --host <ip>         Printer address (IP, hostname, or a full URL like https://192.168.1.50/eSCL)
              --discover          List scanners on the network and exit
              --caps              Show what the scanner supports and exit
              --source <s>        auto (default), flatbed, feeder, duplex
              --dpi <n>           Resolution, default 300
              --colour <c>        colour (default), grey, bw
              --format <f>        pdf (default), jpeg
              --size <s>          a4 (default), letter, max
              -o, --out <name>    Output file name without extension, default ~/Downloads/scan-<date>-<time>
              --no-open           Don't open the scan in Preview
              --http              Use plain http instead of trying https first
              --path <p>          eSCL path on the printer, default eSCL
              --debug             Print the XML going back and forth
              -h, --help          Show this help
            """);
    }
}
