using System.Net;
using System.Net.Sockets;
using System.Text;

namespace BabyEpson;

sealed record FoundScanner(string Name, string Model, string Host, string ResourcePath);

/// <summary>
/// Finds eSCL scanners with a one-shot mDNS query for _uscan._tcp and _uscans._tcp.
/// The query goes out from an ordinary UDP port, so devices answer straight back to us
/// (RFC 6762 legacy unicast) and we don't have to fight the OS for port 5353.
/// </summary>
static class Discovery
{
    const string PlainService = "_uscan._tcp.local";
    const string TlsService = "_uscans._tcp.local";

    public const string NotFoundHint =
        "Pass the printer's address with --host (try its .local name from `dns-sd -L`, or the IP on its network status screen).";

    public static async Task<List<FoundScanner>> FindAsync(TimeSpan listenFor, CancellationToken ct)
    {
        var records = new Records();
        try
        {
            using var udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
            udp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 255);
            var group = new IPEndPoint(IPAddress.Parse("224.0.0.251"), 5353);
            var query = BuildQuery(PlainService, TlsService);

            // Ask twice in case the first packet is lost.
            await udp.SendAsync(query, group, ct);
            await ReceiveUntil(udp, DateTime.UtcNow.AddSeconds(1), records, ct);
            await udp.SendAsync(query, group, ct);
            await ReceiveUntil(udp, DateTime.UtcNow + listenFor, records, ct);
        }
        catch (SocketException)
        {
            // No usable network; report whatever we have (probably nothing).
        }
        return records.Build();
    }

    static async Task ReceiveUntil(UdpClient udp, DateTime until, Records records, CancellationToken ct)
    {
        while (true)
        {
            var wait = until - DateTime.UtcNow;
            if (wait <= TimeSpan.Zero) return;

            using var timer = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timer.CancelAfter(wait);
            UdpReceiveResult r;
            try
            {
                r = await udp.ReceiveAsync(timer.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return;
            }

            try
            {
                Parse(r.Buffer, r.RemoteEndPoint.Address, records);
            }
            catch (InvalidDataException)
            {
                // Malformed packet from something else on the network; ignore it.
            }
        }
    }

    static byte[] BuildQuery(params string[] names)
    {
        var ms = new MemoryStream();
        WriteU16(ms, (ushort)Random.Shared.Next(1, ushort.MaxValue)); // id
        WriteU16(ms, 0); // flags: standard query
        WriteU16(ms, (ushort)names.Length);
        WriteU16(ms, 0);
        WriteU16(ms, 0);
        WriteU16(ms, 0);
        foreach (var name in names)
        {
            foreach (var label in name.Split('.'))
            {
                var bytes = Encoding.UTF8.GetBytes(label);
                ms.WriteByte((byte)bytes.Length);
                ms.Write(bytes);
            }
            ms.WriteByte(0);
            WriteU16(ms, 12); // PTR
            WriteU16(ms, 1);  // IN
        }
        return ms.ToArray();
    }

    static void WriteU16(Stream s, ushort v)
    {
        s.WriteByte((byte)(v >> 8));
        s.WriteByte((byte)v);
    }

    internal static void Parse(byte[] p, IPAddress sender, Records rec)
    {
        int pos = 2; // skip id
        int flags = U16(p, ref pos);
        if ((flags & 0x8000) == 0) return; // a query, not an answer

        int questions = U16(p, ref pos);
        int answers = U16(p, ref pos) + U16(p, ref pos) + U16(p, ref pos);

        for (int i = 0; i < questions; i++)
        {
            ReadName(p, ref pos);
            pos += 4;
        }

        for (int i = 0; i < answers; i++)
        {
            var name = ReadName(p, ref pos);
            int type = U16(p, ref pos);
            pos += 2 + 4; // class, ttl
            int length = U16(p, ref pos);
            int end = pos + length;
            if (end > p.Length) throw new InvalidDataException();

            int at = pos;
            switch (type)
            {
                case 12: // PTR
                    rec.Ptr.Add((name, ReadName(p, ref at)));
                    break;
                case 33: // SRV: priority, weight, port, target
                    at += 4;
                    int port = U16(p, ref at);
                    rec.Srv[name] = (ReadName(p, ref at), port);
                    break;
                case 16: // TXT
                    rec.Txt[name] = ParseTxt(p, pos, end);
                    break;
                case 1 when length == 4: // A
                    rec.A[name] = new IPAddress(p.AsSpan(pos, 4));
                    break;
            }
            rec.Sender.TryAdd(name, sender);
            pos = end;
        }
    }

    static int U16(byte[] p, ref int pos)
    {
        if (pos + 2 > p.Length) throw new InvalidDataException();
        int v = (p[pos] << 8) | p[pos + 1];
        pos += 2;
        return v;
    }

    static string ReadName(byte[] p, ref int pos)
    {
        var labels = new List<string>();
        int at = pos;
        bool jumped = false;
        int jumps = 0;

        while (true)
        {
            if (at >= p.Length) throw new InvalidDataException();
            int len = p[at];

            if (len == 0)
            {
                at++;
                break;
            }

            if ((len & 0xC0) == 0xC0) // compression pointer
            {
                if (at + 1 >= p.Length || ++jumps > 32) throw new InvalidDataException();
                if (!jumped)
                {
                    pos = at + 2;
                    jumped = true;
                }
                at = ((len & 0x3F) << 8) | p[at + 1];
                continue;
            }

            if (at + 1 + len > p.Length) throw new InvalidDataException();
            labels.Add(Encoding.UTF8.GetString(p, at + 1, len));
            at += 1 + len;
        }

        if (!jumped) pos = at;
        return string.Join('.', labels);
    }

    static Dictionary<string, string> ParseTxt(byte[] p, int pos, int end)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        while (pos < end)
        {
            int len = p[pos++];
            if (pos + len > end) break;
            var s = Encoding.UTF8.GetString(p, pos, len);
            pos += len;
            int eq = s.IndexOf('=');
            if (eq > 0) d.TryAdd(s[..eq], s[(eq + 1)..]);
            else if (s.Length > 0) d.TryAdd(s, "");
        }
        return d;
    }

    internal sealed class Records
    {
        public List<(string Owner, string Instance)> Ptr { get; } = new();
        public Dictionary<string, (string Target, int Port)> Srv { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Dictionary<string, string>> Txt { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, IPAddress> A { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, IPAddress> Sender { get; } = new(StringComparer.OrdinalIgnoreCase);

        public List<FoundScanner> Build()
        {
            var byAddress = new Dictionary<string, FoundScanner>();

            foreach (var (owner, instance) in Ptr)
            {
                bool tls = owner.Equals(TlsService, StringComparison.OrdinalIgnoreCase);
                if (!tls && !owner.Equals(PlainService, StringComparison.OrdinalIgnoreCase)) continue;

                bool hasSrv = Srv.TryGetValue(instance, out var srv);
                IPAddress? ip = hasSrv && A.TryGetValue(srv.Target, out var a) ? a : Sender.GetValueOrDefault(instance);
                if (ip is null) continue;

                Txt.TryGetValue(instance, out var txt);
                var rs = txt?.GetValueOrDefault("rs")?.Trim('/');
                if (string.IsNullOrEmpty(rs)) rs = "eSCL";

                var name = instance.EndsWith("." + owner, StringComparison.OrdinalIgnoreCase)
                    ? instance[..^(owner.Length + 1)]
                    : instance;
                var model = txt?.GetValueOrDefault("ty") ?? name;

                // Go by the advertised port: Epson, for one, lists plain _uscan on 443.
                int port = hasSrv ? srv.Port : tls ? 443 : 80;
                var host = port switch
                {
                    443 => $"https://{ip}",
                    80 => $"http://{ip}",
                    _ => $"{(tls ? "https" : "http")}://{ip}:{port}",
                };

                var key = ip.ToString();
                if (!byAddress.TryGetValue(key, out var existing) || (port == 443 && !existing.Host.StartsWith("https:")))
                    byAddress[key] = new FoundScanner(name, model, host, rs);
            }

            return byAddress.Values.OrderBy(s => s.Model).ToList();
        }
    }
}
