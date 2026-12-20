using Shouldly;
using Xunit;

namespace ZollAusfuhr.Desktop.Tests;

/// <summary>Every library in the output folder of the desktop application has a licence text that ships with it; a new library fails here until one is assigned.</summary>
public sealed class ShippedLibrariesTests
{
    // Name of the library (prefix) -> the licence file in "licenses" and a phrase that proves it holds the right text.
    private static readonly (string Prefix, string File, string Phrase)[] Assigned =
    [
        ("ZollAusfuhr.", "LICENSE.txt", "Apache License"),
        ("Microsoft.Extensions.", "MIT-LICENSES.txt", ".NET Foundation"),
        ("System.CommandLine", "MIT-LICENSES.txt", ".NET Foundation"),
        ("UglyToad.PdfPig", "PdfPig-LICENSE.txt", "Apache License"),
        ("WinRT.Runtime", "MIT-LICENSES.txt", "Copyright (c) Microsoft Corporation"),
        ("Microsoft.Windows.SDK.NET", "THIRD-PARTY-NOTICES.md", "Microsoft.Windows.SDK.NET.dll"),
    ];

    [Fact]
    public async Task EveryLibraryOfTheOutputHasItsLicenceText()
    {
        var libraries = Directory.EnumerateFiles(AppContext.BaseDirectory, "*.dll").Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList();
        libraries.ShouldNotBeEmpty();

        var unassigned = new List<string>();
        foreach (var library in libraries)
        {
            var rule = Assigned.FirstOrDefault(entry => library!.StartsWith(entry.Prefix, StringComparison.OrdinalIgnoreCase));
            if (rule.Prefix is null)
            {
                unassigned.Add(library!);
                continue;
            }

            var path = Path.Combine(AppContext.BaseDirectory, "licenses", rule.File);
            File.Exists(path).ShouldBeTrue($"licenses/{rule.File} for {library} is missing");
            (await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).ShouldContain(rule.Phrase, Case.Insensitive, $"licenses/{rule.File} has no text for {library}");
        }

        unassigned.ShouldBeEmpty("These libraries have no licence assigned: add the text to the licences folder and a line to this test.");
    }
}
