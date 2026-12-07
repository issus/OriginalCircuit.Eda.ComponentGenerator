using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// LGA corner lands: rows whose corner lands interleave (the 14-land 2.5 × 3 mm IMUs) are accepted,
/// and the heel trim that keeps lands of neighbouring rows apart touches only the lands that conflict.
/// </summary>
public class LgaCornerTests
{
    /// <summary>ST LGA-14L (LSM6DSO, DS12140 Rev 3 p.142): 2.5 (Y) × 3.0 (X), 4 + 3 lands of 0.25 × 0.475 at 0.5 pitch, 0.1 from the edge.</summary>
    private static PackageDefinition StLga14() => PackageFamilyTests.Package("lga", new()
    {
        ["D"] = Dimension.Tolerance(2.5, 0.1), ["E"] = Dimension.Tolerance(3.0, 0.1), ["A"] = Dimension.Range(0.76, 0.86),
        ["e"] = 0.5, ["b"] = Dimension.Tolerance(0.25, 0.05), ["L"] = Dimension.Tolerance(0.475, 0.05), ["L1"] = 0.1,
    }, """{ "nd": 4, "ne": 3 }""");

    /// <summary>TDK LGA-24 3 × 3 (ICM-40609-D, DS-000330 r1.2 p.46-47): 6 lands a side of 0.2 × 0.3 at 0.4 pitch, 0.07 from the edge.</summary>
    private static PackageDefinition TdkLga24() => PackageFamilyTests.Package("lga", new()
    {
        ["D"] = Dimension.Range(2.9, 3.1), ["E"] = Dimension.Range(2.9, 3.1), ["A"] = Dimension.Range(0.85, 0.97),
        ["e"] = 0.4, ["b"] = Dimension.Range(0.15, 0.25), ["L"] = Dimension.Range(0.25, 0.35), ["L1"] = 0.07,
    }, """{ "nd": 6, "ne": 6 }""");

    private static (IReadOnlyList<Footprint> Footprints, IssueList Issues) Generate(PackageDefinition p)
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("lga")!.Describe(p, issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        IReadOnlyList<Footprint> footprints = [.. FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint)];
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return (footprints, issues);
    }

    private static void AssertLandsApart(Footprint f)
    {
        double least = new FootprintStyle().MinPadSpacing;
        foreach (Pad a in f.Pads)
        {
            foreach (Pad b in f.Pads.Where(b => string.CompareOrdinal(a.Designator, b.Designator) < 0))
            {
                Assert.True(LandPatterns.Gap(a.Bounds, b.Bounds) >= least - 1e-6, $"{f.Name}: pads {a.Designator} and {b.Designator} are {LandPatterns.Gap(a.Bounds, b.Bounds)} apart");
            }
        }
    }

    /// <summary>Whether a land covers its terminal's full length: the terminal runs in from L1 to L1 + L.</summary>
    private static bool CoversTerminal(Pad p, double halfBody, double inset, double length)
    {
        bool across = Math.Abs(p.Centre.X) > Math.Abs(p.Centre.Y);
        double lo = across ? Math.Min(Math.Abs(p.Bounds.Min.X), Math.Abs(p.Bounds.Max.X)) : Math.Min(Math.Abs(p.Bounds.Min.Y), Math.Abs(p.Bounds.Max.Y));
        return lo <= halfBody - inset - length + 1e-6;
    }

    [Fact]
    public void Interleaved_corner_lands_are_accepted_and_kept_apart()
    {
        (IReadOnlyList<Footprint> footprints, IssueList issues) = Generate(StLga14());
        Assert.Equal(3, footprints.Count);
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("cover only", StringComparison.Ordinal));
        foreach (Footprint f in footprints)
        {
            Assert.Equal(14, f.Pads.Count);
            AssertLandsApart(f);

            // Every land still covers its whole terminal: side lands from |x| 0.925, top and bottom from |y| 0.675.
            Assert.All(f.Pads.Where(p => Math.Abs(p.Centre.X) > 1), p => Assert.True(CoversTerminal(p, 1.5, 0.1, 0.475), $"{f.Name}: pad {p.Designator}"));
            Assert.All(f.Pads.Where(p => Math.Abs(p.Centre.X) < 1), p => Assert.True(CoversTerminal(p, 1.25, 0.1, 0.475), $"{f.Name}: pad {p.Designator}"));
        }

        // The middle land of the top and bottom rows is clear of the side rows: it keeps its full IPC land.
        Footprint n = footprints.Single(f => f.Name.EndsWith("-N", StringComparison.Ordinal));
        Assert.True(n.Pads.Single(p => p.Designator == "13").Height > n.Pads.Single(p => p.Designator == "14").Height);
    }

    [Fact]
    public void Corner_lands_that_overlap_on_both_axes_are_still_refused()
    {
        // ne 5 at 0.5 pitch puts the top row's outer lands (|x| to 1.125) over the side lands (from |x| 0.925),
        // and nd 4 already reaches past the top lands' inner ends in Y.
        PackageDefinition p = StLga14();
        p.Params!["ne"] = System.Text.Json.JsonDocument.Parse("5").RootElement;
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("lga")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Message.Contains("do not fit the body", StringComparison.Ordinal));
    }

    [Fact]
    public void Only_the_lands_that_conflict_are_trimmed()
    {
        (IReadOnlyList<Footprint> footprints, IssueList issues) = Generate(TdkLga24());
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("cover only", StringComparison.Ordinal));
        foreach (Footprint f in footprints)
        {
            AssertLandsApart(f);

            // Lands 3 and 4 (and their like on each side) are clear of the top and bottom rows: full IPC length.
            Pad corner = f.Pads.Single(p => p.Designator == "1"), next = f.Pads.Single(p => p.Designator == "2"), middle = f.Pads.Single(p => p.Designator == "3");
            Assert.True(middle.Width > next.Width && next.Width > corner.Width, $"{f.Name}: {middle.Width}, {next.Width}, {corner.Width}");

            // All lands but the corner ones cover their whole terminal; the corner ones more than half of it.
            Assert.All(f.Pads.Where(p => p.Designator is not ("1" or "6" or "7" or "12" or "13" or "18" or "19" or "24")), p => Assert.True(CoversTerminal(p, 1.5, 0.07, 0.3), $"{f.Name}: pad {p.Designator}"));

            // A square package stays symmetric: pin 1's land and pin 24's are the same length.
            Assert.Equal(corner.Width, f.Pads.Single(p => p.Designator == "24").Height, 6);
        }
    }

    [Theory]
    [InlineData(PadShape.Rectangle, 0.0, 0.0424)]
    [InlineData(PadShape.RoundedRectangle, 0.5, 0.1253)]
    public void Corner_lands_are_measured_corner_to_corner(PadShape shape, double ratio, double expected)
    {
        // TDK LGA-24's pins 18 and 19 as AN-000393 Figure 2 places them: 0.3 × 0.2 lands 1.28 from the
        // centre, 0.03 apart on each axis. Their bounding boxes say 0.03; square corners are 0.042
        // apart, and R0.1 corners (the worker's rounded lands) 0.125: the inner shapes, 0.23 apart on
        // each axis, less the two radii.
        var a = new Pad("18", new Vec2(1.28, 1.0), 0.3, 0.2, shape) { CornerRatio = ratio };
        var b = new Pad("19", new Vec2(1.0, 1.28), 0.2, 0.3, shape) { CornerRatio = ratio };
        Assert.Equal(expected, FootprintGenerator.PadGap(a, b), 4);
    }
}
