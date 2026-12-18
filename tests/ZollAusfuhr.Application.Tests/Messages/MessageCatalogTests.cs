using System.Reflection;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Tests.Messages;

public sealed class MessageCatalogTests
{
    private readonly MessageCatalog _catalog = new();

    public static TheoryData<string> AllMessageKeys()
    {
        var data = new TheoryData<string>();
        foreach (var key in IssueKeys().Concat(ConstantKeys(Domain.AssemblyReference.Assembly)).Concat(ConstantKeys(typeof(StorageMessageKeys))).Concat(ConstantKeys(typeof(DocumentMessageKeys))).Concat(ConstantKeys(typeof(ExtractionMessageKeys))).Concat(ConstantKeys(typeof(Application.Items.ItemMemoryMessageKeys))).Distinct())
        {
            data.Add(key);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllMessageKeys))]
    public void EveryMessageKeyHasAGermanText(string key)
    {
        _catalog.Contains(key).ShouldBeTrue(key);
    }

    [Fact]
    public void FormatsIssueWithArguments()
    {
        var issue = Domain.Tenants.TenantIssues.EoriInvalid.For("customsSoftware.eori", "D");

        _catalog.Format(issue).ShouldBe("Die EORI-Nummer „D“ ist ungültig.");
    }

    [Fact]
    public void FormatsErrorWithArguments()
    {
        var error = OperationError.Create(ErrorKind.TooLarge, StorageMessageKeys.TooLarge, "tenant.json", 1_048_576L);

        _catalog.Format(error).ShouldBe("„tenant.json“ ist größer als die zulässigen 1.048.576 Byte.");
    }

    [Fact]
    public void LiteralBracesInTemplatesSurviveFormatting()
    {
        var issue = Domain.Tenants.TenantIssues.PackagesTextInvalid.For("rules.packagesText", "Colli");

        _catalog.Format(issue).ShouldBe("Der Colli-Text „Colli“ muss den Platzhalter {0} für die Anzahl enthalten.");
    }

    [Fact]
    public void TypedArgumentsAreFormattedInGerman()
    {
        var issue = new IssueDefinition("PRES003", Severity.Warning, "Validation_PresentationDateFarAhead")
            .For("presentationDate", new DateOnly(2027, 1, 20), 10);

        _catalog.Format(issue).ShouldBe("Das Gestellungsdatum 20.01.2027 liegt mehr als 10 Arbeitstage in der Zukunft. Bitte prüfen Sie das Datum.");
    }

    [Fact]
    public void MissingArgumentsShowTheTemplateInsteadOfFailing()
    {
        _catalog.Format(OperationError.Create(ErrorKind.Invalid, "Value_EoriInvalid"))
            .ShouldBe("Die EORI-Nummer „{0}“ ist ungültig.");
    }

    [Fact]
    public void UnknownKeyIsShownAsIs()
    {
        _catalog.Contains("Nope").ShouldBeFalse();
        _catalog.Format(OperationError.Create(ErrorKind.Invalid, "Nope")).ShouldBe("Nope");
    }

    private static IEnumerable<string> IssueKeys() =>
        Domain.AssemblyReference.Assembly.GetTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f.FieldType == typeof(IssueDefinition))
            .Select(f => ((IssueDefinition)f.GetValue(null)!).MessageKey);

    private static IEnumerable<string> ConstantKeys(Assembly assembly) =>
        assembly.GetTypes().SelectMany(ConstantKeys);

    private static IEnumerable<string> ConstantKeys(Type type) =>
        type.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string) && (f.Name.EndsWith("MessageKey", StringComparison.Ordinal) || type == typeof(StorageMessageKeys) || type == typeof(DocumentMessageKeys) || type == typeof(ExtractionMessageKeys) || type == typeof(Application.Items.ItemMemoryMessageKeys)))
            .Select(f => (string)f.GetRawConstantValue()!);
}
