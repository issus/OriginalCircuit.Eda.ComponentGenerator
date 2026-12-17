using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using OriginalCircuit.Mech.STEP.Build;
using OriginalCircuit.Mech.STEP.Core;
using OriginalCircuit.Mech.STEP.Geometry;
using OriginalCircuit.Mech.STEP.Modeling;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

public class ExternalBodyTests
{
    /// <summary>The 0603 resistor example, with package.body.model set (or not, when null).</summary>
    internal static string Definition(string? model = "body.step")
    {
        JsonNode node = JsonNode.Parse(File.ReadAllText(TestPaths.Example("resistor-0603.json")))!;
        if (model is not null)
        {
            node["package"]!["body"] = new JsonObject { ["model"] = model };
        }

        return node.ToJsonString();
    }

    /// <summary>A box body from <paramref name="min"/> to <paramref name="max"/> (mm), as a STEP file.</summary>
    internal static byte[] Box(Vec3 min, Vec3 max)
    {
        Part part = new Part("test body").Add("body", OriginalCircuit.Mech.STEP.Modeling.Primitives.Box(min, max, "body"), Appearance.FromHex("#202020", "epoxy"));
        return Encoding.ASCII.GetBytes(StepExporter.Export(part).ToText());
    }

    // The 0603: 1.6 x 0.8 x 0.45 mm.
    internal static byte[] Fitting => Box(new Vec3(-0.8, -0.4, 0), new Vec3(0.8, 0.4, 0.45));

    private static Task<GenerationResult> GenerateAsync(string json, byte[]? model) =>
        new ComponentGenerator().GenerateAsync(json, model is null ? null : new GenerationInputs { BodyModel = model });

    private static IEnumerable<Issue> ModelIssues(GenerationResult r) => r.Issues.Where(i => i.Path == "package.body.model");

