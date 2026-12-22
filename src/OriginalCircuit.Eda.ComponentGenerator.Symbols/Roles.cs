using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Symbols;

/// <summary>
/// A pin role from the controlled vocabulary, with where the house style places it on a
/// rectangular symbol and its electrical type.
/// </summary>
/// <param name="Id">The role ("power.in", "bus.spi.sck").</param>
/// <param name="Description">What the role means.</param>
/// <param name="Side">The side it goes on.</param>
/// <param name="Zone">The zone along the side.</param>
/// <param name="Rank">The order within the zone (lower first); pins of equal rank are ordered by group, index and number.</param>
/// <param name="Electrical">The electrical type when the profile takes types from roles.</param>
/// <param name="System">Whether the pin stays on the first part when a symbol is split (everything but I/O ports).</param>
public sealed record PinRole(string Id, string Description, SymbolSide Side, SymbolZone Zone, int Rank, PinElectrical Electrical, bool System = true);

/// <summary>
/// The role vocabulary and the house placement table: power top left, ground bottom left with
/// configuration straps above it, inputs and controls left, outputs right. One table for every
/// part, so placement is consistent; a pin's explicit placement overrides it.
/// </summary>
public static class Roles
{
    private static readonly PinRole[] s_roles =
    [
        // Left, upper: supplies.
        new("power.in", "Supply input (VIN, VDD, VCC)", SymbolSide.Left, SymbolZone.Upper, 10, PinElectrical.Power),
        new("power.in.analog", "Analog supply input (AVDD, VDDA)", SymbolSide.Left, SymbolZone.Upper, 11, PinElectrical.Power),
        new("power.in.io", "I/O supply input (VDDIO, VIO)", SymbolSide.Left, SymbolZone.Upper, 12, PinElectrical.Power),
        new("power.core", "Core regulator capacitor of a microcontroller (VCAP, DECOUPLE, VDDCORE); v2 puts 523 of 527 VCAP pins here", SymbolSide.Left, SymbolZone.Upper, 13, PinElectrical.Power),
        new("power.ref", "Reference voltage input (VREF, REFIN)", SymbolSide.Left, SymbolZone.Upper, 15, PinElectrical.Power),

        // Left, middle: controls, inputs and clocks.
        new("analog.current", "Current path of a current sensor (IP+, IP−; Allegro ACS, LEM): at the top of the left side's middle, every IP+ then every IP−, kept together however many there are", SymbolSide.Left, SymbolZone.Middle, 19, PinElectrical.Passive),
        new("control.enable", "Enable or shutdown (EN, SHDN, CE); one that enables, sleeps or shuts down the whole chip (EN, CE, SHDN, STB, SLP, SLEEP, PD, ENABLE, with or without an active-low N) goes first below the supplies, after one blank row", SymbolSide.Left, SymbolZone.Middle, 20, PinElectrical.Input),
        new("control.enable.chip", "Whole-chip enable, standby, sleep or shutdown whatever its name, drawn first below the supplies, after one blank row", SymbolSide.Left, SymbolZone.Middle, 20, PinElectrical.Input),
        new("control.reset", "Reset (RST, NRST, MR)", SymbolSide.Left, SymbolZone.Middle, 21, PinElectrical.Input),
        new("control.other", "Other control input (WAKE, LATCH, LE)", SymbolSide.Left, SymbolZone.Middle, 22, PinElectrical.Input),
        new("signal.in", "Digital input", SymbolSide.Left, SymbolZone.Middle, 30, PinElectrical.Input),
        new("analog.in", "Analog input (AIN, IN+, IN−, SENSE)", SymbolSide.Left, SymbolZone.Middle, 31, PinElectrical.Input),
        new("rf.in", "RF input (RFIN, LNA_IN)", SymbolSide.Left, SymbolZone.Middle, 32, PinElectrical.Passive),
        new("clock.in", "Clock input (CLKIN, SYNC)", SymbolSide.Left, SymbolZone.Middle, 40, PinElectrical.Input),
        new("clock.xtal", "Crystal connection (XIN, XOUT, OSC_IN)", SymbolSide.Left, SymbolZone.Middle, 41, PinElectrical.Passive),

        // Left, lower: straps and modes above the grounds.
        new("config.mode", "Mode select (MODE, BOOT0)", SymbolSide.Left, SymbolZone.Lower, 70, PinElectrical.Input),
        new("config.strap", "Configuration strap or setting component (ADDR, ILIM, RT, SS, COMP)", SymbolSide.Left, SymbolZone.Lower, 71, PinElectrical.Input),
        new("power.ref.low", "Low or negative reference input (VREF−, VREFL, VREFN, ADREFLO, AREF−): a reference, not a ground, on the left directly above the ground block, one blank row between. A pin that is also an analog ground (VSSA/VREF−, ADREFLO/VSSAD) is a ground", SymbolSide.Left, SymbolZone.Lower, 89, PinElectrical.Power),
        new("ground", "Ground (GND, VSS)", SymbolSide.Left, SymbolZone.Lower, 90, PinElectrical.Power),
        new("ground.analog", "Analog ground (AGND, VSSA)", SymbolSide.Left, SymbolZone.Lower, 91, PinElectrical.Power),
        new("ground.power", "Power ground (PGND)", SymbolSide.Left, SymbolZone.Lower, 92, PinElectrical.Power),
        new("power.negative", "Negative supply (VEE, V−)", SymbolSide.Left, SymbolZone.Lower, 93, PinElectrical.Power),
        new("thermal", "Exposed or thermal pad (EP, PAD)", SymbolSide.Left, SymbolZone.Lower, 95, PinElectrical.Power),

        // Right, upper: power outputs and what belongs beside them.
        new("power.out", "Supply output (VOUT, OUT)", SymbolSide.Right, SymbolZone.Upper, 10, PinElectrical.Power),
        new("power.switch", "Switch node (SW, LX, PH)", SymbolSide.Right, SymbolZone.Upper, 11, PinElectrical.Output),
        new("power.boot", "Bootstrap capacitor (BOOT, BST, CB); placed above its switch node, one empty row between", SymbolSide.Right, SymbolZone.Upper, 12, PinElectrical.Passive),
        new("power.discharge", "Quick output discharge (QOD): connects, directly or through a resistor, to the output it discharges; placed directly below that output", SymbolSide.Right, SymbolZone.Upper, 13, PinElectrical.Passive),
        new("power.gate", "Gate drive output of a switching controller (PGATE, DR, OUT, GATE, AUX; a synchronous controller's high-side HO, HDRV, UG): above feedback, the high side between its bootstrap and switch node, two rows between each in a synchronous stage", SymbolSide.Right, SymbolZone.Upper, 11, PinElectrical.Output),
        new("power.gate.low", "Low-side gate drive of a synchronous controller (LO, LDRV, LG): below its switch node, two rows between", SymbolSide.Right, SymbolZone.Upper, 13, PinElectrical.Output),
        new("power.sense", "Current-sense input of a switching controller (ISENSE, ISEN, CS, CSP and CSN, CSG): below the gate drives and switch node, above feedback; a pair positive first, a ground return (CSG) below its sense pin", SymbolSide.Right, SymbolZone.Upper, 14, PinElectrical.Input),
        new("feedback.sense", "Output sense of a regulator that connects straight to the output (VOUT or VSNS as a sense input, OUTS): one row below the switch node or supply output, two rows above feedback; a remote-sense pair stays together", SymbolSide.Right, SymbolZone.Upper, 15, PinElectrical.Input),
        new("feedback", "Feedback or output sense (FB, VSENSE, VOS)", SymbolSide.Right, SymbolZone.Upper, 16, PinElectrical.Input),

        // Right, middle: outputs, I/O, host interfaces and debug, status. v2 draws digital interfaces on
        // the right: 103 of 121 SCL, 166 of 196 SWDIO and 38 of 39 DP pins in the v2 symbols.
        new("signal.out", "Digital output", SymbolSide.Right, SymbolZone.Middle, 30, PinElectrical.Output),
        new("analog.out", "Analog output (AOUT, DAC)", SymbolSide.Right, SymbolZone.Middle, 31, PinElectrical.Output),
        new("analog.ref.out", "Reference output (REFOUT, VREFOUT, VZCR): below the analog outputs, one blank row between (VIOUT, a row, VZCR)", SymbolSide.Right, SymbolZone.Middle, 33, PinElectrical.Output),
        new("signal.bidir", "Bidirectional signal", SymbolSide.Right, SymbolZone.Middle, 32, PinElectrical.Bidirectional),
        new("rf", "RF port or output (ANT, RFOUT, RFIO)", SymbolSide.Right, SymbolZone.Middle, 34, PinElectrical.Passive),
        new("io.port", "General-purpose I/O port pin (PA0, P1_3, GPIO5)", SymbolSide.Right, SymbolZone.Middle, 35, PinElectrical.Bidirectional, System: false),
        new("clock.out", "Clock output (CLKOUT, MCO)", SymbolSide.Right, SymbolZone.Middle, 40, PinElectrical.Output),
        new("bus.spi", "SPI, stacked CS, SCLK, MOSI, MISO: name the signal as bus.spi.cs, .sck, .mosi (or .sdi), .miso (or .sdo); a plain bus.spi pin takes it from its name (CS, nCS, SS, NSS, FS and SYNC are the select). Each port (CS_AUX, SDO_AUX) stays together", SymbolSide.Right, SymbolZone.Middle, 50, PinElectrical.Bidirectional),
        new("bus.qspi", "Quad SPI (CLK, IO0–IO3, CS)", SymbolSide.Right, SymbolZone.Middle, 51, PinElectrical.Bidirectional),
        new("bus.i2c", "I²C / SMBus (SCL, SDA)", SymbolSide.Right, SymbolZone.Middle, 52, PinElectrical.Bidirectional),
        new("bus.uart", "UART (TX, RX, RTS, CTS)", SymbolSide.Right, SymbolZone.Middle, 53, PinElectrical.Bidirectional),
        new("bus.usb", "USB (D+, D−, VBUS, ID)", SymbolSide.Right, SymbolZone.Middle, 54, PinElectrical.Bidirectional),
        new("bus.can", "CAN (CANH, CANL, TXD, RXD); on a transceiver (a part with CANH or CANL) TXD and RXD are the logic side, on the left", SymbolSide.Right, SymbolZone.Middle, 55, PinElectrical.Bidirectional),
        new("bus.lin", "LIN transceiver: TXD and RXD on the left as one pair, LIN on the right level with TXD; INH on the right and WAKE on the left, each after a gap", SymbolSide.Right, SymbolZone.Middle, 55, PinElectrical.Bidirectional),
        new("bus.rs485", "RS-485 or RS-422 transceiver: the line (A, B, Y, Z) on the right, A above B; the logic side on the left, its enables (RE, DE) on top and its data (RO, DI) below", SymbolSide.Right, SymbolZone.Middle, 58, PinElectrical.Bidirectional),
        new("bus.rs232", "RS-232 transceiver: the line (TxOUT, RxIN) on the right; the logic side (TxIN, RxOUT) on the left", SymbolSide.Right, SymbolZone.Middle, 59, PinElectrical.Bidirectional),
        new("bus.lvds", "LVDS or another differential line driver or receiver (LVPECL, CML): the line pairs (Y, Z driven; A, B received) on the right, positive above negative; the logic side (D or DI, R or RO, DE, RE) on the left, each driver input level with its pair", SymbolSide.Right, SymbolZone.Middle, 60, PinElectrical.Bidirectional),
        new("bus.i2s", "I²S / audio serial (BCLK, LRCLK, SDIN, SDOUT, MCLK)", SymbolSide.Right, SymbolZone.Middle, 56, PinElectrical.Bidirectional),
        new("bus.other", "Another serial or parallel bus", SymbolSide.Right, SymbolZone.Middle, 57, PinElectrical.Bidirectional),
        new("debug", "Debug and programming (SWDIO, SWCLK, TCK, TMS)", SymbolSide.Right, SymbolZone.Middle, 60, PinElectrical.Bidirectional),
        new("status.out", "Status or interrupt output (PG, FAULT, INT, ALERT)", SymbolSide.Right, SymbolZone.Middle, 65, PinElectrical.OpenCollector),

        // Right, lower: decoupling and the rest.
        new("power.decouple", "Decoupling or noise-reduction capacitor of a regulator or reference (BYP, NR, CAP)", SymbolSide.Right, SymbolZone.Lower, 70, PinElectrical.Passive),
        new("power.pump", "Charge-pump capacitor or rail (C1+, C1−, C2+, C2−, V+, V− of an RS-232 transceiver)", SymbolSide.Right, SymbolZone.Lower, 72, PinElectrical.Passive),
        new("nc", "Not connected (NC, DNC)", SymbolSide.Right, SymbolZone.Lower, 90, PinElectrical.Passive),
    ];

