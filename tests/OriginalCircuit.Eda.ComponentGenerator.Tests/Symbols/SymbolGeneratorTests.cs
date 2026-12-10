using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

public class SymbolGeneratorTests
{
    /// <summary>A symbol-only definition with the given pins (objects with number, name and any other fields).</summary>
    internal static ComponentDefinition Definition(IEnumerable<object> pins, object? symbol = null)
    {
        string json = JsonSerializer.Serialize(new
        {
            schemaVersion = "1.0",
            outputs = new[] { "schlib" },
            part = new { manufacturer = "Acme", partNumber = "X1" },
            pins,
            symbol,
        });
        var issues = new IssueList();
        ComponentDefinition? d = DefinitionJson.Parse(json, issues);
        Assert.True(d is not null, string.Join("\n", issues.All));
        return d;
    }

    internal static object Pin(string number, string name, string? role = null) => role is null ? new { number, name } : new { number, name, role };

    private static (SymbolResult? Result, IssueList Issues) Generate(ComponentDefinition d)
    {
        var issues = new IssueList();
        return (SymbolGenerator.Generate(d, new StyleProfile(), issues), issues);
    }

    private static SymbolPin P(SymbolResult r, string number) => r.Symbol.AllPins.Single(p => p.Number == number);

    [Fact]
    public void A_bootstrap_pin_sits_two_rows_above_its_switch_node_and_feedback_three_rows_below()
    {
        // TI TPS54331: BOOT above PH with a row between them for the bootstrap capacitor, then two
        // empty rows below PH before VSENSE.
        var (r, issues) = Generate(Definition([Pin("1", "BOOT"), Pin("2", "VIN"), Pin("3", "EN"), Pin("4", "SS"), Pin("5", "VSENSE"), Pin("6", "COMP"), Pin("7", "GND"), Pin("8", "PH")]));
        Assert.True(r is not null, string.Join("\n", issues.All));
        double pitch = new StyleProfile().Symbol.GridMils * new StyleProfile().Symbol.PinPitchGrids;
        SymbolPin boot = P(r, "1"), ph = P(r, "8");
        Assert.Equal(SymbolSide.Right, boot.Side);
        Assert.Equal(SymbolSide.Right, ph.Side);
        Assert.Equal(r.Symbol.AllPins.Where(p => p.Side == SymbolSide.Right).Max(p => p.Location.Y), boot.Location.Y);
        Assert.Equal(2 * pitch, boot.Location.Y - ph.Location.Y, 6);
        Assert.Equal(3 * pitch, ph.Location.Y - P(r, "5").Location.Y, 6);
        Assert.Equal(SymbolSide.Right, P(r, "5").Side);
    }

    [Fact]
    public void Each_channel_s_bootstrap_pin_sits_above_its_own_switch_node()
    {
        var (r, issues) = Generate(Definition([
            Pin("1", "VIN"), Pin("2", "GND"), Pin("3", "SW1"), Pin("4", "SW2"), Pin("5", "BOOT2"), Pin("6", "BOOT1"), Pin("7", "FB1"), Pin("8", "FB2")]));
        Assert.True(r is not null, string.Join("\n", issues.All));
        double pitch = new StyleProfile().Symbol.GridMils * new StyleProfile().Symbol.PinPitchGrids;
        string[] right = [.. r.Symbol.AllPins.Where(p => p.Side == SymbolSide.Right && p.Name is "SW1" or "SW2" or "BOOT1" or "BOOT2").OrderByDescending(p => p.Location.Y).Select(p => p.Name)];
        Assert.Equal(["BOOT1", "SW1", "BOOT2", "SW2"], right);
        Assert.Equal(2 * pitch, P(r, "6").Location.Y - P(r, "3").Location.Y, 6);
        Assert.Equal(3 * pitch, P(r, "3").Location.Y - P(r, "5").Location.Y, 6);
        Assert.Equal(2 * pitch, P(r, "5").Location.Y - P(r, "4").Location.Y, 6);
    }

