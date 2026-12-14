using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

/// <summary>
/// A switching controller's power stage on the right (request 20261214-0600): gate drives
/// (power.gate, power.gate.low) and current-sense inputs (power.sense) above feedback, a synchronous
/// stage drawn BOOT, HO, SW, LO as its FETs are, the sense pins below it, then the switch-node gap.
/// </summary>
public class ControllerStageTests
{
    private static readonly double s_pitch = new StyleProfile().Symbol.GridMils * new StyleProfile().Symbol.PinPitchGrids;

    private static object Pin(string number, string name, string? role, string? group = null, int? index = null) =>
        (role, group) switch
        {
            (null, _) => new { number, name },
            (_, null) => new { number, name, role },
            _ => new { number, name, role, group, index },
        };

    private static SymbolResult Generate(IEnumerable<object> pins)
    {
        var issues = new IssueList();
        SymbolResult? r = SymbolGenerator.Generate(SymbolGeneratorTests.Definition(pins), new StyleProfile(), issues);
        Assert.True(r is not null, string.Join("\n", issues.All));
        return r;
    }

    /// <summary>The right side's pins from the top, with null for each empty row.</summary>
    private static List<string?> RightColumn(SymbolResult r)
    {
        var right = r.Symbol.AllPins.Where(p => p.Side == SymbolSide.Right && !p.Hidden).OrderByDescending(p => p.Location.Y).ToList();
        var rows = new List<string?> { right[0].Name };
        for (int i = 1; i < right.Count; i++)
        {
            int empty = (int)Math.Round((right[i - 1].Location.Y - right[i].Location.Y) / s_pitch) - 1;
            rows.AddRange(Enumerable.Repeat<string?>(null, empty));
            rows.Add(right[i].Name);
        }

        return rows;
    }

    /// <summary>TI LM3489 (SOIC-8): a PFET buck controller.</summary>
    private static List<object> Lm3489(bool roles) =>
    [
        Pin("1", "ISENSE", roles ? "power.sense" : null), Pin("2", "GND", "ground"), Pin("3", "EN", "control.enable"),
        Pin("4", "FB", "feedback"), Pin("5", "ADJ", "config.strap"), Pin("6", "PGND", "ground.power"),
        Pin("7", "PGATE", roles ? "power.gate" : null), Pin("8", "VIN", "power.in"),
    ];

    [Fact]
    public void A_single_drive_and_its_sense_sit_above_feedback()
    {
        Assert.Equal(["PGATE", null, null, "ISENSE", null, "FB"], RightColumn(Generate(Lm3489(roles: true))));
    }

    [Fact]
    public void A_controllers_gate_and_sense_pins_are_recognised_by_name()
    {
        Assert.Equal(["PGATE", null, null, "ISENSE", null, "FB"], RightColumn(Generate(Lm3489(roles: false))));
    }

    [Fact]
    public void A_current_mode_controllers_output_is_its_gate_drive()
    {
        // TI UC3842B (SOIC-8): OUTPUT beside ISENSE and VFB is the gate drive; VREF is a supply output.
        SymbolResult r = Generate(
        [
            Pin("1", "COMP", "config.strap"), Pin("2", "VFB", "feedback"), Pin("3", "ISENSE", null), Pin("4", "RT/CT", "config.strap"),
            Pin("5", "GND", "ground"), Pin("6", "OUTPUT", null), Pin("7", "VCC", "power.in"), Pin("8", "VREF", "power.out"),
        ]);
        Assert.Equal(["VREF", null, "OUTPUT", null, null, "ISENSE", null, "VFB"], RightColumn(r));
    }

