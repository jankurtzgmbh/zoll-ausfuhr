using ZollAusfuhr.Tools.SampleInvoiceGenerator;

// Usage: SampleInvoiceGenerator [output folder]; default is samples/invoices below the current folder.
var output = args.Length > 0 ? args[0] : Path.Combine("samples", "invoices");
Directory.CreateDirectory(output);

foreach (var document in SampleCatalog.Documents)
{
    var path = Path.Combine(output, document.Name + ".pdf");
    await File.WriteAllBytesAsync(path, InvoiceRenderer.Render(document));
    Console.WriteLine(path);
}

return 0;