    [Fact]
    public async Task A_fitting_model_is_embedded_in_every_footprint_and_written_as_the_STEP()
    {
        byte[] model = Fitting;
        GenerationResult result = await GenerateAsync(Definition(), model);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Empty(ModelIssues(result));

        // The STEP output and the embedded model are the supplied file, read back through the STEP library.
        string expected = StepFile.ParseBytes(model).ToText();
        Assert.Equal(expected, Encoding.UTF8.GetString(result.File(GeneratedFileKind.Step)!.Content));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        PcbModel embedded = Assert.Single(library.Models);
        Assert.Equal(expected, embedded.StepData);
        Assert.All(library.Components.Cast<PcbComponent>(), c => Assert.Single(c.ComponentBodies));

        // The report and the manifest say where it came from.
        string report = Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content);
        string sha = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(model));
        Assert.Contains($"external model body.step ({model.Length} bytes, SHA-256 {sha})", report, StringComparison.Ordinal);
        Assert.Contains("extent X -0.8 to 0.8, Y -0.4 to 0.4, Z 0 to 0.45 mm", report, StringComparison.Ordinal);
        Assert.Equal("external", result.Manifest!.Package!.Body!.Source);
        Assert.Equal(sha, result.Manifest.Package.Body.Sha256);
        Assert.Equal("body.step", result.Manifest.Package.Body.Path);
    }

    [Fact]
    public async Task A_template_body_is_recorded_as_such()
    {
        GenerationResult result = await GenerateAsync(Definition(model: null), null);
        Assert.Equal(new ManifestBody("template"), result.Manifest!.Package!.Body);
    }

    [Theory]
    [InlineData(-0.4, -0.8, 0, 0.4, 0.8, 0.45, "turned a quarter turn")]
    [InlineData(-0.8, -0.4, 0.3, 0.8, 0.4, 0.75, "above the board")]
    [InlineData(-0.8, -0.4, 0, 1.5, 0.4, 0.45, "past the package")]
    [InlineData(-0.3, -0.4, 0, 1.3, 0.4, 0.45, "centred at 0.5, 0")]
    [InlineData(-0.5, -0.25, 0, 0.5, 0.25, 0.45, "does not cover the body")]
    [InlineData(-0.8, -0.4, 0, 0.8, 0.4, 2.0, "taller than the package")]
    public async Task A_model_that_does_not_fit_is_warned_about(double x0, double y0, double z0, double x1, double y1, double z1, string message)
    {
        GenerationResult result = await GenerateAsync(Definition(), Box(new Vec3(x0, y0, z0), new Vec3(x1, y1, z1)));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Issue warning = Assert.Single(ModelIssues(result));
        Assert.Equal(IssueSeverity.Warning, warning.Severity);
        Assert.Contains(message, warning.Message, StringComparison.Ordinal);
    }


    [Fact]
    public async Task An_axial_model_s_formed_leads_are_within_the_package()
    {
        // Vishay DO-41 formed to 10.16 mm, its 0.86 mm leads reaching 5.51 mm either side and 3 mm
        // below the board (request 20261214-1600: the leads used to be left out of the extent).
        JsonNode node = JsonNode.Parse(File.ReadAllText(TestPaths.Example("vishay-1n4007-do-41.json")))!;
        node["package"]!["body"] = new JsonObject { ["model"] = "body.step" };
        GenerationResult result = await GenerateAsync(node.ToJsonString(), Box(new Vec3(-5.51, -1.35, -3), new Vec3(5.51, 1.35, 2.7)));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(ModelIssues(result), i => i.Severity == IssueSeverity.Warning);

        GenerationResult past = await GenerateAsync(node.ToJsonString(), Box(new Vec3(-7, -1.35, -3), new Vec3(7, 1.35, 2.7)));
        Assert.Contains(ModelIssues(past), i => i.Message.Contains("past the package", StringComparison.Ordinal));
    }
    [Fact]
    public async Task A_model_within_the_plan_outline_is_within_the_part()
    {
        // request 20261217-2310 (Same Sky TS21): package.outline takes in a cover's tabs and clips past
        // the 6 x 6 body, out to x = ±4.5; a model filling it fits, one past it does not.
        const string json = """
            {
              "schemaVersion": "1.0",
              "outputs": ["pcblib", "step"],
              "part": { "manufacturer": "Test", "partNumber": "SW" },
              "package": { "family": "custom", "name": "SW", "dims": { "D": 6.0, "E": 6.0, "A": 2.5 }, "params": { "polarised": false },
                "outline": [[-4.5, -3], [4.5, -3], [4.5, 3], [-4.5, 3]], "body": { "model": "body.step" } },
              "landPatterns": { "manufacturer": { "pads": [
                { "number": "1", "x": -3.5, "y": 2.25, "width": 0.8, "height": 1.0 },
                { "number": "2", "x": 3.5, "y": 2.25, "width": 0.8, "height": 1.0 } ] } },
              "orientation": { "rotation": 0 }
            }
            """;
        GenerationResult result = await GenerateAsync(json, Box(new Vec3(-4.5, -3, 0), new Vec3(4.5, 3, 2.5)));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Empty(ModelIssues(result));

        GenerationResult past = await GenerateAsync(json, Box(new Vec3(-5.5, -3, 0), new Vec3(5.5, 3, 2.5)));
        Assert.Contains(ModelIssues(past), i => i.Message.Contains("past the package", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_model_s_length_unit_is_read()
    {
        // The same numbers in metres are a body 1000 times the size.
        string text = Encoding.ASCII.GetString(Fitting);
        Assert.Contains("SI_UNIT(.MILLI.,.METRE.)", text, StringComparison.Ordinal);
        byte[] metres = Encoding.ASCII.GetBytes(text.Replace("SI_UNIT(.MILLI.,.METRE.)", "SI_UNIT($,.METRE.)", StringComparison.Ordinal));
        GenerationResult result = await GenerateAsync(Definition(), metres);
        Assert.Contains(ModelIssues(result), i => i.Message.Contains("taller than the package", StringComparison.Ordinal));
        Assert.Contains("(modelled in m)", Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_model_that_is_not_supplied_or_not_STEP_is_an_error()
    {
        GenerationResult missing = await GenerateAsync(Definition(), null);
        Assert.False(missing.Success);
        Assert.Contains(ModelIssues(missing), i => i.Severity == IssueSeverity.Error && i.Message.Contains("was not supplied", StringComparison.Ordinal));

        GenerationResult garbage = await GenerateAsync(Definition(), Encoding.ASCII.GetBytes("solid cube\nendsolid\n"));
        Assert.False(garbage.Success);
        // The reader is lenient: text that is not STEP reads as a file with no geometry.
        Assert.Contains(ModelIssues(garbage), i => i.Severity == IssueSeverity.Error && (i.Message.Contains("not a readable STEP file", StringComparison.Ordinal) || i.Message.Contains("no solid geometry", StringComparison.Ordinal)));

        GenerationResult empty = await GenerateAsync(Definition(), []);
        Assert.False(empty.Success);
    }

    [Fact]
    public async Task A_model_the_definition_does_not_name_is_ignored_with_a_warning()
    {
        GenerationResult result = await GenerateAsync(Definition(model: null), Fitting);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Contains(ModelIssues(result), i => i.Severity == IssueSeverity.Warning && i.Message.Contains("ignored", StringComparison.Ordinal));
        Assert.Equal("template", result.Manifest!.Package!.Body!.Source);
    }

    [Theory]
    [InlineData("body.stl")]
    [InlineData("  ")]
    public void The_model_path_must_name_a_STEP_file(string path)
    {
        var issues = new IssueList();
        ComponentDefinition definition = DefinitionJson.Parse(Definition(path), issues)!;
        DefinitionValidator.Validate(definition, issues);
        Assert.Contains(issues.All, i => i.Path == "package.body.model" && i.Severity == IssueSeverity.Error);
    }
}
