using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Micro-X: one flat lead out of each side of a ceramic body, in a cross (request 20261219-1400:
/// Qorvo/RFMD NBB-300, DS131004 p.4: 5.08 square over the lead tips, body 1.78 across the flats,
/// RF leads 0.51 wide, ground leads 1.02, 1.40 tall). Pin 1 is the left lead, numbered
/// counter-clockwise, and its lands are IPC-7351 flat lugs.
/// </summary>
public class MicroXFamilyTests
{
    private static PackageDefinition Nbb300(Dictionary<string, Dimension>? extra = null)
    {
        var dims = new Dictionary<string, Dimension>
        {
            ["E"] = Dimension.Tolerance(5.08, 0.1), ["E1"] = Dimension.Tolerance(1.78, 0.1), ["A"] = Dimension.Exact(1.40),
            ["b"] = Dimension.Tolerance(0.51, 0.05), ["b2"] = Dimension.Tolerance(1.02, 0.05), ["c"] = Dimension.Exact(0.13),
        };
        foreach ((string k, Dimension v) in extra ?? [])
        {
            dims[k] = v;
        }

        return PackageFamilyTests.Package("micro-x", dims);
    }

    [Fact]
    public void One_lead_on_each_side_counter_clockwise_from_the_left()
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilyTests.Describe(Nbb300(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        var leads = g.AllLeads.ToDictionary(x => x.Lead.Designator, x => x.Row);
        Assert.Equal(PackageSide.Left, leads["1"].Side);
        Assert.Equal(PackageSide.Bottom, leads["2"].Side);
        Assert.Equal(PackageSide.Right, leads["3"].Side);
        Assert.Equal(PackageSide.Top, leads["4"].Side);
        Assert.Equal(0.51, leads["1"].TerminalWidth.Nominal);
        Assert.Equal(1.02, leads["4"].TerminalWidth.Nominal);

        // Each lead's exposed underside runs from its tip to the body: (5.08 − 1.78) / 2.
        Assert.Equal(1.65, leads["2"].TerminalLength.Nominal, 6);
        Assert.Equal(2.54, leads["3"].TipDistance.Nominal, 6);
    }

    [Fact]
    public void The_lands_are_flat_lugs_on_all_four_sides()
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilyTests.Describe(Nbb300(), issues);
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(3, results.Count);
        foreach (FootprintResult r in results)
        {
            var pads = r.Footprint.Pads.ToDictionary(p => p.Designator);
            Assert.Equal(4, pads.Count);

            // Left and right lands lie along X, bottom and top along Y, mirrored about the centre.
            Assert.True(pads["1"].Centre.X < 0 && Math.Abs(pads["1"].Centre.Y) < 1e-9 && pads["1"].Width > pads["1"].Height);
            Assert.True(pads["2"].Centre.Y < 0 && Math.Abs(pads["2"].Centre.X) < 1e-9 && pads["2"].Height > pads["2"].Width);
            Assert.Equal(-pads["1"].Centre.X, pads["3"].Centre.X, 6);
            Assert.Equal(-pads["2"].Centre.Y, pads["4"].Centre.Y, 6);

            // Each land reaches past its lead's tip (the IPC toe) and the ground leads' lands are the wider.
            Assert.True(pads["1"].Centre.X - (pads["1"].Width / 2) < -2.54);
            Assert.True(pads["2"].Width > pads["1"].Height);
        }
    }

    [Fact]
    public void The_body_has_its_four_leads_and_takes_its_shape()
    {
        var issues = new IssueList();
        OriginalCircuit.Eda.ComponentGenerator.Bodies.BodyResult body = OriginalCircuit.Eda.ComponentGenerator.Bodies.BodyGenerator.Generate(Nbb300(), "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Path.StartsWith("package.family", StringComparison.Ordinal));
        foreach (string pin in new[] { "pin1", "pin2", "pin3", "pin4" })
        {
            Assert.Contains($"'{pin}'", body.StepText, StringComparison.Ordinal);
        }

        PackageDefinition round = Nbb300();
        round.Params = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, System.Text.Json.JsonElement>>("""{ "bodyShape": "round" }""");
        Assert.NotEqual(body.StepText, OriginalCircuit.Eda.ComponentGenerator.Bodies.BodyGenerator.Generate(round, "X", new IssueList())!.StepText);
    }

    [Fact]
    public void Pin_1_is_on_a_side()
    {
        Assert.True(PackageFamilies.Find("micro-x")!.Pin1OnSide(Nbb300()));
        var issues = new IssueList();
        Assert.Null(Orientation.Resolve(new OrientationDefinition { Pin1 = Pin1Position.TopLeft }, true, issues));
        Assert.NotNull(Orientation.Resolve(new OrientationDefinition { Pin1 = Pin1Position.Left }, true, new IssueList()));
    }

    [Fact]
    public void Leads_must_stand_out_of_the_body_and_be_narrower_than_it()
    {
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("micro-x")!.Describe(Nbb300(new() { ["E"] = Dimension.Exact(1.5) }), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.E");

        issues = new IssueList();
        Assert.Null(PackageFamilies.Find("micro-x")!.Describe(Nbb300(new() { ["b2"] = Dimension.Exact(2.0) }), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.b2");

        issues = new IssueList();
        Assert.Null(PackageFamilies.Find("micro-x")!.Describe(Nbb300(new() { ["L"] = Dimension.Exact(3.0) }), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.L");
    }
}
