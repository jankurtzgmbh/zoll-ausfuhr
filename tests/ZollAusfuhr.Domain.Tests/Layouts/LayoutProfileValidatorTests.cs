using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Layouts;

namespace ZollAusfuhr.Domain.Tests.Layouts;

public sealed class LayoutProfileValidatorTests
{
    private const string Row =
        @"^(?<position>\S+)\s+(?<itemNumber>\S+)\s+(?<description>.*?)\s+(?<unitPrice>[\d.,]+)\s+(?<quantity>[\d.,]+)\s+(?<total>[\d.,]+)$";

    private static readonly LayoutProfile Valid = new(LayoutProfileId.TryCreate("test").Value)
    {
        DisplayName = "Testlayout",
        Fingerprint = ["Handelsrechnung"],
        InvoiceStartPattern = @"^Handelsrechnung\s",
        HeaderFields =
        [
            new HeaderFieldRule(HeaderField.InvoiceNumber, @"^Handelsrechnung\s+(?<value>\S+)"),
            new HeaderFieldRule(HeaderField.InvoiceDate, @"Datum:\s*(?<value>\S+)"),
        ],
        Addresses = new AddressRules
        {
            HeadingPattern = "Importeur",
            DeliveryColumnText = "Lieferadresse",
            CountryLinePattern = @"^(?<country>[A-Z]{2})\s*-",
        },
        ItemTable = new ItemTableRules
        {
            StartPattern = @"^Pos\.",
            EndPattern = "^Frankatur",
            RowPattern = Row,
            WeightPattern = @"(?<net>[\d.]+) kg\s+(?<gross>[\d.]+) kg$",
            PreferentialMark = "EU",
            NonPreferentialMark = "NU",
        },
        Statement = new StatementRules { StartPattern = "^Der Ausf" },
        IgnorePatterns = [@"^Page \d+"],
    };

    [Fact]
    public void CompleteProfileHasNoIssues()
    {
        LayoutProfileValidator.Validate(Valid).ShouldBeEmpty();
    }

    [Fact]
    public void EmptyProfileReportsEveryMissingPart()
    {
        var issues = LayoutProfileValidator.Validate(new LayoutProfile(Valid.Id));

        Codes(issues).ShouldBe(["LAY001", "LAY011", "LAY002", "LAY007", "LAY002", "LAY002", "LAY002", "LAY002", "LAY002"]);
        issues.Where(issue => issue.Code == "LAY002").Select(issue => issue.Field).ShouldBe(
        [
            "invoiceStartPattern",
            "addresses.headingPattern",
            "addresses.countryLinePattern",
            "itemTable.startPattern",
            "itemTable.endPattern",
            "itemTable.rowPattern",
        ]);
        issues.Single(issue => issue.Code == "LAY011").Severity.ShouldBe(Severity.Warning);
    }

    [Fact]
    public void InvalidRegularExpressionIsReportedWithItsField()
    {
        var issue = Single(Valid with { InvoiceStartPattern = "^(Handelsrechnung" });

        issue.Code.ShouldBe("LAY003");
        issue.Field.ShouldBe("invoiceStartPattern");
    }

    [Fact]
    public void MissingNamedGroupsAreReportedOneByOne()
    {
        var profile = Valid with { ItemTable = Valid.ItemTable with { RowPattern = @"^(?<position>\S+)\s+(?<description>.*)$" } };

        var issues = LayoutProfileValidator.Validate(profile);

        Codes(issues).ShouldBe(["LAY004", "LAY004", "LAY004", "LAY004"]);
        issues.Select(issue => issue.Arguments[0]).ShouldBe(["itemNumber", "unitPrice", "quantity", "total"]);
        issues.ShouldAllBe(issue => issue.Field == "itemTable.rowPattern");
    }

    [Fact]
    public void SetHeadingPatternIsOptionalAndNeedsThePositionGroup()
    {
        LayoutProfileValidator.Validate(Valid with { ItemTable = Valid.ItemTable with { SetHeaderPattern = @"^(?<position>\d+)\s+\d{6}\b" } })
            .ShouldBeEmpty();

        var issue = Single(Valid with { ItemTable = Valid.ItemTable with { SetHeaderPattern = @"^(\d+)\s+\d{6}\b" } });

        issue.Code.ShouldBe("LAY004");
        issue.Field.ShouldBe("itemTable.setHeaderPattern");
        issue.Arguments.ShouldBe(["position"]);
    }

    [Fact]
    public void HeaderPatternNeedsTheValueGroup()
    {
        var profile = Valid with { HeaderFields = [new HeaderFieldRule(HeaderField.InvoiceNumber, @"^Handelsrechnung\s+(\S+)")] };

        var issue = Single(profile);

        issue.Code.ShouldBe("LAY004");
        issue.Field.ShouldBe("headerFields[0].pattern");
        issue.Arguments.ShouldBe(["value"]);
    }

    [Fact]
    public void PatternLongerThanTheLimitIsRejectedWithoutCompilingIt()
    {
        var issue = Single(Valid with { IgnorePatterns = [new string('a', 1001)] });

        issue.Code.ShouldBe("LAY005");
        issue.Field.ShouldBe("ignorePatterns[0]");
        issue.Arguments.ShouldBe([1000]);
    }

