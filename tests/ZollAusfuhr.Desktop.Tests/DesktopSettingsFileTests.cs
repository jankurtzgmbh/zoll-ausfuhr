using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Settings;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class DesktopSettingsFileTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "za-desktop-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void MissingFileGivesTheDefaults()
    {
        new DesktopSettingsFile(Path.Combine(folder, "desktop.json")).Load().ShouldBe(new DesktopSettings());
    }

    [Fact]
    public void SavedSettingsAreReadBackAndTheFolderIsCreated()
    {
        var file = new DesktopSettingsFile(Path.Combine(folder, "Zoll-Ausfuhr", "desktop.json"));

        file.Save(new DesktopSettings { LastTenant = "MUSTER" });

        file.Load().LastTenant.ShouldBe("MUSTER");
        Directory.GetFiles(Path.Combine(folder, "Zoll-Ausfuhr")).Select(Path.GetFileName).ShouldBe(["desktop.json"]);
    }

    [Fact]
    public void SecondSaveReplacesTheFirst()
    {
        var file = new DesktopSettingsFile(Path.Combine(folder, "desktop.json"));

        file.Save(new DesktopSettings { LastTenant = "MUSTER" });
        file.Save(new DesktopSettings { LastTenant = "STERN" });

        file.Load().LastTenant.ShouldBe("STERN");
    }

    [Fact]
    public void DamagedFileGivesTheDefaults()
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "desktop.json");
        File.WriteAllText(path, "{ nicht json");

        new DesktopSettingsFile(path).Load().ShouldBe(new DesktopSettings());
    }

    [Fact]
    public void ASettingsFileThatCannotBeWrittenIsNotAnError()
    {
        // The "folder" of the file is a file: creating it fails, and the application goes on without remembering.
        Directory.CreateDirectory(folder);
        var blocker = Path.Combine(folder, "blocker");
        File.WriteAllText(blocker, "x");

        Should.NotThrow(() => new DesktopSettingsFile(Path.Combine(blocker, "desktop.json")).Save(new DesktopSettings { LastTenant = "MUSTER" }));
    }
}
