using Shouldly;
using Xunit;

namespace ZollAusfuhr.Pdf.Tests;

public sealed class AssemblyTests
{
    [Fact]
    public void AssemblyIsNamedAfterItsProject()
    {
        ZollAusfuhr.Pdf.AssemblyReference.Assembly.GetName().Name.ShouldBe("ZollAusfuhr.Pdf");
    }
}
