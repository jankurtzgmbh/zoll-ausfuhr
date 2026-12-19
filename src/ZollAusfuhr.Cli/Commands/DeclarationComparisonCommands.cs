using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Cli.Resources;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;
using ZollAusfuhr.Export.ZAtlas.ExpDat;

namespace ZollAusfuhr.Cli.Commands;

/// <summary>
/// Implements <c>declaration compare</c> and <c>declaration replay</c>: the tools to check the output of this application against
/// the files of the previous solution (1.0.3). They only read the old files and write new ones into a folder of their own.
/// </summary>
internal sealed class DeclarationComparisonCommands(
    DeclarationReplayService replay, IDeclarationFileStore store, MessageCatalog messages, CliConsole console)
{
    private const string FilePattern = "E_EXP_DAT_*.xml";

    // The files of the previous solution are named E_EXP_DAT_*.xml. An archive copy of the export (see docs/export.md) carries the
    // name of its invoice file instead (<name>_HR.xml), so it counts as a declaration file if the invoice file of the same name is
    // beside it (in the invoice folder given for the replay, or in its own folder).
    // <name>.xml or, if the export made several declarations from one invoice file, <name>_Anmeldung01.xml, _Anmeldung02.xml, …
    private static string InvoiceStem(string xmlName) =>
        System.Text.RegularExpressions.Regex.Replace(Path.GetFileNameWithoutExtension(xmlName), @"_Anmeldung\d{2,}$", string.Empty, System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static IEnumerable<string> DeclarationFiles(string xmlFolder, string pdfFolder) =>
        Directory.EnumerateFiles(xmlFolder, "*.xml")
            .Where(file =>
            {
                var name = Path.GetFileName(file);
                return name.StartsWith("E_EXP_DAT_", StringComparison.OrdinalIgnoreCase)
                    || File.Exists(Path.Combine(pdfFolder, InvoiceStem(name) + ".pdf"));
            })
            .Order(StringComparer.Ordinal);

    public async Task<int> CompareAsync(string expected, string actual, string[] ignore, CancellationToken cancellationToken)
    {
        var ignored = ignore.ToHashSet(StringComparer.Ordinal);
        var pairs = new List<(string Label, string? Expected, string? Actual)>();
        var tally = new CompareTally();
        if (File.Exists(expected) && File.Exists(actual))
        {
            pairs.Add((Path.GetFileName(expected), expected, actual));
            tally.ExpectedFiles = 1;
            tally.ActualFiles = 1;
        }
        else if (Directory.Exists(expected) && Directory.Exists(actual))
        {
            var left = await IndexAsync(expected, tally, cancellationToken).ConfigureAwait(false);
            var right = await IndexAsync(actual, tally, cancellationToken).ConfigureAwait(false);
            tally.ExpectedFiles = left.Files;
            tally.ActualFiles = right.Files;
            foreach (var reference in left.Index.Keys.Union(right.Index.Keys).Order(StringComparer.Ordinal))
            {
                left.Index.TryGetValue(reference, out var leftPath);
                right.Index.TryGetValue(reference, out var rightPath);
                pairs.Add((reference, leftPath, rightPath));
            }
        }
        else
        {
            var missing = new[] { expected, actual }.FirstOrDefault(path => !File.Exists(path) && !Directory.Exists(path));
            await ErrorAsync(missing is null ? CliText.Get("Error_ComparePair") : CliText.Format("Error_FileNotFound", missing)).ConfigureAwait(false);
            return ExitCodes.Usage;
        }

        foreach (var (label, leftPath, rightPath) in pairs)
        {
            if (leftPath is null || rightPath is null)
            {
                await OutAsync(CliText.Format("Output_CompareUnpaired", leftPath ?? rightPath ?? label, label)).ConfigureAwait(false);
                tally.Unpaired++;
                continue;
            }

            var left = await ReadTextAsync(leftPath, "expected", cancellationToken).ConfigureAwait(false);
            var right = await ReadTextAsync(rightPath, "actual", cancellationToken).ConfigureAwait(false);
            var outcome = await ReportAsync(label, left, right, ignored).ConfigureAwait(false);
            tally.Add(outcome);
            if (outcome.HasIntended)
            {
                tally.SpotChecks++;
            }
        }

        return await SummarizeAsync(tally).ConfigureAwait(false);
    }

    // The summary says how many files were really compared; a run is only a success if nothing was left out.
    private async Task<int> SummarizeAsync(CompareTally tally)
    {
        await OutAsync(CliText.Format(
            "Output_CompareTotals",
            tally.ExpectedFiles, tally.ActualFiles, tally.Compared, tally.Identical, tally.OnlyIntended, tally.Unexplained,
            tally.Unpaired, tally.Duplicates, tally.Unreadable, tally.Skipped, tally.SpotChecks)).ConfigureAwait(false);
        if (tally.ExpectedFiles + tally.ActualFiles == 0)
        {
            await OutAsync(CliText.Get("Output_CompareNothing")).ConfigureAwait(false);
            return ExitCodes.ValidationErrors;
        }

        if (!tally.IsComplete)
        {
            await OutAsync(CliText.Get("Output_CompareIncomplete")).ConfigureAwait(false);
            return ExitCodes.ValidationErrors;
        }

        return tally.Unexplained == 0 ? ExitCodes.Ok : ExitCodes.ValidationErrors;
    }

    public async Task<int> ReplayAsync(
        string xmlFolder, string tenant, string? pdfFolder, string output, string[] ignore, CancellationToken cancellationToken)
    {
        var tenantId = TenantId.TryCreate(tenant);
        if (!tenantId.IsSuccess)
        {
            await ErrorAsync(messages.Format(tenantId.Error!)).ConfigureAwait(false);
            return ExitCodes.Usage;
        }

        pdfFolder ??= xmlFolder;
        var missing = new[] { xmlFolder, pdfFolder }.FirstOrDefault(path => !Directory.Exists(path));
        if (missing is not null)
        {
            await ErrorAsync(CliText.Format("Error_FolderNotFound", missing)).ConfigureAwait(false);
            return ExitCodes.Usage;
        }

        if (!Path.IsPathFullyQualified(output))
        {
            await ErrorAsync(CliText.Format("Error_OutputNotFullPath", output)).ConfigureAwait(false);
            return ExitCodes.Usage;
        }

        var ignored = ignore.ToHashSet(StringComparer.Ordinal);
        var pdfs = Directory.EnumerateFiles(pdfFolder, "*.pdf").Order(StringComparer.Ordinal).ToList();
        var files = DeclarationFiles(xmlFolder, pdfFolder).ToList();
        var problems = 0;
        foreach (var file in files)
        {
            var result = await ReplayOneAsync(file, tenantId.Value, pdfs, output, ignored, cancellationToken).ConfigureAwait(false);
            if (!result)
            {
                problems++;
            }
        }

        await OutAsync(CliText.Format("Output_CompareSummary", files.Count, problems)).ConfigureAwait(false);
        if (files.Count == 0)
        {
            // An empty folder proves nothing.
            await OutAsync(CliText.Format("Output_ReplayNoFiles", xmlFolder)).ConfigureAwait(false);
            return ExitCodes.ValidationErrors;
        }

        return problems == 0 ? ExitCodes.Ok : ExitCodes.ValidationErrors;
    }

    private async Task<bool> ReplayOneAsync(
        string file, TenantId tenant, List<string> pdfs, string output, HashSet<string> ignored, CancellationToken cancellationToken)
    {
        var name = Path.GetFileName(file);
        var text = await ReadTextAsync(file, "expected", cancellationToken).ConfigureAwait(false);
        var request = text.IsSuccess ? ExpDatReplayReader.Read(text.Value) : text.Error!;
        if (!request.IsSuccess)
        {
            await OutAsync(CliText.Format("Output_ReplayFailed", name, messages.Format(request.Error!))).ConfigureAwait(false);
            return false;
        }

        var companion = await ReadCompanionAsync(file, name, cancellationToken).ConfigureAwait(false);
        if (companion.Failed)
        {
            return false;
        }

        var replayRequest = companion.Inputs is null ? request.Value : request.Value with { Manual = companion.Inputs };
        var reference = replayRequest.Reference;

        // An archive copy belongs to the invoice file of the same name; for the other files the invoice is found by the reference.
        var matches = pdfs.Where(pdf => string.Equals(Path.GetFileNameWithoutExtension(pdf), InvoiceStem(Path.GetFileName(file)), StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count == 0)
        {
            matches = pdfs.Where(pdf => Path.GetFileName(pdf).Contains(reference, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (matches.Count != 1)
        {
            await OutAsync(CliText.Format(matches.Count == 0 ? "Output_ReplayNoPdf" : "Output_ReplayManyPdfs", name, reference)).ConfigureAwait(false);
            return false;
        }

        var replayed = await replay.ReplayAsync(tenant, matches[0], replayRequest, cancellationToken).ConfigureAwait(false);
        if (!replayed.IsSuccess)
        {
            await OutAsync(CliText.Format("Output_ReplayFailed", name, messages.Format(replayed.Error!))).ConfigureAwait(false);
            return false;
        }

        var outcome = replayed.Value;
        if (outcome.File is null)
        {
            foreach (var issue in outcome.Preparation.Check.Check.Issues.Concat(outcome.Preparation.BuildIssues).OrderByDescending(issue => issue.Severity))
            {
                await OutAsync(CliText.Format(
                    "Output_IssueLine", InvoiceCommands.SeverityText(issue.Severity), issue.Code, issue.Field, messages.Format(issue))).ConfigureAwait(false);
            }

            await OutAsync(CliText.Format("Output_ReplayBlocked", name)).ConfigureAwait(false);
            return false;
        }

        var saved = await store.SaveNewAsync(output, tenant.Value, outcome.File.FileName, outcome.File.Content, cancellationToken).ConfigureAwait(false);
        if (!saved.IsSuccess)
        {
            await OutAsync(CliText.Format("Output_ReplayFailed", name, messages.Format(saved.Error!))).ConfigureAwait(false);
            return false;
        }

        await OutAsync(CliText.Format("Output_ReplayWritten", name, saved.Value)).ConfigureAwait(false);
        var actual = await ReadTextAsync(saved.Value, "actual", cancellationToken).ConfigureAwait(false);
        return (await ReportAsync(name, text, actual, ignored).ConfigureAwait(false)).Kind is CompareOutcome.Identical or CompareOutcome.Intended;
    }

    // The companion file (optional, beside the old file) documents the manual inputs that the old file does not show.
    private async Task<(ReplayManualInputs? Inputs, bool Failed)> ReadCompanionAsync(string file, string name, CancellationToken cancellationToken)
    {
        var path = ReplayCompanionFile.PathFor(file);
        if (!File.Exists(path))
        {
            return (null, false);
        }

        var text = await ReadTextAsync(path, "file", cancellationToken).ConfigureAwait(false);
        var (inputs, problem) = text.IsSuccess ? ReplayCompanionFile.Parse(text.Value) : (null, "nicht lesbar");
        if (inputs is null)
        {
            await OutAsync(CliText.Format("Output_ReplayCompanionInvalid", name, Path.GetFileName(path), problem ?? string.Empty)).ConfigureAwait(false);
            return (null, true);
        }

        await OutAsync(CliText.Format("Output_ReplayCompanionUsed", name, Path.GetFileName(path))).ConfigureAwait(false);
        return (inputs, false);
    }

    /// <summary>Prints the differences of one pair and says how it ended.</summary>
    private async Task<Reported> ReportAsync(string label, Result<string> expected, Result<string> actual, HashSet<string> ignored)
    {
        var compared = expected.IsSuccess && actual.IsSuccess
            ? ExpDatComparer.Compare(expected.Value, actual.Value, ignored)
            : expected.Error ?? actual.Error!;
        if (!compared.IsSuccess)
        {
            await OutAsync(CliText.Format("Output_ReplayFailed", label, messages.Format(compared.Error!))).ConfigureAwait(false);
            return new Reported(CompareOutcome.Unreadable, false);
        }

        var differences = compared.Value;
        var intended = differences.Count(difference => difference.IsIntended);
        await OutAsync(CliText.Format("Output_CompareFile", label, differences.Count, intended)).ConfigureAwait(false);
        foreach (var difference in differences)
        {
            var note = difference.DeviationCode is null ? string.Empty : CliText.Format("Output_DiffIntended", difference.DeviationCode);
            var key = difference.Kind switch
            {
                ExpDatDifferenceKind.Changed => "Output_DiffChanged",
                ExpDatDifferenceKind.MissingInActual => "Output_DiffMissing",
                _ => "Output_DiffAdded",
            };
            await OutAsync(CliText.Format(key, difference.Path, difference.Expected ?? string.Empty, difference.Actual ?? string.Empty, note)).ConfigureAwait(false);
        }

        if (intended > 0)
        {
            // The code explains the kind of difference, not the value: the new value is only checked for plausibility within the new file.
            await OutAsync(CliText.Get("Output_CompareSpotCheck")).ConfigureAwait(false);
        }

        var kind = differences.Count == 0 ? CompareOutcome.Identical : intended == differences.Count ? CompareOutcome.Intended : CompareOutcome.Unexplained;
        return new Reported(kind, intended > 0);
    }

    // Pairs the files of a folder by the reference inside them; the file names carry a time that differs.
    // A second file with the same reference is not compared and is counted: it must not be overlooked.
    private async Task<(Dictionary<string, string> Index, int Files)> IndexAsync(string folder, CompareTally tally, CancellationToken cancellationToken)
    {
        var index = new Dictionary<string, string>(StringComparer.Ordinal);
        var files = 0;
        foreach (var file in DeclarationFiles(folder, folder))
        {
            files++;
            var text = await ReadTextAsync(file, "file", cancellationToken).ConfigureAwait(false);
            var reference = text.IsSuccess ? ExpDatComparer.ReferenceOf(text.Value) : text.Error!;
            if (!reference.IsSuccess)
            {
                await OutAsync(CliText.Format("Output_ReplayFailed", Path.GetFileName(file), messages.Format(reference.Error!))).ConfigureAwait(false);
                tally.Unreadable++;
            }
            else if (!index.TryAdd(reference.Value, file))
            {
                await OutAsync(CliText.Format("Output_CompareDuplicate", Path.GetFileName(file), reference.Value, Path.GetFileName(index[reference.Value]))).ConfigureAwait(false);
                tally.Duplicates++;
            }
        }

        return (index, files);
    }

    private static async Task<Result<string>> ReadTextAsync(string path, string which, CancellationToken cancellationToken)
    {
        try
        {
            // Check the size before reading: the files of the previous solution are small.
            if (new FileInfo(path).Length > ExpDatComparer.MaxChars)
            {
                return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.CompareXmlInvalid, which);
            }

            return await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new OperationError(ErrorKind.Invalid, ExportMessageKeys.CompareXmlInvalid, [which]) { Detail = exception.Message };
        }
    }

    // Document text is printed as data: control characters could forge or hide lines (threat T8).
    private Task OutAsync(string line) => console.Out.WriteLineAsync(DeclarationCommands.Printable(line));

    private Task ErrorAsync(string line) => console.Error.WriteLineAsync(DeclarationCommands.Printable(line));

    private readonly record struct Reported(CompareOutcome Kind, bool HasIntended);

    private enum CompareOutcome
    {
        Identical,
        Intended,
        Unexplained,
        Unreadable,
    }

    private sealed class CompareTally
    {
        public int ExpectedFiles { get; set; }

        public int ActualFiles { get; set; }

        public int Identical { get; private set; }

        public int OnlyIntended { get; private set; }

        public int Unexplained { get; private set; }

        public int Unpaired { get; set; }

        public int Duplicates { get; set; }

        public int Unreadable { get; set; }

        public int SpotChecks { get; set; }

        public int Compared => Identical + OnlyIntended + Unexplained;

        // Files that did not go into a comparison: all found files minus the two sides of every compared pair.
        public int Skipped => ExpectedFiles + ActualFiles - (2 * Compared);

        public bool IsComplete => Compared > 0 && Unpaired == 0 && Duplicates == 0 && Unreadable == 0 && Skipped == 0;

        public void Add(Reported reported)
        {
            switch (reported.Kind)
            {
                case CompareOutcome.Identical:
                    Identical++;
                    break;
                case CompareOutcome.Intended:
                    OnlyIntended++;
                    break;
                case CompareOutcome.Unexplained:
                    Unexplained++;
                    break;
                default:
                    Unreadable++;
                    break;
            }
        }
    }
}
