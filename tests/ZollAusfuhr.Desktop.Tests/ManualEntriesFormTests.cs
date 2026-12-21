using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class ManualEntriesFormTests
{
    private static DocumentCheck Check(bool manyInvoices = false) => new()
    {
        Hints = new ManualEntryHints
        {
            GoodsLocations = ["Lager Nord", "Lager Süd"],
            PackagesMissing = true,
            ExitCustomsOfficeMissing = true,
            Invoices =
            [
                new InvoiceHints("1001", "CH", "Der Ausführer erklärt …", [new ItemHints("1", "Schraube", true), new ItemHints("2", "Mutter", false)]),
                .. manyInvoices ? [new InvoiceHints("1002", "CH", null, [])] : Array.Empty<InvoiceHints>(),
            ],
        },
    };

    private static ManualEntriesForm Show(DocumentCheck check, ManualInput? given = null) => ControlTree.ShowInvisibly(
        new ManualEntriesForm(ManualEntriesPresenter.Layout("a.pdf", check, given ?? ManualInput.None)));

    [Fact]
    public void EveryControlHasAnAccessibleNameAndTheTitleNamesTheFile()
    {
        Sta.Run(() =>
        {
            using var form = Show(Check(manyInvoices: true));

            form.Text.ShouldBe("Angaben ergänzen – a.pdf");
            ControlTree.All(form).Where(c => string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.Name).ShouldBeEmpty();
        });
    }

    [Fact]
    public void TheCursorStartsAtTheFirstValueTheCheckLacksAndTheMissingOnesAreSaidInWords()
    {
        Sta.Run(() =>
        {
            using var form = Show(Check());
            System.Windows.Forms.Application.DoEvents();

            form.ActiveControl.ShouldBe(ControlTree.Find<TextBox>(form, "entryPackages"));
            ControlTree.All(form).OfType<Label>().Select(label => label.Text).ShouldContain(label => label.StartsWith("✖ fehlt", StringComparison.Ordinal));
            form.AcceptButton.ShouldBe(ControlTree.Find<Button>(form, "applyEntries"));
            form.CancelButton.ShouldBe(ControlTree.Find<Button>(form, "cancelEntries"));
        });
    }

    [Fact]
    public void RowsAreOfferedOnlyForWhatCanBeGiven()
    {
        Sta.Run(() =>
        {
            using var form = Show(Check(manyInvoices: true));

            ControlTree.All(form).OfType<TextBox>().Select(box => box.Name).Where(name => name.StartsWith("entryStatement", StringComparison.Ordinal)).ShouldBe(["entryStatement0", "entryStatement1"]);
            ControlTree.All(form).OfType<TextBox>().Select(box => box.Name).Where(name => name.StartsWith("entryNetMass", StringComparison.Ordinal)).ShouldBe(["entryNetMass0"]);
            ControlTree.Find<ComboBox>(form, "entryLocation").Items.Cast<string>().ShouldBe(["Standard des Mandanten", "Lager Nord", "Lager Süd"]);
        });
    }

    [Fact]
    public void ValidEntriesAreTheResultAndNothingElse()
    {
        Sta.Run(() =>
        {
            using var form = Show(Check());
            ControlTree.Find<TextBox>(form, "entryPackages").Text = "3";
            ControlTree.Find<TextBox>(form, "entryLoadCarriers").Text = "0";
            ControlTree.Find<TextBox>(form, "entryExitOffice").Text = "de004055";
            ControlTree.Find<TextBox>(form, "entryNetMass0").Text = "3,5";
            ControlTree.Find<ComboBox>(form, "entryLocation").SelectedIndex = 2;
            ControlTree.Find<CheckBox>(form, "entryRepacked").Checked = true;

            form.TryApply().ShouldBeTrue();

            var result = form.Result.ShouldNotBeNull();
            (result.Packages, result.LoadCarriers, result.ExitCustomsOffice, result.GoodsLocation, result.Repacked).ShouldBe((3, 0, "DE004055", "Lager Süd", true));
            result.NetMasses.ShouldHaveSingleItem().Kilograms.ShouldBe(3.5m);
        });
    }

    [Fact]
    public void AWrongValueShowsItsProblemWithSymbolAndWordAndKeepsTheDialogOpen()
    {
        Sta.Run(() =>
        {
            using var form = Show(Check());
            ControlTree.Find<TextBox>(form, "entryPackages").Text = "abc";
            ControlTree.Find<Label>(form, "side_Packages0").Text.ShouldStartWith("✖ fehlt");

            form.TryApply().ShouldBeFalse();

            form.Result.ShouldBeNull();
            var problem = ControlTree.Find<Label>(form, "problem_Packages0");
            problem.Visible.ShouldBeTrue();
            problem.Text.ShouldBe("✖ Colli: bitte eine ganze Zahl ab 1 eingeben.");
            ControlTree.Find<Label>(form, "side_Packages0").Text.ShouldNotContain("fehlt");
            form.ActiveControl.ShouldBe(ControlTree.Find<TextBox>(form, "entryPackages"));

            ControlTree.Find<TextBox>(form, "entryPackages").Text = "2";
            form.TryApply().ShouldBeTrue();
            problem.Visible.ShouldBeFalse();
        });
    }

    [Fact]
    public void WhatWasGivenBeforeStandsInTheFieldsAgain()
    {
        Sta.Run(() =>
        {
            using var form = Show(Check(), new ManualInput { Packages = 7, Freight = 12.5m, PreferenceStatements = [new PreferenceStatementEntry("1001", "Eigener Text")] });

            ControlTree.Find<TextBox>(form, "entryPackages").Text.ShouldBe("7");
            ControlTree.Find<TextBox>(form, "entryFreight").Text.ShouldBe("12,5");
            ControlTree.Find<TextBox>(form, "entryStatement0").Text.ShouldBe("Eigener Text");
        });
    }

    [Fact]
    public void SeveralDeclarationsAreAskedForPerInvoiceAndTheGeneralFieldsAreNotShown()
    {
        Sta.Run(() =>
        {
            var check = new DocumentCheck
            {
                Hints = new ManualEntryHints
                {
                    DeclarationPerInvoice = true,
                    PackagesMissing = true,
                    Invoices = [new InvoiceHints("1001", "CH", null, []) { PackagesMissing = true }, new InvoiceHints("1002", "CH", null, [])],
                },
            };
            using var form = Show(check);

            var names = ControlTree.All(form).OfType<TextBox>().Where(box => box.Parent is not null).Select(box => box.Name).ToList();
            names.ShouldNotContain("entryPackages");
            names.ShouldNotContain("entryFreight");
            names.ShouldContain("entryDeclarationPackages0");
            names.ShouldContain("entryDeclarationLoadCarriers1");
            names.ShouldContain("entryDeclarationFreight1");
            System.Windows.Forms.Application.DoEvents();
            form.ActiveControl.ShouldBe(ControlTree.Find<TextBox>(form, "entryDeclarationPackages0"));
            ControlTree.Find<TextBox>(form, "entryDeclarationPackages0").Text = "3";
            ControlTree.Find<TextBox>(form, "entryDeclarationLoadCarriers1").Text = "2";

            form.TryApply().ShouldBeTrue();

            form.Result.ShouldNotBeNull().PerInvoice.ShouldBe([new InvoiceEntry("1001", Packages: 3), new InvoiceEntry("1002", LoadCarriers: 2)]);
            ControlTree.All(form).Where(c => string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.Name).ShouldBeEmpty();
        });
    }
}
