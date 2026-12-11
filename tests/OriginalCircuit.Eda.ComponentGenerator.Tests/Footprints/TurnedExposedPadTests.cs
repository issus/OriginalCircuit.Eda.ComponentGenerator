using System.Text.Json;
using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using PadShape = OriginalCircuit.Eda.ComponentGenerator.Model.PadShape;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// A turned exposed pad (TI X2SON-4 DQN0004A's 0.48 mm square at 45°): its land keeps its size
/// and outline, and the lead lands are cut back along its edges to keep the spacing from it.
/// </summary>
public class TurnedExposedPadTests
{
    private static readonly FootprintStyle Style = new();

    private static TerminalDefinition T(TerminalSide side, double offset) => new()
    {
        Side = side, Offset = offset, Width = Dimension.Range(0.15, 0.28), Length = Dimension.Range(0.15, 0.30),
    };

    private static PackageDefinition X2son4(double rotation = 45)
    {
        PackageDefinition p = PackageFamilyTests.Package("dfn", new()
        {
            ["D"] = Dimension.Range(0.95, 1.05), ["E"] = Dimension.Range(0.95, 1.05), ["A"] = Dimension.Range(0.35, 0.4),
        });
        p.Terminals = [T(TerminalSide.Left, 0.325), T(TerminalSide.Left, -0.325), T(TerminalSide.Right, -0.325), T(TerminalSide.Right, 0.325)];
        p.ExposedPads = [new ExposedPadDefinition { Width = new Dimension(0.38, 0.48, 0.60), Height = new Dimension(0.38, 0.48, 0.60), Rotation = rotation }];
        return p;
    }