    [Fact]
    public void A_synchronous_stage_is_drawn_as_its_fets_with_the_sense_return_below()
    {
        // TI LM5116 (HTSSOP-20): HB, HO, SW, LO as one block (group DRV), two rows between each (request
        // 20261214-1200), CS and CSG below, then FB and VOUT.
        SymbolResult r = Generate(
        [
            Pin("1", "VIN", "power.in"), Pin("2", "UVLO", "control.other"), Pin("3", "RT/SYNC", "config.strap"), Pin("4", "EN", "control.enable"),
            Pin("5", "RAMP", "config.strap"), Pin("6", "AGND", "ground.analog"), Pin("7", "SS", "config.strap"), Pin("8", "FB", "feedback"),
            Pin("9", "COMP", "config.strap"), Pin("10", "VOUT", "feedback"), Pin("11", "DEMB", "analog.in"),
            Pin("12", "CSG", "power.sense"), Pin("13", "CS", "power.sense"), Pin("14", "PGND", "ground.power"),
            Pin("15", "LO", "power.gate.low", "DRV", 3), Pin("16", "VCC", "power.out"), Pin("17", "VCCX", "power.in"),
            Pin("18", "HB", "power.boot", "DRV", 0), Pin("19", "HO", "power.gate", "DRV", 1), Pin("20", "SW", "power.switch", "DRV", 2),
        ]);
        Assert.Equal(["VCC", null, "HB", null, null, "HO", null, null, "SW", null, null, "LO", null, null, "CS", "CSG", null, "FB", "VOUT"], RightColumn(r));
    }

    [Fact]
    public void Ungrouped_synchronous_pins_take_the_same_order()
    {
        // The same stage without a group: the bootstrap, high gate, switch node and low gate are
        // brought together around the switch node, a differential sense pair below them.
        SymbolResult r = Generate(
        [
            Pin("1", "VIN", "power.in"), Pin("2", "FB", "feedback"), Pin("3", "CSN", "power.sense"), Pin("4", "CSP", "power.sense"),
            Pin("5", "LO", "power.gate.low"), Pin("6", "SW", "power.switch"), Pin("7", "HO", "power.gate"), Pin("8", "BOOT", "power.boot"),
            Pin("9", "GND", "ground"),
        ]);
        Assert.Equal(["BOOT", null, null, "HO", null, null, "SW", null, null, "LO", null, null, "CSP", "CSN", null, "FB"], RightColumn(r));
    }

    [Fact]
    public void Two_separate_gate_drives_stand_two_rows_apart()
    {
        // UCC2897A (request 20261214-1100): "2 grid gap between AUX/OUT and OUT/CS".
        SymbolResult r = Generate(
        [
            Pin("1", "VIN", "power.in"), Pin("2", "OUT", "power.gate"), Pin("3", "AUX", "power.gate"), Pin("4", "CS", "power.sense"),
            Pin("5", "FB", "feedback"), Pin("6", "GND", "ground"),
        ]);
        Assert.Equal(["OUT", null, null, "AUX", null, null, "CS", null, "FB"], RightColumn(r));
    }

    [Fact]
    public void A_drive_s_split_source_and_sink_outputs_stay_together()
    {
        // 3PEAK TPM1025 (request 20261214-1110): OUTH and OUTL are one gate drive.
        SymbolResult r = Generate(
        [
            Pin("1", "VDD", "power.in"), Pin("2", "OUTH", "power.gate"), Pin("3", "OUTL", "power.gate"), Pin("4", "CS", "power.sense"),
            Pin("5", "FB", "feedback"), Pin("6", "GND", "ground"),
        ]);
        Assert.Equal(["OUTH", "OUTL", null, null, "CS", null, "FB"], RightColumn(r));
    }

    [Theory]
    [InlineData("OUTH", "OUTL", true)]
    [InlineData("OUT1L", "OUT1H", true)]
    [InlineData("OUTPH", "OUTNL", true)]
    [InlineData("GATE_H", "GATE_L", true)]
    [InlineData("OUT1H", "OUT2L", false)]
    [InlineData("OUT", "AUX", false)]
    [InlineData("HO", "LO", false)]
    [InlineData("OUTH", "OUTH", false)]
    public void Split_outputs_are_told_by_name(string a, string b, bool split) =>
        Assert.Equal(split, SymbolGenerator.SplitDrive(new PinDefinition { Name = a }, new PinDefinition { Name = b }));

