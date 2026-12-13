using System.Text;
using System.Text.Json.Nodes;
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

    [Fact]
    public async Task Unknown_colours_are_refused()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(ChipLed(new JsonArray("purple")).ToJsonString());
        Assert.False(result.Success);
    }
}
