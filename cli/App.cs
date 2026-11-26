namespace BabyEpson;

static class App
{
    public static async Task<int> RunAsync(Options o, CancellationToken ct)
    {
        if (o.Discover)
        {
            var found = await Discovery.FindAsync(TimeSpan.FromSeconds(2), ct);
            if (found.Count == 0)
            {
                Console.WriteLine("No eSCL scanners found. " + Discovery.NotFoundHint);
                return 1;
            }
            // Tab separated: the Mac app reads this to fill its scanner list.
            foreach (var s in found) Console.WriteLine($"{s.Model}\t{s.Host}/{s.ResourcePath}");
            return 0;
        }

        var host = o.Host;
        string? discoveredPath = null;
        if (host is null)
        {
            Console.WriteLine("Looking for a scanner...");
            var found = await Discovery.FindAsync(TimeSpan.FromSeconds(2), ct);
            if (found.Count == 0) throw new EsclException("no scanner found. " + Discovery.NotFoundHint);
            if (found.Count > 1)
            {
                foreach (var s in found) Console.WriteLine($"  {s.Model}  {s.Host}");
                throw new EsclException("found more than one scanner; pick one with --host");
            }
            host = found[0].Host;
            discoveredPath = found[0].ResourcePath;
            Console.WriteLine($"Found {found[0].Model} at {host}");
        }

        var resourcePath = o.ResourcePath ?? discoveredPath ?? "eSCL";
        using var client = await EsclClient.ConnectAsync(host, o.ForceHttp, resourcePath, o.Debug, ct);

        if (o.ShowCaps)
        {
            PrintCapabilities(client);
            return 0;
        }
        return await Scanner.ScanAsync(client, o, ct);
    }

    static void PrintCapabilities(EsclClient client)
    {
        var c = client.Capabilities;
        Console.WriteLine($"{c.MakeAndModel ?? "Scanner"} (eSCL {c.Version}) at {client.BaseUri}");
        Print("Glass", c.Platen);
        Print("Feeder", c.Adf);
        Console.WriteLine($"  Two-sided feeder scanning: {(c.AdfDuplex is null ? "no" : "yes")}");

        static void Print(string label, InputCaps? ic)
        {
            if (ic is null)
            {
                Console.WriteLine($"  {label}: none");
                return;
            }
            string Mm(int units) => units > 0 ? $"{units / 300.0 * 25.4:0}" : "?";
            var dpi = ic.Resolutions.Count > 0
                ? string.Join(", ", ic.Resolutions)
                : ic.RangeMax > 0 ? $"{ic.RangeMin} to {ic.RangeMax}" : "?";
            Console.WriteLine($"  {label}: up to {Mm(ic.MaxWidth)} x {Mm(ic.MaxHeight)} mm");
            Console.WriteLine($"    dpi: {dpi}");
            Console.WriteLine($"    colour: {string.Join(", ", ic.ColourModes.Select(Scanner.ColourLabel))}");
            Console.WriteLine($"    formats: {string.Join(", ", ic.Formats.Select(Scanner.FormatLabel))}");
        }
    }
}