    [Fact]
    public void Split_outputs_are_told_by_their_source_and_sink_descriptions() =>
        Assert.True(SymbolGenerator.SplitDrive(
            new PinDefinition { Name = "PU", Description = "Gate drive source output" },
            new PinDefinition { Name = "PD", Description = "Gate drive sink output" }));

    [Fact]
    public void A_sense_pair_below_a_switch_node_stands_two_rows_clear_of_it()
    {
        // LT1618 (request 20261214-1100): two rows between SW and ISP/ISN, the pair together, one
        // row to FB.
        SymbolResult r = Generate(
        [
            Pin("1", "VIN", "power.in"), Pin("2", "SW", "power.switch"), Pin("3", "ISP", "power.sense"), Pin("4", "ISN", "power.sense"),
            Pin("5", "FB", "feedback"), Pin("6", "GND", "ground"),
        ]);
        Assert.Equal(["SW", null, null, "ISP", "ISN", null, "FB"], RightColumn(r));
    }

    [Fact]
    public void A_pin_s_gap_before_overrides_the_rules_and_moves_nothing_else()
    {
        // Rohm BD9F800 (request 20261214-1100): "VOUT and FB should have a 1 grid gap between them".
        var pins = new List<object>
        {
            Pin("1", "VIN", "power.in"), Pin("2", "BOOT", "power.boot"), Pin("3", "SW", "power.switch"),
            new { number = "4", name = "VOUT", role = "feedback" },
            new { number = "5", name = "FB", role = "feedback", placement = new { gapBefore = 1 } }, Pin("6", "GND", "ground"),
        };
        Assert.Equal(["BOOT", null, "SW", null, null, "VOUT", null, "FB"], RightColumn(Generate(pins)));
        pins[4] = new { number = "5", name = "FB", role = "feedback", placement = new { gapBefore = 0 } };
        pins[2] = new { number = "3", name = "SW", role = "power.switch", placement = new { gapBefore = 0 } };
        Assert.Equal(["BOOT", "SW", null, null, "VOUT", "FB"], RightColumn(Generate(pins)));
    }

    [Fact]
    public void A_plain_bucks_bootstrap_and_switch_node_keep_their_gaps()
    {
        SymbolResult r = Generate(
        [
            Pin("1", "VIN", "power.in"), Pin("2", "BOOT", "power.boot"), Pin("3", "SW", "power.switch"), Pin("4", "FB", "feedback"), Pin("5", "GND", "ground"),
        ]);
        Assert.Equal(["BOOT", null, "SW", null, null, "FB"], RightColumn(r));
    }

    [Fact]
    public void A_synchronous_stage_with_only_a_low_drive_still_spaces_boot_and_switch()
    {
        // A gate drive in the stage makes it a controller's: two rows between BOOT, SW and LO.
        SymbolResult r = Generate(
        [
            Pin("1", "VIN", "power.in"), Pin("2", "BOOT", "power.boot"), Pin("3", "SW", "power.switch"), Pin("4", "LO", "power.gate.low"),
            Pin("5", "FB", "feedback"), Pin("6", "GND", "ground"),
        ]);
        Assert.Equal(["BOOT", null, null, "SW", null, null, "LO", null, null, "FB"], RightColumn(r));
    }

    [Fact]
    public void An_output_sense_sits_one_row_below_the_switch_node_and_two_above_feedback()
    {
        // Rohm BD95841 (request 20261214-1200): "VOUT can have a single grid gap between SW, and FB
        // needs a two grid gap between VOUT and FB".
        SymbolResult r = Generate(
        [
            Pin("1", "VIN", "power.in"), Pin("2", "BOOT", "power.boot"), Pin("3", "SW", "power.switch"), Pin("4", "VOUT", "feedback.sense"),
            Pin("5", "FB", "feedback"), Pin("6", "GND", "ground"),
        ]);
        Assert.Equal(["BOOT", null, "SW", null, "VOUT", null, null, "FB"], RightColumn(r));
    }

