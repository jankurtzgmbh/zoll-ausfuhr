using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Storage.Json.Tests;

public sealed class JsonSettingsAuditLogTests : IDisposable
{
    private static readonly TenantId Muster = TenantId.TryCreate("MUSTER").Value;
    private readonly TempFolder _folder = TempFolder.WithSamples();

    public void Dispose() => _folder.Dispose();

    private string AuditFile => Path.Combine(_folder.Path, "tenants", "MUSTER", "data", "settings-audit.jsonl");

    private static SettingsAuditEntry Entry(SettingsChangeKind kind, string? old, string? @new) => new(
        new DateTimeOffset(2027, 1, 5, 10, 0, 0, TimeSpan.FromHours(1)), "mustermann", "PC-1", "0.3.0", 2,
        new SettingsChange(kind, "goodsLocations", "Hauptlager", "street", old, @new));

    private JsonSettingsAuditLog Audit() => new(Stores.Options(_folder));

    [Fact]
    public async Task EveryChangeIsOneLineAndLaterChangesAreAppended()
    {
        (await Audit().AppendAsync(Muster, [Entry(SettingsChangeKind.Changed, "Weg 1", "Weg 2"), Entry(SettingsChangeKind.Added, null, "Weg 3")], TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();
        (await Audit().AppendAsync(Muster, [Entry(SettingsChangeKind.Removed, "Weg 3", null)], TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();

        (await File.ReadAllLinesAsync(AuditFile, TestContext.Current.CancellationToken)).ShouldBe(
        [
            """{"timestamp":"2027-01-05T10:00:00.0000000+01:00","user":"mustermann","machine":"PC-1","applicationVersion":"0.3.0","revision":2,"action":"changed","entry":"Hauptlager","field":"goodsLocations.street","old":"Weg 1","new":"Weg 2"}""",
            """{"timestamp":"2027-01-05T10:00:00.0000000+01:00","user":"mustermann","machine":"PC-1","applicationVersion":"0.3.0","revision":2,"action":"added","entry":"Hauptlager","field":"goodsLocations.street","new":"Weg 3"}""",
            """{"timestamp":"2027-01-05T10:00:00.0000000+01:00","user":"mustermann","machine":"PC-1","applicationVersion":"0.3.0","revision":2,"action":"removed","entry":"Hauptlager","field":"goodsLocations.street","old":"Weg 3"}""",
        ]);
    }

    [Fact]
    public async Task ALineWithoutItsBreakIsNotContinued()
    {
        _folder.Write("tenants/MUSTER/data/settings-audit.jsonl", "{\"abgebrochen\"");

        await Audit().AppendAsync(Muster, [Entry(SettingsChangeKind.Changed, "a", "b")], TestContext.Current.CancellationToken);

        var lines = await File.ReadAllLinesAsync(AuditFile, TestContext.Current.CancellationToken);
        lines.Length.ShouldBe(2);
        lines[0].ShouldBe("{\"abgebrochen\"");
    }

    [Fact]
    public async Task AFileThatIsHeldByAnotherProgramIsAnError()
    {
        _folder.Write("tenants/MUSTER/data/settings-audit.jsonl", string.Empty);
        await using var other = new FileStream(AuditFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        (await Audit().CheckWritableAsync(Muster, TestContext.Current.CancellationToken)).Error!.Kind.ShouldBe(ErrorKind.StorageFailure);
    }

    [Fact]
    public async Task TheCheckWritesNothing()
    {
        (await Audit().CheckWritableAsync(Muster, TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();

        new FileInfo(AuditFile).Length.ShouldBe(0);
    }
}
