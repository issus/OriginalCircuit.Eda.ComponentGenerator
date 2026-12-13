using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

/// <summary>
/// On a multi-part symbol, a supply dedicated to a bank of outputs is drawn on the part with those
/// outputs, directly above them (request 20261213-1300). The parts here are a small clock buffer
/// whose inputs and outputs are put on part 2 by hand, so the supplies would otherwise stay on part 1.
/// </summary>
public class OutputSupplyTests
{
    private const double Pitch = 100;

    private static object Pin(string number, string name, string role, object? extra = null) =>
        extra is null ? new { number, name, role } : Merge(new { number, name, role }, extra);

    private static object Merge(object a, object b)
    {
        var d = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (object o in new[] { a, b })
        {
            foreach (System.Reflection.PropertyInfo p in o.GetType().GetProperties())
            {
                d[p.Name] = p.GetValue(o);
            }
        }

        return d;
    }

    private static object OnPart2(string number, string name, string role) => Pin(number, name, role, new { placement = new { part = 2 } });

    /// <summary>Four outputs (OUT0/OUT0b … OUT3/OUT3b) and two inputs on part 2, the given supplies and a core supply on part 1.</summary>
    private static List<object> Buffer(params object[] supplies)
    {
        var pins = new List<object>
        {
            Pin("1", "VDD", "power.in"), Pin("2", "GND", "ground"),
            OnPart2("3", "IN0", "clock.in"), OnPart2("4", "IN0b", "clock.in"),
        };
        for (int i = 0; i < 4; i++)
        {
            pins.Add(OnPart2((10 + (2 * i)).ToString(System.Globalization.CultureInfo.InvariantCulture), $"OUT{i}", "clock.out"));
            pins.Add(OnPart2((11 + (2 * i)).ToString(System.Globalization.CultureInfo.InvariantCulture), $"OUT{i}b", "clock.out"));
        }

        pins.AddRange(supplies);
        return pins;
    }

    private static (Symbol Symbol, IssueList Issues) Generate(IEnumerable<object> pins)
    {
        var issues = new IssueList();
        SymbolResult? r = SymbolGenerator.Generate(SymbolGeneratorTests.Definition(pins), new StyleProfile(), issues);
        Assert.True(r is not null, string.Join("\n", issues.All));
        return (r.Symbol, issues);
    }

    private static int PartOf(Symbol s, string number) => s.Parts.Single(p => p.Pins.Any(x => x.Number == number)).Id;

    private static SymbolPin P(Symbol s, string number) => s.AllPins.Single(p => p.Number == number);

    /// <summary>Asserts the supply sits on the output's part and side, one pitch directly above it.</summary>
    private static void Above(Symbol s, string supply, string output)
    {
        Assert.Equal(PartOf(s, output), PartOf(s, supply));
        Assert.Equal(P(s, output).Side, P(s, supply).Side);
        Assert.Equal(P(s, output).Location.X, P(s, supply).Location.X, 6);
        Assert.Equal(P(s, output).Location.Y + Pitch, P(s, supply).Location.Y, 6);
    }

    [Fact]
    public void Numbered_output_supplies_go_above_their_outputs()
    {
        // Si5344: VDDO0-VDDO3, one per output.
        (Symbol s, _) = Generate(Buffer(Pin("20", "VDDO0", "power.in.io"), Pin("21", "VDDO1", "power.in.io"), Pin("22", "VDDO2", "power.in.io"), Pin("23", "VDDO3", "power.in.io")));
        Above(s, "20", "10");
        Above(s, "21", "12");
        Above(s, "22", "14");
        Above(s, "23", "16");
        Assert.Equal(1, PartOf(s, "1"));
    }

    [Fact]
    public void A_supply_naming_several_outputs_goes_above_the_first()
    {
        // LMK05028: VDDO_01 for OUT0 and OUT1 (there is no OUT01); VDD_Y-style lists work alike.
        (Symbol s, _) = Generate(Buffer(Pin("20", "VDDO_01", "power.in.io"), Pin("21", "VDDO_23", "power.in.io")));
        Above(s, "20", "10");
        Above(s, "21", "14");
    }