    private static readonly Dictionary<string, PinRole> s_byId = s_roles.ToDictionary(r => r.Id, StringComparer.Ordinal);

    /// <summary>
    /// The canonical order of a bus's signals (SPI: select, clock, data out of the host, data into
    /// the host, the library owner's stacking: CS, SCLK, MOSI, MISO). A bus role may name the signal ("bus.spi.sck"); signals not listed follow.
    /// </summary>
    private static readonly Dictionary<string, string[]> s_busOrder = new(StringComparer.Ordinal)
    {
        ["spi"] = ["cs", "sck", "mosi", "sdi", "miso", "sdo"],
        ["qspi"] = ["clk", "io0", "io1", "io2", "io3", "cs"],
        ["i2c"] = ["scl", "sda", "alert"],
        ["uart"] = ["tx", "rx", "rts", "cts", "dtr", "dsr", "dcd", "ri"],
        ["usb"] = ["vbus", "dp", "dm", "id"],
        ["can"] = ["tx", "rx", "h", "l"],
        ["lin"] = ["tx", "rx", "lin", "inh", "wake"],
        ["rs485"] = ["ro", "di", "re", "de", "a", "b", "y", "z"], // data, then enables (request 20261213-1500)
        ["lvds"] = ["ro", "re", "de", "di", "a", "b", "y", "z"],
        ["rs232"] = ["tin", "rout", "tout", "rin"],
        ["i2s"] = ["mclk", "bclk", "lrclk", "sdin", "sdout"],
    };

    /// <summary>Every role.</summary>
    public static IReadOnlyList<PinRole> All => s_roles;

    /// <summary>
    /// The role for an id. Bus roles may carry a signal ("bus.spi.sck" is <c>bus.spi</c>);
    /// returns null for an unknown role.
    /// </summary>
    public static PinRole? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        if (s_byId.TryGetValue(id, out PinRole? role))
        {
            return role;
        }

        string[] parts = id.Split('.');
        return parts.Length == 3 && parts[0] == "bus" && s_byId.TryGetValue($"bus.{parts[1]}", out PinRole? bus) ? bus : null;
    }

    /// <summary>The position of a bus signal in its bus's canonical order (0 for none or unknown).</summary>
    public static int BusOrder(string role)
    {
        ArgumentNullException.ThrowIfNull(role);
        string[] parts = role.Split('.');
        if (parts.Length != 3 || parts[0] != "bus" || !s_busOrder.TryGetValue(parts[1], out string[]? order))
        {
            return 0;
        }

        int i = Array.IndexOf(order, parts[2]);
        return i < 0 ? order.Length + 1 : i + 1;
    }
}
