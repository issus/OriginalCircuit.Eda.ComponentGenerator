using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using OriginalCircuit.Eda.Primitives;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// A hole off its pad's centre (request 20261217-1540 item 1): C&amp;K PTS840's pin-in-paste pins 3
/// and 4 go through plated holes inside their SMD pads, toward the pads' outer ends.
/// </summary>
public class DrillOffsetTests
{
    private static string Switch(string pin3 = """ "drill": 0.5, "drillOffset": { "x": -0.4, "y": 0 } """, int rotation = 0) => $$"""
        {
          "schemaVersion": "1.0",
          "outputs": ["pcblib", "step"],
          "part": { "manufacturer": "Test", "partNumber": "PTS" },
          "package": { "family": "custom", "name": "PTS", "dims": { "D": 3.5, "E": 4.2, "A": 2.0 }, "params": { "polarised": false } },
          "landPatterns": { "manufacturer": { "pads": [
            { "number": "1", "x": -2.0, "y": 1.0, "width": 1.0, "height": 0.8 },
            { "number": "2", "x": 2.0, "y": 1.0, "width": 1.0, "height": 0.8 },
            { "number": "3", "x": -2.0, "y": -1.0, "width": 1.6, "height": 0.8, {{pin3}} },
            { "number": "4", "x": 2.0, "y": -1.0, "width": 1.6, "height": 0.8, "drill": 0.5, "drillOffset": { "x": 0.4, "y": 0 } } ] } },
          "orientation": { "rotation": {{rotation}} }
        }
        """;

    private static async Task<(GenerationResult Result, PcbPad[] Pads)> Generate(string json)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(json);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        return (result, [.. library.Components.Cast<PcbComponent>().Single().Pads.Cast<PcbPad>()]);
    }

    private static (double X, double Y) Mm(CoordPoint p) => (Math.Round(p.X.ToMm(), 4), Math.Round(p.Y.ToMm(), 4));

    [Fact]
    public async Task The_pad_sits_at_its_hole_with_the_copper_offset_back()
    {
        (GenerationResult result, PcbPad[] pads) = await Generate(Switch());
        PcbPad three = pads.Single(p => p.Designator == "3"), four = pads.Single(p => p.Designator == "4");
        Assert.Equal((-2.4, -1.0), Mm(three.Location));
        Assert.Equal((2.4, -1.0), Mm(four.Location));
        Assert.Equal(0.4, Math.Round(Coord.FromRaw(three.OffsetXFromHoleCenter[0]).ToMm(), 4));
        Assert.Equal(-0.4, Math.Round(Coord.FromRaw(four.OffsetXFromHoleCenter[31]).ToMm(), 4));
        Assert.All(three.OffsetYFromHoleCenter, y => Assert.Equal(0, y));
        Assert.Equal(0.5, Math.Round(three.HoleSize.ToMm(), 4));

        // The surface pads are untouched.
        Assert.Equal((-2.0, 1.0), Mm(pads.Single(p => p.Designator == "1").Location));
        Assert.All(pads.Single(p => p.Designator == "1").OffsetXFromHoleCenter, x => Assert.Equal(0, x));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
    }

    [Fact]
    public async Task A_turned_footprint_turns_the_hole_with_its_pad()
    {
        (_, PcbPad[] pads) = await Generate(Switch(rotation: 90));
        PcbPad three = pads.Single(p => p.Designator == "3");

        // (-2.4, -1.0) turned 90° anticlockwise is (1.0, -2.4); the offset stays in the pad's frame.
        Assert.Equal((1.0, -2.4), Mm(three.Location));
        Assert.Equal(90, three.Rotation, 6);
        Assert.Equal(0.4, Math.Round(Coord.FromRaw(three.OffsetXFromHoleCenter[0]).ToMm(), 4));
    }

    [Fact]
    public async Task A_tall_slotted_pad_is_turned_so_its_slot_runs_along_it()
    {
        // E-Switch EG1206's frame legs: a 1.4 × 2.9 obround pad around a 0.7 × 2.2 slot along Y. Altium keeps
        // a slot along its pad's X, so the pad goes out 2.9 × 1.4 turned 90° (as the owner redrew it by hand).
        (GenerationResult result, PcbPad[] pads) = await Generate(Switch(""" "drill": 0.5 """).Replace(
            """{ "number": "4", "x": 2.0, "y": -1.0, "width": 1.6, "height": 0.8, "drill": 0.5, "drillOffset": { "x": 0.4, "y": 0 } }""",
            """{ "number": "4", "x": 2.0, "y": -1.0, "width": 1.4, "height": 2.9, "shape": "obround", "drill": 0.7, "slotLength": 2.2 }""", StringComparison.Ordinal));
        PcbPad four = pads.Single(p => p.Designator == "4");
        Assert.Equal(PadHoleType.Slot, four.HoleType);
        Assert.Equal(90, four.Rotation, 6);
        Assert.Equal((2.9, 1.4), (Math.Round(four.SizeTop.X.ToMm(), 4), Math.Round(four.SizeTop.Y.ToMm(), 4)));
        Assert.Equal(2.2, Math.Round(Coord.FromRaw(four.HoleSlotLength).ToMm(), 4));
        Assert.Equal((2.0, -1.0), Mm(four.Location));
        // The 3D pin stands along Y: its envelope fits it, with no "short of the envelope" warning.
        Assert.DoesNotContain(result.Issues, i => i.Message.Contains("envelope", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_turned_footprint_turns_a_slot_with_its_pad()
    {
        // A slot runs along its pad's X: a quarter turn of the footprint turns the pad, not its sides.
        (_, PcbPad[] pads) = await Generate(Switch(""" "drill": 0.5, "slotLength": 1.2 """, rotation: 90));
        PcbPad three = pads.Single(p => p.Designator == "3");
        Assert.Equal(PadHoleType.Slot, three.HoleType);
        Assert.Equal(90, three.Rotation, 6);
        Assert.Equal((1.6, 0.8), (Math.Round(three.SizeTop.X.ToMm(), 4), Math.Round(three.SizeTop.Y.ToMm(), 4)));
        Assert.Equal((1.0, -2.0), Mm(three.Location));
    }

    [Theory]
    [InlineData(""" "drillOffset": { "x": -0.4, "y": 0 } """)]
    [InlineData(""" "drill": 0.5, "drillOffset": { "x": -0.6, "y": 0 } """)]
    [InlineData(""" "drill": 0.5, "drillOffset": { "x": 0, "y": 0.2 } """)]
    public async Task A_hole_outside_its_pad_is_refused(string pin3)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Switch(pin3));
        Assert.False(result.Success);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "landPatterns.manufacturer.pads[2].drillOffset");
    }
}
