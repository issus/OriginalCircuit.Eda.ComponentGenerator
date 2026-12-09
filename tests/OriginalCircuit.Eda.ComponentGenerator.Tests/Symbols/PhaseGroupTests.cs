using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

/// <summary>
/// Pins that share a <c>group</c> but have different roles (a gate driver's half-bridge phase:
/// bootstrap, high-side gate, switch node, low-side gate) sit together as one block, in index
/// order, with a gap between blocks; each role still sets its pin's side and type.
/// </summary>
public class PhaseGroupTests
{
    private static readonly double s_pitch = new StyleProfile().Symbol.GridMils * new StyleProfile().Symbol.PinPitchGrids;

    private static object Pin(string number, string name, string role, string? group = null, int? index = null) =>
        group is null ? new { number, name, role } : new { number, name, role, group, index };

    private static SymbolResult Generate(IEnumerable<object> pins, StyleProfile? profile = null)
    {
        var issues = new IssueList();
        SymbolResult? r = SymbolGenerator.Generate(SymbolGeneratorTests.Definition(pins), profile ?? new StyleProfile(), issues);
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

    /// <summary>TI DRV8300DPW (TSSOP-20): three phases, each BSTx, GHx, SHx, GLx.</summary>
    private static List<object> Drv8300(bool indexed)
    {
        var pins = new List<object>
        {
            Pin("1", "INHA", "signal.in"), Pin("2", "INHB", "signal.in"), Pin("3", "INHC", "signal.in"),
            Pin("4", "INLA", "signal.in"), Pin("5", "INLB", "signal.in"), Pin("6", "INLC", "signal.in"),
            Pin("7", "GVDD", "power.in"), Pin("8", "GND", "ground"),
        };
        (string Phase, string Bst, string Gh, string Sh, string Gl)[] phases = [("C", "14", "13", "12", "9"), ("B", "17", "16", "15", "10"), ("A", "20", "19", "18", "11")];
        foreach (var (phase, bst, gh, sh, gl) in phases)
        {
            pins.Add(Pin(gl, $"GL{phase}", "signal.out", phase, indexed ? 3 : null));
            pins.Add(Pin(sh, $"SH{phase}", "power.switch", phase, indexed ? 2 : null));
            pins.Add(Pin(gh, $"GH{phase}", "signal.out", phase, indexed ? 1 : null));
            pins.Add(Pin(bst, $"BST{phase}", "power.boot", phase, indexed ? 0 : null));
        }

        return pins;
    }

    [Fact]
    public void Each_phase_sits_together_in_index_order_with_a_gap_between_phases()
    {
        var profile = new StyleProfile();
        profile.Symbol.PinElectricalTypes = "role";
        SymbolResult r = Generate(Drv8300(indexed: true), profile);
        Assert.Equal(["BSTA", "GHA", "SHA", "GLA", null, "BSTB", "GHB", "SHB", "GLB", null, "BSTC", "GHC", "SHC", "GLC"], RightColumn(r));

        // The roles still set the pins' types.
        SymbolPin Pin(string name) => r.Symbol.AllPins.Single(p => p.Name == name);
        Assert.Equal(PinElectrical.Passive, Pin("BSTA").Electrical);
        Assert.Equal(PinElectrical.Output, Pin("SHA").Electrical);
        Assert.Equal(PinElectrical.Output, Pin("GLA").Electrical);
        Assert.All(r.Symbol.AllPins.Where(p => p.Name.StartsWith("IN", StringComparison.Ordinal) || p.Name is "GVDD" or "GND"), p => Assert.Equal(SymbolSide.Left, p.Side));
    }

    [Fact]
    public void Without_indices_a_phase_keeps_its_bootstrap_above_its_switch_node()
    {
        // Role order within the block: the bootstrap pin goes above its switch node with a row for
        // the capacitor, then the gates (one role, so in pin-number order: GL before GH here).
        SymbolResult r = Generate(Drv8300(indexed: false));
        Assert.Equal(["BSTA", null, "SHA", "GLA", "GHA", null, "BSTB", null, "SHB", "GLB", "GHB", null, "BSTC", null, "SHC", "GLC", "GHC"], RightColumn(r));
    }

    [Fact]
    public void A_single_half_bridge_driver_keeps_its_phase_together()
    {
        // EG2132 (SOP-8): VB, HO, VS, LO in one group on the right.
        SymbolResult r = Generate([
            Pin("1", "VCC", "power.in"), Pin("2", "HIN", "signal.in"), Pin("3", "LIN", "signal.in"), Pin("4", "GND", "ground"),
            Pin("5", "LO", "signal.out", "HB", 3), Pin("6", "VS", "power.switch", "HB", 2), Pin("7", "HO", "signal.out", "HB", 1), Pin("8", "VB", "power.boot", "HB", 0)]);
        Assert.Equal(["VB", "HO", "VS", "LO"], RightColumn(r));
    }

    [Fact]
    public void A_group_of_one_role_is_unchanged()
    {
        // Port pins with a group keep sorting as before: one role, so no block.
        var pins = new List<object>();
        for (int i = 0; i < 4; i++)
        {
            pins.Add(Pin($"{i + 1}", $"PA{i}", "io.port", "PA", i));
        }

        pins.Add(Pin("5", "VDD", "power.in"));
        pins.Add(Pin("6", "VSS", "ground"));
        SymbolResult r = Generate(pins);
        Assert.Equal(["PA0", "PA1", "PA2", "PA3"], RightColumn(r));
    }
}
