using Shouldly;
using Xunit;

namespace ZollAusfuhr.Cli.Tests;

public sealed class AssemblyTests
{
    [Fact]
    public void AssemblyIsNamedAfterItsProject()
    {
        ZollAusfuhr.Cli.AssemblyReference.Assembly.GetName().Name.ShouldBe("ZollAusfuhr.Cli");
    }
}