    [Fact]
    public void Regulator_power_top_left_ground_bottom_left_output_right()
    {
        var (r, issues) = Generate(Definition([Pin("1", "IN"), Pin("2", "GND"), Pin("3", "EN"), Pin("4", "NC"), Pin("5", "OUT")]));
        Assert.True(r is not null, string.Join("\n", issues.All));
        SymbolPart part = Assert.Single(r.Symbol.Parts);

        Assert.Equal(SymbolSide.Left, P(r, "1").Side);
        Assert.Equal(SymbolSide.Left, P(r, "2").Side);
        Assert.Equal(SymbolSide.Left, P(r, "3").Side);
        Assert.Equal(SymbolSide.Right, P(r, "5").Side);
        Assert.Equal(SymbolSide.Right, P(r, "4").Side);

        // IN is the top row, GND the bottom row, EN between them; OUT top right, NC bottom right.
        double top = part.Pins.Max(p => p.Location.Y), bottom = part.Pins.Min(p => p.Location.Y);
        Assert.Equal(top, P(r, "1").Location.Y);
        Assert.Equal(bottom, P(r, "2").Location.Y);
        Assert.True(P(r, "3").Location.Y < top && P(r, "3").Location.Y > bottom);
        Assert.Equal(top, P(r, "5").Location.Y);
        Assert.Equal(bottom, P(r, "4").Location.Y);

        // Pins sit on the body edge and are 300 mil long; the body clears the top and bottom pins by a grid.
        Assert.All(part.Pins, p => Assert.Equal(300, p.Length));
        Assert.All(part.Pins.Where(p => p.Side == SymbolSide.Left), p => Assert.Equal(part.Body.Min.X, p.Location.X));
        Assert.All(part.Pins.Where(p => p.Side == SymbolSide.Right), p => Assert.Equal(part.Body.Max.X, p.Location.X));
        Assert.Equal(top + 100, part.Body.Max.Y);
        Assert.Equal(bottom - 100, part.Body.Min.Y);
    }

    [Fact]
    public void Every_pin_end_is_on_the_100_mil_grid()
    {
        var pins = Enumerable.Range(0, 16).Select(i => Pin((i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), $"PA{i}")).ToList();
        pins.Add(Pin("17", "VDD"));
        pins.Add(Pin("18", "VSS"));
        pins.Add(Pin("19", "NRST"));
        pins.Add(Pin("20", "BOOT0"));
        var (r, issues) = Generate(Definition(pins));
        Assert.True(r is not null, string.Join("\n", issues.All));
        foreach (SymbolPin p in r.Symbol.AllPins)
        {
            Assert.Equal(0, p.HotSpot.X % 100, 6);
            Assert.Equal(0, p.HotSpot.Y % 100, 6);
            Assert.Equal(0, p.Location.X % 100, 6);
        }

        // Ports go right in bit order; the body width is a whole number of 200 mil steps.
        var port = r.Symbol.AllPins.Where(p => p.Name.StartsWith("PA", StringComparison.Ordinal)).ToList();
        Assert.All(port, p => Assert.Equal(SymbolSide.Right, p.Side));
        Assert.Equal(port.OrderByDescending(p => p.Location.Y).Select(p => p.Name), Enumerable.Range(0, 16).Select(i => $"PA{i}"));
        Assert.Equal(0, r.Symbol.Parts[0].Body.Width % 200, 6);
    }

    [Fact]
    public void Body_widens_for_long_names()
    {
        var (narrow, _) = Generate(Definition([Pin("1", "IN"), Pin("2", "OUT"), Pin("3", "GND")]));
        var (wide, _) = Generate(Definition([Pin("1", "VDD_CORE_SUPPLY_INPUT"), Pin("2", "OUT"), Pin("3", "GND")]));
        Assert.True(wide!.Symbol.Parts[0].Body.Width > narrow!.Symbol.Parts[0].Body.Width);
        // GND is 2.166 em and OUT 2.055 em of Times New Roman, 217 and 206 mil at 10 pt; with the
        // 50 mil name margins and the 100 mil centre gap that needs 622 mil, so 800 in 200 mil steps.
        Assert.Equal(800, narrow.Symbol.Parts[0].Body.Width);
    }

    [Fact]
    public void Active_low_names_get_an_overbar()
    {
        var (r, _) = Generate(Definition([Pin("1", "nRESET"), Pin("2", "VDD"), Pin("3", "GND"), new { number = "4", name = "EN", activeLow = true }]));
        Assert.Equal("R\\E\\S\\E\\T\\", P(r!, "1").Name);
        Assert.Equal("E\\N\\", P(r!, "4").Name);
    }

