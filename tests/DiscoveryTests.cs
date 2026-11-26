using System.Net;

namespace BabyEpson.Tests;

public class DiscoveryTests
{
    [Fact]
    public void UsesHttpsWhenAPrinterAdvertisesPlainEsclOnPort443()
    {
        // Epson lists _uscan (not _uscans) on 443, so the port decides the scheme, not the service name.
        var records = new Discovery.Records();
        records.Ptr.Add(("_uscan._tcp.local", "EPSON WF-2950 Series._uscan._tcp.local"));
        records.Srv["EPSON WF-2950 Series._uscan._tcp.local"] = ("EPSON0E31D7.local", 443);
        records.Txt["EPSON WF-2950 Series._uscan._tcp.local"] = new() { ["rs"] = "eSCL", ["ty"] = "EPSON WF-2950 Series" };
        records.A["EPSON0E31D7.local"] = IPAddress.Parse("192.168.1.50");

        var scanner = Assert.Single(records.Build());

        Assert.Equal("EPSON WF-2950 Series", scanner.Model);
        Assert.Equal("https://192.168.1.50", scanner.Host);
        Assert.Equal("eSCL", scanner.ResourcePath);
    }

    [Fact]
    public void ListsAPrinterOnceWhenItAdvertisesBothServices()
    {
        var records = new Discovery.Records();
        records.Ptr.Add(("_uscan._tcp.local", "Printer._uscan._tcp.local"));
        records.Ptr.Add(("_uscans._tcp.local", "Printer._uscans._tcp.local"));
        records.Srv["Printer._uscan._tcp.local"] = ("printer.local", 80);
        records.Srv["Printer._uscans._tcp.local"] = ("printer.local", 443);
        records.A["printer.local"] = IPAddress.Parse("192.168.1.60");

        var scanner = Assert.Single(records.Build());

        Assert.Equal("https://192.168.1.60", scanner.Host);
    }
}
