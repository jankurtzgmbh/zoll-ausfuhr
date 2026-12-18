using ZollAusfuhr.Cli;
using ZollAusfuhr.Cli.Resources;

Console.OutputEncoding = System.Text.Encoding.UTF8;
using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

try
{
    return await CliApplication.RunAsync(args, new CliConsole(Console.Out, Console.Error, Environment.GetEnvironmentVariable), cancellation.Token);
}
catch (Exception exception) when (exception is not OperationCanceledException)
{
    // Last line of defence at the composition root: no stack trace for the user, but enough for support.
    await Console.Error.WriteLineAsync(CliText.Get("Error_Unexpected"));
    await Console.Error.WriteLineAsync(exception.GetType().FullName);
    return ExitCodes.ValidationErrors;
}
