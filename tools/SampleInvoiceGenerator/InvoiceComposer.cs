using L = ZollAusfuhr.Tools.SampleInvoiceGenerator.InvoiceLayout;

namespace ZollAusfuhr.Tools.SampleInvoiceGenerator;

/// <summary>Lays out a document as pages of text runs.</summary>
internal sealed class InvoiceComposer
{
    private const string Exporter = "Muster Möbel GmbH - Musterstraße 1 - 70000 Musterstadt";
    private const string Legend = "Präferenz: EU = präferenzbegünstigt, NU = nicht präferenzbegünstigt";

    private readonly List<PageCanvas> pages = [];
    private PageCanvas page = new();
    private double top;
    private string currency = "EUR";

    public static IReadOnlyList<PageCanvas> Compose(SampleDocument document)
    {
        var composer = new InvoiceComposer { currency = document.Currency };
        foreach (var invoice in document.Invoices)
        {
            composer.AddInvoice(invoice);
        }

        composer.AddTotals(document);
        composer.page.Left(L.Left, L.LegendTop, Legend, 8);
        composer.AddPageNumbers();
        return composer.pages;
    }

    private void NewPage()
    {
        page = new PageCanvas();
        pages.Add(page);
        top = L.ContinuedRowTop;
    }

    private void EnsureSpace(double height)
    {
        if (top + height > L.LastRowBottom)
        {
            NewPage();
        }
    }

    private void AddInvoice(SampleInvoice invoice)
    {
        NewPage();
        page.Left(L.Left, 46, Exporter, 8);
        page.Left(L.Left, 70, $"Handelsrechnung {invoice.Number} (nur für Zollzwecke)", L.TitleSize);
        page.Left(L.Left, 96, $"Lieferschein Nr.: {invoice.DeliveryNote}");
        page.Left(L.DateX, 96, $"Datum: {SampleFormat.Date(invoice.Date)}");
        page.Left(L.Left, 120, "Einführer/Importeur");
        page.Left(L.DeliveryAddressX, 120, "Lieferadresse (wenn abweichend)");
        AddAddress(L.Left, invoice.Importer);
        AddAddress(L.DeliveryAddressX, invoice.DeliveryAddress);
        AddTableHeader();
        top = L.FirstRowTop;
        foreach (var line in invoice.Lines)
        {
            AddLine(line);
        }
    }

    private void AddAddress(double x, IReadOnlyList<string> lines)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            page.Left(x, 133 + (i * L.LineHeight), lines[i]);
        }
    }

    private void AddTableHeader()
    {
        const double first = 208;
        page.Left(L.Left, first, "Pos.");
        page.Left(L.ItemNumberX, first, "Artikel-Nr.");
        page.Left(L.DescriptionX, first, "Bezeichnung");
        page.Left(L.PriceX, first, "Preis ST");
        page.Left(L.QuantityX, first, "Menge");
        page.Left(L.TotalX + 30, first, "ges");
        page.Right(L.Right, first, "Zollt.-Nr");
        page.Left(L.PriceX, first + L.LineHeight, "Gew. netto ST");
        page.Left(L.QuantityX, first + L.LineHeight, "Gew. brutto ST");
        page.Right(L.Right, first + L.LineHeight, "Urspr.-Land");
        page.Left(L.PriceX, first + (2 * L.LineHeight), "Gew. netto");
        page.Left(L.QuantityX, first + (2 * L.LineHeight), "Gew. brutto");
        page.Right(L.Right, first + (2 * L.LineHeight), "Präferenz");
    }

    private void AddLine(SampleLine line)
    {
        EnsureSpace(line.IsFreight ? L.FreightRowHeight : L.ItemRowHeight);
        page.Left(L.Left, top, line.Position);
        page.Left(L.ItemNumberX, top, line.ItemNumber);
        page.Left(L.DescriptionX, top, line.Description);
        page.Left(L.PriceX, top, SampleFormat.Price(line.UnitPrice, currency));
        page.Left(L.QuantityX, top, SampleFormat.Quantity(line.Quantity));
        page.Left(L.TotalX, top, SampleFormat.Money(line.Total, currency));
        page.Right(L.Right, top, line.HsCode);
        page.Left(L.DescriptionX, top + L.LineHeight, line.DescriptionContinued);
        if (line.IsFreight)
        {
            top += L.FreightRowHeight;
            return;
        }

        page.Left(L.PriceX, top + L.LineHeight, SampleFormat.ItemWeight(line.NetPerUnit));
        page.Left(L.QuantityX, top + L.LineHeight, SampleFormat.ItemWeight(line.GrossPerUnit));
        page.Left(L.PriceX, top + (2 * L.LineHeight), SampleFormat.ItemWeight(line.NetTotal));
        page.Left(L.QuantityX, top + (2 * L.LineHeight), SampleFormat.ItemWeight(line.GrossTotal));
        page.Right(L.Right - 20, top + (4 * L.LineHeight), line.Origin);
        page.Right(L.Right, top + (5 * L.LineHeight), line.PreferenceMark);
        top += L.ItemRowHeight;
    }

    private void AddTotals(SampleDocument document)
    {
        var statement = TextWrap.Wrap(document.Statement, L.StatementLineLength);
        EnsureSpace((Math.Max(statement.Count, 4) + 5) * L.LineHeight);
        top += L.LineHeight;
        page.Left(L.Left, top, $"Frankatur: {document.Incoterm} Incoterms 2020");
        top += 2 * L.LineHeight;
        page.Left(L.Left, top, $"Sendungs-Warenwert: {SampleFormat.Money(document.TotalValue, currency)}");
        top += L.LineHeight;

        var gross = document.ZeroWeightTotals ? 0 : document.TotalGross;
        var net = document.ZeroWeightTotals ? 0 : document.TotalNet;
        var loadCarriers = document.GrossInclLoadCarriers is { } value
            ? " " + SampleFormat.TotalWeight(value)
            : "__________";
        string[] left =
        [
            $"Sendungsgewicht brutto: {SampleFormat.TotalWeight(gross)}",
            $"Sendungsgewicht netto: {SampleFormat.TotalWeight(net)}",
            $"Bruttogewicht inkl. Ladungsträger:{loadCarriers}",
            document.PackagesLine,
        ];

        for (var i = 0; i < left.Length; i++)
        {
            page.Left(L.Left, top + (i * L.LineHeight), left[i]);
        }

        for (var i = 0; i < statement.Count; i++)
        {
            page.Left(L.StatementX, top + (i * L.LineHeight), statement[i]);
        }

        page.Left(L.StatementX, top + ((statement.Count + 1) * L.LineHeight), document.PlaceAndDate);
    }

    private void AddPageNumbers()
    {
        for (var i = 0; i < pages.Count; i++)
        {
            pages[i].Right(L.Right, 30, $"Page {i + 1} of {pages.Count}", 8);
        }
    }
}
