using System.Runtime.InteropServices;
using CubeLutProcessor.Cli;

using var stdin = Console.OpenStandardInput();
using var stdout = Console.OpenStandardOutput();
using var cts = new CancellationTokenSource();

// Only `pipe` stops cooperatively between frames; for other commands Ctrl+C and SIGTERM keep their default
// behaviour so they still terminate immediately.
bool cancellable = args.Length > 0 && args[0] == "pipe";
Console.CancelKeyPress += (_, e) =>
{
    if (!cancellable)
    {
        return;
    }

    e.Cancel = true;
    cts.Cancel();
};
using var sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx =>
{
    if (!cancellable)
    {
        return;
    }

    ctx.Cancel = true;
    cts.Cancel();
});

var app = new CliApp(Console.Out, Console.Error, stdin, stdout);
return await app.RunAsync(args, cts.Token).ConfigureAwait(false);
