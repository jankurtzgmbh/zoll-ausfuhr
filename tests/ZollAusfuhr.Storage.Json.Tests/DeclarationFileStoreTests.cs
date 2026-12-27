using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Ports;

namespace ZollAusfuhr.Storage.Json.Tests;

public sealed class DeclarationFileStoreTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly DeclarationFileStore _store = new("unused");

    private string Target => Path.Combine(_folder.Path, "out");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task WritesTheFileAndLeavesNoTemporaryFile()
    {
        var result = await _store.SaveNewAsync(Target, "MUSTER", "E_EXP_DAT_A_1.xml", [1, 2, 3], TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(Path.Combine(Target, "E_EXP_DAT_A_1.xml"));
        File.ReadAllBytes(result.Value).ShouldBe([1, 2, 3]);
        Directory.GetFiles(Target).Length.ShouldBe(1);
    }

    // A drive letter and the share behind it are two paths to one folder; a link is the same for a test.
    [Fact]
    public async Task ACopyThatWouldLandInTheOutputFolderByAnotherPathIsRefused()
    {
        Directory.CreateDirectory(Target);
        var link = Path.Combine(_folder.Path, "archive");
        await LinkFolderAsync(link, Target);

        var result = await _store.SaveAllNewAsync(
            [new NewFile(link, "MUSTER", "R-1.xml", [1]), new NewFile(Target, "MUSTER", "E_EXP_DAT_1.xml", [1], PickedUp: true)], TestContext.Current.CancellationToken);

        result.Error!.MessageKey.ShouldBe(ExportMessageKeys.FolderShared);
        Directory.GetFiles(Target).ShouldBeEmpty();
    }

    // The folder can go away between the check of the export and the writing.
    [Fact]
    public async Task TheFolderTheCustomsSoftwareReadsIsNeverCreatedAndNothingIsWritten()
    {
        var invoices = Path.Combine(_folder.Path, "invoices");
        NewFile[] files = [new NewFile(invoices, "MUSTER", "R-1.pdf", [1]), new NewFile(Target, "MUSTER", "E_EXP_DAT_1.xml", [1], PickedUp: true)];

        var refused = await _store.SaveAllNewAsync(files, TestContext.Current.CancellationToken);

        refused.Error!.MessageKey.ShouldBe(ExportMessageKeys.ImportFolderMissing);
        _store.HasFolder(Target, "MUSTER").ShouldBeFalse();
        Directory.Exists(invoices).ShouldBeFalse();

        Directory.CreateDirectory(Target);
        _store.HasFolder(Target, "MUSTER").ShouldBeTrue();
        (await _store.SaveAllNewAsync(files, TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();
        Directory.GetFiles(invoices).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task AFolderOnADiskOfThisComputerIsLocal()
    {
        await _store.SaveNewAsync(Target, "MUSTER", "a.xml", [1], TestContext.Current.CancellationToken);

        _store.IsOnLocalDrive(Target, "MUSTER").ShouldBeTrue();
        _store.IsOnLocalDrive("not a full path", "MUSTER").ShouldBeFalse();
        _store.IsOnLocalDrive(@"\\server\share\in", "MUSTER").ShouldBeFalse();
    }

    // A junction needs no rights on Windows, a symbolic link does.
    private static async Task LinkFolderAsync(string link, string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(link, target);
            return;
        }

        using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { CreateNoWindow = true })!;
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        process.ExitCode.ShouldBe(0);
    }

    [Fact]
    public async Task ExistingFileIsNotReplaced()
    {
        await _store.SaveNewAsync(Target, "MUSTER", "a.xml", [1], TestContext.Current.CancellationToken);

        var result = await _store.SaveNewAsync(Target, "MUSTER", "a.xml", [2], TestContext.Current.CancellationToken);

        result.Error!.MessageKey.ShouldBe(ExportMessageKeys.FileExists);
        File.ReadAllBytes(Path.Combine(Target, "a.xml")).ShouldBe([1]);
        Directory.GetFiles(Target).Length.ShouldBe(1);
    }

    [Theory]
    [InlineData("..\\evil.xml")]
    [InlineData("../evil.xml")]
    [InlineData("sub/evil.xml")]
    [InlineData("..")]
    public async Task NameThatLeavesTheFolderIsRefused(string name)
    {
        var result = await _store.SaveNewAsync(Target, "MUSTER", name, [1], TestContext.Current.CancellationToken);

        result.Error!.MessageKey.ShouldBe(ExportMessageKeys.OutsideFolder);
        Directory.Exists(Path.Combine(_folder.Path, "sub")).ShouldBeFalse();
        File.Exists(Path.Combine(_folder.Path, "evil.xml")).ShouldBeFalse();
    }

    [Fact]
    public async Task PlaceholdersAreReplaced()
    {
        var store = new DeclarationFileStore(_folder.Path);

        var result = await store.SaveNewAsync(Path.Combine("%DOCUMENTS%", "Zoll", "%TENANT%", "XML"), "MUSTER", "a.xml", [1], TestContext.Current.CancellationToken);

        result.Value.ShouldBe(Path.GetFullPath(Path.Combine(_folder.Path, "Zoll", "MUSTER", "XML", "a.xml")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("relative")]
    public async Task FolderThatIsNotAFullPathIsRefused(string folder)
    {
        var result = await _store.SaveNewAsync(folder, "MUSTER", "a.xml", [1], TestContext.Current.CancellationToken);

        result.Error!.MessageKey.ShouldBe(ExportMessageKeys.FolderInvalid);
    }

    [Fact]
    public async Task RemoveDeletesTheFile()
    {
        var saved = await _store.SaveNewAsync(Target, "MUSTER", "a.xml", [1], TestContext.Current.CancellationToken);

        _store.Remove(saved.Value);

        File.Exists(saved.Value).ShouldBeFalse();
    }

    [Fact]
    public async Task ABatchIsWrittenIntoItsFolders()
    {
        var other = Path.Combine(_folder.Path, "invoices");

        var result = await _store.SaveAllNewAsync([new NewFile(Target, "MUSTER", "a.xml", [1]), new NewFile(other, "MUSTER", "a.pdf", [2])], TestContext.Current.CancellationToken);

        result.Value.ShouldBe([Path.Combine(Target, "a.xml"), Path.Combine(other, "a.pdf")]);
        File.ReadAllBytes(result.Value[1]).ShouldBe([2]);
        Directory.GetFiles(Target).Length.ShouldBe(1);
        Directory.GetFiles(other).Length.ShouldBe(1);
    }

    [Fact]
    public async Task ABatchWithATakenNameWritesNothing()
    {
        var other = Path.Combine(_folder.Path, "invoices");
        await _store.SaveNewAsync(other, "MUSTER", "a.pdf", [9], TestContext.Current.CancellationToken);

        var result = await _store.SaveAllNewAsync([new NewFile(Target, "MUSTER", "a.xml", [1]), new NewFile(other, "MUSTER", "a.pdf", [2])], TestContext.Current.CancellationToken);

        result.Error!.MessageKey.ShouldBe(ExportMessageKeys.FileExists);
        Directory.GetFiles(Target).ShouldBeEmpty();
        File.ReadAllBytes(Path.Combine(other, "a.pdf")).ShouldBe([9]);
        Directory.GetFiles(other).Length.ShouldBe(1);
    }

    [Fact]
    public async Task ABatchWithAnUnusableFolderWritesNothing()
    {
        var result = await _store.SaveAllNewAsync([new NewFile(Target, "MUSTER", "a.xml", [1]), new NewFile("relative", "MUSTER", "a.pdf", [2])], TestContext.Current.CancellationToken);

        result.Error!.MessageKey.ShouldBe(ExportMessageKeys.FolderInvalid);
        Directory.Exists(Target).ShouldBeFalse();
    }

    [Fact]
    public async Task TwoFilesOfABatchWithTheSameNameAreRefused()
    {
        var result = await _store.SaveAllNewAsync([new NewFile(Target, "MUSTER", "a.xml", [1]), new NewFile(Target, "MUSTER", "A.XML", [2])], TestContext.Current.CancellationToken);

        result.Error!.MessageKey.ShouldBe(ExportMessageKeys.FileExists);
        Directory.Exists(Target).ShouldBeFalse();
    }

    [Fact]
    public async Task ANameThatIsTakenCanGetANumberInstead()
    {
        await _store.SaveNewAsync(Target, "MUSTER", "a.pdf", [1], TestContext.Current.CancellationToken);
        await _store.SaveNewAsync(Target, "MUSTER", "a_2.pdf", [2], TestContext.Current.CancellationToken);

        var result = await _store.SaveAllNewAsync([new NewFile(Target, "MUSTER", "a.pdf", [3], MakeNameUnique: true)], TestContext.Current.CancellationToken);

        result.Value.ShouldBe([Path.Combine(Target, "a_3.pdf")]);
        File.ReadAllBytes(Path.Combine(Target, "a.pdf")).ShouldBe([1]);
        File.ReadAllBytes(Path.Combine(Target, "a_3.pdf")).ShouldBe([3]);
    }

    [Fact]
    public async Task ACompanionTakesTheFinalNameOfItsMainFileWithItsOwnEnding()
    {
        await _store.SaveNewAsync(Target, "MUSTER", "a.pdf", [1], TestContext.Current.CancellationToken);
        var archive = Path.Combine(_folder.Path, "archive");

        var result = await _store.SaveAllNewAsync(
            [new NewFile(Target, "MUSTER", "a.pdf", [2], MakeNameUnique: true), new NewFile(archive, "MUSTER", "whatever.xml", [3], NameFollows: 0)],
            TestContext.Current.CancellationToken);

        result.Value.ShouldBe([Path.Combine(Target, "a_2.pdf"), Path.Combine(archive, "a_2.xml")]);
    }

    [Fact]
    public async Task SeveralCompanionsCarryTheirOwnNumberBehindTheNameOfTheMainFile()
    {
        await _store.SaveNewAsync(Target, "MUSTER", "a.pdf", [1], TestContext.Current.CancellationToken);

        var result = await _store.SaveAllNewAsync(
            [
                new NewFile(Target, "MUSTER", "a.pdf", [2], MakeNameUnique: true),
                new NewFile(Target, "MUSTER", "a.xml", [3], NameFollows: 0, NameSuffix: "_Anmeldung01"),
                new NewFile(Target, "MUSTER", "a.xml", [4], NameFollows: 0, NameSuffix: "_Anmeldung02"),
            ],
            TestContext.Current.CancellationToken);

        result.Value.Select(Path.GetFileName).ShouldBe(["a_2.pdf", "a_2_Anmeldung01.xml", "a_2_Anmeldung02.xml"]);
    }

    [Fact]
    public async Task ACompanionWhoseNameIsTakenStopsTheWholeBatch()
    {
        var archive = Path.Combine(_folder.Path, "archive");
        await _store.SaveNewAsync(archive, "MUSTER", "a.xml", [9], TestContext.Current.CancellationToken);

        var result = await _store.SaveAllNewAsync(
            [new NewFile(Target, "MUSTER", "a.pdf", [2]), new NewFile(archive, "MUSTER", "a.xml", [3], NameFollows: 0)],
            TestContext.Current.CancellationToken);

        result.Error!.MessageKey.ShouldBe(ExportMessageKeys.FileExists);
        File.Exists(Path.Combine(Target, "a.pdf")).ShouldBeFalse();
        File.ReadAllBytes(Path.Combine(archive, "a.xml")).ShouldBe([9]);
    }

    [Theory]
    [InlineData("CON.pdf")]
    [InlineData("nul")]
    [InlineData("com1.xml")]
    [InlineData("LPT9.tar.gz")]
    [InlineData("AUX .txt")]
    [InlineData("rechnung.")]
    [InlineData("rechnung ")]
    [InlineData("a:b.xml")]
    [InlineData("a:stream.xml")]
    [InlineData("a?.xml")]
    public async Task NameThatWindowsCannotCreateIsRefusedBeforeAnythingIsWritten(string name)
    {
        var result = await _store.SaveNewAsync(Target, "MUSTER", name, [1], TestContext.Current.CancellationToken);

        result.Error!.MessageKey.ShouldBe(ExportMessageKeys.FileNameInvalid);
        Directory.Exists(Target).ShouldBeFalse();
    }

    [Fact]
    public async Task FolderThatCannotBeResolvedIsAnErrorNotAnException()
    {
        var result = await _store.SaveNewAsync(Path.Combine(_folder.Path, "a\0b"), "MUSTER", "a.xml", [1], TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public async Task FilesAreGivenTheirNamesInTheOrderOfTheListAndNoneIsLeftIfALaterOneFails()
    {
        var blocked = Path.Combine(Target, "z.xml");
        Directory.CreateDirectory(blocked);

        var result = await _store.SaveAllNewAsync(
            [new NewFile(Target, "MUSTER", "a.pdf", [1]), new NewFile(Target, "MUSTER", "z.xml", [2])], TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        File.Exists(Path.Combine(Target, "a.pdf")).ShouldBeFalse();
        Directory.GetFiles(Target).ShouldBeEmpty();
    }

    [Fact]
    public async Task AFileThatIsGoneWhenTakenBackIsNamedAndTheFilesBeforeItAreKept()
    {
        // Two declarations of one document: the customs software picks up the first before the second fails.
        Directory.CreateDirectory(Path.Combine(Target, "b.xml"));
        var store = new DeclarationFileStore("unused")
        {
            AfterMove = path =>
            {
                if (Path.GetFileName(path) == "a.xml")
                {
                    File.Delete(path);
                }
            },
        };

        var result = await store.SaveAllNewAsync(
            [new NewFile(Target, "MUSTER", "inv.pdf", [1]), new NewFile(Target, "MUSTER", "a.xml", [2]), new NewFile(Target, "MUSTER", "b.xml", [3])],
            TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.MessageKey.ShouldBe(ExportMessageKeys.RollbackFileGone);
        result.Error.Arguments[0].ShouldBe(Path.Combine(Target, "a.xml"));
        result.Error.Arguments[1].ShouldBe(Path.Combine(Target, "inv.pdf"));
        File.Exists(Path.Combine(Target, "inv.pdf")).ShouldBeTrue();
        Directory.GetFiles(Target).Select(Path.GetFileName).ShouldBe(["inv.pdf"]);
    }

    [Fact]
    public async Task FilesThatAreStillThereAreTakenBackBeforeTheOneThatIsGone()
    {
        // The second declaration file is published, the third fails; the first was picked up. The second is ours and is removed.
        Directory.CreateDirectory(Path.Combine(Target, "c.xml"));
        var store = new DeclarationFileStore("unused")
        {
            AfterMove = path =>
            {
                if (Path.GetFileName(path) == "a.xml")
                {
                    File.Delete(path);
                }
            },
        };

        var result = await store.SaveAllNewAsync(
            [new NewFile(Target, "MUSTER", "a.xml", [1]), new NewFile(Target, "MUSTER", "b.xml", [2]), new NewFile(Target, "MUSTER", "c.xml", [3])],
            TestContext.Current.CancellationToken);

        result.Error!.MessageKey.ShouldBe(ExportMessageKeys.RollbackFileGone);
        File.Exists(Path.Combine(Target, "b.xml")).ShouldBeFalse();
        Directory.GetFiles(Target).ShouldBeEmpty();
    }

    [Fact]
    public async Task ALockedFileStopsTheRollbackAndEverythingWrittenBeforeItStays()
    {
        // Z-ATLAS reads the declaration file right now: the corrected invoice and the archive copy must not disappear from under it.
        Directory.CreateDirectory(Path.Combine(Target, "c.xml"));
        var store = new DeclarationFileStore("unused") { IsLocked = path => Path.GetFileName(path) == "b.xml" };

        var result = await store.SaveAllNewAsync(
            [new NewFile(Target, "MUSTER", "inv.pdf", [1]), new NewFile(Target, "MUSTER", "a.xml", [2]), new NewFile(Target, "MUSTER", "b.xml", [3]), new NewFile(Target, "MUSTER", "c.xml", [4])],
            TestContext.Current.CancellationToken);

        result.Error!.MessageKey.ShouldBe(ExportMessageKeys.RollbackFailed);
        result.Error.Arguments[0].ShouldBe($"{Path.Combine(Target, "inv.pdf")}; {Path.Combine(Target, "a.xml")}; {Path.Combine(Target, "b.xml")}");
        Directory.GetFiles(Target).Select(Path.GetFileName).Order().ShouldBe(["a.xml", "b.xml", "inv.pdf"]);
    }

    // The share renames the file and the connection breaks before the answer arrives: the move fails although the file has its name.
    private static Action<string, string> RenamedButReportedAsFailed(string name, Action<string>? afterwards = null) => (from, to) =>
    {
        File.Move(from, to);
        if (Path.GetFileName(to) == name)
        {
            afterwards?.Invoke(to);
            throw new IOException("The network name is no longer available.");
        }
    };

    [Fact]
    public async Task AFileThatGotItsNameAlthoughTheMoveFailedIsTakenBackWithTheOthers()
    {
        Directory.CreateDirectory(Target);
        var store = new DeclarationFileStore("unused") { Move = RenamedButReportedAsFailed("a.xml") };

        var result = await store.SaveAllNewAsync(
            [new NewFile(Target, "MUSTER", "inv.pdf", [1]), new NewFile(Target, "MUSTER", "a.xml", [2], PickedUp: true)], TestContext.Current.CancellationToken);

        result.Error!.MessageKey.ShouldBe(ExportMessageKeys.WriteFailed);
        Directory.GetFiles(Target).ShouldBeEmpty();
    }

    [Fact]
    public async Task ADeclarationFileThatMayHaveGotItsNameAndIsNotThereCountsAsPickedUp()
    {
        Directory.CreateDirectory(Target);
        // Z-ATLAS takes the file before anybody can look: nothing may be reported as "not published", and the invoice stays.
        var store = new DeclarationFileStore("unused") { Move = RenamedButReportedAsFailed("a.xml", File.Delete) };

        var result = await store.SaveAllNewAsync(
            [new NewFile(Target, "MUSTER", "inv.pdf", [1]), new NewFile(Target, "MUSTER", "a.xml", [2], PickedUp: true)], TestContext.Current.CancellationToken);

        result.Error!.MessageKey.ShouldBe(ExportMessageKeys.RollbackFileGone);
        result.Error.Arguments.ShouldBe([Path.Combine(Target, "a.xml"), Path.Combine(Target, "inv.pdf")]);
        Directory.GetFiles(Target).Select(Path.GetFileName).ShouldBe(["inv.pdf"]);
    }

    [Fact]
    public async Task AForeignFileUnderTheNameIsNeverTakenBack()
    {
        Directory.CreateDirectory(Target);
        var store = new DeclarationFileStore("unused") { Move = RenamedButReportedAsFailed("a.xml", path => File.WriteAllBytes(path, [7, 7])) };

        var result = await store.SaveAllNewAsync([new NewFile(Target, "MUSTER", "a.xml", [2], PickedUp: true)], TestContext.Current.CancellationToken);

        result.Error!.MessageKey.ShouldBe(ExportMessageKeys.RollbackFileGone);
        File.ReadAllBytes(Path.Combine(Target, "a.xml")).ShouldBe([7, 7]);
    }

    [Fact]
    public void ProbeSeparatesAFileThatIsThereFromOneThatIsNotAndFromAFolderThatCannotBeReached()
    {
        Directory.CreateDirectory(Target);
        File.WriteAllBytes(Path.Combine(Target, "a.xml"), [1]);

        _store.Probe(Target, "MUSTER", "a.xml").ShouldBe(FilePresence.Present);
        _store.Probe(Target, "MUSTER", "b.xml").ShouldBe(FilePresence.Absent);

        // A folder that is not there (a share that is offline looks the same): nothing is known about the file.
        _store.Probe(Path.Combine(_folder.Path, "offline"), "MUSTER", "a.xml").ShouldBe(FilePresence.Unknown);
        _store.Probe("relative", "MUSTER", "a.xml").ShouldBe(FilePresence.Unknown);
    }

    [Fact]
    public void ResolveFolderGivesTheFullPathWithThePlaceholdersReplaced()
    {
        var store = new DeclarationFileStore(_folder.Path);

        store.ResolveFolder(Path.Combine("%DOCUMENTS%", "x", "%TENANT%"), "MUSTER")
            .ShouldBe(Path.Combine(_folder.Path, "x", "MUSTER"));
        store.ResolveFolder("relative", "MUSTER").ShouldBeNull();
    }

    [Fact]
    public async Task SavedPathsFollowTheOrderOfTheList()
    {
        var result = await _store.SaveAllNewAsync(
            [new NewFile(Target, "MUSTER", "b.pdf", [1]), new NewFile(Target, "MUSTER", "a.xml", [2])], TestContext.Current.CancellationToken);

        result.Value.Select(Path.GetFileName).ShouldBe(["b.pdf", "a.xml"]);
    }
}
