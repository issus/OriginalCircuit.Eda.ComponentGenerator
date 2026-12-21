using OriginalCircuit.Eda.ComponentGenerator.Symbols;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

public class PinClassifierTests
{
    [Theory]
    [InlineData("VDD", "power.in")]
    [InlineData("VIN", "power.in")]
    [InlineData("VCC", "power.in")]
    [InlineData("AVDD", "power.in.analog")]
    [InlineData("VDDA", "power.in.analog")]
    [InlineData("VDDIO", "power.in.io")]
    [InlineData("GND", "ground")]
    [InlineData("VSS", "ground")]
    [InlineData("AGND", "ground.analog")]
    [InlineData("PGND", "ground.power")]
    [InlineData("EP", "thermal")]
    [InlineData("VOUT", "power.out")]
    [InlineData("EN", "control.enable")]
    [InlineData("nRESET", "control.reset")]
    [InlineData("NRST", "control.reset")]
    [InlineData("RESET#", "control.reset")]
    [InlineData("PG", "status.out")]
    [InlineData("INT", "status.out")]
    [InlineData("VSENSE", "feedback")]
    [InlineData("FB", "feedback")]
    [InlineData("PA7", "io.port")]
    [InlineData("P1_3", "io.port")]
    [InlineData("GPIO12", "io.port")]
    [InlineData("SCL", "bus.i2c.scl")]
    [InlineData("SDA", "bus.i2c.sda")]
    [InlineData("MOSI", "bus.spi.mosi")]
    [InlineData("SWDIO", "debug")]
    [InlineData("XTAL1", "clock.xtal")]
    [InlineData("NC", "nc")]
    [InlineData("ADDR", "config.strap")]
    [InlineData("MODE", "config.mode")]
    [InlineData("CANH", "bus.can.h")]
    public void Classifies_common_names(string name, string role)
    {
        Classification c = PinClassifier.Classify(name, [name]);
        Assert.Equal(role, c.Role);
        Assert.True(c.Confidence >= 0.6, c.Reason);
    }

    [Fact]
    public void Patterns_match_whole_names_only()
    {
        // EN must not match inside VSENSE, nor IN inside INT.
        Assert.Equal("feedback", PinClassifier.Classify("VSENSE", ["VSENSE"]).Role);
        Assert.Equal("status.out", PinClassifier.Classify("INT", ["INT"]).Role);
    }

    [Fact]
    public void Context_settles_names_that_mean_different_things()
    {
        Assert.Equal("bus.spi.cs", PinClassifier.Classify("SS", ["SS", "SCK", "MOSI", "MISO"]).Role);
        Assert.Equal("config.strap", PinClassifier.Classify("SS", ["SS", "VIN", "SW", "FB"]).Role);
        Assert.Equal("power.boot", PinClassifier.Classify("BOOT", ["BOOT", "SW", "FB", "VIN"]).Role);
        Assert.Equal("config.mode", PinClassifier.Classify("BOOT", ["BOOT", "PA0", "VDD"]).Role);

        // A numbered BOOT is a channel's bootstrap on a regulator, a boot-mode strap on a microcontroller.
        Assert.Equal("power.boot", PinClassifier.Classify("BOOT2", ["BOOT1", "BOOT2", "SW1", "SW2", "VIN"]).Role);
        Assert.Equal("config.mode", PinClassifier.Classify("BOOT0", ["BOOT0", "PA0", "VDD", "NRST"]).Role);
        Assert.Equal("power.in", PinClassifier.Classify("IN", ["IN", "OUT", "GND"]).Role);
        Assert.Equal("power.out", PinClassifier.Classify("OUT", ["IN", "OUT", "GND"]).Role);
        Assert.Equal("bus.can.tx", PinClassifier.Classify("TXD", ["TXD", "RXD", "CANH", "CANL"]).Role);
    }