    [Theory]
    [InlineData(@"^(a+)+$")]
    [InlineData(@"^(\d+)*\s$")]
    public void PatternWithRunawayBacktrackingIsRejected(string pattern)
    {
        var issue = Single(Valid with { Statement = new StatementRules { StartPattern = pattern } });

        issue.Code.ShouldBe("LAY006");
        issue.Field.ShouldBe("statement.startPattern");
    }

    [Fact]
    public void RuleForTheInvoiceNumberIsRequired()
    {
        var issue = Single(Valid with { HeaderFields = [Valid.HeaderFields[1]] });

        issue.Code.ShouldBe("LAY007");
        issue.Field.ShouldBe("headerFields");
    }

    [Fact]
    public void HeaderFieldMayHaveOnlyOneRule()
    {
        var issue = Single(Valid with { HeaderFields = [.. Valid.HeaderFields, Valid.HeaderFields[1]] });

        issue.Code.ShouldBe("LAY008");
        issue.Field.ShouldBe("headerFields[2].field");
        issue.Arguments.ShouldBe(["InvoiceDate"]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void PositionsMustBePositiveNumbers(double value)
    {
        var profile = Valid with
        {
            ItemTable = Valid.ItemTable with { RowStartMaxLeft = value, OriginMinLeft = value, ContinuationMinIndent = value },
        };

        var issues = LayoutProfileValidator.Validate(profile);

        Codes(issues).ShouldBe(["LAY009", "LAY009", "LAY009"]);
        issues.Select(issue => issue.Field).ShouldBe(
            ["itemTable.rowStartMaxLeft", "itemTable.originMinLeft", "itemTable.continuationMinIndent"]);
    }

    [Fact]
    public void LineLimitsMustBePositive()
    {
        var profile = Valid with
        {
            Addresses = Valid.Addresses with { MaxLines = 0 },
            Statement = Valid.Statement with { MaxLines = -3 },
        };

        LayoutProfileValidator.Validate(profile).Select(issue => issue.Field).ShouldBe(["addresses.maxLines", "statement.maxLines"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("dd.MM")]
    [InlineData("'Datum'")]
    [InlineData("%")]
    public void DateFormatMustDescribeACompleteDate(string format)
    {
        var issue = Single(Valid with { DateFormat = format });

        issue.Code.ShouldBe("LAY010");
        issue.Field.ShouldBe("dateFormat");
    }

    [Theory]
    [InlineData("dd.MM.yyyy")]
    [InlineData("yyyy-MM-dd")]
    [InlineData("d/M/yyyy")]
    [InlineData("dd.MM.yy")]
    public void UsualDateFormatsAreAccepted(string format)
    {
        LayoutProfileValidator.Validate(Valid with { DateFormat = format }).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("EU", "")]
    [InlineData("", "NU")]
    [InlineData("EU", "EU")]
    public void PreferenceMarksMustBothBeSetAndDiffer(string preferential, string nonPreferential)
    {
        var profile = Valid with
        {
            ItemTable = Valid.ItemTable with { PreferentialMark = preferential, NonPreferentialMark = nonPreferential },
        };

        Single(profile).Code.ShouldBe("LAY012");
    }

    [Fact]
    public void LayoutWithoutPreferenceColumnNeedsNoMarks()
    {
        var profile = Valid with { ItemTable = Valid.ItemTable with { PreferentialMark = string.Empty, NonPreferentialMark = string.Empty } };

        LayoutProfileValidator.Validate(profile).ShouldBeEmpty();
    }

    [Fact]
    public void TextsMustNotContainControlCharacters()
    {
        var profile = Valid with
        {
            DisplayName = "Test\nlayout",
            Fingerprint = ["ok", "a\tb"],
            Addresses = Valid.Addresses with { DeliveryColumnText = "Liefer\u001badresse" },
        };

        var issues = LayoutProfileValidator.Validate(profile);

        Codes(issues).ShouldBe(["LAY013", "LAY013", "LAY013"]);
        issues.Select(issue => issue.Field).ShouldBe(["displayName", "fingerprint[1]", "addresses.deliveryColumnText"]);
    }

    [Theory]
    [InlineData("eur")]
    [InlineData("€")]
    [InlineData("EURO")]
    public void ADefaultCurrencyThatIsNoIsoCodeIsReported(string currency)
    {
        Single(Valid with { DefaultCurrency = currency }).Code.ShouldBe("LAY014");
    }

    [Fact]
    public void AnIsoDefaultCurrencyIsAccepted()
    {
        LayoutProfileValidator.Validate(Valid with { DefaultCurrency = "EUR" }).ShouldBeEmpty();
    }

    private static ValidationIssue Single(LayoutProfile profile) =>
        LayoutProfileValidator.Validate(profile).ShouldHaveSingleItem();

    private static IEnumerable<string> Codes(IEnumerable<ValidationIssue> issues) => issues.Select(issue => issue.Code);
}
