using Microsoft.Extensions.DependencyInjection;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Composition;
using ZollAusfuhr.Desktop.Presentation.Corrections;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;

namespace ZollAusfuhr.Tools.DesktopScreenshots;

/// <summary>
/// The eight synthetic sample invoices of the repository (<c>samples/invoices</c>), checked once with the real check for the tenant MUSTER, plus
/// a damaged file. The PDF view screenshots show them with their marks (plan D4: the marks lie on the values of all eight samples).
/// </summary>
internal sealed class SampleInvoices
{
    private SampleInvoices(IReadOnlyList<string> paths, IReadOnlyDictionary<string, DocumentCheck> checks, IReadOnlyDictionary<string, CorrectionPreview> previews)
    {
        Paths = paths;
        Checks = checks;
        Previews = previews;
    }

    /// <summary>Gets the preview of the corrected invoice per sample name: one that is corrected, one that needs no correction and one that lacks data.</summary>
    public IReadOnlyDictionary<string, CorrectionPreview> Previews { get; }

    /// <summary>Gets the full paths in the order of the list: the samples by name, then the damaged file.</summary>
    public IReadOnlyList<string> Paths { get; }

    /// <summary>Gets the names of the samples without the damaged file, e.g. <c>many-items</c>.</summary>
    public IEnumerable<string> Names => Paths.Take(Paths.Count - 1).Select(path => Path.GetFileNameWithoutExtension(path));

    /// <summary>Gets the result of the check per full path.</summary>
    public IReadOnlyDictionary<string, DocumentCheck> Checks { get; }

    /// <summary>Gets the position of a sample in the list.</summary>
    public int IndexOf(string name) =>
        Paths.Select((path, index) => (path, index)).Single(entry => Path.GetFileNameWithoutExtension(entry.path) == name).index;

    /// <summary>Finds the samples above the current folder (the repository when run by CI) and checks them.</summary>
    public static async Task<SampleInvoices> LoadAsync(string workFolder)
    {
        var root = FindRoot();
        var config = Path.Combine(workFolder, "config");
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "samples", "config"), "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(config, Path.GetRelativePath(Path.Combine(root, "samples", "config"), file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }

        var damaged = Path.Combine(workFolder, "beschaedigt.pdf");
        await File.WriteAllTextAsync(damaged, "%PDF-1.7\nKeine gültige PDF-Datei.\n");
        var paths = Directory.EnumerateFiles(Path.Combine(root, "samples", "invoices"), "*.pdf").Order(StringComparer.Ordinal).Append(damaged).ToList();

        await using var services = new ServiceCollection().AddZollAusfuhr(config).BuildServiceProvider();
        var checker = new InvoiceDocumentChecker(services.GetRequiredService<InvoiceCheckService>(), services.GetRequiredService<MessageCatalog>());
        var checks = new Dictionary<string, DocumentCheck>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in paths)
        {
            checks[path] = await checker.CheckAsync("MUSTER", path, ManualInput.None, CancellationToken.None);
        }

        // The preview of the real code for three samples: the consolidated one is corrected (totals, load carriers, Colli).
        var previewer = new InvoiceCorrectionPreviewer(services.GetRequiredService<DeclarationExportService>(), services.GetRequiredService<MessageCatalog>());
        var previews = new Dictionary<string, CorrectionPreview>(StringComparer.Ordinal)
        {
            ["consolidated-two-invoices"] = await previewer.PreviewAsync(
                "MUSTER", paths.Single(path => path.EndsWith("consolidated-two-invoices.pdf", StringComparison.Ordinal)), new ManualInput { Packages = 5, LoadCarriers = 2 }, null, CancellationToken.None),
            ["standard-single-invoice"] = await previewer.PreviewAsync(
                "MUSTER", paths.Single(path => path.EndsWith("standard-single-invoice.pdf", StringComparison.Ordinal)), ManualInput.None, null, CancellationToken.None),
            ["unknown-destination"] = await previewer.PreviewAsync(
                "MUSTER", paths.Single(path => path.EndsWith("unknown-destination.pdf", StringComparison.Ordinal)), ManualInput.None, null, CancellationToken.None),
        };
        return new SampleInvoices(paths, checks, previews);
    }

    private static string FindRoot()
    {
        foreach (var start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            for (var folder = new DirectoryInfo(start); folder is not null; folder = folder.Parent)
            {
                if (Directory.Exists(Path.Combine(folder.FullName, "samples", "invoices")))
                {
                    return folder.FullName;
                }
            }
        }

        throw new DirectoryNotFoundException("The folder samples/invoices of the repository was not found above the current folder.");
    }

    /// <summary>Answers the checks from the table, at once.</summary>
    public sealed class Checker(IReadOnlyDictionary<string, DocumentCheck> checks) : IDocumentChecker
    {
        public Task<DocumentCheck> CheckAsync(string tenantId, string path, ManualInput manual, CancellationToken cancellationToken) => Task.FromResult(checks[path]);
    }
}
