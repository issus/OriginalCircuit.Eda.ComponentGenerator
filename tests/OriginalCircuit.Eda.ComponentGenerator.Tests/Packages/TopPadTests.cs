using System.Text;
using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Exposed metal on a package's top (package.body.topPads; request 20261214-1030): a top-cooled
/// DFN's clip (onsemi Dual Cool), set into the moulding by the STEP library's no-lead and dual-row
/// templates.
/// </summary>
public class TopPadTests
{
    private static JsonObject Example(string file, JsonObject? body)
    {
        var definition = (JsonObject)JsonNode.Parse(File.ReadAllText(TestPaths.Example(file)))!;
        definition["outputs"] = new JsonArray("pcblib", "step");
        if (body is not null)
        {
            definition["package"]!["body"] = body;
        }

        return definition;
    }

    private static JsonObject Pads(double width, double height, double x = 0, double y = 0, double? protrusion = null)
    {
        var body = new JsonObject { ["topPads"] = new JsonArray(new JsonObject { ["x"] = x, ["y"] = y, ["width"] = width, ["height"] = height }) };
        if (protrusion is double p)
        {
            body["topPadProtrusion"] = p;
        }

        return body;
    }

    private static async Task<(string Step, double Height)> GenerateAsync(JsonObject definition)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        PcbComponentBody body = library.Components.Cast<PcbComponent>().First().ComponentBodies.Cast<PcbComponentBody>().First();
        return (Encoding.UTF8.GetString(result.File(GeneratedFileKind.Step)!.Content), body.OverallHeight.ToMm());
    }

    private static async Task<IReadOnlyList<Issue>> ErrorsAsync(JsonObject definition)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.False(result.Success);
        return [.. result.Issues.Where(i => i.Severity == IssueSeverity.Error)];
    }

    [Theory]
    [InlineData("ti-vson-10-drc0010k.json", 1.6, 2.2)]
    [InlineData("nexperia-so14-sot108-1.json", 2.0, 5.0)]
    public async Task A_top_pad_is_set_into_the_moulding(string file, double width, double height)
    {
        (string plain, double flush) = await GenerateAsync(Example(file, null));
        (string step, double withPad) = await GenerateAsync(Example(file, Pads(width, height)));
        Assert.DoesNotContain("'top pad'", plain, StringComparison.Ordinal);
        Assert.Contains("'top pad'", step, StringComparison.Ordinal);
        Assert.Equal(flush, withPad, 4); // flush with the top by default
    }

    [Fact]
    public async Task A_proud_top_pad_raises_the_body()
    {
        (_, double flush) = await GenerateAsync(Example("ti-vson-10-drc0010k.json", Pads(1.6, 2.2)));
        (_, double proud) = await GenerateAsync(Example("ti-vson-10-drc0010k.json", Pads(1.6, 2.2, protrusion: 0.05)));
        Assert.Equal(flush + 0.05, proud, 4);
    }

    [Fact]
    public async Task Several_top_pads_are_numbered()
    {
        var body = new JsonObject
        {
            ["topPads"] = new JsonArray(
                new JsonObject { ["x"] = -0.6, ["y"] = 0, ["width"] = 0.8, ["height"] = 2.0, ["cornerRadius"] = 0.1 },
                new JsonObject { ["x"] = 0.6, ["y"] = 0, ["width"] = 0.8, ["height"] = 2.0 }),
        };
        (string step, _) = await GenerateAsync(Example("ti-vson-10-drc0010k.json", body));
        Assert.Contains("'top pad 1'", step, StringComparison.Ordinal);
        Assert.Contains("'top pad 2'", step, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_family_without_them_refuses_top_pads() =>
        Assert.Contains(await ErrorsAsync(Example("resistor-0603.json", Pads(0.5, 0.5))), i => i.Path == "package.body.topPads");

    [Fact]
    public async Task A_thickness_without_pads_is_refused() =>
        Assert.Contains(await ErrorsAsync(Example("ti-vson-10-drc0010k.json", new JsonObject { ["topPadThickness"] = 0.1 })), i => i.Path == "package.body.topPadThickness");

    [Theory]
    [InlineData(0, 1, null, "package.body.topPads[0]")]
    [InlineData(1, 1, 0.5, "package.body.topPads[0].cornerRadius")]
    public async Task A_bad_pad_is_refused_at_its_path(double width, double height, double? radius, string path)
    {
        JsonObject body = Pads(width, height);
        if (radius is double r)
        {
            body["topPads"]![0]!["cornerRadius"] = r;
        }

        Assert.Contains(await ErrorsAsync(Example("ti-vson-10-drc0010k.json", body)), i => i.Path == path);
    }

    [Fact]
    public async Task A_pad_off_the_top_is_refused() =>
        Assert.Contains(await ErrorsAsync(Example("nexperia-so14-sot108-1.json", Pads(2.0, 2.0, x: 2.5))), i => i.Path == "package" && i.Message.Contains("top pad", StringComparison.Ordinal));
}
