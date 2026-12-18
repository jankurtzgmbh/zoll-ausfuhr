using System.Globalization;
using ZollAusfuhr.Cli;
using ZollAusfuhr.Cli.Resources;

// The user interface is German, also on Windows installations with another display language.
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture;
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
catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
{
    await Console.Error.WriteLineAsync(CliText.Get("Error_Cancelled"));
    return ExitCodes.Cancelled;
}
catch (Exception exception)
{
    // Last line of defence at the composition root. Technical details may contain paths or document
    // content, so they are shown only on request until the logging pipeline exists.
    await Console.Error.WriteLineAsync(CliText.Get("Error_Unexpected"));
    if (Environment.GetEnvironmentVariable("ZOLLAUSFUHR_DEBUG") == "1")
    {
        await Console.Error.WriteLineAsync(exception.ToString());
    }

    return ExitCodes.Unexpected;
}
