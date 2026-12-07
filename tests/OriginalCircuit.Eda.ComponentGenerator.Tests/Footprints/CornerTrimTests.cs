using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>The heel trim that keeps the corner lands of a quad no-lead package apart.</summary>
public class CornerTrimTests
{
    private static PackageDefinition QfnPackage(double d, double e, Dimension l) => PackageFamilyTests.Package("qfn", new()
    {
        ["D"] = Dimension.Tolerance(d, 0.1), ["E"] = Dimension.Tolerance(e, 0.1), ["A"] = Dimension.Range(0.7, 0.8), ["A1"] = Dimension.Range(0, 0.05),
        ["e"] = 0.4, ["b"] = Dimension.Range(0.15, 0.25), ["L"] = l,
    }, """{ "nd": 4, "ne": 4 }""");

    private static PackageGeometry Qfn(double d, double e, Dimension l) => PackageFamilyTests.Describe(QfnPackage(d, e, l));

    private static (IReadOnlyList<Footprint> Ipc, IssueList Issues) Generate(PackageGeometry g)
    {
        var issues = new IssueList();
        IReadOnlyList<Footprint> footprints = [.. FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint)];
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return (footprints, issues);
    }

    private static Dimension Range(double min, double max) => Dimension.Range(min, max);

    /// <summary>The rows of lands (those along the long and short sides) and how far each terminal's lands reach in.</summary>
    private static (Pad[] Long, Pad[] Short) Rows(PackageGeometry g, Footprint f)
    {
        // The long body sides carry the lands whose length runs across the short dimension.
        bool wide = g.BodyRect.Width > g.BodyRect.Height;
        Pad[] leads = [.. f.Pads.Where(p => p.Role != PadRole.ExposedPad)];
        Pad[] onLeftRight = [.. leads.Where(p => Math.Abs(p.Centre.X) > Math.Abs(p.Centre.Y))];
        Pad[] onTopBottom = [.. leads.Where(p => Math.Abs(p.Centre.X) <= Math.Abs(p.Centre.Y))];
        return wide ? (onTopBottom, onLeftRight) : (onLeftRight, onTopBottom);
    }

    [Fact]
    public void Only_the_rows_that_need_least_trimming_are_trimmed_on_a_small_oblong_body()
    {
        // TI RTR0016A (WQFN-16): 3 × 2 mm, 4 × 4 terminals at 0.4 pitch, L 0.5–0.7, no exposed pad.
        // Trimming the short-side rows' heels 0.175 mm clears the corners; the long-side rows' lands
        // (the terminals at the 2 mm sides, |inner| 0.4 to 1.0) keep their full IPC length.
        PackageGeometry g = Qfn(3, 2, Range(0.5, 0.7));
        (IReadOnlyList<Footprint> ipc, IssueList issues) = Generate(g);
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("cover only", StringComparison.Ordinal));
        var style = new FootprintStyle();
        foreach (Footprint f in ipc)
        {
            (Pad[] longSide, Pad[] shortSide) = Rows(g, f);
            Assert.Equal(8, longSide.Length);
            Assert.Equal(8, shortSide.Length);

            // The long-side lands still cover the whole terminal and more (the IPC heel goal reaches in past 0.4).
            Assert.All(longSide, p => Assert.True(InnerReach(p) < 0.4, $"{f.Name}: pad {p.Designator} reaches in only to {InnerReach(p)}"));

            // The corner lands keep the minimum copper gap.
            foreach (Pad a in longSide)
            {
                foreach (Pad b in shortSide)
                {
                    Assert.False(a.Bounds.Inflate(style.MinPadSpacing - 1e-6).Overlaps(b.Bounds), $"{f.Name}: pads {a.Designator} and {b.Designator} closer than {style.MinPadSpacing}");
                }
            }
        }

        string trim = Assert.Single(issues.All, i => i.Message.Contains("ipc-n: lands trimmed", StringComparison.Ordinal)).Message;
        Assert.Contains("0.175 mm", trim, StringComparison.Ordinal);
        Assert.Equal(2, trim.Split("mm,").Length);
    }

    [Fact]
    public void A_square_body_trims_both_pairs_and_warns_when_the_lands_barely_cover_their_terminals()
    {
        // 2 × 2 mm with 0.6–0.8 terminals: either pair alone would have to be trimmed back to 0.9
        // from the centre, leaving 0.1 mm of a 0.7 mm terminal under its land. Trimming both corner
        // lands so they clear diagonally stops at 0.85, leaving 0.15 mm: still too little, so warned.
        PackageGeometry g = Qfn(2, 2, Range(0.6, 0.8));
        (IReadOnlyList<Footprint> ipc, IssueList issues) = Generate(g);
        foreach (Footprint f in ipc)
        {
            (Pad[] a, Pad[] b) = Rows(g, f);
            Assert.Equal(a.Select(InnerReach).Min(), b.Select(InnerReach).Min(), 6);
        }

        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package" && i.Message.Contains("cover only 0.15 mm of the 0.7 mm terminals", StringComparison.Ordinal));
    }

    [Fact]
    public void The_body_template_models_a_small_oblong_body_whose_corner_terminals_clear()
    {
        // RTR0016A: the left terminals pass the top ones' inner ends, but the top ones stop 0.2 mm
        // short of the left ones', so the corners clear (Mech.STEP e6e21f1).
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(QfnPackage(3, 2, Range(0.5, 0.7)), "WQFN", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Null(body.External);
        Assert.Equal(16, body.Terminals.Count);
    }

    /// <summary>How close to the body centre a lead land reaches, across its row.</summary>
    private static double InnerReach(Pad p) => Math.Abs(p.Centre.X) > Math.Abs(p.Centre.Y)
        ? Math.Min(Math.Abs(p.Bounds.Min.X), Math.Abs(p.Bounds.Max.X))
        : Math.Min(Math.Abs(p.Bounds.Min.Y), Math.Abs(p.Bounds.Max.Y));
}
