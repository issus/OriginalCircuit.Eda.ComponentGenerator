using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using OriginalCircuit.Eda.Primitives;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// Request 20261217-1400 part 2: a custom part's non-plated peg holes (package.holes), slotted
/// plated pads (slotLength), and the board access hole a rear-adjust trimmer's wiper needs
/// (package.boardHole).
/// </summary>
public class NonPlatedHoleTests
{
    /// <summary>A 6 mm tactile switch: four pins (pin 1's in a slot), two pegs, and an access hole under it.</summary>
    private static string Switch(string holes = """[ { "x": -2.25, "y": 0, "diameter": 1.0 }, { "x": 2.25, "y": 0, "diameter": 0.8, "slotLength": 1.6, "rotation": 90 } ]""", string pin1 = """ "drill": 0.6, "slotLength": 1.2 """, string family = "custom") => $$"""
        {
          "schemaVersion": "1.0",
          "outputs": ["pcblib", "step"],
          "part": { "manufacturer": "Test", "partNumber": "SW1" },
          "package": {
            "family": "{{family}}", "name": "SW6", "dims": { "D": 6.0, "E": 6.0, "A": 3.5 },
            "holes": {{holes}},
            "boardHole": { "shape": "round", "width": 1.5, "height": 1.5, "x": 0, "y": 0 }
          },
          "landPatterns": { "manufacturer": { "pads": [
            { "number": "1", "x": -3.25, "y": 2.25, "width": 1.8, "height": 1.2, {{pin1}} },
            { "number": "2", "x": 3.25, "y": 2.25, "width": 1.6, "height": 1.6, "drill": 1.0, "shape": "circle" },
            { "number": "3", "x": -3.25, "y": -2.25, "width": 1.6, "height": 1.6, "drill": 1.0, "shape": "circle" },
            { "number": "4", "x": 3.25, "y": -2.25, "width": 1.6, "height": 1.6, "drill": 1.0, "shape": "circle" } ] } },
          "orientation": { "rotation": 0 }
        }
        """;

    private static async Task<GenerationResult> Generate(string json) => await new ComponentGenerator().GenerateAsync(json);

    [Fact]
    public async Task Peg_holes_slots_and_the_access_hole_are_written_as_altium_reads_them()
    {
        GenerationResult result = await Generate(Switch());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);

        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        PcbComponent footprint = library.Components.Cast<PcbComponent>().Single();
        PcbPad[] pads = [.. footprint.Pads.Cast<PcbPad>()];

        // Two unnumbered, unplated holes with no copper beyond them: one round, one slotted.
        PcbPad[] holes = [.. pads.Where(p => string.IsNullOrEmpty(p.Designator))];
        Assert.Equal(2, holes.Length);
        Assert.All(holes, h => Assert.False(h.IsPlated));
        PcbPad peg = holes.Single(h => h.HoleType == PadHoleType.Round);
        Assert.Equal(1.0, Math.Round(peg.HoleSize.ToMm(), 4));
        Assert.Equal(1.0, Math.Round(peg.SizeTop.X.ToMm(), 4));
        PcbPad slot = holes.Single(h => h.HoleType == PadHoleType.Slot);
        Assert.Equal(0.8, Math.Round(slot.HoleSize.ToMm(), 4));
        Assert.Equal(1.6, Math.Round(Coord.FromRaw(slot.HoleSlotLength).ToMm(), 4));
        Assert.Equal(90, slot.Rotation, 6);

        // Pin 1's plated slot, 0.6 wide and 1.2 long.
        PcbPad pin1 = pads.Single(p => p.Designator == "1");
        Assert.True(pin1.IsPlated);
        Assert.Equal(PadHoleType.Slot, pin1.HoleType);
        Assert.Equal(1.2, Math.Round(Coord.FromRaw(pin1.HoleSlotLength).ToMm(), 4));

        // The access hole is a board cutout.
        Assert.Contains(footprint.Regions.Cast<PcbRegion>(), r => r.IsBoardCutout == true);
    }

    [Fact]
    public async Task The_body_puts_pins_in_the_plated_holes_only()
    {
        GenerationResult result = await Generate(Switch());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        string step = System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Step)!.Content);
        Assert.Contains("pin 1 1", step, StringComparison.Ordinal);
        Assert.Contains("pin 4 4", step, StringComparison.Ordinal);
        Assert.DoesNotContain("pin  ", step, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""[ { "x": 0, "y": 0, "diameter": 0 } ]""", null, "custom", "package.holes[0].diameter")]
    [InlineData("""[ { "x": 0, "y": 0, "diameter": 1.0, "slotLength": 0.8 } ]""", null, "custom", "package.holes[0].slotLength")]
    [InlineData("[]", """ "drill": 0.6, "slotLength": 0.5 """, "custom", "landPatterns.manufacturer.pads[0].slotLength")]
    [InlineData("[]", """ "drill": 0.6, "slotLength": 2.0 """, "custom", "landPatterns.manufacturer.pads[0].slotLength")]
    [InlineData("[]", """ "slotLength": 1.0 """, "custom", "landPatterns.manufacturer.pads[0].slotLength")]
    public async Task Holes_and_slots_that_cannot_be_made_are_refused(string holes, string? pin1, string family, string path)
    {
        GenerationResult result = await Generate(pin1 is null ? Switch(holes, family: family) : Switch(holes, pin1, family));
        Assert.False(result.Success);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void Only_custom_takes_holes()
    {
        PackageDefinition p = Tests.Packages.PackageFamilyTests.Package("dfn", new() { ["D"] = 1.0, ["E"] = 0.6, ["A"] = 0.4, ["e"] = 0.65, ["b"] = 0.25, ["L"] = 0.25 }, """{ "pinsPerSide": 1 }""");
        p.Holes = [new NonPlatedHoleDefinition { X = 0, Y = 0, Diameter = 0.3 }];
        var issues = new IssueList();
        Assert.Null(OriginalCircuit.Eda.ComponentGenerator.Packages.PackageFamilies.Find("dfn")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.holes");
    }
}