    [Fact]
    public void Leaves_unknown_and_ambiguous_names_unclassified()
    {
        Assert.Null(PinClassifier.Classify("XYZZY", ["XYZZY"]).Role);

        // CSN is an SPI chip select or a current-sense input: too close to call without context.
        Classification csn = PinClassifier.Classify("CSN", ["CSN"]);
        Assert.Null(csn.Role);
        Assert.Contains("could be", csn.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_rule_role_is_in_the_vocabulary()
    {
        foreach (string role in PinClassifier.RuleRoles)
        {
            Assert.True(Roles.Find(role) is not null, role);
        }
    }

    [Fact]
    public void Bus_signals_have_a_canonical_order()
    {
        // The library owner's SPI stacking: CS, SCLK, MOSI, MISO.
        Assert.True(Roles.BusOrder("bus.spi.cs") < Roles.BusOrder("bus.spi.sck"));
        Assert.True(Roles.BusOrder("bus.spi.sck") < Roles.BusOrder("bus.spi.mosi"));
        Assert.True(Roles.BusOrder("bus.spi.mosi") < Roles.BusOrder("bus.spi.miso"));
        Assert.Equal(0, Roles.BusOrder("bus.spi"));
        Assert.Null(Roles.Find("bus.nonsense.x"));
    }
}

public class PinNamesTests
{
    [Theory]
    [InlineData("PA7", "PA", 7)]
    [InlineData("PB12", "PB", 12)]
    [InlineData("P1_3", "P1", 3)]
    [InlineData("P0.15", "P0", 15)]
    [InlineData("PIO0_12", "PIO0", 12)]
    [InlineData("GPIO5", "GPIO", 5)]
    [InlineData("RA4", "RA", 4)]
    public void Reads_port_and_bit(string name, string group, int index)
    {
        Assert.Equal(new PortBit(group, index), PinNames.Port(name));
    }

    [Theory]
    [InlineData("VDD")]
    [InlineData("PGND")]
    [InlineData("PA")]
    public void Other_names_are_not_ports(string name) => Assert.Null(PinNames.Port(name));

    [Fact]
    public void Recognises_active_low_markers()
    {
        Assert.True(PinNames.LooksActiveLow("nRESET"));
        Assert.True(PinNames.LooksActiveLow("RESET#"));
        Assert.True(PinNames.LooksActiveLow("~CS"));
        Assert.True(PinNames.LooksActiveLow("CS_N", ["CS_N"]));
        Assert.False(PinNames.LooksActiveLow("TX_N", ["TX_P", "TX_N"]));
        // TI CDCI6214: XIN/FB_N's mate is FB_P in XOUT/FB_P, a differential pair.
        Assert.False(PinNames.LooksActiveLow("XIN/FB_N", ["XOUT/FB_P", "XIN/FB_N"]));
        Assert.True(PinNames.LooksActiveLow("XIN/FB_N", ["XOUT", "XIN/FB_N"]));
        Assert.False(PinNames.LooksActiveLow("NC"));
        Assert.Equal("RESET", PinNames.WithoutMarker("nRESET"));
        Assert.Equal("RESET", PinNames.WithoutMarker("RESET#"));
        Assert.Equal("CS_N", PinNames.WithoutMarker("CS_N"));
    }

    /// <summary>
    /// TI processor names: the marker after an upper-case stem, before any index (request
    /// 20261221-1200: AM335x); a differential pair's negative half is not active low, by its _P, p
    /// or bare mate (20261219-2300 item 5: AM62x DDR0_CK0_n).
    /// </summary>
    [Theory]
    [InlineData("DDR_RASn", true)]
    [InlineData("DDR_RESETn", true)]
    [InlineData("TRSTn", true)]
    [InlineData("MCU_PORz", true)]
    [InlineData("DDR_CSn0", true)]
    [InlineData("CSn1", true)]
    [InlineData("DDR_CKn", false)]
    [InlineData("DDR_DQSn0", false)]
    [InlineData("DDR_DQSn1", false)]
    [InlineData("CK_n", false)]
    [InlineData("DDR0_CK0_n", false)]
    [InlineData("DQS0_n", false)]
    [InlineData("XTALin", false)]
    [InlineData("VIN", false)]
    [InlineData("Vin", false)]
    public void Recognises_inner_markers_and_skips_pair_halves(string name, bool activeLow)
    {
        string[] all = ["DDR_RASn", "DDR_RESETn", "TRSTn", "MCU_PORz", "DDR_CSn0", "CSn1", "DDR_CK", "DDR_CKn", "DDR_DQS0", "DDR_DQSn0", "DDR_DQSp1", "DDR_DQSn1", "CK_t", "CK", "CK_n", "DDR0_CK0_p", "DDR0_CK0_n", "DQS0", "DQS0_n", "XTALin", "VIN", "Vin"];
        Assert.Equal(activeLow, PinNames.LooksActiveLow(name, all));
    }

    [Fact]
    public void Draws_overbars_the_Altium_way()
    {
        Assert.Equal("R\\S\\T\\", PinNames.Overbar("RST"));
        Assert.Equal("RST", PinNames.Plain("R\\S\\T\\"));
    }

    [Fact]
    public void Orders_naturally()
    {
        string[] sorted = new[] { "PA10", "PA2", "PA1", "PB0" }.Order(NaturalComparer.Instance).ToArray();
        Assert.Equal(["PA1", "PA2", "PA10", "PB0"], sorted);
    }

    [Fact]
    public void Measures_text_in_Times_New_Roman()
    {
        // Advance widths from the font's hmtx table: W is 944/1000 em, i 278/1000.
        Assert.Equal(0.944, TextMetrics.TimesNewRoman.Ems("W"), 3);
        Assert.Equal(0.278, TextMetrics.TimesNewRoman.Ems("i"), 3);
        Assert.True(TextMetrics.TimesNewRoman.Ems("VDDIO") > TextMetrics.TimesNewRoman.Ems("IN"));
    }
}
