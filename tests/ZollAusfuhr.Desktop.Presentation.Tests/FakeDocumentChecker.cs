using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

/// <summary>Answers checks from a table by file name; a file that is not in it is read as a clean single invoice. Can hold a check back.</summary>
internal sealed class FakeDocumentChecker : IDocumentChecker
{
    public Dictionary<string, DocumentCheck> Answers { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<string> Checked { get; } = [];

    /// <summary>Gets what each check was given by hand, in the order of the checks.</summary>
    public List<ManualInput> Given { get; } = [];

    public HashSet<string> Throwing { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets or sets a gate; every check waits for it (and for cancellation) when it is set.</summary>
    public TaskCompletionSource? Gate { get; set; }

    public async Task<DocumentCheck> CheckAsync(string tenantId, string path, ManualInput manual, CancellationToken cancellationToken)
    {
        var name = path[(path.LastIndexOfAny(['\\', '/']) + 1)..];
        Checked.Add(name);
        Given.Add(manual);
        if (Gate is not null)
        {
            await Gate.Task.WaitAsync(cancellationToken);
        }

        if (Throwing.Contains(name))
        {
            throw new InvalidOperationException("boom");
        }

        return Answers.TryGetValue(name, out var check) ? check : Clean(name);
    }

    public static DocumentCheck Clean(string number) => new() { Invoices = [new InvoiceCheck(number, 1, DocumentStatus.Ready, 0, 0)] };

    public static DocumentCheck WithWarning(params string[] numbers) =>
        new() { Invoices = [.. numbers.Select(number => new InvoiceCheck(number, 1, DocumentStatus.Review, 0, 1))], Warnings = numbers.Length };

    public static DocumentCheck WithErrors(string number, int errors) =>
        new() { Invoices = [new InvoiceCheck(number, 1, DocumentStatus.DataMissing, errors, 0)], Errors = errors };
}
