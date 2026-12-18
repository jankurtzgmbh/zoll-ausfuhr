using Shouldly;
using Xunit;

namespace ZollAusfuhr.Application.Tests;

public sealed class AssemblyTests
{
    [Fact]
    public void AssemblyIsNamedAfterItsProject()
    {
        ZollAusfuhr.Application.AssemblyReference.Assembly.GetName().Name.ShouldBe("ZollAusfuhr.Application");
    }
}
