using System.Runtime.InteropServices;
using BabyEpson;

Options opts;
try
{
    opts = Options.Parse(args);
}
catch (ArgumentException ex)
{
    Console.Error.WriteLine($"error: {ex.Message}");
    Console.Error.WriteLine();
    Options.PrintUsage(Console.Error);
    return 2;
}

if (opts.Help)
{
    Options.PrintUsage(Console.Out);
    return 0;
}

// Ctrl+C, the app's Cancel button, quitting the app and closing the terminal all land here.
// Cancelling (rather than letting the signal kill us) gives the scan job a chance to be
// deleted on the printer, so it isn't left holding a half-finished job.
using var cts = new CancellationTokenSource();
void Stop(PosixSignalContext context)
{
    context.Cancel = true;
    cts.Cancel();
}
using var sigint = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
using var sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);
using var sighup = PosixSignalRegistration.Create(PosixSignal.SIGHUP, Stop);

try
{
    return await App.RunAsync(opts, cts.Token);
}
catch (OperationCanceledException) when (cts.IsCancellationRequested)
{
    Console.Error.WriteLine("Cancelled.");
    return 130;
}
catch (EsclException ex)
{
    Console.Error.WriteLine($"error: {ex.Message}");
    return 1;
}
catch (HttpRequestException ex)
{
    Console.Error.WriteLine($"error: lost contact with the scanner ({ex.Message})");
    return 1;
}
