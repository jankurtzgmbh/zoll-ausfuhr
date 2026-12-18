using Shouldly;
using Xunit;

namespace ZollAusfuhr.Storage.Json.Tests;

public sealed class AssemblyTests
{
    [Fact]
    public void AssemblyIsNamedAfterItsProject()
    {
        ZollAusfuhr.Storage.Json.AssemblyReference.Assembly.GetName().Name.ShouldBe("ZollAusfuhr.Storage.Json");
    }
}
