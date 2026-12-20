using Shouldly;
using Xunit;

namespace ZollAusfuhr.Desktop.Tests;

/// <summary>
/// Every library that the desktop application needs (its references, followed transitively, that lie next to the program and not in the .NET runtime)
/// has a licence text that ships with it; a new library fails here until one is assigned. The test output folder also holds test libraries, which do not ship.
/// </summary>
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
        var libraries = Shipped().Select(name => name + ".dll").Order(StringComparer.Ordinal).ToList();
        libraries.ShouldContain("WinRT.Runtime.dll");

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

    private static HashSet<string> Shipped()
    {
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<System.Reflection.Assembly>();
        queue.Enqueue(ZollAusfuhr.Desktop.AssemblyReference.Assembly);
        while (queue.Count > 0)
        {
            var assembly = queue.Dequeue();
            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                var name = reference.Name;
                if (name is null || found.Contains(name) || !File.Exists(Path.Combine(AppContext.BaseDirectory, name + ".dll")))
                {
                    continue;
                }

                found.Add(name);
                queue.Enqueue(System.Reflection.Assembly.Load(reference));
            }
        }

        return found;
    }
}
