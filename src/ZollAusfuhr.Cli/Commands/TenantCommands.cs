using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Cli.Resources;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Cli.Commands;

/// <summary>Handlers of <c>tenants list</c> and <c>tenants validate</c>.</summary>
internal sealed class TenantCommands(TenantService service, MessageCatalog messages, CliConsole console)
{
    public async Task<int> ListAsync(CancellationToken cancellationToken)
    {
        var checkedTenants = await CheckAsync(null, cancellationToken).ConfigureAwait(false);
        if (checkedTenants is null)
        {
            return ExitCodes.ValidationErrors;
        }

        if (checkedTenants.Value.Reports.Count == 0)
        {
            await OutAsync(CliText.Get("Output_NoTenants")).ConfigureAwait(false);
        }

        foreach (var report in checkedTenants.Value.Reports)
        {
            await OutAsync(CliText.Format("Output_TenantLine", report.Id.Value, report.DisplayName, Status(report))).ConfigureAwait(false);
        }

        return ExitCodes.Ok;
    }

    public async Task<int> ValidateAsync(string? tenant, CancellationToken cancellationToken)
    {
        TenantId? only = null;
        if (tenant is not null)
        {
            var parsed = TenantId.TryCreate(tenant);
            if (!parsed.IsSuccess)
            {
                await ErrorAsync(messages.Format(parsed.Error!)).ConfigureAwait(false);
                return ExitCodes.Usage;
            }

            only = parsed.Value;
        }

        var checkedTenants = await CheckAsync(only, cancellationToken).ConfigureAwait(false);
        if (checkedTenants is null)
        {
            return ExitCodes.ValidationErrors;
        }

        var (globalIssues, reports) = checkedTenants.Value;
        await WriteGlobalAsync(globalIssues).ConfigureAwait(false);
        foreach (var report in reports)
        {
            await WriteReportAsync(report).ConfigureAwait(false);
        }

        await OutAsync(CliText.Format("Output_Summary", reports.Count, reports.Count(r => r.IsUsable))).ConfigureAwait(false);
        var failed = reports.Any(r => !r.IsUsable) || globalIssues.Any(i => i.Severity == Severity.Error);
        return failed ? ExitCodes.ValidationErrors : ExitCodes.Ok;
    }

    /// <summary>Loads the global settings and validates the tenants; writes load errors and returns null on failure.</summary>
    private async Task<(IReadOnlyList<ValidationIssue> GlobalIssues, IReadOnlyList<TenantReport> Reports)?> CheckAsync(
        TenantId? only, CancellationToken cancellationToken)
    {
        var global = await service.LoadGlobalSettingsAsync(cancellationToken).ConfigureAwait(false);
        if (!global.IsSuccess)
        {
            await ErrorAsync(messages.Format(global.Error!)).ConfigureAwait(false);
            return null;
        }

        var reports = await service.ValidateAsync(only, global.Value.Settings, cancellationToken).ConfigureAwait(false);
        if (!reports.IsSuccess)
        {
            await ErrorAsync(messages.Format(reports.Error!)).ConfigureAwait(false);
            return null;
        }

        return (global.Value.Issues, reports.Value);
    }

    private async Task WriteGlobalAsync(IReadOnlyList<ValidationIssue> issues)
    {
        if (issues.Count == 0)
        {
            return;
        }

        await OutAsync(CliText.Get("Output_GlobalSettings")).ConfigureAwait(false);
        foreach (var issue in issues)
        {
            await WriteIssueAsync(issue).ConfigureAwait(false);
        }
    }

    private async Task WriteReportAsync(TenantReport report)
    {
        await OutAsync(CliText.Format("Output_TenantLine", report.Id.Value, report.DisplayName, Status(report))).ConfigureAwait(false);
        if (report.LoadError is not null)
        {
            await OutAsync(CliText.Format("Output_LoadErrorLine", messages.Format(report.LoadError))).ConfigureAwait(false);
            return;
        }

        if (report.Issues.Count == 0)
        {
            await OutAsync(CliText.Get("Output_NoIssues")).ConfigureAwait(false);
        }

        foreach (var issue in report.Issues.OrderByDescending(i => i.Severity))
        {
            await WriteIssueAsync(issue).ConfigureAwait(false);
        }
    }

    private Task WriteIssueAsync(ValidationIssue issue) =>
        OutAsync(CliText.Format("Output_IssueLine", SeverityText(issue.Severity), issue.Code, issue.Field, messages.Format(issue)));

    // Configuration text is printed as data: control characters could forge or hide lines (threat T8).
    private Task OutAsync(string line) => console.Out.WriteLineAsync(Printable(line));

    private Task ErrorAsync(string line) => console.Error.WriteLineAsync(Printable(line));

    private static string Printable(string line) =>
        line.Any(char.IsControl) ? string.Concat(line.Select(c => char.IsControl(c) ? '\uFFFD' : c)) : line;

    private static string Status(TenantReport report) =>
        report.LoadError is not null ? CliText.Get("Output_StatusLoadError")
        : !report.IsUsable ? CliText.Get("Output_StatusIncomplete")
        : report.Issues.Any(i => i.Severity == Severity.Warning) ? CliText.Get("Output_StatusCheck")
        : CliText.Get("Output_StatusReady");

    private static string SeverityText(Severity severity) => severity switch
    {
        Severity.Error => CliText.Get("Severity_Error"),
        Severity.Warning => CliText.Get("Severity_Warning"),
        _ => CliText.Get("Severity_Info"),
    };
}
