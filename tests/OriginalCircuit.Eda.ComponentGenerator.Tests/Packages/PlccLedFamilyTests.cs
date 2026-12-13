using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// The plcc-led family (request 20261214-0230): a mid-power LED's two bottom-only pads of different
/// sizes, each end's IPC lands worked from the centre of the real gap between them.
/// </summary>
public class PlccLedFamilyTests
{
    /// <summary>Cree J Series 2835 (CLJ-DS40 p.57): 3.50 × 2.80 × 0.70, cathode pad 2.06, anode 0.99, both 2.10 wide, ±0.1.</summary>
    private static Dictionary<string, Dimension> J2835() => new()
    {
        ["L"] = Dimension.Tolerance(3.5, 0.1), ["W"] = Dimension.Tolerance(2.8, 0.1), ["A"] = Dimension.Tolerance(0.7, 0.1),
        ["T1"] = Dimension.Tolerance(2.06, 0.1), ["b1"] = Dimension.Tolerance(2.1, 0.1),
        ["T2"] = Dimension.Tolerance(0.99, 0.1), ["b2"] = Dimension.Tolerance(2.1, 0.1),
    };

    private static List<Footprint> Footprints(Dictionary<string, Dimension> dims, string? parameters = null, IssueList? issues = null)
    {
        issues ??= new IssueList();
        PackageGeometry g = PackageFamilyTests.Describe(PackageFamilyTests.Package("plcc-led", dims, parameters), issues);
        var results = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return [.. results.Select(r => r.Footprint)];
    }

    private static Footprint Nominal(List<Footprint> fs) => fs.Single(f => f.Variant == FootprintVariant.IpcNominal);

    private static Pad Pad(Footprint f, string designator) => f.Pads.Single(p => p.Designator == designator);

    [Fact]
    public void Unequal_pads_take_their_lands_from_the_real_gap()
    {
        // Gap 3.5 − 2.06 − 0.99 = 0.45, centred at x = (2.06 − 0.99) / 2 = 0.535. Table 3-8 nominal
        // (JT 0.35, JH 0.35) closes G to the 0.2 floor; Z = 5.4 from the left tip's 2.7 + 0.535 =
        // 2.57 … so the K land runs −2.165 to 0.435 and the A land 0.635 to 2.235.
        Footprint f = Nominal(Footprints(J2835()));
        Pad k = Pad(f, "1"), a = Pad(f, "2");
        Assert.Equal(-2.165, k.Bounds.Min.X, 3);
        Assert.Equal(0.435, k.Bounds.Max.X, 3);
        Assert.Equal(0.635, a.Bounds.Min.X, 3);
        Assert.Equal(2.235, a.Bounds.Max.X, 3);
        Assert.Equal(0.2, a.Bounds.Min.X - k.Bounds.Max.X, 6);
    }

    [Fact]
    public void Alike_pads_give_lands_symmetric_about_the_body_centre()
    {
        var dims = J2835();
        dims["T1"] = Dimension.Tolerance(1.2, 0.1);
        dims.Remove("T2");
        dims.Remove("b2");
        Footprint f = Nominal(Footprints(dims));
        Assert.Equal(-Pad(f, "2").Centre.X, Pad(f, "1").Centre.X, 6);
        Assert.Equal(Pad(f, "2").Width, Pad(f, "1").Width, 6);
    }

    [Fact]
    public void A_stated_gap_replaces_the_stack()
    {
        // A 1.5 cathode pad leaves a 1.01 gap. The stack gives Smin = 3.4 − 1.6 − 1.09 = 0.71 and its
        // RSS tolerance closes the least lands (JH 0.25) to the floor; G 1.01 exact opens them. (On the
        // J2835's own 0.45 gap the heel goals alone, 2 × 0.25, are wider than the gap: no G helps.)
        var dims = J2835();
        dims["T1"] = Dimension.Tolerance(1.5, 0.1);
        Footprint without = Footprints(dims).Single(f => f.Variant == FootprintVariant.IpcLeast);
        dims["G"] = 1.01;
        Footprint with = Footprints(dims).Single(f => f.Variant == FootprintVariant.IpcLeast);
        double Gap(Footprint f) => Pad(f, "2").Bounds.Min.X - Pad(f, "1").Bounds.Max.X;
        Assert.Equal(0.2, Gap(without), 6);
        Assert.True(Gap(with) > 0.2 + 1e-6, $"gap {Gap(with)}");
    }