    [Fact]
    public void Alternate_functions_go_in_Functions_only()
    {
        var (r, _) = Generate(Definition([new { number = "1", name = "PA24", alternateFunctions = new[] { "SPI0_CS2", "TIMG14_C1", "ADC0_3 (A3)" } }, Pin("2", "VDD"), Pin("3", "VSS")]));
        SymbolPin pin = P(r!, "1");
        Assert.Equal("PA24", pin.Name);
        Assert.Equal(["SPI0_CS2", "TIMG14_C1", "ADC0_3 (A3)"], pin.Functions);
    }

    [Fact]
    public void A_profile_can_join_alternate_functions_to_the_name_as_v2()
    {
        var profile = new StyleProfile();
        profile.Symbol.AlternateFunctionsInName = true;
        var issues = new IssueList();
        SymbolResult r = SymbolGenerator.Generate(Definition([new { number = "1", name = "PA0", alternateFunctions = new[] { "ADC_IN0", "TIM2_CH1" } }, Pin("2", "VDD"), Pin("3", "VSS")]), profile, issues)!;
        SymbolPin pin = P(r, "1");
        Assert.Equal("PA0/ADC_IN0/TIM2_CH1", pin.Name);
        Assert.Equal(["ADC_IN0", "TIM2_CH1"], pin.Functions);
    }

    [Fact]
    public void Overbar_markers_in_a_name_bar_only_that_part()
    {
        var (r, issues) = Generate(Definition([new { number = "1", name = "PA1/N\\R\\S\\T\\", role = "control.reset", activeLow = true }, Pin("2", "VDD"), Pin("3", "VSS"), Pin("4", "PA0")]));
        Assert.True(r is not null, string.Join("\n", issues.All));
        Assert.Equal("PA1/N\\R\\S\\T\\", P(r, "1").Name);
        Assert.Equal(SymbolSide.Left, P(r, "1").Side);
    }

    [Fact]
    public void A_marked_name_is_classified_without_its_markers()
    {
        var (r, issues) = Generate(Definition([Pin("1", "R\\E\\S\\E\\T\\"), Pin("2", "VDD"), Pin("3", "GND")]));
        Assert.True(r is not null, string.Join("\n", issues.All));
        Assert.Equal("R\\E\\S\\E\\T\\", P(r, "1").Name);
        Assert.Equal(SymbolSide.Left, P(r, "1").Side);
    }

    [Theory]
    [InlineData("\\RST")]
    [InlineData("R\\\\ST")]
    [InlineData("PA1/ \\NRST")]
    public void Stray_overbar_markers_are_errors(string name)
    {
        var issues = new IssueList();
        DefinitionValidator.Validate(Definition([Pin("1", name, "control.reset"), Pin("2", "VDD")]), issues);
        Assert.Contains(issues.All, i => i.Path == "pins[0].name" && i.Message.Contains("backslash", StringComparison.Ordinal));
    }

    [Fact]
    public void Port_pins_read_in_bit_order_whatever_their_role()
    {
        // TI MSPM0C1104 (WSON-8): the owner expects PA0, PA19, PA20, PA24, PA27 down the right, with
        // the debug pins in their place in port A, and PA1/NRST (a reset) on the left.
        var (r, issues) = Generate(Definition(
        [
            Pin("1", "PA24", "io.port"), Pin("2", "PA27", "io.port"), Pin("3", "VDD"), Pin("4", "VSS"),
            Pin("5", "PA19/SWDIO", "debug"), Pin("6", "PA20/SWCLK", "debug"), Pin("7", "PA0", "io.port"),
            Pin("8", "PA1/N\\R\\S\\T\\", "control.reset"),
        ]));
        Assert.True(r is not null, string.Join("\n", issues.All));
        string[] right = [.. r.Symbol.AllPins.Where(p => p.Side == SymbolSide.Right).OrderByDescending(p => p.Location.Y).Select(p => p.Name)];
        Assert.Equal(["PA0", "PA19/SWDIO", "PA20/SWCLK", "PA24", "PA27"], right);

        // One group: no gap between the debug pins and the rest of the port.
        double[] ys = [.. r.Symbol.AllPins.Where(p => p.Side == SymbolSide.Right).Select(p => p.Location.Y).OrderDescending()];
        Assert.All(ys.Zip(ys.Skip(1)), pair => Assert.Equal(pair.First - pair.Second, ys[0] - ys[1], 6));
        Assert.Equal(SymbolSide.Left, P(r, "8").Side);
    }

