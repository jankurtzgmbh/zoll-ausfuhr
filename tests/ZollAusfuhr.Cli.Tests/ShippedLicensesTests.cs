using Shouldly;
using Xunit;

namespace ZollAusfuhr.Cli.Tests;

/// <summary>The licence texts that the Apache and OFL licences ask to be passed on must be in the output that is shipped.</summary>
public sealed class ShippedLicensesTests
{
    [Theory]
    [InlineData("LICENSE.txt", "Apache License")]
    [InlineData("NOTICE.txt", "Jan Kurtz GmbH")]
    [InlineData("PdfPig-LICENSE.txt", "Apache License")]
    [InlineData("NotoSans-OFL.txt", "SIL OPEN FONT LICENSE")]
    [InlineData("MIT-LICENSES.txt", "Permission is hereby granted")]
    [InlineData("MIT-LICENSES.txt", "Copyright (c) Microsoft Corporation")]
    [InlineData("THIRD-PARTY-NOTICES.md", "PdfPig")]
    public async Task TheLicenceTextIsInTheOutputFolder(string file, string expected)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "licenses", file);

        File.Exists(path).ShouldBeTrue($"licenses/{file} is missing from the build output");
        (await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).ShouldContain(expected, Case.Insensitive);
    }
}
