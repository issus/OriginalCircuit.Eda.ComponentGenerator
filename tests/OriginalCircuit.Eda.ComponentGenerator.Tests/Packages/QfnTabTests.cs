using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// 3PEAK QFN3.5X3.5-14-A ("QFM", TPP20608x datasheet EA20230403A2 p.19; request 20261211-0250):
/// a 3.5 mm square QFN with pins 1 and 14 on the short top edge at x = ±0.75 (e1 0.75 BSC), five
/// pins on each side at 0.5 (e), 7 and 8 on the bottom, and a 2.05 mm exposed pad with tie-bar tabs
/// out to the top and bottom edges: solid 0.75 wide out to E3/2 = 1.35, then two 0.2 mm prongs with
/// a 0.35 mm notch between them. The terminals are placed one by one; the tabs are one piece with
/// the pad.
/// </summary>
public class QfnTabTests
{
    // Each tab's land is checked as its own pad: one pad per land would make the pad and its
    // tabs one polygon pad (request 20261215-0100; UnitedPadTests).
    private static readonly StyleProfile Pieces = new() { Footprint = { OnePadPerLand = false } };

    private const string Terminal = """ "width": { "min": 0.20, "max": 0.30 }, "length": { "min": 0.35, "max": 0.45 } """;

    private static string Terminals()
    {
        var list = new List<string>();
        void Add(string number, string side, double offset) =>
            list.Add(FormattableString.Invariant($$"""{ "number": "{{number}}", "side": "{{side}}", "offset": {{offset}}, {{Terminal}} }"""));
        Add("1", "top", -0.75);
        for (int i = 0; i < 5; i++)
        {
            Add((2 + i).ToString(System.Globalization.CultureInfo.InvariantCulture), "left", 1.0 - (0.5 * i));
        }

        Add("7", "bottom", -0.75);
        Add("8", "bottom", 0.75);
        for (int i = 0; i < 5; i++)
        {
            Add((9 + i).ToString(System.Globalization.CultureInfo.InvariantCulture), "right", -1.0 + (0.5 * i));
        }

        Add("14", "top", 0.75);
        return string.Join(",\n", list);
    }

    private const string Tabs = """
        [ { "x": 0, "y": 1.1875, "width": 0.75, "height": 0.325 }, { "x": -0.275, "y": 1.55, "width": 0.2, "height": 0.4 }, { "x": 0.275, "y": 1.55, "width": 0.2, "height": 0.4 },
          { "x": 0, "y": -1.1875, "width": 0.75, "height": 0.325 }, { "x": -0.275, "y": -1.55, "width": 0.2, "height": 0.4 }, { "x": 0.275, "y": -1.55, "width": 0.2, "height": 0.4 } ]
        """;

    private static string Qfm(string tabs = Tabs, string pad = "") => $$"""
        {
          "family": "qfn", "name": "QFN3.5X3.5-14-A",
          "dims": { "D": { "min": 3.4, "max": 3.6 }, "E": { "min": 3.4, "max": 3.6 }, "A": { "min": 0.85, "max": 0.95 }, "A1": { "min": 0, "max": 0.05 }, "A3": 0.203 },
          "terminals": [ {{Terminals()}} ],
          "exposedPads": [ { "number": "15", "width": { "min": 1.95, "max": 2.15 }, "height": { "min": 1.95, "max": 2.15 }{{pad}}, "tabs": {{tabs}} } ],
          "params": { "kind": "QFN" }
        }
        """;

