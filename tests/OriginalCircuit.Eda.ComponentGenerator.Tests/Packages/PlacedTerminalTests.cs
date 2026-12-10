using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>A dfn's terminals placed one by one (package.terminals): mixed sizes and pitches, a strip out to one end.</summary>
public class PlacedTerminalTests
{
    private static readonly FootprintStyle Style = new();

    private static TerminalDefinition T(TerminalSide side, double offset, double width, double length) =>
        new() { Side = side, Offset = offset, Width = Dimension.Tolerance(width, 0.05), Length = Dimension.Tolerance(length, 0.05) };

    /// <summary>
    /// Diodes V-DFN3020-13/SWP (AP63357QZV-7), 2 × 3: a large terminal at the top of each side,
    /// three small ones below it at 0.45, and a switch-node strip from the centre out to the top.
    /// </summary>
    internal static PackageDefinition VDfn3020()
    {
        PackageDefinition p = PackageFamilyTests.Package("dfn", new()
        {
            ["D"] = Dimension.Tolerance(3.0, 0.05), ["E"] = Dimension.Tolerance(2.0, 0.05), ["A"] = Dimension.Tolerance(0.85, 0.05),
        });
        p.Terminals =
        [
            T(TerminalSide.Left, 0.675, 1.525, 0.60), T(TerminalSide.Left, -0.375, 0.20, 0.40), T(TerminalSide.Left, -0.825, 0.20, 0.40), T(TerminalSide.Left, -1.275, 0.20, 0.40),
            T(TerminalSide.Right, -1.275, 0.20, 0.40), T(TerminalSide.Right, -0.825, 0.20, 0.40), T(TerminalSide.Right, -0.375, 0.20, 0.40), T(TerminalSide.Right, 0.675, 1.525, 0.60),
            T(TerminalSide.Top, 0, 0.20, 1.50),
        ];
        return p;
    }

    private static LandPattern Lands(PackageGeometry g, FootprintVariant variant = FootprintVariant.IpcNominal, IssueList? issues = null)
    {
        issues ??= new IssueList();
        return LandPatterns.FromIpc(g, IpcCalculator.Calculate(g, variant, Style, IpcDataSet.Ipc7351_2005, issues), Style, issues);
    }

    [Fact]
    public void Terminals_are_numbered_in_list_order_and_grouped_into_rows_by_side_and_length()
    {
        PackageGeometry g = PackageFamilyTests.Describe(VDfn3020());
        Assert.Equal(["1", "2", "3", "4", "5", "6", "7", "8", "9"], g.AllLeads.Select(x => x.Lead.Designator).Order(NaturalComparer.Instance));
        Assert.Equal(5, g.Rows.Count);
        Assert.All(g.Rows, r => Assert.True(r.Placed));
        (LeadRow row, Lead lead) = g.AllLeads.Single(x => x.Lead.Designator == "9");
        Assert.Equal(PackageSide.Top, row.Side);
        Assert.Equal(1.5, row.TipDistance.Nominal, 6);
        Assert.Equal(1.5, row.TerminalLength.Nominal, 6);
        Assert.Equal(0.20, lead.Width!.Value.Nominal, 6);
        Assert.Equal(new Geometry.Vec2(-0.7, 0.675), g.Pin1Position);
    }

    [Fact]
    public void Each_terminal_gets_its_IPC_land_and_neighbours_keep_the_copper_gap()
    {
        LandPattern lands = Lands(PackageFamilyTests.Describe(VDfn3020()));
        Pad big = lands.Pads.Single(p => p.Designator == "1"), small = lands.Pads.Single(p => p.Designator == "2"), strip = lands.Pads.Single(p => p.Designator == "9");

        // Table 3-14 at the nominal level: Z = 2.7 across the sides, 3.7 along the strip.
        Assert.Equal(-1.35, big.Bounds.Min.X, 6);
        Assert.Equal(1.85, strip.Bounds.Max.Y, 6);

        // The small terminal beside the large one gets only its share of the gap between them, so
        // its land is narrower than its neighbours'.
        Assert.True(small.Height < lands.Pads.Single(p => p.Designator == "3").Height);
        Assert.InRange(big.Bounds.Min.Y - small.Bounds.Max.Y, Style.MinPadSpacing - 1e-9, Style.MinPadSpacing + 0.01);

        for (int i = 0; i < lands.Pads.Count; i++)
        {
            for (int j = i + 1; j < lands.Pads.Count; j++)
            {
                Assert.False(lands.Pads[i].Bounds.Inflate(Style.MinPadSpacing - 0.006).Overlaps(lands.Pads[j].Bounds),
                    $"lands {lands.Pads[i].Designator} and {lands.Pads[j].Designator} are closer than {Style.MinPadSpacing}");
            }
        }
    }