    private static (IReadOnlyList<FootprintResult> Results, IssueList Issues) Generate(PackageDefinition p)
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilyTests.Describe(p, issues);
        return (FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues), issues);
    }

    [Fact]
    public void The_pad_s_land_is_its_turned_outline_at_full_size()
    {
        (IReadOnlyList<FootprintResult> results, IssueList issues) = Generate(X2son4());
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(3, results.Count);
        foreach (Footprint f in results.Select(r => r.Footprint))
        {
            Pad pad = f.Pads.Single(p => p.Designator == "5");
            Assert.Equal(PadShape.Polygon, pad.Shape);
            Assert.Equal(PadRole.ExposedPad, pad.Role);

            // A diamond: corners 0.48/√2 out along each axis; the full 0.48 × 0.48 area.
            IReadOnlyList<Vec2> outline = pad.PlacedOutline!;
            Assert.Equal(4, outline.Count);
            Assert.All(outline, v => Assert.Equal(0.48 / Math.Sqrt(2), Math.Abs(v.X) + Math.Abs(v.Y), 5));
            Assert.Equal(0.48 * 0.48, Math.Abs(Polygon2.SignedArea(outline)), 5);
        }
    }

    [Fact]
    public void Lead_lands_are_cut_at_45_degrees_to_keep_the_spacing()
    {
        (IReadOnlyList<FootprintResult> results, IssueList issues) = Generate(X2son4());
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Info && i.Message.Contains("lands of leads 1, 2, 3, 4 are cut back", StringComparison.Ordinal));
        foreach (Footprint f in results.Select(r => r.Footprint))
        {
            IReadOnlyList<Vec2> diamond = f.Pads.Single(p => p.Designator == "5").PlacedOutline!;
            foreach (Pad lead in f.Pads.Where(p => p.Designator != "5"))
            {
                Assert.Equal(PadShape.Polygon, lead.Shape);
                IReadOnlyList<Vec2> land = lead.PlacedOutline!;
                Assert.Equal(Style.MinExposedPadSpacing, Polygon2.Distance(land, diamond), 4);
                Assert.True(Polygon2.ContainsStrictly(land, lead.Centre), $"lead {lead.Designator}'s anchor is inside its land");

                // One edge of the cut land runs at 45° (parallel to the diamond's facing edge).
                Assert.Contains(Enumerable.Range(0, land.Count), k =>
                {
                    Vec2 e = land[(k + 1) % land.Count] - land[k];
                    return e.Length > 1e-6 && Math.Abs(Math.Abs(e.X) - Math.Abs(e.Y)) < 1e-6;
                });
            }

            // The leads keep their symmetry: pin 1 mirrors pin 4 across Y.
            Vec2[] one = [.. f.Pads.Single(p => p.Designator == "1").PlacedOutline!.Select(v => new Vec2(Math.Round(-v.X, 5), Math.Round(v.Y, 5))).OrderBy(v => v.X).ThenBy(v => v.Y)];
            Vec2[] four = [.. f.Pads.Single(p => p.Designator == "4").PlacedOutline!.Select(v => new Vec2(Math.Round(v.X, 5), Math.Round(v.Y, 5))).OrderBy(v => v.X).ThenBy(v => v.Y)];
            Assert.Equal(one, four);
        }
    }

    [Fact]
    public void A_pad_square_to_the_body_is_unchanged()
    {
        // rotation 90 is still square to the body: the old rectangle rules apply (and, here, refuse it).
        (_, IssueList issues) = Generate(X2son4(rotation: 90));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Message.Contains("pad 5's land would be", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(90, 0.2, 0.3)]
    [InlineData(-270, 0.2, 0.3)]
    [InlineData(180, 0.3, 0.2)]
    public void A_quarter_turn_swaps_the_pad_s_sides(double rotation, double x, double y)
    {
        PackageDefinition p = X2son4(rotation);
        p.ExposedPads![0].Width = Dimension.Tolerance(0.3, 0.02);
        p.ExposedPads[0].Height = Dimension.Tolerance(0.2, 0.02);
        ExposedPad pad = Assert.Single(PackageFamilyTests.Describe(p).ExposedPads);
        Assert.False(pad.Turned);
        Assert.Equal(x, pad.Width.Nominal, 9);
        Assert.Equal(y, pad.Height.Nominal, 9);
    }

    [Theory]
    [InlineData("""{ "rotation": 400 }""", "package.exposedPads[0].rotation")]
    [InlineData("""{ "rotation": 45, "joins": ["1"] }""", "package.exposedPads[0].joins")]
    [InlineData("""{ "rotation": 45, "width": { "nom": 0.8, "min": 0.75, "max": 0.85 }, "height": { "nom": 0.8, "min": 0.75, "max": 0.85 } }""", "package.exposedPads[0]")]
    public void Bad_turned_pads_are_refused_at_their_path(string change, string path)
    {
        // The last: a 0.85 square turned 45° spans 1.2 mm, wider than the 1 mm body.
        JsonObject node = JsonNode.Parse(JsonSerializer.Serialize(X2son4(), DefinitionJson.Options))!.AsObject();
        var pad = (JsonObject)node["exposedPads"]![0]!;
        foreach ((string key, JsonNode? value) in JsonNode.Parse(change)!.AsObject())
        {
            pad[key] = value?.DeepClone();
        }

        PackageDefinition p = JsonSerializer.Deserialize<PackageDefinition>(node.ToJsonString(), DefinitionJson.Options)!;
        var issues = new IssueList();
        PackageFamilies.Find("dfn")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void The_body_draws_the_turned_pad_beside_TI_s_bevelled_terminals()
    {
        // Each terminal bevelled 0.18 on its corner facing the diamond, as TI draws DQN0004A.
        PackageDefinition p = X2son4();
        PadCorner[] facing = [PadCorner.BottomRight, PadCorner.TopRight, PadCorner.TopLeft, PadCorner.BottomLeft];
        for (int i = 0; i < 4; i++)
        {
            p.Terminals![i].Corners = [new CornerDefinition { Corner = facing[i], Shape = CornerShape.Chamfer, Size = 0.18 }];
        }

        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "X2SON", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.Equal(["1", "2", "3", "4", "5"], body.Terminals.Select(t => t.Name).Order(StringComparer.Ordinal));
        BodyTerminal pad = body.Terminals.Single(t => t.Name == "5");
        Assert.Equal(0, pad.X, 3);
        Assert.Equal(0, pad.Y, 3);
        Assert.DoesNotContain(body.Notes, n => n.Contains("no exposed pads", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(CornerShape.Chamfer, 0.18, 0.0, null)]
    [InlineData(CornerShape.Chamfer, 0.22, 0.0, "package.terminals[0].corners[0].size")]
    [InlineData(CornerShape.Round, 0.11, 0.0, "package.terminals[0].corners[0].size")]
    [InlineData(CornerShape.Chamfer, 0.15, 0.1, "package.terminals[0].corners")]
    public void Terminal_bevels_may_run_up_to_the_smaller_side_as_TI_s_do(CornerShape shape, double size, double other, string? path)
    {
        // Pin 1 is 0.225 long (X) by 0.215 wide (Y) at nominal: TI bevels its corner facing the pad by
        // 0.18. A round corner stays under half the side; two corners on one edge must leave some of it.
        PackageDefinition p = X2son4();
        p.Terminals![0].Corners = [new CornerDefinition { Corner = PadCorner.BottomRight, Shape = shape, Size = size }];
        if (other > 0)
        {
            p.Terminals[0].Corners!.Add(new CornerDefinition { Corner = PadCorner.TopRight, Shape = CornerShape.Chamfer, Size = other });
        }

        var issues = new IssueList();
        PackageFamilies.Find("dfn")!.Describe(p, issues);
        if (path is not null)
        {
            Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
            return;
        }

        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "X2SON", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(5, body.Terminals.Count);
    }

    [Fact]
    public async Task The_cut_lands_and_the_diamond_read_back_as_custom_shape_pads()
    {
        var definition = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib"),
            ["part"] = new JsonObject { ["manufacturer"] = "Texas Instruments", ["partNumber"] = "TLV74018PDQNR" },
            ["package"] = JsonNode.Parse(JsonSerializer.Serialize(X2son4(), DefinitionJson.Options)),
            ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
        };
        definition["package"]!["name"] = "X2SON-4";
        definition["package"]!["code"] = "DQN0004A";
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));

        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Equal(3, library.Components.Count);
        foreach (PcbComponent c in library.Components.Cast<PcbComponent>())
        {
            Assert.Equal(5, c.Pads.Count);
            Assert.All(c.Pads.Cast<PcbPad>(), p => Assert.Single(c.GetCustomPadShapes(p)));
        }
    }

    /// <summary>
    /// Toshiba DFN5B (TCR8BM datasheet Rev.5.0.A pp.13-14; request 20261212-0030): a 0.63 square
    /// turned 45°, with a 0.20 wide stem running 0.18 out from its corner toward pins 3 and 4.
    /// </summary>
    private static PackageDefinition Dfn5b(double stemX = 0.4355, double stemLength = 0.18)
    {
        PackageDefinition p = PackageFamilyTests.Package("dfn", new()
        {
            ["D"] = Dimension.Tolerance(1.20, 0.05), ["E"] = Dimension.Tolerance(1.20, 0.05), ["A"] = Dimension.Range(0.35, 0.40), ["A1"] = 0,
        });
        TerminalDefinition Pin(TerminalSide side, double offset, string number) => new()
        {
            Side = side, Offset = offset, Number = number, Width = Dimension.Tolerance(0.30, 0.05), Length = Dimension.Tolerance(0.30, 0.05),
        };
        p.Terminals = [Pin(TerminalSide.Top, -0.40, "1"), Pin(TerminalSide.Bottom, -0.40, "2"), Pin(TerminalSide.Bottom, 0.40, "3"), Pin(TerminalSide.Top, 0.40, "4")];
        p.ExposedPads =
        [
            new ExposedPadDefinition
            {
                Number = "5", Width = Dimension.Tolerance(0.63, 0.05), Height = Dimension.Tolerance(0.63, 0.05), Rotation = 45,
                Tabs = [new PadTabDefinition { X = stemX, Y = 0, Width = Dimension.Exact(stemLength), Height = Dimension.Exact(0.20) }],
            },
        ];
        return p;
    }

    [Fact]
    public void A_turned_pad_takes_a_tab_square_to_the_body()
    {
        (IReadOnlyList<FootprintResult> results, IssueList issues) = Generate(Dfn5b());
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        foreach (Footprint f in results.Select(r => r.Footprint))
        {
            List<Pad> five = [.. f.Pads.Where(p => p.Designator == "5")];
            Assert.Equal(2, five.Count);
            Pad stem = five.Single(p => p.Shape != PadShape.Polygon);
            Assert.Equal(PadRole.ExposedPad, stem.Role);
            Assert.True(stem.Bounds.Max.X > 0.52, $"{f.Variant}: the stem reaches {stem.Bounds.Max.X}");
            Assert.True(Polygon2.Overlaps(five.Single(p => p.Shape == PadShape.Polygon).PlacedOutline!, stem.Bounds.Corners));
            foreach (Pad lead in f.Pads.Where(p => p.Designator != "5"))
            {
                Assert.True(Polygon2.Distance(lead.PlacedOutline ?? lead.Bounds.Corners, stem.Bounds.Corners) >= Style.MinExposedPadSpacing - 1e-6, $"{f.Variant}: lead {lead.Designator} is too close to the stem");
            }
        }

        var bodyIssues = new IssueList();
        // The body takes the stem one piece with the pad. (Toshiba's exact stem, its inner corners
        // on the diamond's edges, waits on the STEP union; this one starts 0.01 further in.)
        BodyResult? body = BodyGenerator.Generate(Dfn5b(0.4305, 0.19), "X", bodyIssues);
        Assert.False(bodyIssues.HasErrors, string.Join("; ", bodyIssues.All));
        Assert.True(body is not null, string.Join("; ", bodyIssues.All));
    }

    [Fact]
    public void A_tab_clear_of_the_turned_pad_is_refused()
    {
        // At x 0.55 the stem (0.46-0.64) starts beyond the diamond's corner (0.4455).
        var issues = new IssueList();
        PackageFamilies.Find("dfn")!.Describe(Dfn5b(0.55), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path.Contains(".tabs[0]", StringComparison.Ordinal));
    }
}
