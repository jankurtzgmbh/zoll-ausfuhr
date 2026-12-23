using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Tests.Declarations;

public sealed class LoggedFoldersTests
{
    private static readonly StorageSettings Storage = new() { DeclarationsFolder = @"\\server\zoll\in", InvoicesFolder = @"D:\Zoll\HR", FormerServers = ["old"] };

    [Theory]
    [InlineData(@"\\server\zoll\in", null)]
    [InlineData(@"\\SERVER\old\in", null)]
    [InlineData(@"\\OLD\zoll\in", null)]
    [InlineData(@"C:\Zoll\old", null)]
    [InlineData("%DOCUMENTS%\\Zoll", null)]
    [InlineData(@"\\other\zoll\in", "other")]
    [InlineData(@"\\old.example.com\zoll\in", "old.example.com")]
    [InlineData("//other/zoll/in", "other")]
    [InlineData(@"\\?\UNC\other\zoll", "?")]
    [InlineData(@"\\.\pipe\x", ".")]
    public void OnlyDrivesAndServersOfTheSettingsAreLookedAt(string folder, string? foreign) =>
        LoggedFolders.ForeignServer(folder, Storage).ShouldBe(foreign);

    // A device path in the settings names no server: it must not open every server behind such a path.
    [Fact]
    public void ADevicePathInTheSettingsAllowsNoOther()
    {
        var storage = Storage with { DeclarationsFolder = @"\\?\UNC\server\zoll", FormerServers = ["?"] };

        LoggedFolders.ForeignServer(@"\\?\UNC\other\zoll", storage).ShouldBe("?");
        LoggedFolders.KeepServers(storage with { FormerServers = [] }, new StorageSettings()).FormerServers.ShouldBeEmpty();
    }

    [Fact]
    public void AServerThatNoFolderIsOnAnyMoreIsKept()
    {
        var renamed = LoggedFolders.KeepServers(Storage, Storage with { DeclarationsFolder = @"\\server.example.com\zoll\in" });
        renamed.FormerServers.ShouldBe(["old", "server"]);

        var drive = LoggedFolders.KeepServers(renamed, renamed with { DeclarationsFolder = @"Z:\in" });
        drive.FormerServers.ShouldBe(["old", "server", "server.example.com"]);

        // Back again: it is a server of today.
        LoggedFolders.KeepServers(drive, drive with { DeclarationsFolder = @"\\Server\zoll\in" }).FormerServers.ShouldBe(["old", "server.example.com"]);
    }
}
