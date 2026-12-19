using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Tenants;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class TenantSwitchPresenterTests
{
    [Fact]
    public void WithoutOpenDocumentsNothingIsAskedBecauseNothingIsLost()
    {
        TenantSwitchPresenter.Confirmation(0).ShouldBeNull();
    }

    [Fact]
    public void OneDocumentIsNamedInTheSingular()
    {
        var content = TenantSwitchPresenter.Confirmation(1)!;

        content.Heading.ShouldBe("Mandant wechseln?");
        content.Text.ShouldStartWith("Die Liste mit 1 Dokument wird geleert");
    }

    [Fact]
    public void SeveralDocumentsAreCounted()
    {
        TenantSwitchPresenter.Confirmation(12)!.Text.ShouldStartWith("Die Liste mit 12 Dokumenten wird geleert");
    }

    [Fact]
    public void ButtonsNameTheirVerbInsteadOfYesAndNo()
    {
        var content = TenantSwitchPresenter.Confirmation(3)!;

        content.ConfirmButton.ShouldBe("Mandant wechseln");
        content.CancelButton.ShouldBe("Abbrechen");
    }
}
