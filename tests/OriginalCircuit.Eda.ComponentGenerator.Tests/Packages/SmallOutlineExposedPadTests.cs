using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>Thermal-pad small outlines (PowerPAD HSOIC, HTSSOP, EPAD SO-8) through the soic and sop families.</summary>
public class SmallOutlineExposedPadTests
{
    /// <summary>TI DDA0008J (HSOIC-8 PowerPAD), from its package outline (SLVS632L p.35).</summary>
    internal static Dictionary<string, Dimension> Dda0008J() => new()
    {
        ["D"] = Dimension.Range(4.8, 5.0), ["E1"] = Dimension.Range(3.8, 4.0), ["E"] = Dimension.Range(5.8, 6.2),
        ["A"] = 1.7, ["A1"] = Dimension.Range(0, 0.15), ["e"] = 1.27, ["b"] = Dimension.Range(0.31, 0.51),
        ["c"] = Dimension.Range(0.10, 0.25), ["L"] = Dimension.Range(0.40, 1.27),
        ["D2"] = Dimension.Range(2.5, 3.1), ["E2"] = Dimension.Range(2.0, 2.6),
    };

    [Theory]
    [InlineData("soic", """{ "pinsPerSide": 4 }""")]
    [InlineData("sop", """{ "pinsPerSide": 4, "kind": "SOP" }""")]
    public void The_body_has_the_pad_under_its_centre_numbered_as_the_footprint_s(string family, string parameters)
    {
        PackageDefinition p = PackageFamilyTests.Package(family, Dda0008J(), parameters.Replace(" }", ", \"exposedPadNumber\": \"EP\" }", StringComparison.Ordinal));
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(p, "HSOIC", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        BodyTerminal pad = body.Terminals.Single(t => t.Name == "EP");
        Assert.Equal(0, pad.X, 0.001);
        Assert.Equal(0, pad.Y, 0.001);
        Assert.DoesNotContain(body.Notes, n => n.Contains("exposed pad", StringComparison.Ordinal));
    }

    [Fact]
    public void An_off_centre_soic_pad_is_left_off_the_body_and_the_report_says_so()
    {
        Dictionary<string, Dimension> dims = Dda0008J();
        dims.Remove("D2");
        dims.Remove("E2");
        PackageDefinition p = PackageFamilyTests.Package("soic", dims, """{ "pinsPerSide": 4 }""");
        p.ExposedPads = [new ExposedPadDefinition { Width = Dimension.Range(2.0, 2.6), Height = Dimension.Range(2.5, 3.1), Y = 0.5 }];
        BodyResult body = BodyGenerator.Generate(p, "HSOIC", new IssueList())!;
        Assert.DoesNotContain(body.Terminals, t => t.Name == "9");
        Assert.Contains(body.Notes, n => n.Contains("the STEP soic template draws one centred pad", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("soic", """{ "pinsPerSide": 4 }""")]
    [InlineData("sop", """{ "pinsPerSide": 4, "kind": "SOP" }""")]
    public void A_small_outline_takes_a_centred_exposed_pad_numbered_after_the_leads(string family, string parameters)
    {
        PackageGeometry g = PackageFamilyTests.Describe(PackageFamilyTests.Package(family, Dda0008J(), parameters));
        ExposedPad pad = Assert.Single(g.ExposedPads);
        Assert.Equal("9", pad.Designator);
        Assert.Equal(2.3, pad.Width.Nominal, 6);
        Assert.Equal(2.8, pad.Height.Nominal, 6);
        Assert.Equal(0, pad.Centre.X, 6);
        Assert.Equal(0, pad.Centre.Y, 6);
    }

    [Fact]
    public void The_exposed_pad_number_may_be_given()
    {
        PackageGeometry g = PackageFamilyTests.Describe(PackageFamilyTests.Package("soic", Dda0008J(), """{ "pinsPerSide": 4, "exposedPadNumber": "EP" }"""));
        Assert.Equal("EP", Assert.Single(g.ExposedPads).Designator);
    }

    [Fact]
    public void A_sot_23_has_no_exposed_pad()
    {
        var issues = new IssueList();
        var dims = new Dictionary<string, Dimension>
        {
            ["D"] = Dimension.Range(2.8, 3.0), ["E1"] = Dimension.Range(1.5, 1.7), ["E"] = Dimension.Range(2.6, 3.0), ["A"] = Dimension.Range(0.9, 1.45),
            ["e"] = 0.95, ["b"] = Dimension.Range(0.3, 0.5), ["L"] = Dimension.Range(0.3, 0.6), ["D2"] = 1.0, ["E2"] = 1.0,
        };
        PackageFamilies.Find("sot-23")!.Describe(PackageFamilyTests.Package("sot-23", dims, """{ "pinsPerSide": 3 }"""), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.D2");
    }

    [Fact]
    public async Task Every_footprint_of_a_PowerPAD_SOIC_has_the_pad_and_so_does_the_body()
    {
        var dims = new JsonObject();
        foreach ((string k, Dimension v) in Dda0008J())
        {
            dims[k] = new JsonObject { ["min"] = v.Min, ["max"] = v.Max };
        }

        dims["e"] = 1.27;
        dims["A"] = new JsonObject { ["max"] = 1.7 };
        var definition = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib", "step"),
            ["part"] = new JsonObject { ["manufacturer"] = "Texas Instruments", ["partNumber"] = "TPS5430DDAR" },
            ["package"] = new JsonObject
            {
                ["family"] = "soic", ["name"] = "HSOIC-8", ["code"] = "DDA0008J", ["dims"] = dims,
                ["params"] = new JsonObject { ["pinsPerSide"] = 4 },
            },
            ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
        };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));

        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        Assert.Equal(3, library.Components.Count);
        foreach (PcbComponent footprint in library.Components.Cast<PcbComponent>())
        {
            Assert.Equal(["1", "2", "3", "4", "5", "6", "7", "8", "9"], footprint.Pads.Select(p => p.Designator).Order(StringComparer.Ordinal));
        }

        // The template draws the pad (terminal 9, function "pad") and it sits on pad 9 of every footprint.
        Assert.DoesNotContain("exposed pad", System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        Assert.Contains("pad", System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Step)!.Content), StringComparison.Ordinal);
    }
}
