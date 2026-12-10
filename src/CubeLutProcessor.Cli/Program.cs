using CubeLutProcessor.Cli;

using var stdin = Console.OpenStandardInput();
using var stdout = Console.OpenStandardOutput();
var app = new CliApp(Console.Out, Console.Error, stdin, stdout);
return await app.RunAsync(args).ConfigureAwait(false);
