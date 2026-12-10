using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using static OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols.SymbolGeneratorTests;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

/// <summary>
/// The library owner's stacking conventions: SPI pins top to bottom CS, SCLK, MOSI, MISO, each
/// port together; a quick-output-discharge pin directly below the output it discharges.
/// </summary>
public class PinStackingTests
{
    private static SymbolResult Generate(ComponentDefinition d)
    {
        var issues = new IssueList();
        SymbolResult? r = SymbolGenerator.Generate(d, new StyleProfile(), issues);
        Assert.True(r is not null, string.Join("\n", issues.All));
        return r;
    }

    /// <summary>The right side's pins from top to bottom, by name.</summary>
    private static string[] RightSide(SymbolResult r) =>
        [.. r.Symbol.AllPins.Where(p => p.Side == SymbolSide.Right).OrderByDescending(p => p.Location.Y).Select(p => p.Name)];

    private static string[] Only(string[] side, params string[] names) => [.. side.Where(names.Contains)];

    [Fact]
    public void Spi_pins_stack_cs_sclk_mosi_miso()
    {
        // A generic SPI peripheral with every signal named.
        SymbolResult r = Generate(Definition([
            Pin("1", "MISO", "bus.spi.miso"), Pin("2", "MOSI", "bus.spi.mosi"), Pin("3", "SCLK", "bus.spi.sck"), Pin("4", "CS", "bus.spi.cs"),
            Pin("5", "VDD", "power.in"), Pin("6", "GND", "ground")]));
        Assert.Equal(["CS", "SCLK", "MOSI", "MISO"], RightSide(r));
    }

    [Fact]
    public void A_read_only_converter_keeps_the_order_of_the_pins_it_has()
    {
        // TI TLV2542 (VSSOP-8), request #165: CS, SCLK, SDO.
        SymbolResult r = Generate(Definition([
            Pin("1", "CS", "bus.spi.cs"), Pin("2", "VREF", "power.ref"), Pin("3", "GND", "ground"), Pin("4", "AIN0", "analog.in"),
            Pin("5", "AIN1", "analog.in"), Pin("6", "VDD", "power.in"), Pin("7", "SCLK", "bus.spi.sck"), Pin("8", "SDO", "bus.spi.sdo")]));
        Assert.Equal(["CS", "SCLK", "SDO"], Only(RightSide(r), "CS", "SCLK", "SDO"));
    }

    [Theory]
    [InlineData("CS")]
    [InlineData("CSB")]
    [InlineData("nCS")]
    [InlineData("SS")]
    [InlineData("NSS")]
    [InlineData("SYNC")]
    public void A_plain_spi_select_sorts_as_the_select(string name)
    {
        SymbolResult r = Generate(Definition([
            Pin("1", "SDO", "bus.spi"), Pin("2", "SDI", "bus.spi"), Pin("3", "SCLK", "bus.spi"), Pin("4", name, "bus.spi"),
            Pin("5", "VDD", "power.in"), Pin("6", "GND", "ground")]));
        Assert.Equal(["4", "3", "2", "1"], r.Symbol.AllPins.Where(p => p.Side == SymbolSide.Right).OrderByDescending(p => p.Location.Y).Select(p => p.Number));
    }

    [Fact]
    public void A_frame_sync_used_as_the_select_goes_where_cs_goes()
    {
        // TI TLC2551 (VSSOP-8), request #168: CS, and FS (DSP frame sync) given plain bus.spi.
        SymbolResult r = Generate(Definition([
            Pin("1", "CS", "bus.spi.cs"), Pin("2", "VREF", "power.ref"), Pin("3", "GND", "ground"), Pin("4", "AIN", "analog.in"),
            Pin("5", "SCLK", "bus.spi.sck"), Pin("6", "VDD", "power.in"), Pin("7", "FS", "bus.spi"), Pin("8", "SDO", "bus.spi.sdo")]));
        Assert.Equal(["CS", "FS", "SCLK", "SDO"], Only(RightSide(r), "CS", "FS", "SCLK", "SDO"));
    }