    [Fact]
    public void A_port_reads_in_bit_order_when_only_some_pins_give_their_group()
    {
        // As submitted: the io.port pins give group and index, the debug pins are bare port names.
        var (r, issues) = Generate(Definition(
        [
            new { number = "1", name = "PA27", role = "io.port", group = "PA", index = 27 },
            Pin("3", "VSS"), Pin("4", "VDD"),
            new { number = "5", name = "PA0", role = "io.port", group = "PA", index = 0 },
            Pin("6", "PA19", "debug"), Pin("7", "PA20", "debug"),
            new { number = "8", name = "PA24", role = "io.port", group = "PA", index = 24 },
        ]));
        Assert.True(r is not null, string.Join("\n", issues.All));
        string[] right = [.. r.Symbol.AllPins.Where(p => p.Side == SymbolSide.Right).OrderByDescending(p => p.Location.Y).Select(p => p.Name)];
        Assert.Equal(["PA0", "PA19", "PA20", "PA24", "PA27"], right);
    }

    [Theory]
    [InlineData("PA19/SWDIO", "PA", 19)]
    [InlineData("PA0-WKUP", "PA", 0)]
    [InlineData("PB3 (JTDO)", "PB", 3)]
    public void Port_names_may_carry_a_function_after_the_bit(string name, string group, int index) =>
        Assert.Equal(new PortBit(group, index), PinNames.Port(name));

    [Fact]
    public void Explicit_placement_overrides_the_table()
    {
        var (r, _) = Generate(Definition([Pin("1", "VDD"), Pin("2", "GND"), new { number = "3", name = "OUT", role = "signal.out", placement = new { side = "left" } }]));
        Assert.Equal(SymbolSide.Left, P(r!, "3").Side);
    }

    [Fact]
    public void Unknown_role_and_unclassifiable_pin_are_errors_with_paths()
    {
        var (r, issues) = Generate(Definition([Pin("1", "VDD", "power.bogus"), Pin("2", "XYZZY")]));
        Assert.Null(r);
        Assert.Contains(issues.All, i => i.Path == "pins[0].role" && i.Message.Contains("Unknown role", StringComparison.Ordinal));
        Assert.Contains(issues.All, i => i.Path == "pins[1].role" && i.Message.Contains("cannot be classified", StringComparison.Ordinal));
    }

    [Fact]
    public void Role_electrical_types_when_the_profile_asks()
    {
        var profile = new StyleProfile();
        profile.Symbol.PinElectricalTypes = "role";
        var issues = new IssueList();
        SymbolResult r = SymbolGenerator.Generate(Definition([Pin("1", "VDD"), Pin("2", "GND"), Pin("3", "EN"), Pin("4", "PG")]), profile, issues)!;
        Assert.Equal(PinElectrical.Power, P(r, "1").Electrical);
        Assert.Equal(PinElectrical.Input, P(r, "3").Electrical);
        Assert.Equal(PinElectrical.OpenCollector, P(r, "4").Electrical);

        // The default (v2) profile makes every pin passive.
        var (v2, _) = Generate(Definition([Pin("1", "VDD"), Pin("2", "GND")]));
        Assert.All(v2!.Symbol.AllPins, p => Assert.Equal(PinElectrical.Passive, p.Electrical));
    }

    /// <summary>An STM32-style 100-pin MCU: five 16-bit ports and the system pins.</summary>
    internal static List<object> Mcu100()
    {
        var pins = new List<object>();
        int n = 1;
        foreach (char port in "ABCDE")
        {
            for (int i = 0; i < 16; i++)
            {
                pins.Add(Pin((n++).ToString(System.Globalization.CultureInfo.InvariantCulture), $"P{port}{i}"));
            }
        }

        foreach (string name in new[] { "VDD", "VDD", "VDD", "VDD", "VDD", "VSS", "VSS", "VSS", "VSS", "VSS", "VBAT", "VDDA", "VSSA", "VREF+", "NRST", "BOOT0", "PH0", "PH1", "VCAP1", "VCAP2" })
        {
            pins.Add(Pin((n++).ToString(System.Globalization.CultureInfo.InvariantCulture), name));
        }

        return pins;
    }

