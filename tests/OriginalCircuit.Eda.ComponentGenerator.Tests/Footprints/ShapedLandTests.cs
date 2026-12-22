using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// IPC lands shaped by their terminals' corners (corners[].land), and an exposed pad's land kept
/// at its nominal size where the spacing would leave it nothing (request 20261222-0000: Nexperia
/// X2SON6 SOT1255-2, triangular pads 2 and 5 0.075 mm from the chamfered corner terminals).
/// </summary>
public class ShapedLandTests
{
    private static string Sot1255(bool land)
    {
        string l = land ? """, "land": true""" : "";
        string Terminal(string side, double offset, string number, string corner) =>
            $$"""{ "side": "{{side}}", "offset": {{offset}}, "number": "{{number}}", "width": { "min": 0.21, "nom": 0.26, "max": 0.31 }, "length": { "min": 0.15, "nom": 0.20, "max": 0.25 }, "corners": [ { "corner": "{{corner}}", "shape": "chamfer", "size": 0.18, "sizeY": 0.11{{l}} } ] }""";
        string Pad(string number, double x, string a, string b) =>
            $$"""{ "number": "{{number}}", "x": {{x}}, "y": 0, "width": { "min": 0.173, "nom": 0.217, "max": 0.260 }, "height": { "min": 0.20, "nom": 0.25, "max": 0.30 }, "corners": [ { "corner": "{{a}}", "shape": "chamfer", "size": 0.216, "sizeY": 0.12{{l}} }, { "corner": "{{b}}", "shape": "chamfer", "size": 0.216, "sizeY": 0.12{{l}} } ] }""";
        return $$"""
        { "family": "qfn", "name": "X2SON6", "dims": { "D": { "nom": 0.80, "tol": 0.025 }, "E": { "nom": 1.00, "tol": 0.025 }, "A": { "min": 0.30, "nom": 0.32, "max": 0.35 }, "A1": { "min": 0, "nom": 0.02, "max": 0.04 }, "A3": 0.10 },
          "terminals": [ {{Terminal("top", -0.30, "1", "bottom-right")}}, {{Terminal("bottom", -0.30, "3", "top-right")}}, {{Terminal("bottom", 0.30, "4", "top-left")}}, {{Terminal("top", 0.30, "6", "bottom-left")}} ],
          "exposedPads": [ {{Pad("2", -0.236, "top-left", "bottom-left")}}, {{Pad("5", 0.236, "top-right", "bottom-right")}} ] }
        """;
    }

    private static (Footprint Nominal, IssueList Issues) Generate(bool land)
    {
        PackageDefinition p = System.Text.Json.JsonSerializer.Deserialize<PackageDefinition>(Sot1255(land), DefinitionJson.Options)!;
        var issues = new IssueList();
        PackageGeometry? g = PackageFamilies.Find("qfn")!.Describe(p, issues);
        Assert.NotNull(g);
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(g!, "X", null, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return (results.Single(r => r.Footprint.Variant == FootprintVariant.IpcNominal).Footprint, issues);
    }

    private static double Gap(Footprint f, string a, string b) => FootprintGenerator.PadGap(f.Pads.Single(p => p.Designator == a), f.Pads.Single(p => p.Designator == b));

    [Fact]
    public void Corners_marked_land_shape_the_lands()
    {
        (Footprint f, _) = Generate(land: true);
        Pad one = f.Pads.Single(p => p.Designator == "1"), two = f.Pads.Single(p => p.Designator == "2");
        Assert.Equal(PadShape.Polygon, one.Shape);
        Assert.Equal(PadShape.Polygon, two.Shape);

        // Pad 2's land is the triangle: three corners of its outline (two chamfers meeting at the apex).
        Assert.Equal(0.25, two.Height, 6);
        Assert.True(two.Outline!.Count(v => v.X < -two.Width / 2 + 0.01) <= 2, string.Join(" ", two.Outline!));
    }

    [Fact]
    public void A_pad_the_spacing_would_leave_nothing_keeps_its_nominal_land()
    {
        // Rectangles: the drawing's own 0.075 gap, with a warning instead of the old error.
        (Footprint rect, IssueList issues) = Generate(land: false);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("exposed pad 2's land is kept at its nominal", StringComparison.Ordinal));
        Assert.Equal(0.25, rect.Pads.Single(p => p.Designator == "2").Height, 6);
        Assert.Equal(0.075, Gap(rect, "1", "2"), 3);

        // Shaped, the copper comes no nearer than the shapes allow.
        (Footprint shaped, _) = Generate(land: true);
        Assert.True(Gap(shaped, "1", "2") > 0.15, $"{Gap(shaped, "1", "2")}");
        Assert.True(Gap(shaped, "6", "5") > 0.15, $"{Gap(shaped, "6", "5")}");
    }

    [Fact]
    public void Land_corners_on_a_turned_pad_are_refused()
    {
        string json = Sot1255(land: true).Replace("\"x\": 0.236, \"y\": 0,", "\"x\": 0.236, \"y\": 0, \"rotation\": 45,", StringComparison.Ordinal);
        PackageDefinition p = System.Text.Json.JsonSerializer.Deserialize<PackageDefinition>(json, DefinitionJson.Options)!;
        var issues = new IssueList();
        PackageFamilies.Find("qfn")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.exposedPads[1].corners");
    }
}