    [Fact]
    public void Each_spi_port_stays_together_with_its_select_first()
    {
        // ST LSM6DSO, request #133: the main SPI (CS, SCL/SPC, SDA/SDI, SDO/SA0) and the auxiliary
        // one (OCS_Aux, SDO_Aux), both given plain bus.spi.
        SymbolResult r = Generate(Definition([
            Pin("1", "SDO/SA0", "bus.spi"), Pin("10", "OCS_Aux", "bus.spi"), Pin("11", "SDO_Aux", "bus.spi"),
            Pin("12", "CS", "bus.spi"), Pin("13", "SPC", "bus.spi"), Pin("14", "SDI", "bus.spi"),
            Pin("5", "VDD", "power.in"), Pin("6", "GND", "ground")]));
        Assert.Equal(["CS", "SPC", "SDI", "SDO/SA0", "OCS_Aux", "SDO_Aux"], RightSide(r));
    }

    [Fact]
    public void A_port_named_by_one_pin_alone_is_the_device_s_main_port()
    {
        // Skyworks Si5327, request 20261211-0040: A2_SS (I2C address bit A2, or SPI select) is the
        // select of the one port, first with SCL, SDI and SDO, not a port "A2" of its own.
        SymbolResult r = Generate(Definition([
            Pin("1", "SDO", "bus.spi"), Pin("2", "SDI", "bus.spi"), Pin("3", "SCL", "bus.spi"), Pin("4", "A2_SS", "bus.spi"),
            Pin("5", "VDD", "power.in"), Pin("6", "GND", "ground")]));
        Assert.Equal(["A2_SS", "SCL", "SDI", "SDO"], RightSide(r));

        // A group names the port outright.
        r = Generate(Definition([
            Pin("1", "SDO", "bus.spi"), Pin("2", "SDI", "bus.spi"), Pin("3", "SCL", "bus.spi"), Pin("4", "A2_SS", "bus.spi"),
            new { number = "7", name = "CS2", role = "bus.spi", group = "AUX" }, new { number = "8", name = "SDO2", role = "bus.spi", group = "AUX" },
            Pin("5", "VDD", "power.in"), Pin("6", "GND", "ground")]));
        List<string> right = [.. RightSide(r)];
        int main = right.IndexOf("A2_SS"), aux = right.IndexOf("CS2");
        Assert.Equal(["A2_SS", "SCL", "SDI", "SDO"], right.Skip(main).Take(4));
        Assert.Equal(["CS2", "SDO2"], right.Skip(aux).Take(2));
    }

    [Theory]
    [InlineData("CS", "cs", "")]
    [InlineData("CS_N", "cs", "")]
    [InlineData("OCS_Aux", "cs", "AUX")]
    [InlineData("SDO_Aux", "sdo", "AUX")]
    [InlineData("SDO/SA0", "sdo", "")]
    [InlineData("SPI_SCK", "sck", "")]
    [InlineData("SCL", "sck", "")]
    [InlineData("A2_SS", "cs", "A2")]
    [InlineData("FS", "cs", "")]
    [InlineData("VDD", null, "")]
    public void Spi_signals_and_ports_are_read_from_names(string name, string? signal, string port)
    {
        Assert.Equal((signal, port), PinClassifier.SpiSignal(name));
    }

    [Fact]
    public void A_quick_output_discharge_pin_sits_directly_below_its_output()
    {
        // TI TPS22917 load switch (SOT-23-6), request #142: QOD beside VOUT on the right.
        SymbolResult r = Generate(Definition([
            Pin("1", "VIN"), Pin("2", "GND"), Pin("3", "ON", "control.enable"), Pin("4", "CT", "config.strap"), Pin("5", "QOD"), Pin("6", "VOUT")]));
        Assert.Equal(["VOUT", "QOD"], RightSide(r));
        double pitch = new StyleProfile().Symbol.GridMils * new StyleProfile().Symbol.PinPitchGrids;
        SymbolPin vout = r.Symbol.AllPins.Single(p => p.Name == "VOUT"), qod = r.Symbol.AllPins.Single(p => p.Name == "QOD");
        Assert.Equal(pitch, vout.Location.Y - qod.Location.Y, 6);
        Assert.Equal("power.discharge", PinClassifier.Classify("QOD", ["VIN", "GND", "ON", "CT", "QOD", "VOUT"]).Role);
    }

    [Fact]
    public void A_discharge_pin_follows_the_last_pin_of_its_output()
    {
        // Two VOUT pins, and a feedback pin that would otherwise come between.
        SymbolResult r = Generate(Definition([
            Pin("1", "VIN"), Pin("2", "GND"), Pin("3", "VOUT"), Pin("4", "VOUT"), Pin("5", "FB", "feedback"), Pin("6", "QOD", "power.discharge")]));
        Assert.Equal(["VOUT", "VOUT", "QOD", "FB"], RightSide(r));
    }
}