    [Fact]
    public void Large_parts_split_with_system_pins_on_part_one_and_ports_whole()
    {
        var (r, issues) = Generate(Definition(Mcu100()));
        Assert.True(r is not null, string.Join("\n", issues.All));
        Assert.True(r.Symbol.Parts.Count > 1);
        Assert.Contains(r.Notes, n => n.Contains("split into", StringComparison.Ordinal));
        Assert.Equal(100, r.Symbol.AllPins.Count());

        SymbolPart first = r.Symbol.Parts[0];
        foreach (string name in new[] { "VDD", "VSS", "NRST", "BOOT0", "VDDA", "VSSA", "VBAT" })
        {
            Assert.Contains(first.Pins, p => p.Name == name);
        }

        // Each port stays on one side of one part, and no side has more than 30 pins.
        foreach (char port in "ABCDE")
        {
            var places = r.Symbol.Parts.SelectMany(part => part.Pins.Where(p => p.Name.StartsWith($"P{port}", StringComparison.Ordinal)).Select(p => (part.Id, p.Side))).Distinct().ToList();
            Assert.Single(places);
        }

        foreach (SymbolPart part in r.Symbol.Parts)
        {
            Assert.True(part.Pins.Count(p => p.Side == SymbolSide.Left) <= 30);
            Assert.True(part.Pins.Count(p => p.Side == SymbolSide.Right) <= 30);
        }
    }

    [Fact]
    public void Pins_given_a_part_keep_it()
    {
        var pins = Mcu100();
        pins[0] = new { number = "1", name = "PA0", placement = new { side = "right", part = 3 } };
        var (r, _) = Generate(Definition(pins));
        Assert.Contains(r!.Symbol.Parts.Single(p => p.Id == 3).Pins, p => p.Number == "1");
    }

    [Fact]
    public void An_explicit_active_low_wins_over_the_name()
    {
        // A trailing _N the name guess would bar stays plain with activeLow false, and a plain
        // name is barred with activeLow true.
        var (r, issues) = Generate(Definition([
            new { number = "1", name = "LOCK_N", role = "status.out", activeLow = false },
            new { number = "2", name = "PDN", role = "control.enable", activeLow = true },
            new { number = "3", name = "READY_N", role = "status.out" },
            Pin("4", "VDD"), Pin("5", "GND")]));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal("LOCK_N", r!.Symbol.AllPins.Single(p => p.Number == "1").Name);
        Assert.Equal(PinNames.Overbar("PDN"), r.Symbol.AllPins.Single(p => p.Number == "2").Name);
        Assert.Equal(PinNames.Overbar("READY_N"), r.Symbol.AllPins.Single(p => p.Number == "3").Name);
    }
}

public class DiffPairTests
{
    [Fact]
    public void Differential_pairs_sit_together_positive_first()
    {
        var d = SymbolGeneratorTests.Definition([
            SymbolGeneratorTests.Pin("1", "VDD"), SymbolGeneratorTests.Pin("2", "GND"),
            SymbolGeneratorTests.Pin("3", "RX_N", "signal.bidir"), SymbolGeneratorTests.Pin("4", "TX_N", "signal.bidir"),
            SymbolGeneratorTests.Pin("5", "STATUS", "signal.bidir"), SymbolGeneratorTests.Pin("6", "TX_P", "signal.bidir"),
            SymbolGeneratorTests.Pin("7", "RX_P", "signal.bidir"),
        ]);
        var r = SymbolGenerator.Generate(d, new OriginalCircuit.Eda.ComponentGenerator.Profile.StyleProfile(), new OriginalCircuit.Eda.ComponentGenerator.Validation.IssueList())!;
        var right = r.Symbol.AllPins.Where(p => p.Side == OriginalCircuit.Eda.ComponentGenerator.Definitions.SymbolSide.Right)
            .OrderByDescending(p => p.Location.Y).Select(p => p.Name).ToList();
        Assert.Equal(["RX_P", "RX_N", "TX_P", "TX_N", "STATUS"], right);

        // TX_N is not active low when TX_P is beside it.
        Assert.DoesNotContain(r.Symbol.AllPins, p => p.Name.Contains('\\', StringComparison.Ordinal));
    }
}
