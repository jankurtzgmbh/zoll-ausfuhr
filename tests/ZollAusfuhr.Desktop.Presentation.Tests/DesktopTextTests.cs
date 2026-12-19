using System.Collections;
using System.Globalization;
using System.Resources;
using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Resources;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class DesktopTextTests
{
    [Fact]
    public void EveryTextIsFilled()
    {
        var resources = new ResourceManager("ZollAusfuhr.Desktop.Presentation.Resources.DesktopText", typeof(DesktopText).Assembly);
        var set = resources.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: true);

        set.ShouldNotBeNull();
        var entries = set.Cast<DictionaryEntry>().ToList();
        entries.ShouldNotBeEmpty();
        entries.ShouldAllBe(e => !string.IsNullOrWhiteSpace(e.Value as string));
    }

    [Fact]
    public void MissingKeyIsAProgrammingError()
    {
        Should.Throw<InvalidOperationException>(() => DesktopText.Get("Does_Not_Exist"));
    }
}
