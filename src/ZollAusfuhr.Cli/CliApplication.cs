using System.CommandLine;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ZollAusfuhr.Cli.Commands;
using ZollAusfuhr.Cli.Resources;
using ZollAusfuhr.Composition;

namespace ZollAusfuhr.Cli;

/// <summary>Builds the command tree, resolves the configuration root and runs one command.</summary>
public static class CliApplication
{
    /// <summary>Name of the environment variable with the configuration root.</summary>
    public const string ConfigVariable = "ZOLLAUSFUHR_CONFIG";

    /// <summary>Runs the command line.</summary>
    /// <param name="args">The arguments.</param>
    /// <param name="console">Output streams and environment.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>The exit code (see <see cref="ExitCodes"/>).</returns>
    public static async Task<int> RunAsync(string[] args, CliConsole console, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(console);
        var configOption = new Option<string?>("--config") { Description = CliText.Get("Option_Config"), Recursive = true };
        var root = BuildCommands(configOption, console);
        var parsed = root.Parse(args);
        if (parsed.Errors.Count > 0)
        {
            foreach (var error in parsed.Errors)
            {
                await console.Error.WriteLineAsync(error.Message).ConfigureAwait(false);
            }

            return ExitCodes.Usage;
        }

        // Exceptions must reach the composition root instead of being printed with a stack trace (threat T12).
        var configuration = new InvocationConfiguration
        {
            Output = console.Out,
            Error = console.Error,
            EnableDefaultExceptionHandler = false,
        };
        return await parsed.InvokeAsync(configuration, cancellationToken).ConfigureAwait(false);
    }

    private static RootCommand BuildCommands(Option<string?> configOption, CliConsole console)
    {
        var root = new RootCommand(CliText.Get("Root_Description"));
        root.Options.Add(configOption);

        var list = new Command("list", CliText.Get("Command_TenantsList"));
        list.SetAction((result, token) => WithCommandsAsync<TenantCommands>(result, configOption, console, c => c.ListAsync(token)));

        var tenantArgument = new Argument<string?>("id") { Description = CliText.Get("Argument_TenantId"), Arity = ArgumentArity.ZeroOrOne };
        var validate = new Command("validate", CliText.Get("Command_TenantsValidate")) { tenantArgument };
        validate.SetAction((result, token) =>
            WithCommandsAsync<TenantCommands>(result, configOption, console, c => c.ValidateAsync(result.GetValue(tenantArgument), token)));

        root.Subcommands.Add(new Command("tenants", CliText.Get("Command_Tenants")) { list, validate });
        root.Subcommands.Add(InvoiceCommand(configOption, console));
        root.Subcommands.Add(ItemsCommand(configOption, console));
        root.Subcommands.Add(DeclarationCommand(configOption, console));
        return root;
    }