    [Fact]
    public void Closed_lands_are_reported_against_the_pads_gap()
    {
        // LUXEON 2835 (DS383 Figure 8): pads 2.02 and 0.96 on 3.5, a 0.52 gap; Smin = 3.4 − 2.12 − 1.06 = 0.22.
        var dims = J2835();
        dims["T1"] = Dimension.Tolerance(2.02, 0.1);
        dims["T2"] = Dimension.Tolerance(0.96, 0.1);
        var issues = new IssueList();
        Footprints(dims, issues: issues);
        Issue warning = issues.All.First(i => i.Severity == IssueSeverity.Warning);
        Assert.Contains("though the terminations are 0.52 mm apart (L1 − T1 − T2)", warning.Message, StringComparison.Ordinal);
        Assert.Contains("Smin = L1 min − T1 max − T2 max = 0.22 mm", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_courtyard_takes_in_the_cathode_bar()
    {
        foreach (Footprint f in Footprints(J2835()))
        {
            Rect2 courtyard = f.On(FootprintLayer.TopCourtyard).Select(g => g.Bounds).Aggregate((a, b) => a.Union(b));
            foreach (FootprintGraphic g in f.On(FootprintLayer.TopSilkscreen))
            {
                Assert.True(g.Bounds.Min.X >= courtyard.Min.X - 1e-6 && g.Bounds.Max.X <= courtyard.Max.X + 1e-6, $"{f.Variant}: silkscreen {g.Bounds} outside the courtyard {courtyard}");
            }
        }
    }

    [Fact]
    public void Anode_first_moves_the_cathode_mark_to_pad_2()
    {
        // The bar is the bold silkscreen line: beyond pad 1 (left) by default, pad 2 (right) with anodeFirst.
        static double Bar(Footprint f) => f.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>().MaxBy(l => l.Width)!.Start.X;
        Assert.True(Bar(Nominal(Footprints(J2835()))) < 0);
        Assert.True(Bar(Nominal(Footprints(J2835(), """{ "anodeFirst": true }"""))) > 0);
    }

    [Theory]
    [InlineData("T1", 2.6, "package.dims.T2")]
    [InlineData("T2", 1.44, "package.dims.T2")]
    [InlineData("L1", 3.8, "package.dims.L1")]
    [InlineData("b1", 3.0, "package.dims.b1")]
    [InlineData("G", 3.6, "package.dims.G")]
    public void Impossible_pads_are_refused_with_their_path(string key, double value, string path)
    {
        var dims = J2835();
        dims[key] = value;
        var issues = new IssueList();
        PackageFamilies.Find("plcc-led")!.Describe(PackageFamilyTests.Package("plcc-led", dims), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void A_cup_with_no_fill_takes_no_emitters()
    {
        PackageDefinition p = PackageFamilyTests.Package("plcc-led", J2835(), """{ "fill": "none" }""");
        p.Emitters = [EmitterColour.Red];
        var issues = new IssueList();
        PackageFamilies.Find("plcc-led")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.emitters");
    }

    [Fact]
    public async Task The_part_generates_with_its_body_named_K_and_A()
    {
        var definition = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib", "step"),
            ["part"] = new JsonObject { ["description"] = "2835 LED" },
            ["orientation"] = new JsonObject { ["pin1"] = "left" },
            ["package"] = new JsonObject
            {
                ["family"] = "plcc-led",
                ["name"] = "T2835",
                ["dims"] = new JsonObject
                {
                    ["L"] = new JsonObject { ["nom"] = 3.5, ["tol"] = 0.1 }, ["W"] = new JsonObject { ["nom"] = 2.8, ["tol"] = 0.1 },
                    ["A"] = new JsonObject { ["nom"] = 0.7, ["tol"] = 0.1 },
                    ["T1"] = new JsonObject { ["nom"] = 2.06, ["tol"] = 0.1 }, ["b1"] = new JsonObject { ["nom"] = 2.1, ["tol"] = 0.1 },
                    ["T2"] = new JsonObject { ["nom"] = 0.99, ["tol"] = 0.1 },
                },
                ["params"] = new JsonObject { ["cavity"] = "round", ["fill"] = "clear", ["mark"] = "dot" },
            },
        };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.NotNull(result.File(GeneratedFileKind.Step));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        PcbComponent fp = library.Components.Cast<PcbComponent>().First();
        Assert.Equal(["A", "K"], fp.Pads.Cast<PcbPad>().Select(p => p.Designator).Order(StringComparer.Ordinal));
        Assert.NotEmpty(fp.ComponentBodies);
    }
}
