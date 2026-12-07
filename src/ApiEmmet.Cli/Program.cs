using ApiEmmet.Cli;
using ApiEmmet.Core.OpenApi;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += Cancel;
try
{
    return await new CliApplication(new OpenApiParser(), Console.Out, Console.Error)
        .RunAsync(args, cancellation.Token);
}
finally
{
    Console.CancelKeyPress -= Cancel;
}

void Cancel(object? sender, ConsoleCancelEventArgs eventArgs)
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
}
