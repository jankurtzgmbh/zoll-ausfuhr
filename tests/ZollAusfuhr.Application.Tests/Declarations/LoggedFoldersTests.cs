using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Tests.Declarations;

public sealed class LoggedFoldersTests
{
    private static readonly StorageSettings Storage = new() { DeclarationsFolder = @"\\server\zoll\in", InvoicesFolder = @"D:\Zoll\HR" };

    [Theory]
    [InlineData(@"\\server\zoll\in", true)]
    [InlineData(@"\\SERVER\old\in", true)]
    [InlineData(@"C:\Zoll\old", true)]
    [InlineData("%DOCUMENTS%\\Zoll", true)]
    [InlineData(@"\\other\zoll\in", false)]
    [InlineData("//other/zoll/in", false)]
    [InlineData(@"\\?\UNC\other\zoll", false)]
    [InlineData(@"\\.\pipe\x", false)]
    public void OnlyDrivesAndServersOfTheSettingsAreLookedAt(string folder, bool allowed) =>
        LoggedFolders.MayLookIn(folder, Storage).ShouldBe(allowed);
}
