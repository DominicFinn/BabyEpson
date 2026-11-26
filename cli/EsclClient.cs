using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Text;
using System.Xml;

namespace BabyEpson;

sealed class EsclException(string message) : Exception(message);

sealed record ScannedDocument(byte[] Data, string? ContentType);

/// <summary>
/// Minimal eSCL client: GET ScannerCapabilities / ScannerStatus, POST ScanJobs,
/// GET {job}/NextDocument until 404, DELETE {job} when finished with it.
/// </summary>
sealed class EsclClient : IDisposable
{
    readonly HttpClient _http;
    readonly bool _debug;

    public Uri BaseUri { get; }
    public Capabilities Capabilities { get; }

    EsclClient(HttpClient http, Uri baseUri, Capabilities caps, bool debug)
    {
        _http = http;
        BaseUri = baseUri;
        Capabilities = caps;
        _debug = debug;
    }

    public static async Task<EsclClient> ConnectAsync(string host, bool forceHttp, string resourcePath, bool debug, CancellationToken ct)
    {
        var http = CreateHttpClient();
        Exception? last = null;

        foreach (var baseUri in CandidateBases(host, forceHttp, resourcePath))
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(10));
                var xml = await http.GetStringAsync(new Uri(baseUri, "ScannerCapabilities"), timeout.Token);
                if (debug) Console.Error.WriteLine($"[debug] capabilities from {baseUri}\n{xml}\n");
                return new EsclClient(http, baseUri, Capabilities.Parse(xml), debug);
            }
            catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or XmlException) && !ct.IsCancellationRequested)
            {
                if (debug) Console.Error.WriteLine($"[debug] {baseUri}: {ex.Message}");
                last = ex;
            }
        }

        http.Dispose();
        var reason = last switch
        {
            TaskCanceledException => "timed out",
            XmlException => "it answered, but not with eSCL",
            null => "no address to try",
            _ => last.Message,
        };
        throw new EsclException($"couldn't reach an eSCL scanner at {host} ({reason}). Check the address and that the printer is on the same network.");
    }

    public async Task<ScannerStatus> GetStatusAsync(CancellationToken ct)
    {
        try
        {
            var xml = await _http.GetStringAsync(new Uri(BaseUri, "ScannerStatus"), ct);
            if (_debug) Console.Error.WriteLine($"[debug] status\n{xml}\n");
            return ScannerStatus.Parse(xml);
        }
        catch (Exception ex) when (ex is HttpRequestException or XmlException)
        {
            return ScannerStatus.Unknown;
        }
    }

    public async Task<Uri> CreateJobAsync(string settingsXml, CancellationToken ct)
    {
        var url = new Uri(BaseUri, "ScanJobs");
        var waiting = Stopwatch.StartNew();
        bool clearedLeftovers = false;

        while (true)
        {
            using var content = new StringContent(settingsXml, Encoding.UTF8, "text/xml");
            using var resp = await _http.PostAsync(url, content, ct);
            if (_debug) Console.Error.WriteLine($"[debug] POST ScanJobs -> {(int)resp.StatusCode} {resp.Headers.Location}");

            if (resp.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK)
            {
                var location = resp.Headers.Location
                    ?? throw new EsclException("the scanner accepted the job but didn't say where to collect it");
                return JobUri(location);
            }

            // Busy. Normally it's finishing the last job and is ready again within a few seconds.
            // If it's still busy after that, an earlier run probably left a job open (some printers
            // hold on to one until they're switched off), so delete it and keep trying.
            if (resp.StatusCode == HttpStatusCode.ServiceUnavailable && waiting.Elapsed < TimeSpan.FromSeconds(30))
            {
                if (!clearedLeftovers && waiting.Elapsed > TimeSpan.FromSeconds(5))
                {
                    clearedLeftovers = true;
                    await EndLeftoverJobsAsync(ct);
                }
                await Task.Delay(1000, ct);
                continue;
            }

            var body = await resp.Content.ReadAsStringAsync(ct);
            if (_debug && body.Length > 0) Console.Error.WriteLine(body);
            throw new EsclException($"the scanner refused the scan job: {(int)resp.StatusCode} {resp.ReasonPhrase}"
                + (resp.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.ServiceUnavailable ? " (it may be busy)" : "")
                + (_debug ? "" : ". Run with --debug to see the request."));
        }
    }

    /// <summary>Returns the next page, or null when the job has no more.</summary>
    public async Task<ScannedDocument?> NextDocumentAsync(Uri job, CancellationToken ct)
    {
        var url = new Uri(job, "NextDocument");
        var giveUpAt = DateTime.UtcNow.AddMinutes(2);

        while (true)
        {
            using var resp = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if (_debug) Console.Error.WriteLine($"[debug] GET NextDocument -> {(int)resp.StatusCode} {resp.Content.Headers.ContentType}");

            switch (resp.StatusCode)
            {
                case HttpStatusCode.OK:
                    var data = await resp.Content.ReadAsByteArrayAsync(ct);
                    return new ScannedDocument(data, resp.Content.Headers.ContentType?.MediaType);

                case HttpStatusCode.NotFound:
                case HttpStatusCode.Gone:
                    return null;

                // Still scanning on printers that don't hold the request open.
                case HttpStatusCode.ServiceUnavailable when DateTime.UtcNow < giveUpAt:
                    await Task.Delay(1000, ct);
                    continue;

                default:
                    throw new EsclException($"the scanner returned {(int)resp.StatusCode} {resp.ReasonPhrase} when collecting the page");
            }
        }
    }

    /// <summary>
    /// Deletes the job on the printer. Do this whenever a job is finished with, after the last page
    /// as well as on errors and cancels: a printer that still thinks a job is open turns new jobs
    /// away, and some only let go of it when they're switched off and on again.
    /// </summary>
    public async Task EndJobAsync(Uri job)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            using var resp = await _http.DeleteAsync(new Uri(job.AbsoluteUri.TrimEnd('/')), timeout.Token);
            if (_debug) Console.Error.WriteLine($"[debug] DELETE {job.AbsolutePath} -> {(int)resp.StatusCode}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // Best effort: if the printer has gone away there's nothing left to tidy up.
            if (_debug) Console.Error.WriteLine($"[debug] DELETE {job.AbsolutePath}: {ex.Message}");
        }
    }

    async Task EndLeftoverJobsAsync(CancellationToken ct)
    {
        var leftovers = (await GetStatusAsync(ct)).Jobs.Where(j => j.Active).ToList();
        if (leftovers.Count == 0) return;

        Console.WriteLine(leftovers.Count == 1
            ? "The scanner is still holding an unfinished job. Clearing it..."
            : $"The scanner is still holding {leftovers.Count} unfinished jobs. Clearing them...");
        foreach (var j in leftovers) await EndJobAsync(JobUri(new Uri(BaseUri, j.Uri)));
    }

    public void Dispose() => _http.Dispose();

    // Some printers put the wrong host or scheme in Location (even "localhost"),
    // so keep only the path and use the address we're already talking to.
    Uri JobUri(Uri location)
    {
        var absolute = location.IsAbsoluteUri ? location : new Uri(BaseUri, location);
        return new UriBuilder(BaseUri) { Path = absolute.AbsolutePath.TrimEnd('/') + "/" }.Uri;
    }

    static IEnumerable<Uri> CandidateBases(string host, bool forceHttp, string resourcePath)
    {
        var rs = resourcePath.Trim('/');

        if (host.Contains("://"))
        {
            var u = new Uri(host);
            var path = u.AbsolutePath.Trim('/');
            yield return new Uri($"{u.Scheme}://{u.Authority}/{(path.Length > 0 ? path : rs)}/");
            yield break;
        }

        if (!forceHttp) yield return new Uri($"https://{host}/{rs}/");
        yield return new Uri($"http://{host}/{rs}/");
    }

    static HttpClient CreateHttpClient()
    {
        var handler = new SocketsHttpHandler
        {
            // The printer is on the local network; never send this through a proxy.
            UseProxy = false,
            ConnectTimeout = TimeSpan.FromSeconds(5),
            // Printers ship with self-signed certificates, and this client only talks to the
            // one scanner address it was given, so accept whatever certificate it presents.
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, _, _, _) => true,
            },
        };
        // Long timeout: the printer sends nothing until the page is scanned, and a 1200 dpi
        // colour page on the glass takes around five minutes on a WF-2950.
        return new HttpClient(handler) { Timeout = TimeSpan.FromMinutes(15) };
    }
}
