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
}
