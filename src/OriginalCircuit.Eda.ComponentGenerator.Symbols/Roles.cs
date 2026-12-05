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
        new("power.ref", "Reference voltage input or output (VREF, REFIN)", SymbolSide.Left, SymbolZone.Upper, 15, PinElectrical.Power),

        // Left, middle: controls, inputs, clocks, host interfaces, debug.
        new("control.enable", "Enable or shutdown (EN, SHDN, CE)", SymbolSide.Left, SymbolZone.Middle, 20, PinElectrical.Input),
        new("control.reset", "Reset (RST, NRST, MR)", SymbolSide.Left, SymbolZone.Middle, 21, PinElectrical.Input),
        new("control.other", "Other control input (WAKE, LATCH, LE)", SymbolSide.Left, SymbolZone.Middle, 22, PinElectrical.Input),
        new("signal.in", "Digital input", SymbolSide.Left, SymbolZone.Middle, 30, PinElectrical.Input),
        new("analog.in", "Analog input (AIN, IN+, IN−, SENSE)", SymbolSide.Left, SymbolZone.Middle, 31, PinElectrical.Input),
        new("clock.in", "Clock input (CLKIN, SYNC)", SymbolSide.Left, SymbolZone.Middle, 40, PinElectrical.Input),
        new("clock.xtal", "Crystal connection (XIN, XOUT, OSC_IN)", SymbolSide.Left, SymbolZone.Middle, 41, PinElectrical.Passive),
        new("bus.spi", "SPI (SCK, MOSI/SDI, MISO/SDO, CS)", SymbolSide.Left, SymbolZone.Middle, 50, PinElectrical.Bidirectional),
        new("bus.qspi", "Quad SPI (CLK, IO0–IO3, CS)", SymbolSide.Left, SymbolZone.Middle, 51, PinElectrical.Bidirectional),
        new("bus.i2c", "I²C / SMBus (SCL, SDA)", SymbolSide.Left, SymbolZone.Middle, 52, PinElectrical.Bidirectional),
        new("bus.uart", "UART (TX, RX, RTS, CTS)", SymbolSide.Left, SymbolZone.Middle, 53, PinElectrical.Bidirectional),
        new("bus.usb", "USB (D+, D−, VBUS, ID)", SymbolSide.Left, SymbolZone.Middle, 54, PinElectrical.Bidirectional),
        new("bus.can", "CAN (CANH, CANL, TXD, RXD)", SymbolSide.Left, SymbolZone.Middle, 55, PinElectrical.Bidirectional),
        new("bus.i2s", "I²S / audio serial (BCLK, LRCLK, SDIN, SDOUT, MCLK)", SymbolSide.Left, SymbolZone.Middle, 56, PinElectrical.Bidirectional),
        new("bus.other", "Another serial or parallel bus", SymbolSide.Left, SymbolZone.Middle, 57, PinElectrical.Bidirectional),
        new("debug", "Debug and programming (SWDIO, SWCLK, TCK, TMS)", SymbolSide.Left, SymbolZone.Middle, 60, PinElectrical.Bidirectional),

        // Left, lower: straps and modes above the grounds.
        new("config.mode", "Mode select (MODE, BOOT0)", SymbolSide.Left, SymbolZone.Lower, 70, PinElectrical.Input),
        new("config.strap", "Configuration strap or setting component (ADDR, ILIM, RT, SS, COMP)", SymbolSide.Left, SymbolZone.Lower, 71, PinElectrical.Input),
        new("ground", "Ground (GND, VSS)", SymbolSide.Left, SymbolZone.Lower, 90, PinElectrical.Power),
        new("ground.analog", "Analog ground (AGND, VSSA)", SymbolSide.Left, SymbolZone.Lower, 91, PinElectrical.Power),
        new("ground.power", "Power ground (PGND)", SymbolSide.Left, SymbolZone.Lower, 92, PinElectrical.Power),
        new("power.negative", "Negative supply (VEE, V−)", SymbolSide.Left, SymbolZone.Lower, 93, PinElectrical.Power),
        new("thermal", "Exposed or thermal pad (EP, PAD)", SymbolSide.Left, SymbolZone.Lower, 95, PinElectrical.Power),

        // Right, upper: power outputs and what belongs beside them.
        new("power.out", "Supply output (VOUT, OUT)", SymbolSide.Right, SymbolZone.Upper, 10, PinElectrical.Power),
        new("power.switch", "Switch node (SW, LX, PH)", SymbolSide.Right, SymbolZone.Upper, 11, PinElectrical.Output),
        new("power.boot", "Bootstrap capacitor (BOOT, BST, CB)", SymbolSide.Right, SymbolZone.Upper, 12, PinElectrical.Passive),
        new("feedback", "Feedback or output sense (FB, VSENSE, VOS)", SymbolSide.Right, SymbolZone.Upper, 15, PinElectrical.Input),

        // Right, middle: outputs, I/O, status.
        new("signal.out", "Digital output", SymbolSide.Right, SymbolZone.Middle, 30, PinElectrical.Output),
        new("analog.out", "Analog output (AOUT, DAC)", SymbolSide.Right, SymbolZone.Middle, 31, PinElectrical.Output),
        new("signal.bidir", "Bidirectional signal", SymbolSide.Right, SymbolZone.Middle, 32, PinElectrical.Bidirectional),
        new("rf", "RF port (ANT, RFIN, RFOUT)", SymbolSide.Right, SymbolZone.Middle, 34, PinElectrical.Passive),
        new("io.port", "General-purpose I/O port pin (PA0, P1_3, GPIO5)", SymbolSide.Right, SymbolZone.Middle, 35, PinElectrical.Bidirectional, System: false),
        new("clock.out", "Clock output (CLKOUT, MCO)", SymbolSide.Right, SymbolZone.Middle, 40, PinElectrical.Output),
        new("status.out", "Status or interrupt output (PG, FAULT, INT, ALERT)", SymbolSide.Right, SymbolZone.Middle, 50, PinElectrical.OpenCollector),

        // Right, lower: decoupling and the rest.
        new("power.decouple", "Decoupling or noise-reduction capacitor (BYP, NR, CAP, VCAP)", SymbolSide.Right, SymbolZone.Lower, 70, PinElectrical.Passive),
        new("nc", "Not connected (NC, DNC)", SymbolSide.Right, SymbolZone.Lower, 90, PinElectrical.Passive),
    ];

    private static readonly Dictionary<string, PinRole> s_byId = s_roles.ToDictionary(r => r.Id, StringComparer.Ordinal);

    /// <summary>
    /// The canonical order of a bus's signals (SPI: clock, data out of the host, data into the
    /// host, select). A bus role may name the signal ("bus.spi.sck"); signals not listed follow.
    /// </summary>
    private static readonly Dictionary<string, string[]> s_busOrder = new(StringComparer.Ordinal)
    {
        ["spi"] = ["sck", "mosi", "sdi", "miso", "sdo", "cs"],
        ["qspi"] = ["clk", "io0", "io1", "io2", "io3", "cs"],
        ["i2c"] = ["scl", "sda", "alert"],
        ["uart"] = ["tx", "rx", "rts", "cts", "dtr", "dsr", "dcd", "ri"],
        ["usb"] = ["vbus", "dp", "dm", "id"],
        ["can"] = ["tx", "rx", "h", "l"],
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
