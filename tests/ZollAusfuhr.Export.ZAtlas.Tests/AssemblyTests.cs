using Shouldly;
using Xunit;

namespace ZollAusfuhr.Export.ZAtlas.Tests;

public sealed class AssemblyTests
{
    [Fact]
    public void AssemblyIsNamedAfterItsProject()
    {
        ZollAusfuhr.Export.ZAtlas.AssemblyReference.Assembly.GetName().Name.ShouldBe("ZollAusfuhr.Export.ZAtlas");
    }
}
