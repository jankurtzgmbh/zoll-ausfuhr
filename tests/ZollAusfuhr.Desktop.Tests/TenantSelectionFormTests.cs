using System.Reflection;
using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Tenants;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class TenantSelectionFormTests
{
    [Fact]
    public void FormIsBuiltFromTilesAndEveryControlHasAnAccessibleName()
    {
        Sta.Run(() =>
        {
            using var form = new TenantSelectionForm(State(Tile("MUSTER", "Muster Möbel GmbH"), Tile("STERN", "Stern", logo: TestLogos.Png(300, 80))));
            form.CreateControl();
            form.PerformLayout();

            ControlTree.All(form).OfType<TenantTile>().Select(t => t.TenantId).ShouldBe(["MUSTER", "STERN"]);
            // Every tile has a size of its own: a control without one is invisible in a flow layout.
            ControlTree.All(form).OfType<TenantTile>().ShouldAllBe(t => t.Width > 0 && t.Height > 0);
            ControlTree.All(form).Where(c => string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.Name).ShouldBeEmpty();
            form.Text.ShouldBe("Zoll-Ausfuhr 0.3.0 – Mandant wählen");
        });
    }

    [Fact]
    public void LoadingStateShowsTheMessageAndTheProgressBarInsteadOfTiles()
    {
        Sta.Run(() =>
        {
            using var form = ControlTree.ShowInvisibly(new TenantSelectionForm(TenantSelectionPresenter.Loading("0.3.0", switching: false)));

            ControlTree.Find<Control>(form, "tiles").Visible.ShouldBeFalse();
            ControlTree.Find<Label>(form, "messageText").Text.ShouldBe("Mandanten werden gelesen …");
            ControlTree.Find<ProgressBar>(form, "progress").Visible.ShouldBeTrue();
            ControlTree.Find<Button>(form, "cancel").Text.ShouldBe("Beenden");
        });
    }

    [Fact]
    public void SetStateReplacesTheTiles()
    {
        Sta.Run(() =>
        {
            using var form = ControlTree.ShowInvisibly(new TenantSelectionForm(TenantSelectionPresenter.Loading("0.3.0", switching: true)));

            form.SetState(State(Tile("MUSTER", "Muster"), Tile("STERN", "Stern")));

            ControlTree.All(form).OfType<TenantTile>().Count().ShouldBe(2);
            ControlTree.Find<Control>(form, "tiles").Visible.ShouldBeTrue();
            ControlTree.Find<Control>(form, "message").Visible.ShouldBeFalse();

            form.SetState(State(Tile("STERN", "Stern")));

            ControlTree.All(form).OfType<TenantTile>().Single().TenantId.ShouldBe("STERN");
        });
    }

    [Fact]
    public void NoticeIsShownWithSymbolAndWordsOnlyIfThereIsOne()
    {
        Sta.Run(() =>
        {
            using var without = ControlTree.ShowInvisibly(new TenantSelectionForm(State(Tile("MUSTER", "Muster"))));
            using var with = ControlTree.ShowInvisibly(
                new TenantSelectionForm(State(Tile("MUSTER", "Muster")) with { Notice = "Der Mandant „X“ kann nicht geöffnet werden." }));

            ControlTree.Find<Control>(without, "noticeRow").Visible.ShouldBeFalse();
            ControlTree.Find<Control>(with, "noticeRow").Visible.ShouldBeTrue();
            ControlTree.Find<Label>(with, "notice").Text.ShouldBe("Der Mandant „X“ kann nicht geöffnet werden.");
            ControlTree.Find<Label>(with, "noticeSymbol").Text.ShouldBe("⚠");
        });
    }

    [Fact]
    public void ChoosingATileClosesTheFormWithThatTenant()
    {
        Sta.Run(() =>
        {
            using var form = new TenantSelectionForm(State(Tile("MUSTER", "Muster"), Tile("STERN", "Stern")));
            form.CreateControl();

            ControlTree.Find<TenantTile>(form, "tile_STERN").Choose();

            form.Chosen!.Id.ShouldBe("STERN");
            form.DialogResult.ShouldBe(DialogResult.OK);
        });
    }

    [Theory]
    [InlineData(Keys.Enter)]
    [InlineData(Keys.Space)]
    public void EnterAndSpaceChooseTheFocusedTile(Keys key)
    {
        Sta.Run(() =>
        {
            using var form = new TenantSelectionForm(State(Tile("MUSTER", "Muster")));
            form.CreateControl();
            var tile = ControlTree.Find<TenantTile>(form, "tile_MUSTER");

            typeof(TenantTile).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(tile, [new KeyEventArgs(key)]);

            form.Chosen!.Id.ShouldBe("MUSTER");
        });
    }

    [Fact]
    public void ATenantThatCannotBeOpenedDoesNotReactButStaysInTheTabOrder()
    {
        Sta.Run(() =>
        {
            var broken = new TenantTileState
            {
                Id = "KAPUTT",
                DisplayName = "KAPUTT",
                Note = "Nicht lesbar",
                HasProblem = true,
                ToolTip = "KAPUTT",
                AccessibleName = "KAPUTT, Mandant KAPUTT, Nicht lesbar",
            };
            using var form = new TenantSelectionForm(State(broken, Tile("MUSTER", "Muster")));
            form.CreateControl();
            var tile = ControlTree.Find<TenantTile>(form, "tile_KAPUTT");

            tile.Choose();

            form.Chosen.ShouldBeNull();
            tile.TabStop.ShouldBeTrue();
            tile.Tenant.ShouldBeNull();
        });
    }

    [Fact]
    public void TabOrderFollowsTheOrderOfTheTiles()
    {
        Sta.Run(() =>
        {
            using var form = new TenantSelectionForm(State(Tile("A", "A"), Tile("B", "B"), Tile("C", "C")));
            form.CreateControl();

            var order = ControlTree.All(form).OfType<TenantTile>().OrderBy(t => t.TabIndex).Select(t => t.TenantId);

            order.ShouldBe(["A", "B", "C"]);
        });
    }

    [Fact]
    public void ADamagedLogoFileIsRecognisedAndDoesNotBreakTheTile()
    {
        Sta.Run(() =>
        {
            using var form = new TenantSelectionForm(State(Tile("MUSTER", "Muster", logo: TestLogos.Damaged())));
            form.CreateControl();
            form.PerformLayout();

            ControlTree.Find<TenantTile>(form, "tile_MUSTER").LogoDecoded.ShouldBeFalse();
        });
    }

    [Theory]
    [InlineData(300, 80)]
    [InlineData(100, 100)]
    [InlineData(60, 200)]
    public void TilesAreDrawnWithEveryLogoShape(int width, int height)
    {
        Sta.Run(() =>
        {
            using var form = new TenantSelectionForm(State(Tile("MUSTER", "Muster", logo: TestLogos.Png(width, height))));
            form.CreateControl();
            var tile = ControlTree.Find<TenantTile>(form, "tile_MUSTER");
            tile.Size = tile.GetPreferredSize(Size.Empty);
            using var bitmap = new Bitmap(tile.Width, tile.Height);

            tile.DrawToBitmap(bitmap, new Rectangle(Point.Empty, tile.Size));

            tile.LogoDecoded.ShouldBeTrue();
        });
    }

    private static TenantSelectionState State(params TenantTileState[] tiles) => new()
    {
        WindowTitle = "Zoll-Ausfuhr 0.3.0 – Mandant wählen",
        Heading = "Mandant wählen",
        Text = "Für welchen Mandanten möchten Sie Rechnungen bearbeiten?",
        CancelButton = "Beenden",
        Tiles = tiles,
        InitialId = tiles.FirstOrDefault(t => t.IsEnabled)?.Id,
    };

    private static TenantTileState Tile(string id, string name, LogoView? logo = null) => new()
    {
        Id = id,
        DisplayName = name,
        Tenant = new ActiveTenant { Id = id, DisplayName = name, Logo = logo },
        ToolTip = name,
        AccessibleName = $"{name}, Mandant {id}",
    };
}
