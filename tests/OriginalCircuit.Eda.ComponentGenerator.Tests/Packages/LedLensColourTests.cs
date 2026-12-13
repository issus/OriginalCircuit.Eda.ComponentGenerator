using System.Text;
using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// An LED's 3D lens takes its emitters' colours (requests 20261214-0500 and 0510): a tint from the
/// STEP library's palette, striped when they differ, a white emitter keeping the phosphor yellow.
/// </summary>
public class LedLensColourTests
{
    private static JsonObject ChipLed(JsonArray? emitters, string fill = "clear") => new()
    {
        ["schemaVersion"] = "1.0",
        ["outputs"] = new JsonArray("step"),
        ["part"] = new JsonObject { ["description"] = "chip LED" },
        ["package"] = new JsonObject
        {
            ["family"] = "chip-led",
            ["emitters"] = emitters,
            ["dims"] = new JsonObject
            {
                ["L"] = new JsonObject { ["nom"] = 1.6, ["tol"] = 0.1 }, ["W"] = new JsonObject { ["nom"] = 0.8, ["tol"] = 0.1 },
                ["A"] = new JsonObject { ["nom"] = 0.6, ["tol"] = 0.1 }, ["T"] = new JsonObject { ["nom"] = 0.3, ["tol"] = 0.1 },
            },
            ["params"] = new JsonObject { ["fill"] = fill },
        },
    };

    private static JsonObject Radial(JsonArray? emitters, string? style = null)
    {
        var parameters = new JsonObject { ["polarised"] = true };
        if (style is not null)
        {
            parameters["style"] = style;
        }

        return new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("step"),
            ["part"] = new JsonObject { ["description"] = "5 mm LED" },
            ["package"] = new JsonObject
            {
                ["family"] = "radial",
                ["name"] = "LED5",
                ["emitters"] = emitters,
                ["dims"] = new JsonObject { ["D"] = 5.0, ["A"] = 8.6, ["e"] = 2.54, ["b"] = 0.5 },
                ["params"] = parameters,
            },
        };
    }

    private static async Task<string> StepAsync(JsonObject definition)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        return Encoding.UTF8.GetString(result.File(GeneratedFileKind.Step)!.Content);
    }

    private static async Task<IReadOnlyList<Issue>> ErrorsAsync(JsonObject definition)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.False(result.Success);
        return [.. result.Issues.Where(i => i.Severity == IssueSeverity.Error)];
    }

    [Fact]
    public async Task A_red_emitter_tints_a_clear_lens_translucent_red()
    {
        string step = await StepAsync(ChipLed(new JsonArray("red")));
        Assert.Contains("'clear red lens'", step, StringComparison.Ordinal);
        Assert.Contains("SURFACE_STYLE_TRANSPARENT(", step, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Different_emitters_stripe_the_lens()
    {
        string step = await StepAsync(ChipLed(new JsonArray("red", "green", "blue"), "diffused"));
        foreach (string colour in new[] { "red", "green", "blue" })
        {
            Assert.Contains($"'diffused {colour} lens'", step, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task A_white_emitter_keeps_the_phosphor_yellow()
    {
        string step = await StepAsync(ChipLed(new JsonArray("white")));
        Assert.Contains("'phosphor'", step, StringComparison.Ordinal);
        Assert.DoesNotContain("SURFACE_STYLE_TRANSPARENT(", step, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_emitters_the_lens_is_as_before()
    {
        string step = await StepAsync(ChipLed(null));
        Assert.Contains("'clear silicone'", step, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_through_hole_led_drawn_as_a_radial_part_takes_its_colour_not_a_can()
    {
        string step = await StepAsync(Radial(new JsonArray("green")));
        Assert.Contains("'diffused green lens'", step, StringComparison.Ordinal);
        Assert.DoesNotContain("sleeve", step, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Emitters_are_refused_where_there_is_no_lens()
    {
        Assert.Contains(await ErrorsAsync(Radial(new JsonArray("green"), "electrolytic")), i => i.Path == "package.emitters");
        Assert.Contains(await ErrorsAsync(ChipLed(new JsonArray())), i => i.Path == "package.emitters");

        JsonObject soic = ChipLed(new JsonArray("red"));
        soic["package"]!["family"] = "custom";
        soic["package"]!["dims"] = new JsonObject { ["D"] = 2.0, ["E"] = 2.0, ["A"] = 1.0 };
        soic["package"]!.AsObject().Remove("params");
        Assert.Contains(await ErrorsAsync(soic), i => i.Path == "package.emitters");
    }

    private static async Task<List<PcbComponentBody>> BodiesAsync(JsonObject definition)
    {
        definition["outputs"] = new JsonArray("pcblib", "step");
        definition["orientation"] = new JsonObject { ["pin1"] = "left" };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        PcbComponent first = library.Components.Cast<PcbComponent>().First();
        return [.. first.ComponentBodies.Cast<PcbComponentBody>()];
    }

    [Theory]
    [InlineData("clear", 0.5)]
    [InlineData("diffused", 0.75)]
    public async Task The_pcblib_carries_a_tinted_lens_as_a_translucent_body_of_its_own(string fill, double opacity)
    {
        // Altium sets opacity per body and ignores the STEP file's transparency (request 20261214-0900).
        List<PcbComponentBody> bodies = await BodiesAsync(ChipLed(new JsonArray("red"), fill));
        Assert.Equal(2, bodies.Count);
        Assert.Equal(1, bodies[0].BodyOpacity3D, 6);
        Assert.Equal(opacity, bodies[1].BodyOpacity3D, 6);
        Assert.EndsWith(" lens.step", bodies[1].ModelName, StringComparison.Ordinal);
        Assert.True(bodies[1].StandoffHeight.ToMm() > 0, "the lens sits on the frame");
        Assert.Equal(0.6, bodies[1].OverallHeight.ToMm(), 4); // the lens top, at the 0.6 nominal height
        Assert.True(bodies[1].OverallHeight.ToMm() <= bodies[0].OverallHeight.ToMm() + 1e-9);
    }

    [Fact]
    public async Task The_opaque_body_leaves_the_lens_out_and_the_standalone_step_keeps_it()
    {
        JsonObject definition = ChipLed(new JsonArray("red"));
        string whole = await StepAsync(ChipLed(new JsonArray("red")));
        Assert.Contains("'clear red lens'", whole, StringComparison.Ordinal);
        definition["outputs"] = new JsonArray("pcblib", "step");
        definition["orientation"] = new JsonObject { ["pin1"] = "left" };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        var models = library.Models.ToDictionary(m => m.Name, m => m.StepData ?? "");
        Assert.Equal(2, models.Count);
        Assert.DoesNotContain("lens'", models.Single(m => !m.Key.Contains("lens", StringComparison.Ordinal)).Value, StringComparison.Ordinal);
        Assert.Contains("'clear red lens'", models.Single(m => m.Key.Contains("lens", StringComparison.Ordinal)).Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_opaque_lens_stays_in_the_one_body()
    {
        Assert.Single(await BodiesAsync(ChipLed(new JsonArray("white"))));
        Assert.Single(await BodiesAsync(ChipLed(null)));
    }

    [Fact]
    public async Task Unknown_colours_are_refused()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(ChipLed(new JsonArray("purple")).ToJsonString());
        Assert.False(result.Success);
    }
}