    [Theory]
    [InlineData(FootprintVariant.IpcLeast)]
    [InlineData(FootprintVariant.IpcNominal)]
    [InlineData(FootprintVariant.IpcMost)]
    public void Uniform_terminals_placed_one_by_one_give_the_uniform_lands(FootprintVariant variant)
    {
        // A 2 × 2 DFN-6 at 0.65: placing its terminals by hand gives the same lands as pinsPerSide.
        var dims = new Dictionary<string, Dimension>
        {
            ["D"] = Dimension.Tolerance(2.0, 0.1), ["E"] = Dimension.Tolerance(2.0, 0.1), ["A"] = Dimension.Tolerance(0.75, 0.05),
        };
        PackageDefinition uniform = PackageFamilyTests.Package("dfn", new(dims) { ["e"] = 0.65, ["b"] = Dimension.Tolerance(0.3, 0.05), ["L"] = Dimension.Tolerance(0.3, 0.05) }, """{ "pinsPerSide": 3 }""");
        PackageDefinition placed = PackageFamilyTests.Package("dfn", dims);
        placed.Terminals =
        [
            T(TerminalSide.Left, 0.65, 0.3, 0.3), T(TerminalSide.Left, 0, 0.3, 0.3), T(TerminalSide.Left, -0.65, 0.3, 0.3),
            T(TerminalSide.Right, -0.65, 0.3, 0.3), T(TerminalSide.Right, 0, 0.3, 0.3), T(TerminalSide.Right, 0.65, 0.3, 0.3),
        ];
        placed.Terminals.ForEach(t => t.Width = Dimension.Tolerance(0.3, 0.05));
        var a = Lands(PackageFamilyTests.Describe(uniform), variant).Pads.OrderBy(p => p.Designator, StringComparer.Ordinal).ToList();
        var b = Lands(PackageFamilyTests.Describe(placed), variant).Pads.OrderBy(p => p.Designator, StringComparer.Ordinal).ToList();
        Assert.Equal(a, b);
    }

    [Theory]
    [InlineData("pinsPerSide too", "package.params.pinsPerSide")]
    [InlineData("pitch too", "package.dims.e")]
    [InlineData("overlap", "package.terminals")]
    [InlineData("past the end", "package.terminals[0]")]
    [InlineData("too long", "package.terminals[8].length")]
    [InlineData("duplicate number", "package.terminals[1].number")]
    public void Bad_terminal_lists_are_refused_by_path(string fault, string path)
    {
        PackageDefinition p = VDfn3020();
        switch (fault)
        {
            case "pinsPerSide too": p.Params = new() { ["pinsPerSide"] = System.Text.Json.JsonDocument.Parse("4").RootElement }; break;
            case "pitch too": p.Dims["e"] = 0.45; break;
            case "overlap": p.Terminals![2].Offset = -0.45; break;
            case "past the end": p.Terminals![0].Offset = 1.0; break;
            case "too long": p.Terminals![8].Length = Dimension.Exact(3.0); break;
            default: p.Terminals![0].Number = "2"; p.Terminals[1].Number = "2"; break;
        }

        var issues = new IssueList();
        PackageFamilies.Find("dfn")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void A_dfn_or_qfn_without_terminals_still_needs_its_pitch_and_pin_counts()
    {
        var issues = new IssueList();
        PackageDefinition p = VDfn3020();
        p.Terminals = null;
        PackageFamilies.Find("dfn")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.e");
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.pinsPerSide");

        // A qfn takes placed terminals too (request 20261211-0250); without them it needs its rows.
        var qfn = new IssueList();
        PackageDefinition q = VDfn3020();
        q.Family = "qfn";
        q.Terminals = null;
        PackageFamilies.Find("qfn")!.Describe(q, qfn);
        Assert.Contains(qfn.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.e");
        Assert.Contains(qfn.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.nd");
    }

    [Fact]
    public async Task The_body_places_each_terminal_on_its_land()
    {
        PackageDefinition p = VDfn3020();
        p.Terminals![0].Corners = [new CornerDefinition { Corner = PadCorner.TopRight, Shape = CornerShape.Notch, Size = 0.15 }];
        p.Terminals[8].Number = "SW";
        var definition = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib", "step"),
            ["part"] = new JsonObject { ["manufacturer"] = "Diodes Inc", ["partNumber"] = "AP63357QZV-7" },
            ["package"] = JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(p, DefinitionJson.Options)),
            ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
        };
        definition["package"]!["name"] = "V-DFN3020-13";
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Equal(3, result.Manifest!.Footprints.Count);
        Assert.NotNull(result.File(GeneratedFileKind.Step));

        // Every terminal's contact is on the footprint pad of its number (else a warning), the strip's included.
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        BodyResult body = BodyGenerator.Generate(p, "VDFN", new IssueList())!;
        Assert.Equal(["1", "2", "3", "4", "5", "6", "7", "8", "SW"], body.Terminals.Select(t => t.Name).Order(StringComparer.Ordinal));
        BodyTerminal strip = body.Terminals.Single(t => t.Name == "SW");
        Assert.Equal(0, strip.X, 0.001);
        Assert.Equal(0.75, strip.Y, 0.001);
    }

    [Theory]
    [InlineData(0.05, null)]
    [InlineData(0.0, "package.terminals[1].corners[0].size")]
    [InlineData(0.10, "package.terminals[1].corners[0].size")]
    public void Terminal_corners_are_checked(double size, string? path)
    {
        // Terminal 2 is 0.20 wide: a corner may be at most just under 0.10.
        PackageDefinition p = VDfn3020();
        p.Terminals![1].Corners = [new CornerDefinition { Corner = PadCorner.TopRight, Shape = CornerShape.Round, Size = size }];
        var issues = new IssueList();
        PackageFamilies.Find("dfn")!.Describe(p, issues);
        if (path is null)
        {
            Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        }
        else
        {
            Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
        }
    }
}