    [Fact]
    public void An_output_sense_below_a_supply_output_keeps_one_row()
    {
        // MAX8627-style: POUT, a row, OUTS (the supply taken from the output), two rows, FB.
        SymbolResult r = Generate(
        [
            Pin("1", "IN", "power.in"), Pin("2", "POUT", "power.out"), Pin("3", "OUTS", "feedback.sense"), Pin("4", "FB", "feedback"), Pin("5", "GND", "ground"),
        ]);
        Assert.Equal(["POUT", null, "OUTS", null, null, "FB"], RightColumn(r));
    }

    [Fact]
    public void A_remote_sense_pair_stays_together()
    {
        SymbolResult r = Generate(
        [
            Pin("1", "VIN", "power.in"), Pin("2", "SW", "power.switch"), Pin("3", "VSEN+", "feedback.sense"), Pin("4", "VSEN-", "feedback.sense"),
            Pin("5", "FB", "feedback"), Pin("6", "GND", "ground"),
        ]);
        Assert.Equal(["SW", null, "VSEN+", "VSEN-", null, null, "FB"], RightColumn(r));
    }

    [Fact]
    public void Switch_node_pins_of_two_names_stand_two_rows_apart()
    {
        // Vishay SiC461 (request 20261214-1200): "Two grid gap between PHASE and SW", "2 grid gap
        // between VSNS and VFB".
        SymbolResult r = Generate(
        [
            Pin("1", "VIN", "power.in"), Pin("2", "BOOT", "power.boot"), Pin("3", "PHASE", "power.switch"), Pin("4", "PHASE", "power.switch"),
            Pin("5", "SW", "power.switch"), Pin("6", "SW", "power.switch"), Pin("7", "SW", "power.switch"),
            Pin("8", "VSNS", "feedback.sense"), Pin("9", "VFB", "feedback"), Pin("10", "GND", "ground"),
        ]);
        Assert.Equal(["BOOT", null, "PHASE", "PHASE", null, null, "SW", "SW", "SW", null, "VSNS", null, null, "VFB"], RightColumn(r));
    }

    [Theory]
    [InlineData("HDRV", "power.gate")]
    [InlineData("LDRV", "power.gate.low")]
    [InlineData("CSP", "power.sense")]
    [InlineData("CSG", "power.sense")]
    public void Synchronous_controller_names_take_their_roles(string name, string role)
    {
        string[] names = ["VIN", "FB", "COMP", "HDRV", "LDRV", "SW", "BOOT", "CSP", "CSN", "CSG", "GND"];
        Assert.Equal(role, PinClassifier.Classify(name, names).Role);
    }

    [Fact]
    public void Cs_without_a_gate_drive_is_not_a_current_sense()
    {
        Assert.NotEqual("power.sense", PinClassifier.Classify("CS", ["VCC", "CS", "SCK", "MOSI", "MISO", "GND"]).Role);
    }

    [Theory]
    [InlineData("PHASE", null)]
    [InlineData("BST_RTN", null)]
    [InlineData("BOOT_RTN", null)]
    [InlineData("VSWH", "Bootstrap return")]
    public void The_bootstrap_return_sits_below_boot_above_the_switch_node(string name, string? description)
    {
        // SiC438A-style numbering (request 20261214-1310): SW (pin 5) before PHASE (pin 24) by number.
        object Return(string number) => description is null
            ? new { number, name, role = "power.switch" }
            : new { number, name, role = "power.switch", description };
        SymbolResult r = Generate(
        [
            Pin("1", "VIN", "power.in"), Pin("5", "SW", "power.switch"), Pin("6", "SW", "power.switch"),
            Pin("20", "VSNS", "feedback.sense"), Pin("21", "VFB", "feedback"), Pin("23", "BOOT", "power.boot"), Return("24"),
            Pin("25", "GND", "ground"),
        ]);
        Assert.Equal(["BOOT", null, name, null, null, "SW", "SW", null, "VSNS", null, null, "VFB"], RightColumn(r));
    }
}
