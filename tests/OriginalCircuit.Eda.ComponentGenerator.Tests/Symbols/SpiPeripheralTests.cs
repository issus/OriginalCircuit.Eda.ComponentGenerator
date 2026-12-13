using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

/// <summary>
/// An SPI peripheral (a slave-only device) takes its select, clock and data in: they go on the
/// left as inputs. Data out is an output, kept with the port on the left in bus order (request
/// 20261213-1000). A controller keeps every SPI pin on the right. TI TLV5618A (SOIC-8): DIN, SCLK, CS, OUTA, AGND, REF, OUTB, VDD.
/// </summary>
public class SpiPeripheralTests
{
    private static readonly object[] s_tlv5618 =
    [
        SymbolGeneratorTests.Pin("1", "DIN", "bus.spi"), SymbolGeneratorTests.Pin("2", "SCLK", "bus.spi"), SymbolGeneratorTests.Pin("3", "CS", "bus.spi"),
        SymbolGeneratorTests.Pin("4", "OUTA", "analog.out"), SymbolGeneratorTests.Pin("5", "AGND", "ground"), SymbolGeneratorTests.Pin("6", "REF", "power.ref"),
        SymbolGeneratorTests.Pin("7", "OUTB", "analog.out"), SymbolGeneratorTests.Pin("8", "VDD", "power.in"),
    ];

    private static Symbol Generate(IEnumerable<object> pins, string? spi)
    {
        var profile = new StyleProfile();
        profile.Symbol.PinElectricalTypes = "role";
        var issues = new IssueList();
        SymbolResult? r = SymbolGenerator.Generate(SymbolGeneratorTests.Definition(pins, spi is null ? null : new { spi }), profile, issues);
        Assert.True(r is not null, string.Join("\n", issues.All));
        return r.Symbol;
    }

    private static SymbolPin Pin(Symbol s, string name) => s.AllPins.Single(p => p.Name == name);

    [Fact]
    public void A_peripheral_s_select_clock_and_data_in_are_inputs_on_the_left()
    {
        Symbol s = Generate(s_tlv5618, "peripheral");
        foreach (string name in new[] { "CS", "SCLK", "DIN" })
        {
            Assert.Equal(SymbolSide.Left, Pin(s, name).Side);
            Assert.Equal(PinElectrical.Input, Pin(s, name).Electrical);
        }

        // Stacked in bus order, CS on top.
        var left = s.AllPins.Where(p => p.Side == SymbolSide.Left && p.Name is "CS" or "SCLK" or "DIN").OrderByDescending(p => p.Location.Y).Select(p => p.Name);
        Assert.Equal(["CS", "SCLK", "DIN"], left);
    }

    [Fact]
    public void A_peripheral_s_data_out_is_an_output_kept_with_its_port_on_the_left()
    {
        object[] pins = [.. s_tlv5618, SymbolGeneratorTests.Pin("9", "SDO", "bus.spi")];
        Symbol s = Generate(pins, "peripheral");
        Assert.Equal(SymbolSide.Left, Pin(s, "SDO").Side);
        Assert.Equal(PinElectrical.Output, Pin(s, "SDO").Electrical);

        // One stack in bus order, data out last, with nothing between.
        var left = s.AllPins.Where(p => p.Side == SymbolSide.Left).OrderByDescending(p => p.Location.Y).Select(p => p.Name).ToList();
        int cs = left.IndexOf("CS");
        Assert.Equal(["CS", "SCLK", "DIN", "SDO"], left.Skip(cs).Take(4));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("controller")]
    public void A_controller_keeps_its_SPI_pins_on_the_right(string? spi)
    {
        Symbol s = Generate(s_tlv5618, spi);
        Assert.All(new[] { "CS", "SCLK", "DIN" }, n => Assert.Equal(SymbolSide.Right, Pin(s, n).Side));
    }

    [Fact]
    public void A_pin_placed_by_hand_keeps_its_place()
    {
        object[] pins = [.. s_tlv5618.Skip(1), new { number = "1", name = "DIN", role = "bus.spi", placement = new { side = "right" } }];
        Assert.Equal(SymbolSide.Right, Pin(Generate(pins, "peripheral"), "DIN").Side);
    }
}