    private static Command InvoiceCommand(Option<string?> configOption, CliConsole console)
    {
        var pdf = new Argument<FileInfo>("pdf") { Description = CliText.Get("Argument_Pdf") };
        var tenant = new Option<string>("--tenant") { Description = CliText.Get("Option_Tenant"), Required = true };
        var json = new Option<bool>("--json") { Description = CliText.Get("Option_Json") };
        var sources = new Option<bool>("--sources") { Description = CliText.Get("Option_Sources") };
        var read = new Command("read", CliText.Get("Command_InvoiceRead")) { pdf, tenant, json, sources };
        read.SetAction((result, token) =>
        {
            var output = result.GetValue(sources) ? InvoiceOutput.JsonWithSources
                : result.GetValue(json) ? InvoiceOutput.Json
                : InvoiceOutput.Text;
            return WithCommandsAsync<InvoiceCommands>(
                result, configOption, console, c => c.ReadAsync(result.GetValue(pdf)!.FullName, result.GetValue(tenant)!, output, token));
        });
        var checkPdf = new Argument<FileInfo>("pdf") { Description = CliText.Get("Argument_Pdf") };
        var checkTenant = new Option<string>("--tenant") { Description = CliText.Get("Option_Tenant"), Required = true };
        var checkJson = new Option<bool>("--json") { Description = CliText.Get("Option_Json") };
        var check = new Command("check", CliText.Get("Command_InvoiceCheck")) { checkPdf, checkTenant, checkJson };
        check.SetAction((result, token) =>
            WithCommandsAsync<InvoiceCommands>(
                result, configOption, console, c => c.CheckAsync(result.GetValue(checkPdf)!.FullName, result.GetValue(checkTenant)!, result.GetValue(checkJson), token)));
        var learnPdf = new Argument<FileInfo>("pdf") { Description = CliText.Get("Argument_Pdf") };
        var learnTenant = new Option<string>("--tenant") { Description = CliText.Get("Option_Tenant"), Required = true };
        var learn = new Command("learn", CliText.Get("Command_InvoiceLearn")) { learnPdf, learnTenant };
        learn.SetAction((result, token) =>
            WithCommandsAsync<InvoiceCommands>(
                result, configOption, console, c => c.LearnAsync(result.GetValue(learnPdf)!.FullName, result.GetValue(learnTenant)!, token)));
        var correctPdf = new Argument<FileInfo>("pdf") { Description = CliText.Get("Argument_Pdf") };
        var correctTenant = new Option<string>("--tenant") { Description = CliText.Get("Option_Tenant"), Required = true };
        var correctDate = new Option<string?>("--date") { Description = CliText.Get("Option_CorrectDate") };
        var correctPackages = new Option<int?>("--packages") { Description = CliText.Get("Option_Packages") };
        var correctRepacked = new Option<bool>("--repacked") { Description = CliText.Get("Option_Repacked") };
        var correctLoadCarriers = new Option<int?>("--load-carriers") { Description = CliText.Get("Option_LoadCarriers") };
        var correctGoodsLocation = new Option<string?>("--goods-location") { Description = CliText.Get("Option_GoodsLocation") };
        var correctExitOffice = new Option<string?>("--exit-customs-office") { Description = CliText.Get("Option_ExitCustomsOffice") };
        var correctAccept = new Option<bool>("--accept-warnings") { Description = CliText.Get("Option_AcceptWarnings") };
        var correctRateDay = new Option<string?>("--rate-day") { Description = CliText.Get("Option_RateDay") };
        var correctFreight = new Option<decimal?>("--freight") { Description = CliText.Get("Option_Freight") };
        var correctNetMass = new Option<string[]>("--net-mass") { Description = CliText.Get("Option_NetMass"), AllowMultipleArgumentsPerToken = true };
        var correctPreferenceText = new Option<string?>("--preference-text") { Description = CliText.Get("Option_PreferenceText") };
        var correct = new Command("correct", CliText.Get("Command_InvoiceCorrect"))
        {
            correctPdf, correctTenant, correctDate, correctPackages, correctRepacked, correctLoadCarriers, correctGoodsLocation, correctExitOffice, correctAccept, correctRateDay, correctFreight, correctNetMass, correctPreferenceText,
        };
        correct.SetAction((result, token) =>
            WithCommandsAsync<DeclarationCommands>(
                result,
                configOption,
                console,
                c => c.CorrectAsync(
                    result.GetValue(correctPdf)!.FullName,
                    result.GetValue(correctTenant)!,
                    new ExportOptions(
                        result.GetValue(correctDate),
                        result.GetValue(correctPackages),
                        result.GetValue(correctRepacked),
                        result.GetValue(correctLoadCarriers),
                        result.GetValue(correctGoodsLocation),
                        result.GetValue(correctExitOffice),
                        result.GetValue(correctAccept),
                        result.GetValue(correctRateDay),
                        result.GetValue(correctFreight),
                        result.GetValue(correctNetMass) ?? [],
                        result.GetValue(correctPreferenceText)),
                    token)));
        return new Command("invoice", CliText.Get("Command_Invoice")) { read, check, learn, correct };
    }

