using Shouldly;
using Xunit;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class AssemblyTests
{
    [Fact]
    public void AssemblyIsNamedAfterItsProject()
    {
        ZollAusfuhr.Desktop.AssemblyReference.Assembly.GetName().Name.ShouldBe("ZollAusfuhr.Desktop");
    }
}
