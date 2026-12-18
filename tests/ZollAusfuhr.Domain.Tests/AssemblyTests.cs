using Shouldly;
using Xunit;

namespace ZollAusfuhr.Domain.Tests;

public sealed class AssemblyTests
{
    [Fact]
    public void AssemblyIsNamedAfterItsProject()
    {
        ZollAusfuhr.Domain.AssemblyReference.Assembly.GetName().Name.ShouldBe("ZollAusfuhr.Domain");
    }
}