    private static Command DeclarationCommand(Option<string?> configOption, CliConsole console)
    {
        var pdf = new Argument<FileInfo>("pdf") { Description = CliText.Get("Argument_Pdf") };
        var tenant = new Option<string>("--tenant") { Description = CliText.Get("Option_Tenant"), Required = true };
        var date = new Option<string?>("--date") { Description = CliText.Get("Option_Date") };
        var packages = new Option<int?>("--packages") { Description = CliText.Get("Option_Packages") };
        var repacked = new Option<bool>("--repacked") { Description = CliText.Get("Option_Repacked") };
        var loadCarriers = new Option<int?>("--load-carriers") { Description = CliText.Get("Option_LoadCarriers") };
        var goodsLocation = new Option<string?>("--goods-location") { Description = CliText.Get("Option_GoodsLocation") };
        var exitCustomsOffice = new Option<string?>("--exit-customs-office") { Description = CliText.Get("Option_ExitCustomsOffice") };
        var acceptWarnings = new Option<bool>("--accept-warnings") { Description = CliText.Get("Option_AcceptWarnings") };
        var rateDay = new Option<string?>("--rate-day") { Description = CliText.Get("Option_RateDay") };
        var freight = new Option<decimal?>("--freight") { Description = CliText.Get("Option_Freight") };
        var netMass = new Option<string[]>("--net-mass") { Description = CliText.Get("Option_NetMass"), AllowMultipleArgumentsPerToken = true };
        var preferenceText = new Option<string?>("--preference-text") { Description = CliText.Get("Option_PreferenceText") };
        var export = new Command("export", CliText.Get("Command_DeclarationExport")) { pdf, tenant, date, packages, repacked, loadCarriers, goodsLocation, exitCustomsOffice, acceptWarnings, rateDay, freight, netMass, preferenceText };
        export.SetAction((result, token) =>
            WithCommandsAsync<DeclarationCommands>(
                result,
                configOption,
                console,
                c => c.ExportAsync(
                    result.GetValue(pdf)!.FullName,
                    result.GetValue(tenant)!,
                    new ExportOptions(
                        result.GetValue(date),
                        result.GetValue(packages),
                        result.GetValue(repacked),
                        result.GetValue(loadCarriers),
                        result.GetValue(goodsLocation),
                        result.GetValue(exitCustomsOffice),
                        result.GetValue(acceptWarnings),
                        result.GetValue(rateDay),
                        result.GetValue(freight),
                        result.GetValue(netMass) ?? [],
                        result.GetValue(preferenceText)),
                    token)));

        var expected = new Argument<string>("expected") { Description = CliText.Get("Argument_Expected") };
        var actual = new Argument<string>("actual") { Description = CliText.Get("Argument_Actual") };
        var ignore = new Option<string[]>("--ignore") { Description = CliText.Get("Option_Ignore"), AllowMultipleArgumentsPerToken = true };
        var compare = new Command("compare", CliText.Get("Command_DeclarationCompare")) { expected, actual, ignore };
        compare.SetAction((result, token) =>
            WithCommandsAsync<DeclarationComparisonCommands>(
                result, configOption, console, c => c.CompareAsync(result.GetValue(expected)!, result.GetValue(actual)!, result.GetValue(ignore) ?? [], token)));

        var xmlFolder = new Argument<string>("xml-folder") { Description = CliText.Get("Argument_XmlFolder") };
        var replayTenant = new Option<string>("--tenant") { Description = CliText.Get("Option_Tenant"), Required = true };
        var pdfFolder = new Option<string?>("--pdf-folder") { Description = CliText.Get("Option_PdfFolder") };
        var output = new Option<string>("--output") { Description = CliText.Get("Option_Output"), Required = true };
        var replayIgnore = new Option<string[]>("--ignore") { Description = CliText.Get("Option_Ignore"), AllowMultipleArgumentsPerToken = true };
        var replay = new Command("replay", CliText.Get("Command_DeclarationReplay")) { xmlFolder, replayTenant, pdfFolder, output, replayIgnore };
        replay.SetAction((result, token) =>
            WithCommandsAsync<DeclarationComparisonCommands>(
                result,
                configOption,
                console,
                c => c.ReplayAsync(
                    result.GetValue(xmlFolder)!,
                    result.GetValue(replayTenant)!,
                    result.GetValue(pdfFolder),
                    result.GetValue(output)!,
                    result.GetValue(replayIgnore) ?? [],
                    token)));
        var resolveTenant = new Option<string>("--tenant") { Description = CliText.Get("Option_Tenant"), Required = true };
        var resolveInvoice = new Option<string?>("--invoice") { Description = CliText.Get("Option_ResolveInvoice") };
        var resolveImported = new Option<bool>("--imported") { Description = CliText.Get("Option_ResolveImported") };
        var resolveNotImported = new Option<bool>("--not-imported") { Description = CliText.Get("Option_ResolveNotImported") };
        var resolve = new Command("resolve", CliText.Get("Command_DeclarationResolve")) { resolveTenant, resolveInvoice, resolveImported, resolveNotImported };
        resolve.SetAction((result, token) =>
            WithCommandsAsync<DeclarationCommands>(
                result,
                configOption,
                console,
                c => c.ResolveAsync(
                    result.GetValue(resolveTenant)!,
                    result.GetValue(resolveInvoice),
                    result.GetValue(resolveImported),
                    result.GetValue(resolveNotImported),
                    token)));
        return new Command("declaration", CliText.Get("Command_Declaration")) { export, compare, replay, resolve };
    }

