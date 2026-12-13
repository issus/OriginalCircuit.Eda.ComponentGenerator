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

    /// <summary>Asserts the supply sits on the output's part and side, above it with one blank row between (request 20261213-2330).</summary>
    private static void Above(Symbol s, string supply, string output)
    {
        Assert.Equal(PartOf(s, output), PartOf(s, supply));
        Assert.Equal(P(s, output).Side, P(s, supply).Side);
        Assert.Equal(P(s, output).Location.X, P(s, supply).Location.X, 6);
        Assert.Equal(P(s, output).Location.Y + (2 * Pitch), P(s, supply).Location.Y, 6);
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

        // A bank's supplies sit together, no blank row between them.
        Assert.Equal(P(s, "21").Location.Y + Pitch, P(s, "20").Location.Y, 6);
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

    /// <summary>An LMK04828-style clock: seven groups of four outputs, CG0 supplying groups 0 and 6 (request 20261213-1900).</summary>
    private static List<object> ClockGroups(bool indexed)
    {
        var pins = new List<object> { Pin("1", "VDD", "power.in"), Pin("2", "GND", "ground"), Pin("3", "IN", "clock.in"), Pin("4", "INb", "clock.in") };
        var banks = new Dictionary<string, List<string>>(StringComparer.Ordinal) { ["CG0"] = [], ["CG1"] = [], ["CG2"] = [], ["CG3"] = [] };
        for (int g = 0; g < 7; g++)
        {
            string bank = g switch { 0 or 6 => "CG0", 1 => "CG1", 2 or 3 => "CG2", _ => "CG3" };
            for (int i = 0; i < 4; i++)
            {
                string name = $"OUT{g}_{i}";
                banks[bank].Add(name);
                pins.Add(indexed
                    ? Pin($"{10 + (4 * g) + i}", name, "clock.out", new { group = $"CLKout{g}", index = i })
                    : Pin($"{10 + (4 * g) + i}", name, "clock.out", new { group = $"CLKout{g}" }));
            }
        }

        pins.Add(Pin("40", "OSCout", "clock.out"));
        pins.Add(Pin("41", "OSCoutb", "clock.out"));
        int n = 50;
        foreach ((string bank, List<string> outputs) in banks)
        {
            pins.Add(Pin($"{n++}", $"Vcc_{bank}", "power.in", new { supplies = outputs }));
        }

        return pins;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_bank_of_several_groups_is_one_block_on_one_part(bool indexed)
    {
        (Symbol s, _) = Generate(ClockGroups(indexed));
        Assert.True(s.Parts.Count > 1);

        // CG0's groups 0 and 6 on one part, group 6 straight after group 0, the supply above them.
        Above(s, "50", "10");
        Assert.Equal(PartOf(s, "10"), PartOf(s, "34"));
        Assert.Equal(P(s, "13").Location.Y - (2 * Pitch), P(s, "34").Location.Y, 6);
        Above(s, "51", "14");
    }

    [Fact]
    public void A_bank_spread_over_parts_takes_its_supply_to_the_part_with_most_of_it()
    {
        List<object> pins = Buffer(Pin("20", "VDDX", "power.in.io", new { supplies = new[] { "OUT0", "OUT0b", "OUT1", "OUT1b", "OUT4", "OUT4b" } }));
        pins.Add(Pin("30", "OUT4", "clock.out", new { placement = new { part = 3 } }));
        pins.Add(Pin("31", "OUT4b", "clock.out", new { placement = new { part = 3 } }));
        var issues = new IssueList();
        SymbolResult r = SymbolGenerator.Generate(SymbolGeneratorTests.Definition(pins), new StyleProfile(), issues)!;
        Above(r.Symbol, "20", "10");
        Assert.Contains(r.Notes, n => n.Contains("VDDX goes on part 2 above OUT0, with 4 of the 6 outputs it supplies (the rest are on part 3)", StringComparison.Ordinal));
    }

    [Fact]
    public void A_supply_the_split_puts_on_its_bank_s_part_goes_above_the_bank()
    {
        // LMK03806 rev 3: so many supplies that the split puts the output supplies on part 2, the
        // outputs' part, where they were left in a column with the others.
        List<object> pins = Buffer(Pin("20", "VDDO0", "power.in.io"), Pin("21", "VDDO1", "power.in.io"), Pin("22", "VDDO2", "power.in.io"), Pin("23", "VDDO3", "power.in.io"));
        for (int i = 1; i <= 26; i++)
        {
            pins.Add(Pin($"{100 + i}", $"VDDC{i}", "power.in"));
        }

        (Symbol s, _) = Generate(pins);
        Above(s, "20", "10");
        Above(s, "23", "16");
    }

    [Fact]
    public void Banks_placed_on_a_part_too_small_for_them_with_their_supplies_spill_onto_new_parts()
    {
        // Twenty-four outputs put on part 2 by hand, six supplies of two pairs each: with each supply
        // and the blank row under it that is more than 3000 mil, so the banks go on parts 2 and 3,
        // whole and even, each supply above its outputs (request 20261214-0030; the SKY63104s).
        var pins = new List<object> { Pin("1", "VDD", "power.in"), Pin("2", "GND", "ground"), Pin("3", "IN", "clock.in") };
        for (int i = 0; i < 12; i++)
        {
            pins.Add(Pin($"{10 + (2 * i)}", $"CLKout{i}", "clock.out", new { placement = new { part = 2, side = "right" } }));
            pins.Add(Pin($"{11 + (2 * i)}", $"CLKout{i}*", "clock.out", new { placement = new { part = 2, side = "right" } }));
        }

        for (int b = 0; b < 6; b++)
        {
            pins.Add(Pin($"{50 + b}", $"Vcc{b}", "power.in", new { supplies = new[] { $"CLKout{2 * b}", $"CLKout{2 * b}*", $"CLKout{(2 * b) + 1}", $"CLKout{(2 * b) + 1}*" } }));
        }

        var issues = new IssueList();
        SymbolResult r = SymbolGenerator.Generate(SymbolGeneratorTests.Definition(pins), new StyleProfile(), issues)!;
        Assert.Equal(3, r.Symbol.Parts.Count);
        Assert.All(r.Symbol.Parts, p => Assert.True(p.Body.Height <= 3000, $"part {p.Id} is {p.Body.Height} mil tall"));
        Above(r.Symbol, "50", "10");
        Above(r.Symbol, "52", "18");
        Above(r.Symbol, "53", "22");
        Assert.Equal(2, PartOf(r.Symbol, "52"));
        Assert.Equal(3, PartOf(r.Symbol, "53"));
        Assert.Contains(r.Notes, n => n.Contains("so they go on parts 2 to 3, whole banks", StringComparison.Ordinal));
        Assert.Contains(r.Notes, n => n.Contains("part 3 carries the banks of VCC3, VCC4, VCC5", StringComparison.Ordinal));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
    }

    [Fact]
    public void A_bank_too_tall_for_a_part_with_its_supply_stays_with_the_supplies()
    {
        // One supply for twenty-eight outputs put on part 2 by hand: the bank alone, with its supply
        // and the blank row, is over 3000 mil, so its supply stays on part 1, and the report says why.
        var pins = new List<object> { Pin("1", "VDD", "power.in"), Pin("2", "GND", "ground"), Pin("3", "IN", "clock.in") };
        for (int i = 0; i < 14; i++)
        {
            pins.Add(Pin($"{10 + (2 * i)}", $"CLKout{i}", "clock.out", new { placement = new { part = 2, side = "right" } }));
            pins.Add(Pin($"{11 + (2 * i)}", $"CLKout{i}*", "clock.out", new { placement = new { part = 2, side = "right" } }));
        }

        pins.Add(Pin("50", "VCC_OUT", "power.in"));
        var issues = new IssueList();
        SymbolResult r = SymbolGenerator.Generate(SymbolGeneratorTests.Definition(pins), new StyleProfile(), issues)!;
        Assert.Equal(2, r.Symbol.Parts.Count);
        Assert.Equal(1, PartOf(r.Symbol, "50"));
        Assert.Contains(r.Notes, n => n.Contains("the bank supplies stay with the other supplies", StringComparison.Ordinal));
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
