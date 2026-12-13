using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

/// <summary>
/// Line transceivers read from the controller on the left to the line on the right (requests
/// 20261211-0200 and 0210): the logic side (CAN TXD and RXD; RS-485 RO, RE, DE and DI; RS-232 TxIN
/// and RxOUT) on the left, each pin in its direction, and the line (CANH and CANL; A, B, Y and Z;
/// TxOUT and RxIN) on the right in bus order.
/// </summary>
public class TransceiverTests
{
    private static SymbolPart One(IEnumerable<object> pins)
    {
        var issues = new IssueList();
        var profile = new StyleProfile();
        profile.Symbol.PinElectricalTypes = "role";
        SymbolResult? r = SymbolGenerator.Generate(SymbolGeneratorTests.Definition(pins, null), profile, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return Assert.Single(r!.Symbol.Parts);
    }

    private static List<string> Side(SymbolPart part, SymbolSide side) =>
        [.. part.Pins.Where(p => p.Side == side).OrderByDescending(p => p.Location.Y).Select(p => p.Name)];

    [Theory]
    [InlineData("control.other")]
    [InlineData("config.mode")]
    public void A_can_transceiver_s_txd_and_rxd_face_the_controller(string sRole)
    {
        // NXP TJA1050 (SO8), and SIT1050T with S a mode pin (request 20261211-0230): VREF on the
        // right had pushed CANH a row below TXD.
        SymbolPart part = One(
        [
            new { number = "1", name = "TXD", role = "bus.can" },
            new { number = "2", name = "GND", role = "ground" },
            new { number = "3", name = "VCC", role = "power.in" },
            new { number = "4", name = "RXD", role = "bus.can" },
            new { number = "5", name = "VREF", role = "analog.out" },
            new { number = "6", name = "CANL", role = "bus.can" },
            new { number = "7", name = "CANH", role = "bus.can" },
            new { number = "8", name = "S", role = sRole },
        ]);
        double Y(string name) => part.Pins.Single(p => p.Name == name).Location.Y;
        Assert.Equal(Y("TXD"), Y("CANH"), 6);
        Assert.Equal(Y("RXD"), Y("CANL"), 6);
        Assert.True(Y("VREF") < Y("CANL"));
        Assert.Equal(["TXD", "RXD"], Side(part, SymbolSide.Left).Where(n => n is "TXD" or "RXD"));
        Assert.Equal(["CANH", "CANL"], Side(part, SymbolSide.Right).Where(n => n.StartsWith("CAN", StringComparison.Ordinal)));
        Assert.Equal(PinElectrical.Input, part.Pins.Single(p => p.Name == "TXD").Electrical);
        Assert.Equal(PinElectrical.Output, part.Pins.Single(p => p.Name == "RXD").Electrical);
    }

    [Fact]
    public void A_controller_s_can_pins_stay_on_the_right()
    {
        // No CANH or CANL: the part is the controller, and its TX and RX are its outputs to a transceiver.
        SymbolPart part = One(
        [
            new { number = "1", name = "VDD", role = "power.in" },
            new { number = "2", name = "GND", role = "ground" },
            new { number = "3", name = "CAN_TX", role = "bus.can" },
            new { number = "4", name = "CAN_RX", role = "bus.can" },
        ]);
        Assert.All(part.Pins.Where(p => p.Name.StartsWith("CAN", StringComparison.Ordinal)), p => Assert.Equal(SymbolSide.Right, p.Side));
    }

    [Fact]
    public void An_rs485_transceiver_has_its_logic_left_and_a_above_b_right()
    {
        // TI SN75176B (SO8).
        SymbolPart part = One(
        [
            new { number = "1", name = "R", role = "bus.rs485" },
            new { number = "2", name = "RE", role = "bus.rs485", activeLow = true },
            new { number = "3", name = "DE", role = "bus.rs485" },
            new { number = "4", name = "D", role = "bus.rs485" },
            new { number = "5", name = "GND", role = "ground" },
            new { number = "6", name = "A", role = "bus.rs485" },
            new { number = "7", name = "B", role = "bus.rs485" },
            new { number = "8", name = "VCC", role = "power.in" },
        ]);
        // The enables on top, RE above DE, then a gap and the data pins together, level with A and B
        // (requests 20261213-1500 and 2300).
        Assert.Equal(["R\\E\\", "DE", "R", "D"], Side(part, SymbolSide.Left).Where(n => n is not ("VCC" or "GND")));
        Assert.Equal(["A", "B"], Side(part, SymbolSide.Right));
        double Y(string name) => part.Pins.Single(p => p.Name == name).Location.Y;
        Assert.Equal((Y("A"), Y("B")), (Y("R"), Y("D")));
        Assert.Equal(Y("DE") - Y("R"), 2 * (Y("R") - Y("D")), 6);
        Assert.Equal(Y("R") - Y("D"), Y("R\\E\\") - Y("DE"), 6);
        Assert.Equal(PinElectrical.Output, part.Pins.Single(p => p.Name == "R").Electrical);
    }

    private static IssueList Issues(IEnumerable<object> pins)
    {
        var issues = new IssueList();
        var profile = new StyleProfile();
        profile.Symbol.PinElectricalTypes = "role";
        SymbolGenerator.Generate(SymbolGeneratorTests.Definition(pins, null), profile, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return issues;
    }

    [Fact]
    public void Groups_that_split_an_rs485_transceiver_s_logic_from_its_line_are_warned_of()
    {
        // BL3085 as first drawn by hand (request 20261213-1700): LOGIC on RO, RE, DE, DI and BUS on A, B.
        IssueList issues = Issues(
        [
            new { number = "1", name = "RO", role = "bus.rs485.ro", group = "LOGIC" },
            new { number = "2", name = "RE", role = "bus.rs485.re", group = "LOGIC", activeLow = true },
            new { number = "3", name = "DE", role = "bus.rs485.de", group = "LOGIC" },
            new { number = "4", name = "DI", role = "bus.rs485.di", group = "LOGIC" },
            new { number = "5", name = "GND", role = "ground" },
            new { number = "6", name = "A", role = "bus.rs485.a", group = "BUS" },
            new { number = "7", name = "B", role = "bus.rs485.b", group = "BUS" },
            new { number = "8", name = "VCC", role = "power.in" },
        ]);
        Issue warning = Assert.Single(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.Equal("pins[0].group", warning.Path);
        Assert.Contains("BUS, LOGIC", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Groups_that_keep_each_channel_whole_are_not_warned_of()
    {
        // A dual transceiver: each channel's group holds its logic and line pins.
        IssueList issues = Issues(
        [
            new { number = "1", name = "RO1", role = "bus.rs485.ro", group = "CH1" },
            new { number = "2", name = "DI1", role = "bus.rs485.di", group = "CH1" },
            new { number = "3", name = "A1", role = "bus.rs485.a", group = "CH1" },
            new { number = "4", name = "B1", role = "bus.rs485.b", group = "CH1" },
            new { number = "5", name = "RO2", role = "bus.rs485.ro", group = "CH2" },
            new { number = "6", name = "DI2", role = "bus.rs485.di", group = "CH2" },
            new { number = "7", name = "A2", role = "bus.rs485.a", group = "CH2" },
            new { number = "8", name = "B2", role = "bus.rs485.b", group = "CH2" },
            new { number = "9", name = "GND", role = "ground" },
            new { number = "10", name = "VCC", role = "power.in" },
        ]);
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
    }

    [Fact]
    public void A_full_duplex_rs485_transceiver_has_its_enables_above_the_data_pins()
    {
        // Maxim MAX3491 style (SO14): RO, RE, DE, DI and Y, Z, B, A.
        SymbolPart part = One(
        [
            new { number = "2", name = "RO", role = "bus.rs485" },
            new { number = "3", name = "RE", role = "bus.rs485", activeLow = true },
            new { number = "4", name = "DE", role = "bus.rs485" },
            new { number = "5", name = "DI", role = "bus.rs485" },
            new { number = "6", name = "GND", role = "ground" },
            new { number = "9", name = "Y", role = "bus.rs485" },
            new { number = "10", name = "Z", role = "bus.rs485" },
            new { number = "11", name = "B", role = "bus.rs485" },
            new { number = "12", name = "A", role = "bus.rs485" },
            new { number = "14", name = "VCC", role = "power.in" },
        ]);
        // RE, DE on top, a gap, then RO and DI level with A and B, Y and Z below (request 20261213-2300).
        Assert.Equal(["R\\E\\", "DE", "RO", "DI"], Side(part, SymbolSide.Left).Where(n => n is not ("VCC" or "GND")));
        Assert.Equal(["A", "B", "Y", "Z"], Side(part, SymbolSide.Right));
        double Y(string name) => part.Pins.Single(p => p.Name == name).Location.Y;
        Assert.Equal((Y("A"), Y("B")), (Y("RO"), Y("DI")));
        double pitch = Y("Y") - Y("Z");
        Assert.Equal(2 * pitch, Y("DE") - Y("RO"), 6);
    }

    [Fact]
    public void An_rs485_transceiver_s_shutdown_joins_its_enables()
    {
        // Maxim MAX13487 (SO8): RE and SHDN, no DE; SHDN goes under RE, not under the supply (request 20261213-2300).
        SymbolPart part = One(
        [
            new { number = "1", name = "RO", role = "bus.rs485" },
            new { number = "2", name = "RE", role = "bus.rs485", activeLow = true },
            new { number = "3", name = "SHDN", role = "control.enable" },
            new { number = "4", name = "DI", role = "bus.rs485" },
            new { number = "5", name = "GND", role = "ground" },
            new { number = "6", name = "A", role = "bus.rs485" },
            new { number = "7", name = "B", role = "bus.rs485" },
            new { number = "8", name = "VCC", role = "power.in" },
        ]);
        Assert.Equal(["VCC", "R\\E\\", "SHDN", "RO", "DI", "GND"], Side(part, SymbolSide.Left));
        Assert.Equal((Y(part, "A"), Y(part, "B")), (Y(part, "RO"), Y(part, "DI")));
    }

    private static double Y(SymbolPart part, string name) => part.Pins.Single(p => p.Name == name).Location.Y;

    [Fact]
    public void A_can_transceiver_s_split_follows_a_gap_below_canh_and_canl()
    {
        // NXP TJA1042 (SO8; request 20261213-2000).
        SymbolPart part = One(
        [
            new { number = "1", name = "TXD", role = "bus.can" },
            new { number = "2", name = "GND", role = "ground" },
            new { number = "3", name = "VCC", role = "power.in" },
            new { number = "4", name = "RXD", role = "bus.can" },
            new { number = "5", name = "SPLIT", role = "analog.out" },
            new { number = "6", name = "CANL", role = "bus.can" },
            new { number = "7", name = "CANH", role = "bus.can" },
            new { number = "8", name = "STB", role = "config.mode" },
        ]);
        double pitch = Y(part, "CANH") - Y(part, "CANL");
        Assert.Equal((Y(part, "CANH"), Y(part, "CANL")), (Y(part, "TXD"), Y(part, "RXD")));
        Assert.Equal(2 * pitch, Y(part, "CANL") - Y(part, "SPLIT"), 6);
    }

    [Fact]
    public void A_lin_transceiver_pairs_txd_and_rxd_with_lin_and_its_enable_under_the_supply()
    {
        // onsemi NCV7321 (SOIC-8; request 20261213-2000): VBB, gap, EN (request 20261213-2300); TxD, RxD; WAKE; GND. LIN, then INH.
        SymbolPart part = One(
        [
            new { number = "1", name = "RxD", role = "bus.lin" },
            new { number = "2", name = "EN", role = "control.enable" },
            new { number = "3", name = "WAKE", role = "bus.lin" },
            new { number = "4", name = "TxD", role = "bus.lin" },
            new { number = "5", name = "GND", role = "ground" },
            new { number = "6", name = "LIN", role = "bus.lin" },
            new { number = "7", name = "VBB", role = "power.in" },
            new { number = "8", name = "INH", role = "bus.lin" },
        ]);
        Assert.Equal(["VBB", "EN", "TxD", "RxD", "WAKE", "GND"], Side(part, SymbolSide.Left));
        Assert.Equal(["LIN", "INH"], Side(part, SymbolSide.Right));
        double pitch = Y(part, "TxD") - Y(part, "RxD");
        Assert.Equal(2 * pitch, Y(part, "VBB") - Y(part, "EN"), 6);
        Assert.Equal(2 * pitch, Y(part, "EN") - Y(part, "TxD"), 6);
        Assert.Equal(2 * pitch, Y(part, "RxD") - Y(part, "WAKE"), 6);
        Assert.Equal(Y(part, "TxD"), Y(part, "LIN"), 6);
        Assert.Equal(2 * pitch, Y(part, "LIN") - Y(part, "INH"), 6);
        Assert.Equal(PinElectrical.Input, part.Pins.Single(p => p.Name == "TxD").Electrical);
        Assert.Equal(PinElectrical.Output, part.Pins.Single(p => p.Name == "RxD").Electrical);
    }

    [Fact]
    public void A_lin_transceiver_s_pins_are_read_from_their_names()
    {
        // NXP TJA1027 with no roles given but the supply's and ground's.
        SymbolPart part = One(
        [
            new { number = "1", name = "RXD", role = (string?)null },
            new { number = "2", name = "SLP_N", role = (string?)"control.enable" },
            new { number = "4", name = "TXD", role = (string?)null },
            new { number = "5", name = "GND", role = (string?)"ground" },
            new { number = "6", name = "LIN", role = (string?)null },
            new { number = "7", name = "VBAT", role = (string?)"power.in" },
        ]);
        Assert.Equal(["7", "2", "4", "1", "5"], part.Pins.Where(p => p.Side == SymbolSide.Left).OrderByDescending(p => p.Location.Y).Select(p => p.Number));
        Assert.Equal(["LIN"], Side(part, SymbolSide.Right));
    }

    [Fact]
    public void An_lvds_channel_has_its_enable_on_top_and_its_data_pins_together()
    {
        // One SN65LVDM051 channel (request 20261213-2000): DE, a gap, D and R; Y, Z, A, B level with D.
        SymbolPart part = One(
        [
            new { number = "15", name = "D", role = "bus.lvds" },
            new { number = "4", name = "DE", role = "bus.lvds" },
            new { number = "3", name = "R", role = "bus.lvds" },
            new { number = "14", name = "Y", role = "bus.lvds" },
            new { number = "13", name = "Z", role = "bus.lvds" },
            new { number = "2", name = "A", role = "bus.lvds" },
            new { number = "1", name = "B", role = "bus.lvds" },
            new { number = "16", name = "VCC", role = "power.in" },
            new { number = "8", name = "GND", role = "ground" },
        ]);
        Assert.Equal(["DE", "D", "R"], Side(part, SymbolSide.Left).Where(n => n is not ("VCC" or "GND")));
        Assert.Equal(["Y", "Z", "A", "B"], Side(part, SymbolSide.Right));
        double pitch = Y(part, "D") - Y(part, "R");
        Assert.Equal(2 * pitch, Y(part, "DE") - Y(part, "D"), 6);
        Assert.Equal((Y(part, "D"), Y(part, "R")), (Y(part, "Y"), Y(part, "Z")));
    }

    [Fact]
    public void An_rs232_transceiver_has_its_drivers_and_receivers_split_by_side()
    {
        // TI MAX3232 (SO16).
        SymbolPart part = One(
        [
            new { number = "1", name = "C1+", role = "power.pump" },
            new { number = "2", name = "V+", role = "power.pump" },
            new { number = "3", name = "C1-", role = "power.pump" },
            new { number = "4", name = "C2+", role = "power.pump" },
            new { number = "5", name = "C2-", role = "power.pump" },
            new { number = "6", name = "V-", role = "power.pump" },
            new { number = "7", name = "T2OUT", role = "bus.rs232" },
            new { number = "8", name = "R2IN", role = "bus.rs232" },
            new { number = "9", name = "R2OUT", role = "bus.rs232" },
            new { number = "10", name = "T2IN", role = "bus.rs232" },
            new { number = "11", name = "T1IN", role = "bus.rs232" },
            new { number = "12", name = "R1OUT", role = "bus.rs232" },
            new { number = "13", name = "R1IN", role = "bus.rs232" },
            new { number = "14", name = "T1OUT", role = "bus.rs232" },
            new { number = "15", name = "GND", role = "ground" },
            new { number = "16", name = "VCC", role = "power.in" },
        ]);
        Assert.All(["T1IN", "T2IN", "R1OUT", "R2OUT"], n => Assert.Equal(SymbolSide.Left, part.Pins.Single(p => p.Name == n).Side));
        Assert.All(["T1OUT", "T2OUT", "R1IN", "R2IN"], n => Assert.Equal(SymbolSide.Right, part.Pins.Single(p => p.Name == n).Side));
        Assert.All(["C1+", "C1-", "C2+", "C2-", "V+", "V-"], n => Assert.Equal(SymbolSide.Right, part.Pins.Single(p => p.Name == n).Side));
        Assert.Equal(PinElectrical.Input, part.Pins.Single(p => p.Name == "R1IN").Electrical);

        // Each channel's logic pin is level with its line pin (request 20261211-0220), the supply
        // above the channels.
        double Y(string name) => part.Pins.Single(p => p.Name == name).Location.Y;
        Assert.All(new[] { ("T1IN", "T1OUT"), ("R1OUT", "R1IN"), ("T2IN", "T2OUT"), ("R2OUT", "R2IN") }, pair => Assert.Equal(Y(pair.Item1), Y(pair.Item2), 6));
        Assert.True(Y("VCC") > Y("T1IN"));
    }

    [Fact]
    public void An_lvds_driver_and_receiver_pair_each_logic_pin_with_its_line_pair()
    {
        // TI SN65LVDS050 (request 20261211-0240): two drivers (nD to nY, nZ) and two receivers (nA,
        // nB to nR), the channel numbered in front. Each driver input is level with the pair it
        // drives, each receiver output with the pair it receives.
        var pins = new List<object>
        {
            new { number = "16", name = "VCC", role = "power.in" },
            new { number = "8", name = "GND", role = "ground" },
            new { number = "12", name = "DE", role = "control.enable" },
            new { number = "4", name = "RE", role = "control.enable", activeLow = true },
        };
        int n = 1;
        foreach (int ch in new[] { 1, 2 })
        {
            foreach (string s in new[] { "D", "R", "Y", "Z", "A", "B" })
            {
                pins.Add(new { number = $"{n++ + 20}", name = $"{ch}{s}", role = "bus.lvds" });
            }
        }

        SymbolPart part = One(pins);
        double Y(string name) => part.Pins.Single(p => p.Name == name).Location.Y;
        foreach (int ch in new[] { 1, 2 })
        {
            Assert.Equal(Y($"{ch}D"), Y($"{ch}Y"), 6);
            Assert.Equal(Y($"{ch}R"), Y($"{ch}A"), 6);
            Assert.True(Y($"{ch}Y") > Y($"{ch}Z") && Y($"{ch}Z") > Y($"{ch}A") && Y($"{ch}A") > Y($"{ch}B"));
            Assert.Equal(SymbolSide.Left, part.Pins.Single(p => p.Name == $"{ch}R").Side);
            Assert.Equal(PinElectrical.Output, part.Pins.Single(p => p.Name == $"{ch}R").Electrical);
        }

        Assert.True(Y("1B") > Y("2D"));
    }

    [Fact]
    public void A_microcontroller_s_lvds_lanes_do_not_make_it_a_transceiver()
    {
        // STM32F779 (request 20261211-0710): six MIPI DSI lanes as bus.lvds among two 16-pin ports
        // had stacked the ports in channel rows, one above the other.
        var pins = new List<object>();
        int n = 0;
        foreach (string port in new[] { "PA", "PB" })
        {
            for (int i = 0; i < 16; i++)
            {
                pins.Add(new { number = (++n).ToString(System.Globalization.CultureInfo.InvariantCulture), name = $"{port}{i}", role = "io.port", group = port, index = i });
            }
        }

        foreach (string lane in new[] { "DSI_D0P", "DSI_D0N", "DSI_D1P", "DSI_D1N", "DSI_CKP", "DSI_CKN" })
        {
            pins.Add(new { number = (++n).ToString(System.Globalization.CultureInfo.InvariantCulture), name = lane, role = "bus.lvds" });
        }

        pins.Add(new { number = (++n).ToString(System.Globalization.CultureInfo.InvariantCulture), name = "VDD", role = "power.in" });
        pins.Add(new { number = (++n).ToString(System.Globalization.CultureInfo.InvariantCulture), name = "VSS", role = "ground" });

        var issues = new IssueList();
        SymbolResult? r = SymbolGenerator.Generate(SymbolGeneratorTests.Definition(pins, null), new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(r!.Notes, x => x.Contains("line transceiver", StringComparison.Ordinal));
    }
}