    [Fact]
    public void A_supply_listing_its_outputs_by_name_goes_above_them()
    {
        // CDCM6208: VDD_Y0_Y1 and VDD_Y2_Y3 with Y0_P/Y0_N to Y3_P/Y3_N.
        var pins = new List<object> { Pin("1", "VDD", "power.in"), Pin("2", "GND", "ground"), OnPart2("3", "REF_P", "clock.in"), OnPart2("4", "REF_N", "clock.in") };
        for (int i = 0; i < 4; i++)
        {
            pins.Add(OnPart2($"{10 + (2 * i)}", $"Y{i}_P", "clock.out"));
            pins.Add(OnPart2($"{11 + (2 * i)}", $"Y{i}_N", "clock.out"));
        }

        pins.Add(Pin("20", "VDD_Y0_Y1", "power.in.io"));
        pins.Add(Pin("21", "VDD_Y2_Y3", "power.in.io"));
        (Symbol s, _) = Generate(pins);
        Above(s, "20", "10");
        Above(s, "21", "14");
    }

    [Fact]
    public void A_supply_sharing_a_group_with_outputs_supplies_them()
    {
        object[] supplies = [Pin("20", "VDDA_OUT", "power.in.io", new { group = "BANKA" })];
        List<object> pins = Buffer(supplies);
        pins[6] = Pin("12", "OUT1", "clock.out", new { group = "BANKA", placement = new { part = 2 } });
        pins[7] = Pin("13", "OUT1b", "clock.out", new { group = "BANKA", placement = new { part = 2 } });
        (Symbol s, _) = Generate(pins);
        Above(s, "20", "12");
    }

    [Fact]
    public void The_definition_can_name_a_supply_s_outputs()
    {
        (Symbol s, IssueList issues) = Generate(Buffer(Pin("20", "VDDOB", "power.in.io", new { supplies = new[] { "OUT2", "OUT3" } })));
        Above(s, "20", "14");
        Assert.DoesNotContain(issues.All, i => i.Severity != IssueSeverity.Info);
    }

    [Fact]
    public void A_supply_entry_naming_nothing_is_reported()
    {
        (Symbol s, IssueList issues) = Generate(Buffer(Pin("20", "VDDOB", "power.in.io", new { supplies = new[] { "OUT9" } })));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "pins[12].supplies[0]");
        Assert.Equal(1, PartOf(s, "20"));
    }

    [Fact]
    public void Generic_output_supplies_go_above_the_outputs()
    {
        // CDCE18005: eight VCC_OUT pins for every output.
        (Symbol s, _) = Generate(Buffer(Pin("20", "VCC_OUT", "power.in.io"), Pin("21", "VCC_OUT", "power.in.io")));
        Above(s, "21", "10");
        Above(s, "20", "21");
    }

    [Fact]
    public void Names_that_don_t_divide_the_outputs_into_banks_are_left_alone()
    {
        // SKY63106: VDDO1-VDDO4 for twelve outputs; here VDDO1 and VDDO2 for four.
        (Symbol s, _) = Generate(Buffer(Pin("20", "VDDO1", "power.in.io"), Pin("21", "VDDO2", "power.in.io")));
        Assert.Equal(1, PartOf(s, "20"));
        Assert.Equal(1, PartOf(s, "21"));
    }

    [Fact]
    public void A_supply_placed_by_hand_stays_where_it_was_put()
    {
        (Symbol s, _) = Generate(Buffer(Pin("20", "VDDO0", "power.in.io", new { placement = new { part = 1 } }), Pin("21", "VDDO1", "power.in.io"), Pin("22", "VDDO2", "power.in.io"), Pin("23", "VDDO3", "power.in.io")));
        Assert.Equal(1, PartOf(s, "20"));
        Above(s, "21", "12");
    }

    [Fact]
    public void A_single_part_symbol_is_unchanged()
    {
        object[] pins =
        [
            Pin("1", "VDD", "power.in"), Pin("2", "GND", "ground"), Pin("3", "IN0", "clock.in"),
            Pin("10", "OUT0", "clock.out"), Pin("11", "OUT1", "clock.out"), Pin("20", "VDDO0", "power.in.io"), Pin("21", "VDDO1", "power.in.io"),
        ];
        (Symbol s, _) = Generate(pins);
        Assert.Single(s.Parts);
        Assert.Equal(SymbolSide.Left, P(s, "20").Side);
        Assert.Equal(SymbolSide.Right, P(s, "10").Side);
    }

    [Fact]
    public void An_empty_supplies_entry_is_refused()
    {
        var definition = SymbolGeneratorTests.Definition([Pin("1", "VDDO", "power.in.io", new { supplies = new[] { " " } }), Pin("2", "OUT", "clock.out")]);
        var issues = new IssueList();
        DefinitionValidator.Validate(definition, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "pins[0].supplies[0]");
    }
}
