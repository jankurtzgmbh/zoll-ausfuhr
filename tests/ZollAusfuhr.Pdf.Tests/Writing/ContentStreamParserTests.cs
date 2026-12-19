using System.Text;
using Shouldly;
using UglyToad.PdfPig.Tokens;
using Xunit;
using ZollAusfuhr.Pdf.Writing;

namespace ZollAusfuhr.Pdf.Tests.Writing;

public sealed class ContentStreamParserTests
{
    [Fact]
    public void OperationsCoverTheStreamWithoutGaps()
    {
        const string stream = "q 1 0 0 1 5 5 cm\nBT/F1 9 Tf(a)Tj[(b)2(c)]TJ ET %comment\nQ";
        var content = Encoding.Latin1.GetBytes(stream);

        var operations = ContentStreamParser.Parse(content);

        operations.Select(operation => operation.Operator).ShouldBe(["q", "cm", "BT", "Tf", "Tj", "TJ", "ET", "Q"]);
        operations[0].Start.ShouldBe(0);
        operations.Zip(operations.Skip(1)).ShouldAllBe(pair => pair.First.End == pair.Second.Start);
        operations[^1].End.ShouldBe(content.Length);
        stream[operations[4].Start..operations[4].End].ShouldBe("(a)Tj");
        operations[3].Operands.OfType<NameToken>().Single().Data.ShouldBe("F1");
    }

    [Fact]
    public void AnInlineImageIsOneOperation()
    {
        const string stream = "q BI /W 2 /H 1 /BPC 8 /CS /G ID \u00ffx EI Q";

        var operations = ContentStreamParser.Parse(Encoding.Latin1.GetBytes(stream));

        operations.Select(operation => operation.Operator).ShouldBe(["q", "BI", "Q"]);
        stream[operations[1].Start..operations[1].End].ShouldBe(" BI /W 2 /H 1 /BPC 8 /CS /G ID \u00ffx EI");
    }
}
