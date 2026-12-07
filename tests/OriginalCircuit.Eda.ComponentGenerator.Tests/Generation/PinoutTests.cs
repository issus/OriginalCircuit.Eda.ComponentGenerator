using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Altium.Models.Sch;
using OriginalCircuit.Eda.ComponentGenerator.Altium;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>Pads named by letters through package.pinout (G/D/S, A/K), several sharing one name.</summary>
public partial class PinoutTests
{
    private static JsonNode Example(string name) => JsonNode.Parse(File.ReadAllText(TestPaths.Example(name)))!;

    private static JsonObject Pinout(params (string Position, string Designator)[] pads)
    {
        var o = new JsonObject();
        foreach ((string position, string designator) in pads)
        {
            o[position] = designator;
        }

        return o;
    }

    private static async Task<GenerationResult> GenerateAsync(JsonNode definition) => await new ComponentGenerator().GenerateAsync(definition.ToJsonString());

    private static async Task<string> DumpAsync(GenerationResult result)
    {
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        return AltiumTextDump.Dump(library);
    }

    [GeneratedRegex(@"Designator=(\S+)")]
    private static partial Regex DesignatorAttribute();

    // Primitive ids are derived from the footprint name, so they differ with the name.
    [GeneratedRegex(@"\{[0-9A-F-]{36}\}")]
    private static partial Regex Guid();

    [Fact]
    public async Task A_pinout_renames_the_pads_and_changes_nothing_else_but_the_names()
    {
        // SOD-123F with pin 1 the cathode: K and A. The bar across the pin-1 end, the copper and the
        // body are exactly those of the numbered footprint.
        JsonNode plain = Example("diodes-sod-123f.json");
        JsonNode lettered = Example("diodes-sod-123f.json");
        lettered["package"]!["pinout"] = Pinout(("1", "K"), ("2", "A"));
        GenerationResult before = await GenerateAsync(plain), after = await GenerateAsync(lettered);
        Assert.True(after.Success, string.Join("\n", after.Issues));

        Assert.Equal(["DIODES SOD-123F KA", "DIODES SOD-123F KA-L", "DIODES SOD-123F KA-N", "DIODES SOD-123F KA-M"], after.Manifest!.Footprints.Select(f => f.Name));
        Assert.Equal("PCB - DIODES - DIODES SOD-123F KA.PcbLib", after.File(GeneratedFileKind.PcbLib)!.Name);

        // The 3D body does not depend on the pads' names: one STEP model, named without the pinout.
        Assert.Equal(before.File(GeneratedFileKind.Step)!.Name, after.File(GeneratedFileKind.Step)!.Name);
        Assert.Equal(before.File(GeneratedFileKind.Step)!.Content, after.File(GeneratedFileKind.Step)!.Content);
        Assert.All(after.Manifest.Footprints, f => Assert.Equal("DIODES SOD-123F.step", f.Model));

        string renamed = DesignatorAttribute().Replace(await DumpAsync(after), m => m.Groups[1].Value switch
        {
            "K" => "Designator=1",
            "A" => "Designator=2",
            _ => m.Value,
        }).Replace("DIODES SOD-123F KA", "DIODES SOD-123F", StringComparison.Ordinal);
        Assert.Equal(Guid().Replace(await DumpAsync(before), "{id}"), Guid().Replace(renamed, "{id}"));
    }

