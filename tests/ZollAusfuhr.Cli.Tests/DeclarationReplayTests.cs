using Shouldly;
using Xunit;
using ZollAusfuhr.Export.ZAtlas.ExpDat;

namespace ZollAusfuhr.Cli.Tests;

/// <summary>
/// Runs <c>declaration compare</c> and <c>declaration replay</c> on the synthetic sample invoices. The "old" files are made with
/// <c>declaration export</c>, which stands in for the previous solution; a replay of them must reproduce them.
/// </summary>
public sealed class DeclarationReplayTests : IDisposable
{
    private readonly StringWriter _out = new();
    private readonly StringWriter _error = new();
    private readonly string _root;
    private readonly string _config;

    public DeclarationReplayTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "zollausfuhr-tests", Guid.NewGuid().ToString("N"));
        _config = Path.Combine(_root, "config");
        var source = Path.Combine(AppContext.BaseDirectory, "samples", "config");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(_config, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        var tenantFile = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        var json = File.ReadAllText(tenantFile).Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\XML", Escaped(ExportFolder), StringComparison.Ordinal);
        json.ShouldContain(Escaped(ExportFolder));
        json = json.Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\HR", Escaped(InvoiceFolder), StringComparison.Ordinal);
        json.ShouldContain(Escaped(InvoiceFolder));
        File.WriteAllText(tenantFile, json);
        Directory.CreateDirectory(ExportFolder);
    }

    private string ExportFolder => Path.Combine(_root, "export");

    private string InvoiceFolder => Path.Combine(_root, "invoices");

    private string OldFolder => Path.Combine(_root, "old");

    private string NewFolder => Path.Combine(_root, "new");

    public void Dispose()
    {
        _out.Dispose();
        _error.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task ReplayOfAnExportReproducesIt()
    {
        var old = await PrepareOldFolder();

        (await Run("replay", OldFolder, "--tenant", "MUSTER", "--output", NewFolder)).ShouldBe(ExitCodes.Ok);

        var created = Directory.GetFiles(NewFolder);
        created.Length.ShouldBe(1);
        _out.ToString().ShouldContain("0 Abweichung(en)");
        _out.ToString().ShouldContain("1 Paar(e) verglichen, 0 mit");
        (await Run("compare", old, created[0])).ShouldBe(ExitCodes.Ok);
        (await Run("compare", OldFolder, NewFolder)).ShouldBe(ExitCodes.Ok);
    }

    [Fact]
    public async Task AnArchiveCopyOfAnExportCanBeReplayedAndComparedWithoutRenaming()
    {
        var sample = Path.Combine(AppContext.BaseDirectory, "samples", "invoices", "standard-single-invoice.pdf");
        (await CliApplication.RunAsync(
            ["declaration", "export", sample, "--tenant", "MUSTER", "--date", "2026-03-10", "--packages", "3", "--config", _config],
            new CliConsole(StringWriter.Null, _error, _ => null, new FixedTimeProvider(new DateTimeOffset(2026, 3, 9, 9, 0, 0, TimeSpan.Zero))),
            CancellationToken.None)).ShouldBe(ExitCodes.Ok);
        var archive = Directory.GetFiles(InvoiceFolder, "*.xml").ShouldHaveSingleItem();
        Path.GetFileName(archive).ShouldBe("900101-11012027_HR.xml");

        // The invoice folder holds the pair; nothing is renamed or moved.
        (await Run("replay", InvoiceFolder, "--tenant", "MUSTER", "--output", NewFolder)).ShouldBe(ExitCodes.Ok);

        _out.ToString().ShouldContain("1 Paar(e) verglichen, 0 mit");
        var created = Directory.GetFiles(NewFolder).ShouldHaveSingleItem();
        (await Run("compare", archive, created)).ShouldBe(ExitCodes.Ok);
        (await Run("compare", InvoiceFolder, NewFolder)).ShouldBe(ExitCodes.Ok);
    }

    [Fact]
    public async Task AnArchiveCopyWithADeclarationNumberIsAssignedToTheInvoiceFileBeforeIt()
    {
        var old = await PrepareOldFolder();
        var invoice = Directory.GetFiles(OldFolder, "*.pdf").ShouldHaveSingleItem();
        var stem = Path.GetFileNameWithoutExtension(invoice);
        File.Move(old, Path.Combine(OldFolder, stem + "_Anmeldung01.xml"));

        (await Run("replay", OldFolder, "--tenant", "MUSTER", "--output", NewFolder)).ShouldBe(ExitCodes.Ok);

        _out.ToString().ShouldContain("1 Paar(e) verglichen, 0 mit");
    }

    [Fact]
    public async Task ADocumentWithOneDeclarationPerInvoiceIsReplayedDeclarationByDeclaration()
    {
        // Two old files of one document, one per invoice, each with the packages of its own declaration.
        var template = await PrepareOldFolder("consolidated-two-invoices", "--packages", "5", "--load-carriers", "2");
        var text = await File.ReadAllTextAsync(template, TestContext.Current.CancellationToken);
        text.ShouldContain("<vo01RefnrVorsystem>900201-12012027<");
        File.Delete(template);
        await File.WriteAllTextAsync(Path.Combine(OldFolder, "E_EXP_DAT_1.xml"), text, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            Path.Combine(OldFolder, "E_EXP_DAT_2.xml"),
            text.Replace("<vo01RefnrVorsystem>900201-12012027<", "<vo01RefnrVorsystem>900202-12012027<", StringComparison.Ordinal),
            TestContext.Current.CancellationToken);
        File.Move(Directory.GetFiles(OldFolder, "*.pdf").ShouldHaveSingleItem(), Path.Combine(OldFolder, "900201-12012027_900202-12012027_Rechnung.pdf"));
        await WriteLoadCarriers(Path.Combine(OldFolder, "E_EXP_DAT_1.replay.json"));
        await WriteLoadCarriers(Path.Combine(OldFolder, "E_EXP_DAT_2.replay.json"));
        await DeclareEveryInvoiceOnItsOwn();

        // Before: the packages of the old file counted for the whole document, which yields two declarations, and the replay stopped.
        // The old files are made up from one declaration of both invoices, so the new ones differ from them; both are written.
        (await Run("replay", OldFolder, "--tenant", "MUSTER", "--output", NewFolder)).ShouldBe(ExitCodes.ValidationErrors);
        _out.ToString().ShouldNotContain("gelten für eine Anmeldung");
        Directory.Exists(NewFolder).ShouldBeTrue(_out.ToString());
        var replayed = Directory.GetFiles(NewFolder).Order(StringComparer.Ordinal).ToList();
        replayed.Count.ShouldBe(2);
        var references = new List<string>();
        foreach (var file in replayed)
        {
            references.Add(ExpDatComparer.ReferenceOf(await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken)).Value);
        }

        references.Order(StringComparer.Ordinal).ShouldBe(["900201-12012027", "900202-12012027"]);

        // The two new files as archive copies beside their invoice file (<name>_Anmeldung01.xml, _Anmeldung02.xml) reproduce themselves.
        var archive = Path.Combine(_root, "archive");
        Directory.CreateDirectory(archive);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "samples", "invoices", "consolidated-two-invoices.pdf"), Path.Combine(archive, "900201-12012027_HR.pdf"));
        for (var index = 0; index < replayed.Count; index++)
        {
            File.Copy(replayed[index], Path.Combine(archive, $"900201-12012027_HR_Anmeldung{index + 1:00}.xml"));
            await WriteLoadCarriers(Path.Combine(archive, $"900201-12012027_HR_Anmeldung{index + 1:00}.replay.json"));
        }

        var again = Path.Combine(_root, "again");
        _out.GetStringBuilder().Clear();
        (await Run("replay", archive, "--tenant", "MUSTER", "--output", again)).ShouldBe(ExitCodes.Ok);
        _out.ToString().ShouldContain("2 Paar(e) verglichen, 0 mit");
        (await Run("compare", archive, again)).ShouldBe(ExitCodes.Ok);
    }

    [Fact]
    public async Task ReplayReportsEveryDifferenceToTheOldFile()
    {
        var old = await PrepareOldFolder();
        await File.WriteAllTextAsync(old, (await File.ReadAllTextAsync(old, TestContext.Current.CancellationToken)).Replace("<ja10Container>0<", "<ja10Container>1<", StringComparison.Ordinal), TestContext.Current.CancellationToken);

        (await Run("replay", OldFolder, "--tenant", "MUSTER", "--output", NewFolder)).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("ja10Container: alt „1“, neu „0“");
        _out.ToString().ShouldContain("1 mit ungeklärten");

        (await Run("compare", OldFolder, NewFolder, "--ignore", "ja10Container")).ShouldBe(ExitCodes.Ok);
    }

    [Fact]
    public async Task ReplayWithoutAMatchingInvoiceFails()
    {
        var old = await PrepareOldFolder();
        foreach (var pdf in Directory.GetFiles(OldFolder, "*.pdf"))
        {
            File.Delete(pdf);
        }

        (await Run("replay", OldFolder, "--tenant", "MUSTER", "--output", NewFolder)).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("keine Rechnung (PDF) gefunden");
        Directory.Exists(NewFolder).ShouldBeFalse();
        File.Exists(old).ShouldBeTrue();
    }

    [Fact]
    public async Task ReplayNeedsAFullOutputPath()
    {
        await PrepareOldFolder();

        (await Run("replay", OldFolder, "--tenant", "MUSTER", "--output", "relative")).ShouldBe(ExitCodes.Usage);

        _error.ToString().ShouldContain("vollständiger Pfad");
    }

    [Fact]
    public async Task CompareOfAFileWithAFolderIsAUsageError()
    {
        var old = await PrepareOldFolder();

        (await Run("compare", old, OldFolder)).ShouldBe(ExitCodes.Usage);

        _error.ToString().ShouldContain("beide Ordner");
    }

    [Fact]
    public async Task CompareFindsFilesWithoutPartner()
    {
        await PrepareOldFolder();
        Directory.CreateDirectory(NewFolder);

        (await Run("compare", OldFolder, NewFolder)).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("keine Datei der anderen Seite");
    }

    [Fact]
    public async Task CompareRefusesAFileThatIsNotXml()
    {
        var old = await PrepareOldFolder();
        var broken = Path.Combine(_root, "broken.xml");
        await File.WriteAllTextAsync(broken, "kein XML", TestContext.Current.CancellationToken);

        (await Run("compare", old, broken)).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("keine lesbare Importdatei");
    }

    [Fact]
    public async Task CompareOfIdenticalFoldersSaysHowManyFilesWereCompared()
    {
        await PrepareOldFolder();
        CopyFolder(OldFolder, NewFolder);

        (await Run("compare", OldFolder, NewFolder)).ShouldBe(ExitCodes.Ok);

        _out.ToString().ShouldContain("Verglichen (Paare): 1");
        _out.ToString().ShouldContain("Vollständig identisch: 1");
        _out.ToString().ShouldContain("Übersprungene Dateien: 0");
    }

    [Fact]
    public async Task CompareOfTwoEmptyFoldersIsNotASuccess()
    {
        Directory.CreateDirectory(OldFolder);
        Directory.CreateDirectory(NewFolder);

        (await Run("compare", OldFolder, NewFolder)).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("Verglichen (Paare): 0");
        _out.ToString().ShouldContain("keine XML-Datei");
    }

    [Fact]
    public async Task CompareWithASecondFileOfTheSameReferenceFailsAndCountsIt()
    {
        var old = await PrepareOldFolder();
        CopyFolder(OldFolder, NewFolder);
        File.Copy(old, Path.Combine(NewFolder, "E_EXP_DAT_zweite_Kopie.xml"));

        (await Run("compare", OldFolder, NewFolder)).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("Doppelte Referenzen: 1");
        _out.ToString().ShouldContain("Verglichen (Paare): 1");
        _out.ToString().ShouldContain("Übersprungene Dateien: 1");
        _out.ToString().ShouldContain("unvollständig");
    }

    [Fact]
    public async Task CompareWithAnUnreadableFileInAFolderFailsAndCountsIt()
    {
        var old = await PrepareOldFolder();
        CopyFolder(OldFolder, NewFolder);
        await File.WriteAllTextAsync(Path.Combine(NewFolder, "E_EXP_DAT_kaputt.xml"), "kein XML", TestContext.Current.CancellationToken);

        (await Run("compare", OldFolder, NewFolder)).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("Nicht lesbare Dateien: 1");
        _out.ToString().ShouldContain("Übersprungene Dateien: 1");
        File.Exists(old).ShouldBeTrue();
    }

    [Fact]
    public async Task ArchiveCopiesInAFolderOfTheirOwnAreComparedWithoutTheirInvoiceFiles()
    {
        // The tenant keeps the copies in a folder of their own: the invoice files are elsewhere.
        var archive = Path.Combine(_root, "archive");
        var tenantFile = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        var json = await File.ReadAllTextAsync(tenantFile, TestContext.Current.CancellationToken);
        const string Name = "\"invoiceFileName\": \"{InvoiceNo}_HR\"";
        json.ShouldContain(Name);
        await File.WriteAllTextAsync(tenantFile, json.Replace(Name, Name + ", \"xmlArchive\": \"" + Escaped(archive) + "\"", StringComparison.Ordinal), TestContext.Current.CancellationToken);
        var sample = Path.Combine(AppContext.BaseDirectory, "samples", "invoices", "standard-single-invoice.pdf");
        (await CliApplication.RunAsync(
            ["declaration", "export", sample, "--tenant", "MUSTER", "--date", "2026-03-10", "--packages", "3", "--config", _config],
            new CliConsole(StringWriter.Null, _error, _ => null, new FixedTimeProvider(new DateTimeOffset(2026, 3, 9, 9, 0, 0, TimeSpan.Zero))),
            CancellationToken.None)).ShouldBe(ExitCodes.Ok);
        Directory.GetFiles(archive).Select(Path.GetFileName).ShouldBe(["900101-11012027_HR.xml"]);

        (await Run("replay", archive, "--tenant", "MUSTER", "--pdf-folder", InvoiceFolder, "--output", NewFolder)).ShouldBe(ExitCodes.Ok);
        _out.GetStringBuilder().Clear();

        // Before, the copy counted only with its invoice file beside it: the archive folder looked empty and the run failed.
        (await Run("compare", archive, NewFolder)).ShouldBe(ExitCodes.Ok);
        _out.ToString().ShouldContain("Verglichen (Paare): 1");
    }

    [Fact]
    public async Task AnArchiveCopyWithoutItsInvoiceFileIsReportedInsteadOfLeftOut()
    {
        var old = await PrepareOldFolder();
        await File.WriteAllTextAsync(Path.Combine(OldFolder, "900999-01012027_HR.xml"), await File.ReadAllTextAsync(old, TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);

        // The replayed files are named after the time: with the clock of the machine both could fall into the same second, and the second file
        // would then fail as already there (this made the test depend on the time it ran). The clock moves on, so both are written.
        var code = await CliApplication.RunAsync(
            ["declaration", "replay", OldFolder, "--tenant", "MUSTER", "--output", NewFolder, "--config", _config],
            new CliConsole(_out, _error, _ => null, new SteppingTimeProvider(new DateTimeOffset(2026, 3, 9, 9, 0, 0, TimeSpan.Zero))),
            CancellationToken.None);

        // The copy is the second file of the same reference: it is replayed against the same invoice and counted, not ignored.
        code.ShouldBe(ExitCodes.Ok, _out.ToString());
        _out.ToString().ShouldContain("900999-01012027_HR.xml");
        _out.ToString().ShouldContain("2 Paar(e) verglichen");
        Directory.GetFiles(NewFolder, "*.xml").Length.ShouldBe(2);
    }

    [Fact]
    public async Task AnXmlFileThatIsNoDeclarationMakesTheFolderComparisonIncomplete()
    {
        await PrepareOldFolder();
        CopyFolder(OldFolder, NewFolder);
        await File.WriteAllTextAsync(Path.Combine(NewFolder, "notizen.xml"), "<notiz>kein Ausfuhrdatensatz</notiz>", TestContext.Current.CancellationToken);

        (await Run("compare", OldFolder, NewFolder)).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("notizen.xml");
        _out.ToString().ShouldContain("Nicht lesbare Dateien: 1");
    }

    [Fact]
    public async Task ReplayOfAnEmptyFolderIsNotASuccess()
    {
        Directory.CreateDirectory(OldFolder);

        (await Run("replay", OldFolder, "--tenant", "MUSTER", "--output", NewFolder)).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("keine XML-Datei");
    }

    [Fact]
    public async Task ReplayWithoutTheCompanionFileMissesTheLoadCarriersAndWithItReproducesThem()
    {
        var old = await PrepareOldFolder("consolidated-two-invoices", "--packages", "5", "--load-carriers", "2");

        (await Run("replay", OldFolder, "--tenant", "MUSTER", "--output", NewFolder)).ShouldBe(ExitCodes.ValidationErrors);
        _out.ToString().ShouldContain("1 mit ungeklärten");

        _out.GetStringBuilder().Clear();
        await File.WriteAllTextAsync(Path.ChangeExtension(old, ".replay.json"), """{ "note": "invented case", "loadCarriers": 2 }""", TestContext.Current.CancellationToken);

        (await Run("replay", OldFolder, "--tenant", "MUSTER", "--output", NewFolder)).ShouldBe(ExitCodes.Ok);

        _out.ToString().ShouldContain("Begleitdatei");
        _out.ToString().ShouldContain("0 Abweichung(en)");
    }

    [Theory]
    [InlineData("""{ "loadCarrier": 2 }""", "unbekannte Angabe")]
    [InlineData("""{ "loadCarriers": -1 }""", "loadCarriers")]
    [InlineData("""{ "rateDay": "10.03.2026" }""", "rateDay")]
    [InlineData("""{ "netMasses": [ { "position": "1" } ] }""", "netMasses")]
    [InlineData("not json", "kein gültiges JSON")]
    [InlineData("""{ "packages": "12" }""", "packages")]
    [InlineData("""{ "packages": null }""", "packages")]
    [InlineData("""{ "loadCarriers": true }""", "loadCarriers")]
    [InlineData("""{ "loadCarriers": [] }""", "loadCarriers")]
    [InlineData("""{ "freight": 120.00, "freight": 210.00 }""", "doppelt")]
    [InlineData("""{ "netMasses": [ { "position": "1", "kilograms": 2, "kilograms": 3 } ] }""", "doppelt")]
    public async Task ReplayWithAnInvalidCompanionFileFailsAndSaysWhy(string content, string expected)
    {
        var old = await PrepareOldFolder();
        await File.WriteAllTextAsync(Path.ChangeExtension(old, ".replay.json"), content, TestContext.Current.CancellationToken);

        (await Run("replay", OldFolder, "--tenant", "MUSTER", "--output", NewFolder)).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("nicht verwendbar");
        _out.ToString().ShouldContain(expected);
        Directory.Exists(NewFolder).ShouldBeFalse();
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from, "E_EXP_DAT_*.xml"))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }
    }

    // Exports the sample invoice into the export folder and copies file and invoice, named after the reference, to the "old" folder.
    private Task<string> PrepareOldFolder() => PrepareOldFolder("standard-single-invoice", "--packages", "3");

    private async Task<string> PrepareOldFolder(string sampleName, params string[] exportOptions)
    {
        var sample = Path.Combine(AppContext.BaseDirectory, "samples", "invoices", sampleName + ".pdf");
        (await CliApplication.RunAsync(
            ["declaration", "export", sample, "--tenant", "MUSTER", "--date", "2026-03-10", .. exportOptions, "--config", _config],
            new CliConsole(StringWriter.Null, _error, _ => null, new FixedTimeProvider(new DateTimeOffset(2026, 3, 9, 9, 0, 0, TimeSpan.Zero))),
            CancellationToken.None)).ShouldBe(ExitCodes.Ok);
        var exported = Directory.GetFiles(ExportFolder).ShouldHaveSingleItem();
        var reference = ExpDatComparer.ReferenceOf(await File.ReadAllTextAsync(exported, TestContext.Current.CancellationToken)).Value;
        Directory.CreateDirectory(OldFolder);
        var old = Path.Combine(OldFolder, Path.GetFileName(exported));
        File.Move(exported, old);
        File.Copy(sample, Path.Combine(OldFolder, reference + "_Rechnung.pdf"));
        _error.GetStringBuilder().Clear();
        return old;
    }

    // The sample prints no gross mass with load carriers; the companion file says what was typed in.
    private static Task WriteLoadCarriers(string path) =>
        File.WriteAllTextAsync(path, "{ \"loadCarriers\": 1 }", TestContext.Current.CancellationToken);

    private async Task DeclareEveryInvoiceOnItsOwn()
    {
        var tenantFile = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        var json = await File.ReadAllTextAsync(tenantFile, TestContext.Current.CancellationToken);
        const string Mode = "\"shipmentDeclaration\": \"OneDeclaration\"";
        json.ShouldContain(Mode);
        await File.WriteAllTextAsync(tenantFile, json.Replace(Mode, "\"shipmentDeclaration\": \"OneDeclarationPerInvoice\"", StringComparison.Ordinal), TestContext.Current.CancellationToken);
    }

    private static string Escaped(string path) => path.Replace("\\", "\\\\", StringComparison.Ordinal);

    private Task<int> Run(string command, params string[] arguments) =>
        CliApplication.RunAsync(
            ["declaration", command, .. arguments, "--config", _config],
            new CliConsole(_out, _error, _ => null),
            CancellationToken.None);
}
