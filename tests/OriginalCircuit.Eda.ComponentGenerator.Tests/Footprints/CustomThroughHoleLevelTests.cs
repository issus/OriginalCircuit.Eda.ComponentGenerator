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
/// A custom part's drilled pads take the profile's through-hole levels from a lead size (request
/// 20261222-0330 item 1: switches and trimmers made as custom): package b for every hole, or a pad's
/// lead. Each level keeps the maker's places and shapes (an obround's elongation), and leaves surface
/// pads, slots and pads without a lead as given.
/// </summary>
public class CustomThroughHoleLevelTests
{
    private static ManufacturerLandPattern Pattern() => new()
    {
        Source = "test",
        Pads =
        [
            new ManufacturerPad { Number = "1", X = -2.5, Y = 0, Width = 1.8, Height = 1.8, Drill = 1.0, Shape = PadShapeName.Rect },
            new ManufacturerPad { Number = "2", X = 0, Y = 0, Width = 2.2, Height = 1.8, Drill = 1.0, Shape = PadShapeName.Obround, Lead = 0.6 },
            new ManufacturerPad { Number = "3", X = 2.5, Y = 0, Width = 1.8, Height = 1.8, Drill = 1.0, Shape = PadShapeName.Circle },
            new ManufacturerPad { Number = "4", X = 0, Y = 2.5, Width = 1.2, Height = 0.8 },
        ],
    };

    private static List<FootprintResult> Generate(bool givePinSize, ManufacturerLandPattern? pattern = null)
    {
        Dictionary<string, Dimension> dims = new() { ["D"] = 4.0, ["E"] = 8.0, ["A"] = 5.0 };
        if (givePinSize)
        {
            dims["b"] = Dimension.Range(0.75, 0.8);
        }

        PackageDefinition p = PackageFamilyTests.Package("custom", dims);
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("custom")!.Describe(p, issues)!;
        List<FootprintResult> results = [.. FootprintGenerator.Generate(g, "X", pattern ?? Pattern(), Rotation.None, new StyleProfile(), issues)];
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return results;
    }

    private static Pad PadOf(FootprintResult r, string number) => r.Footprint.Pads.Single(p => p.Designator == number);

    [Fact]
    public void Package_b_levels_every_plated_hole()
    {
        List<FootprintResult> results = Generate(givePinSize: true);
        Assert.Equal(["X", "X-L", "X-N", "X-M"], results.Select(r => r.Footprint.Name));

        // The maker's stays as given.
        Assert.Equal(1.0, PadOf(results[0], "1").Drill!.Diameter, 3);
        Assert.Equal(1.8, PadOf(results[0], "1").Width, 3);

        // Pin 1, the 0.8 lead: holes 0.95 / 1.0 / 1.05 (+0.15 / 0.20 / 0.25), pads +0.25 / 0.30 / 0.35 a side.
        double[] drills = [0.95, 1.0, 1.05], pads = [1.45, 1.6, 1.75];
        for (int i = 0; i < 3; i++)
        {
            Pad one = PadOf(results[i + 1], "1");
            Assert.Equal(drills[i], one.Drill!.Diameter, 3);
            Assert.Equal(pads[i], one.Width, 3);
            Assert.Equal(pads[i], one.Height, 3);
            Assert.Equal(new Vec2(-2.5, 0), one.Centre);

            // Pin 2's own 0.6 lead wins over b, and the obround keeps its 0.4 elongation.
            Pad two = PadOf(results[i + 1], "2");
            Assert.Equal(Snap.Up(0.6 + new[] { 0.15, 0.2, 0.25 }[i], 0.05), two.Drill!.Diameter, 3);
            Assert.Equal(two.Height + 0.4, two.Width, 3);

            // The surface pad is untouched.
            Assert.Equal(1.2, PadOf(results[i + 1], "4").Width, 3);
        }
    }

    [Fact]
    public void Without_a_lead_size_a_custom_part_keeps_one_pattern()
    {
        ManufacturerLandPattern pattern = Pattern();
        pattern.Pads![1].Lead = null;
        Assert.Single(Generate(givePinSize: false, pattern));
    }

    [Fact]
    public void A_pad_s_lead_alone_levels_that_pad()
    {
        List<FootprintResult> results = Generate(givePinSize: false);
        Assert.Equal(4, results.Count);
        Assert.Equal(1.0, PadOf(results[1], "1").Drill!.Diameter, 3);
        Assert.Equal(0.75, PadOf(results[1], "2").Drill!.Diameter, 3);
    }

    [Fact]
    public void An_offset_hole_takes_the_levels_and_keeps_its_offset()
    {
        // C&K PTS840's pin-in-paste pads (request 20261222-0230 item 7): a 1.0 hole 0.4 off centre in
        // a 2.2 x 1.4 pad, for a 0.6 lead.
        var pattern = new ManufacturerLandPattern
        {
            Source = "test",
            Pads = [new ManufacturerPad { Number = "1", X = 0, Y = 0, Width = 2.2, Height = 1.4, Drill = 1.0, Lead = 0.6, DrillOffset = new PadOffsetDefinition { X = 0.4, Y = 0 }, Shape = PadShapeName.Obround }],
        };
        List<FootprintResult> results = Generate(givePinSize: false, pattern);
        double[] drills = [0.75, 0.8, 0.85], rings = [0.25, 0.3, 0.35];
        for (int i = 0; i < 3; i++)
        {
            Pad one = PadOf(results[i + 1], "1");
            Assert.Equal(drills[i], one.Drill!.Diameter, 3);
            Assert.Equal(new Vec2(0.4, 0), one.Drill.Offset);

            // The ring round the offset hole is at least the level's on the near end.
            Assert.True((one.Width / 2) - 0.4 - (drills[i] / 2) >= rings[i] - 1e-9, $"{one.Width} pad leaves too little ring");
            Assert.Equal(Snap.Up(drills[i] + (2 * rings[i]), 0.05), one.Height, 3);
        }
    }
}