    private static JsonObject Definition(string package, Action<JsonObject>? edit = null)
    {
        var definition = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib", "step"),
            ["part"] = new JsonObject { ["manufacturer"] = "Test", ["partNumber"] = "QFM1" },
            ["package"] = JsonNode.Parse(package),
            ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
        };
        edit?.Invoke((JsonObject)definition["package"]!);
        return definition;
    }

    private static PackageDefinition Package(string package)
    {
        var issues = new IssueList();
        PackageDefinition p = DefinitionJson.Parse(Definition(package).ToJsonString(), issues)!.Package!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return p;
    }

    [Fact]
    public void A_qfn_places_its_terminals_one_by_one_with_pin_1_on_a_short_side()
    {
        PackageGeometry g = PackageFamilyTests.Describe(Package(Qfm()));
        var leads = g.Rows.SelectMany(r => r.Leads.Select(l => (Row: r, Lead: l))).ToDictionary(x => x.Lead.Designator);
        Assert.Equal(14, leads.Count);
        Assert.All(g.Rows, r => Assert.Equal(LeadType.FlatNoLead, r.LeadType));
        Assert.Equal(PackageSide.Top, leads["1"].Row.Side);
        Assert.Equal(-0.75, leads["1"].Lead.Offset, 6);
        Assert.Equal(PackageSide.Left, leads["2"].Row.Side);
        Assert.Equal(1.0, leads["2"].Lead.Offset, 6);
        Assert.Equal(PackageSide.Top, leads["14"].Row.Side);

        ExposedPad pad = Assert.Single(g.ExposedPads);
        Assert.Equal("15", pad.Designator);
        Assert.Equal(6, pad.Tabs.Count);
        Assert.Equal(Rect2.Centred(new Vec2(0, 1.1875), 0.75, 0.325), pad.Tabs[0]);
    }

    [Fact]
    public void Each_tab_is_a_land_of_the_pad_s_number_that_meets_it_and_keeps_clear_of_the_leads()
    {
        var issues = new IssueList();
        var style = new FootprintStyle();
        PackageGeometry g = PackageFamilyTests.Describe(Package(Qfm()));
        IpcLandPattern pattern = IpcCalculator.Calculate(g, FootprintVariant.IpcNominal, style, IpcDataSet.Ipc7351_2005, issues);
        LandPattern lands = LandPatterns.FromIpc(g, pattern, style, issues);
        Assert.DoesNotContain(issues.All, i => i.Severity != IssueSeverity.Info && i.Message.Contains("tab", StringComparison.Ordinal));

        var pieces = lands.Pads.Where(p => p.Designator == "15").ToList();
        Assert.Equal(7, pieces.Count);
        Assert.All(pieces, p => Assert.Equal(PadRole.ExposedPad, p.Role));
        Pad main = pieces[0], solid = pieces[1], prong = pieces[2];
        Assert.Equal(2.05, main.Width, 6);
        Assert.Equal(0.75, solid.Width, 6);
        Assert.Equal(0.325, solid.Height, 6);
        Assert.Equal(1.1875, solid.Centre.Y, 6);
        Assert.Equal(new Vec2(-0.275, 1.55), prong.Centre);
        Assert.Equal(0.2, prong.Width, 6);
        Assert.Equal(0.4, prong.Height, 6);

        // The solid part meets the pad and the prongs meet the solid part: one piece of copper.
        Assert.Equal(main.Bounds.Max.Y, solid.Bounds.Min.Y, 6);
        Assert.Equal(solid.Bounds.Max.Y, prong.Bounds.Min.Y, 6);

        // ...and every piece keeps the exposed-pad spacing from the lead lands.
        foreach (Pad lead in lands.Pads.Where(p => p.Role != PadRole.ExposedPad))
        {
            Assert.All(pieces, piece => Assert.True(
                Math.Max(Math.Max(lead.Bounds.Min.X - piece.Bounds.Max.X, piece.Bounds.Min.X - lead.Bounds.Max.X), Math.Max(lead.Bounds.Min.Y - piece.Bounds.Max.Y, piece.Bounds.Min.Y - lead.Bounds.Max.Y)) >= style.MinExposedPadSpacing - 1e-6,
                $"tab at {piece.Centre} is too close to lead {lead.Designator}"));
        }
    }

    [Fact]
    public async Task The_part_generates_without_warnings_and_reads_back()
    {
        GenerationResult result = await new ComponentGenerator(Pieces).GenerateAsync(Definition(Qfm()).ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);

        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        Assert.All(library.Components.Cast<PcbComponent>(), c => Assert.Equal(7, c.Pads.Count(p => p.Designator == "15")));
        string report = System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content);
        Assert.DoesNotContain("tabs aren't drawn", report, StringComparison.Ordinal);

        // The body draws the pad with its tabs as one piece: one contact, numbered 15.
        BodyResult body = BodyGenerator.Generate(Package(Qfm()), "QFM", new IssueList())!;
        Assert.Equal(15, body.Terminals.Count);
        Assert.Single(body.Terminals, t => t.Name == "15");
    }

    [Fact]
    public async Task Pads_the_pinout_names_alike_are_not_too_close()
    {
        // The library's first go at the part: the tabs as terminals 15 and 16 joined to pad 17, all
        // three named 15 through the pinout. The spacing check ran on the numbers before the
        // pinout and warned "pads 15 and 17 are -0.175 mm apart".
        const string tab = """ "width": { "min": 0.65, "nom": 0.75, "max": 0.85 }, "length": { "min": 0.625, "nom": 0.725, "max": 0.825 } """;
        string package = $$"""
            {
              "family": "qfn", "name": "QFN3.5X3.5-14-A", "footprintName": "TEST QFM",
              "dims": { "D": { "min": 3.4, "max": 3.6 }, "E": { "min": 3.4, "max": 3.6 }, "A": { "min": 0.85, "max": 0.95 }, "A1": { "min": 0, "max": 0.05 } },
              "terminals": [ {{Terminals()}},
                { "number": "15", "side": "top", "offset": 0, {{tab}} }, { "number": "16", "side": "bottom", "offset": 0, {{tab}} } ],
              "exposedPads": [ { "number": "17", "width": { "min": 1.95, "max": 2.15 }, "height": { "min": 1.95, "max": 2.15 }, "joins": ["15", "16"] } ],
              "pinout": { {{string.Join(", ", Enumerable.Range(1, 15).Select(n => $"\"{n}\": \"{n}\""))}}, "16": "15", "17": "15" }
            }
            """;
        GenerationResult result = await new ComponentGenerator(Pieces).GenerateAsync(Definition(package).ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Message.Contains("apart", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("""[ { "x": 0, "y": 1.3, "width": 0.75, "height": 0.2 } ]""", "", "package.exposedPads[0].tabs[0]")]
    [InlineData("""[ { "x": 0, "y": 1.4, "width": 0.75, "height": 0.75 } ]""", "", "package.exposedPads[0].tabs[0]")]
    [InlineData("""[ { "x": 0, "y": 1.1875, "width": 0, "height": 0.325 } ]""", "", "package.exposedPads[0].tabs[0].width")]
    [InlineData("""[ { "x": 0, "y": 1.6, "width": 0.2, "height": 0.2 } ]""", """, "rotation": 45""", "package.exposedPads[0].tabs[0]")]
    public void Wrong_tabs_are_refused(string tabs, string pad, string path)
    {
        var issues = new IssueList();
        PackageFamilies.Find("qfn")!.Describe(Package(Qfm(tabs, pad)), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void A_qfn_with_placed_terminals_takes_no_row_counts()
    {
        var issues = new IssueList();
        PackageDefinition p = Package(Qfm());
        p.Params!["nd"] = System.Text.Json.JsonDocument.Parse("5").RootElement;
        PackageFamilies.Find("qfn")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.nd");
    }
}
