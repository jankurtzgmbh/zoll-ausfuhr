using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Declarations;

namespace ZollAusfuhr.Application.Tests.Declarations;

public sealed class FileNamesTests
{
    [Theory]
    [InlineData("CON.pdf", "_CON.pdf")]
    [InlineData("nul.pdf", "_nul.pdf")]
    [InlineData("Com1_HR.pdf", "Com1_HR.pdf")]
    [InlineData("COM1.pdf", "_COM1.pdf")]
    [InlineData("R-123_HR.pdf", "R-123_HR.pdf")]
    public void DeviceNamesGetAnUnderscore(string name, string expected) => FileNames.AvoidDeviceName(name).ShouldBe(expected);

    [Fact]
    public void ForbiddenCharactersAreReplaced() => FileNames.Safe("A/B:C*D?\"E<F>G|H\u0001").ShouldBe("A_B_C_D__E_F_G_H_");

    [Theory]
    [InlineData("a.xml", true)]
    [InlineData("E_EXP_DAT_R-1_20261124103544.xml", true)]
    [InlineData("", false)]
    [InlineData("CON", false)]
    [InlineData("a.", false)]
    [InlineData("a ", false)]
    [InlineData("a:b", false)]
    public void UsableNames(string name, bool expected) => FileNames.IsUsable(name).ShouldBe(expected);
}
