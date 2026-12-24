using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// The courtyard takes in the paste openings (request 20261224-0820: Samtec ERF8's 2.24 mm paste
/// rounds over plated holes with a narrower ring), just as far as they reach.
/// </summary>
public class CourtyardPasteTests
{
    /// <summary>A 10 × 4 mm body with a 2 mm round pad at (4, 0) as its only pad: the courtyard is the body's.</summary>
    private static readonly PackageGeometry s_package = new("custom", new(10, 10, 10), new(4, 4, 4), 2, []);

    private static readonly Pad[] s_pads = [new("1", new Vec2(4, 0), 2, 2, PadShape.Circle)];

    private static FootprintPolygon Paste(double x, double y, double size, FootprintLayer layer = FootprintLayer.TopPaste) =>
        new(layer, Rect2.Centred(new Vec2(x, y), size, size).Corners);

    private static (Rect2 Courtyard, List<string> Notes) Draw(double excess, bool snap, params FootprintGraphic[] openings)
    {
        var notes = new List<string>();
        IReadOnlyList<FootprintGraphic> graphics = FootprintGraphics.Draw(s_package, s_pads, excess, new StyleProfile().Footprint, snap, openings, notes);
        List<FootprintLine> lines = [.. graphics.OfType<FootprintLine>().Where(l => l.Layer == FootprintLayer.TopCourtyard)];
        Assert.Equal(4, lines.Count);
        return (Rect2.Bounding([.. lines.SelectMany(l => new[] { l.Start, l.End })]), notes);
    }

    private static void Equal(double x0, double y0, double x1, double y1, Rect2 r)
    {
        Assert.Equal(x0, r.Min.X, 6);
        Assert.Equal(y0, r.Min.Y, 6);
        Assert.Equal(x1, r.Max.X, 6);
        Assert.Equal(y1, r.Max.Y, 6);
    }

    [Fact]
    public void An_opening_past_the_courtyard_takes_it_out_to_its_edge()
    {
        // 0.1 round the body, then out to the paste's right edge at 5.62 and onto the 0.05 grid.
        (Rect2 levelled, List<string> notes) = Draw(0.1, true, Paste(4.5, 0, 2.24));
        Equal(-5.1, -2.1, 5.65, 2.1, levelled);
        Assert.Equal("courtyard taken out to hold the paste openings, which would reach up to 0.52 mm past it.", Assert.Single(notes));

        // The manufacturer pattern's courtyard is not on the grid.
        Equal(-5.2, -2.2, 5.62, 2.2, Draw(0.2, false, Paste(4.5, 0, 2.24)).Courtyard);
    }

    [Fact]
    public void Paste_on_the_bottom_and_past_every_side_counts()
    {
        (Rect2 courtyard, List<string> notes) = Draw(0.1, true, Paste(-5, -2, 1), Paste(5, 2, 1.2, FootprintLayer.BottomPaste));
        Equal(-5.5, -2.5, 5.6, 2.6, courtyard);
        Assert.Contains("up to 0.5 mm", Assert.Single(notes), StringComparison.Ordinal);
    }

    [Fact]
    public void Paste_the_courtyard_holds_already_changes_nothing()
    {
        (Rect2 without, _) = Draw(0.1, true);
        // Past the pad and the body, but not past the courtyard: to its very edge.
        (Rect2 with, List<string> notes) = Draw(0.1, true, Paste(4.5, 0, 1.2));
        Assert.Equal(without, with);
        Assert.Empty(notes);
    }

    [Fact]
    public void A_mask_opening_does_not_move_the_courtyard()
    {
        Assert.Equal(Draw(0.1, true).Courtyard, Draw(0.1, true, Paste(5, 0, 2, FootprintLayer.TopSolderMask)).Courtyard);
    }
}