    [Fact]
    public async Task Several_pads_may_share_a_designator_and_join_one_symbol_pin()
    {
        // The SOT-23-5 LDO example's package as a MOSFET: 1, 4, 5 = D, 2 = G, 3 = S. The symbol has
        // three pins, G, S and D, and each finds its pads.
        JsonNode d = Example("ti-tlv75533p-dbv.json");
        d["pins"] = new JsonArray(
            new JsonObject { ["number"] = "G", ["name"] = "G", ["role"] = "control.other" },
            new JsonObject { ["number"] = "S", ["name"] = "S", ["role"] = "ground" },
            new JsonObject { ["number"] = "D", ["name"] = "D", ["role"] = "power.switch" });
        d["package"]!["pinout"] = Pinout(("1", "D"), ("2", "G"), ("3", "S"), ("4", "D"), ("5", "D"));
        GenerationResult result = await GenerateAsync(d);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity != IssueSeverity.Info);
        Assert.All(result.Manifest!.Footprints, f => Assert.StartsWith("TI SOT-23-5 DBV0005A DGSDD", f.Name, StringComparison.Ordinal));

        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        foreach (PcbComponent footprint in library.Components.Cast<PcbComponent>())
        {
            Assert.Equal(["D", "D", "D", "G", "S"], footprint.Pads.Select(p => p.Designator).Order(StringComparer.Ordinal));
        }

        using var schStream = new MemoryStream(result.File(GeneratedFileKind.SchLib)!.Content);
        var symbols = (SchLibrary)await AltiumLibrary.OpenSchLibAsync(schStream);
        SchComponent symbol = Assert.Single(symbols.Components.Cast<SchComponent>());
        Assert.Equal(["D", "G", "S"], symbol.Pins.Select(p => p.Designator).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_symbol_pin_with_no_pad_of_its_letter_is_an_error()
    {
        JsonNode d = Example("ti-tlv75533p-dbv.json");
        d["pins"] = new JsonArray(
            new JsonObject { ["number"] = "G", ["name"] = "G", ["role"] = "control.other" },
            new JsonObject { ["number"] = "S", ["name"] = "S", ["role"] = "ground" },
            new JsonObject { ["number"] = "D", ["name"] = "D", ["role"] = "power.switch" },
            new JsonObject { ["number"] = "K", ["name"] = "K", ["role"] = "nc" });
        d["package"]!["pinout"] = Pinout(("1", "D"), ("2", "G"), ("3", "S"), ("4", "D"), ("5", "D"));
        GenerationResult result = await GenerateAsync(d);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Message.Contains("no pad for pin K", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_position_the_package_does_not_have_is_an_error_and_one_left_out_keeps_its_number()
    {
        JsonNode unknown = Example("diodes-sod-123f.json");
        unknown["package"]!["pinout"] = Pinout(("1", "K"), ("3", "A"));
        GenerationResult bad = await GenerateAsync(unknown);
        Assert.False(bad.Success);
        Issue error = Assert.Single(bad.Issues, i => i.Severity == IssueSeverity.Error);
        Assert.Equal("package.pinout.3", error.Path);
        Assert.Contains("no pad '3'", error.Message, StringComparison.Ordinal);

        JsonNode partial = Example("diodes-sod-123f.json");
        partial["package"]!["pinout"] = Pinout(("1", "K"));
        GenerationResult result = await GenerateAsync(partial);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Warning && i.Path == "package.pinout" && i.Message.Contains("Pad 2 is not in the pinout", StringComparison.Ordinal));
        Assert.Contains("Designator=2", await DumpAsync(result), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("1", "")]
    [InlineData("1", "G S")]
    [InlineData("1", "DRAIN12")]
    [InlineData("1", "D/2")]
    public void A_designator_must_be_a_few_letters_or_digits(string position, string designator)
    {
        JsonNode d = Example("diodes-sod-123f.json");
        d["package"]!["pinout"] = Pinout((position, designator));
        var issues = new IssueList();
        ComponentDefinition definition = DefinitionJson.Parse(d.ToJsonString(), issues)!;
        DefinitionValidator.Validate(definition, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == $"package.pinout.{position}");
    }

    [Fact]
    public async Task A_pinout_that_makes_a_name_too_long_is_refused()
    {
        JsonNode d = Example("diodes-sod-123f.json");
        d["package"]!["code"] = "LONGCODE";
        d["package"]!["pinout"] = Pinout(("1", "KATHOD"), ("2", "ANODE"));
        GenerationResult result = await GenerateAsync(d);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.name" && i.Message.Contains("Altium keeps", StringComparison.Ordinal));
    }
}
