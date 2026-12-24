using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A two-sided dfn whose drawing gives the gap between its terminals, G (request 20261224-0710):
/// TTM C6N50Z4 (Rev D p.2), body 2.03 × 1.27, the input terminal 0.43 long, the ground 1.02, 0.58
/// between them, all ± 0.10.
/// </summary>
public class DfnStatedGapTests
{
    private static JsonObject Tol(double nom, double tol = 0.10) => new() { ["nom"] = nom, ["tol"] = tol };

    private static JsonObject Terminal(string side, string number, double length) =>
        new() { ["side"] = side, ["offset"] = 0, ["number"] = number, ["width"] = Tol(1.17), ["length"] = Tol(length) };

    private static JsonObject Definition(JsonNode? gap, params JsonObject[] terminals)
    {
        var dims = new JsonObject { ["D"] = Tol(1.27), ["E"] = Tol(2.03), ["A"] = Tol(0.33) };
        if (gap is not null)
        {
            dims["G"] = gap;
        }

        var package = new JsonObject { ["family"] = "dfn", ["name"] = "C6N50Z4", ["dims"] = dims, ["params"] = new JsonObject { ["kind"] = "DFN" } };
        package["terminals"] = new JsonArray([.. terminals.Length > 0 ? terminals : [Terminal("left", "1", 0.43), Terminal("right", "2", 1.02)]]);
        return new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib"),
            ["part"] = new JsonObject { ["manufacturer"] = "TTM", ["partNumber"] = "C6N50Z4" },
            ["package"] = package,
            ["orientation"] = new JsonObject { ["rotation"] = 0 },
        };
    }

    private static JsonObject Uniform(JsonNode? gap)
    {
        JsonObject definition = Definition(gap);
        var package = (JsonObject)definition["package"]!;
        package.Remove("terminals");
        var dims = (JsonObject)package["dims"]!;
        (dims["e"], dims["b"], dims["L"]) = (0.65, Tol(0.30, 0.05), Tol(0.60));
        ((JsonObject)package["params"]!)["pinsPerSide"] = 2;
        return definition;
    }

    private static async Task<GenerationResult> Generate(JsonObject definition) => await new ComponentGenerator().GenerateAsync(definition.ToJsonString());

    private static List<Footprint> Footprints(JsonObject definition)
    {
        var issues = new IssueList();
        ComponentDefinition parsed = DefinitionJson.Parse(definition.ToJsonString(), issues)!;
        PackageGeometry g = PackageFamilies.Find("dfn")!.Describe(parsed.Package!, issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return [.. FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint)];
    }

    /// <summary>Each level's pads on the left and right, the topmost of each side.</summary>
    private static List<(Pad Left, Pad Right)> Ipc(JsonObject definition) =>
        [.. Footprints(definition).Select(f => (f.Pads.First(p => p.Bounds.Min.X < -0.9), f.Pads.First(p => p.Bounds.Max.X > 0.9)))];

    [Fact]
    public void The_lands_are_the_drawing_s_gap_apart_at_every_level()
    {
        var levels = Ipc(Definition(Tol(0.58)));
        Assert.Equal(3, levels.Count);
        foreach ((Pad left, Pad right) in levels)
        {
            // The terminals' own inner ends: 1.015 − 0.43 on the left, 1.015 − 1.02 on the right.
            Assert.Equal(-0.585, left.Bounds.Max.X, 3);
            Assert.Equal(-0.005, right.Bounds.Min.X, 3);
        }

        // The toes and widths are the plain calculation's.
        var plain = Ipc(Definition(null));
        foreach (((Pad left, Pad right), (Pad l, Pad r)) in levels.Zip(plain))
        {
            Assert.Equal(l.Bounds.Min.X, left.Bounds.Min.X, 6);
            Assert.Equal(r.Bounds.Max.X, right.Bounds.Max.X, 6);
            Assert.Equal(l.Height, left.Height, 6);
            Assert.Equal(0.25, r.Bounds.Min.X - l.Bounds.Max.X, 3);
        }
    }

    [Fact]
    public void Rows_of_one_length_take_it_too()
    {
        // 2.03 − 2 × 0.60 = 0.83; the drawing says 0.80, so the lands are centred 0.80 apart.
        foreach ((Pad left, Pad right) in Ipc(Uniform(0.80)))
        {
            Assert.Equal(-0.40, left.Bounds.Max.X, 3);
            Assert.Equal(0.40, right.Bounds.Min.X, 3);
        }

        foreach ((Pad left, Pad right) in Ipc(Uniform(null)))
        {
            Assert.True(right.Bounds.Min.X - left.Bounds.Max.X < 0.80 - 0.05);
        }
    }

    [Fact]
    public void Terminals_on_the_top_and_bottom_take_it_too()
    {
        JsonObject definition = Definition(0.27, Terminal("top", "1", 0.40), Terminal("bottom", "2", 0.60));
        foreach (Footprint fp in Footprints(definition))
        {
            Pad top = fp.Pads.Single(p => p.Designator == "1"), bottom = fp.Pads.Single(p => p.Designator == "2");
            Assert.Equal(0.27, top.Bounds.Min.Y - bottom.Bounds.Max.Y, 3);
        }
    }

    [Fact]
    public async Task The_report_says_so()
    {
        GenerationResult result = await Generate(Definition(Tol(0.58)));
        Issue note = Assert.Single(result.Issues, i => i.Path == "package.dims.G");
        Assert.Equal(IssueSeverity.Info, note.Severity);
        Assert.Contains("0.58 mm apart", note.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Issues, i => i.Message.Contains("lands are", StringComparison.Ordinal) && i.Severity == IssueSeverity.Warning);
    }

    [Fact]
    public async Task A_gap_the_sizes_can_t_leave_is_questioned()
    {
        // E and the lengths leave 0.58, 0.28 to 0.88 with their tolerances.
        GenerationResult result = await Generate(Definition(1.10));
        Assert.True(result.Success);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Warning && i.Path == "package.dims.G" && i.Message.Contains("0.58", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.2)]
    [InlineData(2.5)]
    public async Task A_gap_out_of_range_is_an_error(double gap)
    {
        GenerationResult result = await Generate(Definition(gap));
        Assert.False(result.Success);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.G");
    }

    [Fact]
    public async Task It_is_for_two_opposite_rows_with_nothing_between()
    {
        JsonObject corner = Definition(0.58, Terminal("left", "1", 0.43), Terminal("top", "2", 0.30));
        JsonObject three = Definition(0.58, Terminal("left", "1", 0.43));
        JsonObject pad = Uniform(0.58);
        ((JsonObject)pad["package"]!["dims"]!)["D2"] = 0.8;
        ((JsonObject)pad["package"]!["dims"]!)["E2"] = 0.3;
        foreach (JsonObject definition in new[] { corner, three, pad })
        {
            GenerationResult result = await Generate(definition);
            Assert.False(result.Success);
            Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.G" && i.Message.Contains("leave it out", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task A_qfn_has_no_such_dimension()
    {
        JsonObject definition = Definition(0.58);
        definition["package"]!["family"] = "qfn";
        ((JsonObject)definition["package"]!["params"]!).Remove("kind");
        GenerationResult result = await Generate(definition);
        Assert.Contains(result.Issues, i => i.Path == "package.dims.G" && i.Severity != IssueSeverity.Info);
    }
}