    private static Command ItemsCommand(Option<string?> configOption, CliConsole console)
    {
        static Option<string> TenantOption() => new("--tenant") { Description = CliText.Get("Option_Tenant"), Required = true };
        static Argument<string> NumberArgument() => new("item-number") { Description = CliText.Get("Argument_ItemNumber") };

        var listTenant = TenantOption();
        var list = new Command("list", CliText.Get("Command_ItemsList")) { listTenant };
        list.SetAction((result, token) =>
            WithCommandsAsync<ItemCommands>(result, configOption, console, c => c.ListAsync(result.GetValue(listTenant)!, token)));

        var setTenant = TenantOption();
        var setNumber = NumberArgument();
        var hs = new Option<string>("--hs") { Description = CliText.Get("Option_Hs"), Required = true };
        var origin = new Option<string>("--origin") { Description = CliText.Get("Option_Origin"), Required = true };
        var state = new Option<string?>("--state") { Description = CliText.Get("Option_State") };
        var set = new Command("set", CliText.Get("Command_ItemsSet")) { setNumber, setTenant, hs, origin, state };
        set.SetAction((result, token) =>
            WithCommandsAsync<ItemCommands>(
                result,
                configOption,
                console,
                c => c.SetAsync(
                    result.GetValue(setTenant)!, result.GetValue(setNumber)!, result.GetValue(hs)!, result.GetValue(origin)!, result.GetValue(state), token)));

        var forgetTenant = TenantOption();
        var forgetNumber = NumberArgument();
        var forget = new Command("forget", CliText.Get("Command_ItemsForget")) { forgetNumber, forgetTenant };
        forget.SetAction((result, token) =>
            WithCommandsAsync<ItemCommands>(
                result, configOption, console, c => c.ForgetAsync(result.GetValue(forgetTenant)!, result.GetValue(forgetNumber)!, token)));

        return new Command("items", CliText.Get("Command_Items")) { list, set, forget };
    }

    private static async Task<int> WithCommandsAsync<TCommands>(
        ParseResult result, Option<string?> configOption, CliConsole console, Func<TCommands, Task<int>> run)
        where TCommands : class
    {
        var configRoot = result.GetValue(configOption) ?? console.GetEnvironmentVariable(ConfigVariable);
        if (string.IsNullOrWhiteSpace(configRoot))
        {
            await console.Error.WriteLineAsync(CliText.Get("Error_ConfigMissing")).ConfigureAwait(false);
            return ExitCodes.Usage;
        }

        if (!Directory.Exists(configRoot))
        {
            await console.Error.WriteLineAsync(CliText.Format("Error_ConfigFolderNotFound", configRoot)).ConfigureAwait(false);
            return ExitCodes.Usage;
        }

        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Services.AddZollAusfuhr(configRoot);
        if (console.Time is not null)
        {
            builder.Services.AddSingleton(console.Time);
        }

        builder.Services.AddSingleton(console);
        builder.Services.AddSingleton<TenantCommands>();
        builder.Services.AddSingleton<InvoiceCommands>();
        builder.Services.AddSingleton<ItemCommands>();
        builder.Services.AddSingleton<DeclarationCommands>();
        builder.Services.AddSingleton<DeclarationComparisonCommands>();
        using var host = builder.Build();
        return await run(host.Services.GetRequiredService<TCommands>()).ConfigureAwait(false);
    }
}
