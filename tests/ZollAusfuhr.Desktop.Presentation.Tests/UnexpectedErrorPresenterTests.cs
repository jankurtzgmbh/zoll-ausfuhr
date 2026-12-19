using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Errors;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class UnexpectedErrorPresenterTests
{
    [Fact]
    public void ErrorOnTheUserInterfaceThreadOffersToContinue()
    {
        var content = UnexpectedErrorPresenter.Describe(new InvalidOperationException("boom"), canContinue: true);

        content.ContinueButton.ShouldBe("Weiterarbeiten");
        content.ExitButton.ShouldBe("Programm beenden");
        content.Text.ShouldContain("weiterarbeiten");
    }

    [Fact]
    public void FatalErrorOnlyOffersToEnd()
    {
        var content = UnexpectedErrorPresenter.Describe(new InvalidOperationException("boom"), canContinue: false);

        content.ContinueButton.ShouldBeNull();
        content.Text.ShouldContain("beendet");
    }

    [Fact]
    public void TechnicalDetailsStayOutOfTheMessage()
    {
        var content = UnexpectedErrorPresenter.Describe(new InvalidOperationException("Object reference not set"), canContinue: true);

        content.Heading.ShouldNotContain("Exception");
        content.Text.ShouldNotContain("Object reference");
        content.Details.ShouldContain("InvalidOperationException");
        content.Details.ShouldContain("Object reference not set");
    }

    [Fact]
    public void ButtonsAreNamedVerbsNotYesOrNo()
    {
        var content = UnexpectedErrorPresenter.Describe(new InvalidOperationException(), canContinue: true);

        new[] { content.ContinueButton, content.ExitButton }.ShouldAllBe(b => b != "Ja" && b != "Nein" && b != "Yes" && b != "No");
    }
}
