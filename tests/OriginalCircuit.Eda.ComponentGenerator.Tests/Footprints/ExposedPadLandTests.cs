using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>How an exposed pad's land is cut back to clear the lead lands.</summary>
public class ExposedPadLandTests
{
    private static readonly FootprintStyle Style = new();

    /// <summary>Two rows of four 1.4 × 0.6 lands at 1.27 pitch, centred ±2.0 from the body centre.</summary>
    private static List<Pad> TwoRows() =>
    [
        .. new[] { 1.905, 0.635, -0.635, -1.905 }.SelectMany(y => new[]
        {
            new Pad("L", new Vec2(-2.0, y), 1.4, 0.6, PadShape.Rectangle),
            new Pad("R", new Vec2(2.0, y), 1.4, 0.6, PadShape.Rectangle),
        }),
    ];

    [Fact]
    public void Lands_along_the_sides_cut_the_pad_across_the_rows_only()
    {
        // The pad (3.0 × 3.0) reaches to within 0.2 of the lands' heels (x = ±1.3), so it loses
        // 0.4 a side across the rows: 2.2 wide. The corner lands (y = ±1.905, past the pad's ends)
        // overlap its ends by only 0.095 once spaced, but they belong to the rows: the pad keeps
        // its full 3.0 along them.
        var ep = new ExposedPad("9", Vec2.Zero, Dimension.Exact(3.0), Dimension.Exact(3.0));
        (Pad pad, _) = LandPatterns.ExposedPadLand(ep, TwoRows(), Style);
        Assert.Equal(2.2, pad.Width, 6);
        Assert.Equal(3.0, pad.Height, 6);
        Assert.Equal(Vec2.Zero, pad.Centre);
    }

    [Fact]
    public void A_pad_clear_of_the_lands_keeps_its_size()
    {
        var ep = new ExposedPad("9", Vec2.Zero, Dimension.Exact(2.0), Dimension.Exact(3.0));
        (Pad pad, _) = LandPatterns.ExposedPadLand(ep, TwoRows(), Style);
        Assert.Equal(2.0, pad.Width, 6);
        Assert.Equal(3.0, pad.Height, 6);
    }

    [Fact]
    public void A_square_land_off_a_corner_moves_the_nearer_edge()
    {
        // A 0.5 × 0.5 land off the top-right corner, 0.05 into the spaced zone across X and 0.15
        // along Y: the right edge moves.
        var ep = new ExposedPad("9", Vec2.Zero, Dimension.Exact(2.0), Dimension.Exact(2.0));
        Pad corner = new("C", new Vec2(1.0 + 0.2 + 0.25 - 0.05, 1.0 + 0.2 + 0.25 - 0.15), 0.5, 0.5, PadShape.Rectangle);
        (Pad pad, _) = LandPatterns.ExposedPadLand(ep, [corner], Style);
        Assert.Equal(1.95, pad.Width, 6);
        Assert.Equal(2.0, pad.Height, 6);
    }

    [Fact]
    public void A_long_land_below_a_corner_lifts_the_bottom_edge_not_the_side()
    {
        // Infineon PQFN-35 (IR38060, request 20261214-1070): the PVIN pad (1.01 x 1.75 at -1.695,
        // 1.825) above the left row, whose top land (lead 2, 0.8 x 0.3 at -2.4, 0.625) reaches
        // 0.025 into the spaced zone under the pad's bottom-left corner. Pulling the side in would
        // leave 0.58 of the pad's width; lifting the bottom edge costs 0.025 of its height.
        var ep = new ExposedPad("1", new Vec2(-1.695, 1.825), Dimension.Exact(1.01), Dimension.Exact(1.75));
        Pad lead = new("2", new Vec2(-2.4, 0.625), 0.8, 0.3, PadShape.Rectangle);
        (Pad pad, _) = LandPatterns.ExposedPadLand(ep, [lead], Style, snap: false);
        Assert.Equal(1.01, pad.Width, 6);
        Assert.Equal(1.725, pad.Height, 6);
        Assert.Equal(0.975, pad.Bounds.Min.Y, 6);
    }
}
