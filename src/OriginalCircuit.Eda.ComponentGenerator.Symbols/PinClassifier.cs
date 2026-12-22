using System.Text.RegularExpressions;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Symbols;

/// <summary>A classifier's verdict for one pin.</summary>
/// <param name="Role">The role, or null when the pin could not be classified.</param>
/// <param name="Confidence">How sure the classifier is, 0 to 1.</param>
/// <param name="Reason">Why: the rule that matched, or the roles that tied.</param>
public sealed record Classification(string? Role, double Confidence, string Reason);

/// <summary>
/// Suggests a role for a pin from its name, for pins whose definition gives none. Every rule is
/// an anchored pattern over the whole name (so EN cannot match VSENSE, nor IN match INT), every
/// matching rule is scored rather than the first taken, and a few names that mean different
/// things on different parts (SS, CLK, IN, OUT, BOOT, TX, RX) are settled by the part's other pins.
/// When the best two roles score within <see cref="TieMargin"/> the pin is left unclassified.
/// </summary>
public static partial class PinClassifier
{
    /// <summary>How close two roles' scores may be before the result is ambiguous.</summary>
    public const double TieMargin = 0.1;

    private sealed record Rule(Regex Pattern, string Role, double Score);

    private static Rule R(string pattern, string role, double score) =>
        new(new Regex("^(?:" + pattern + ")$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase), role, score);

    // Patterns run over the name without its active-low marker, upper-cased. Each has unit tests.
    private static readonly Rule[] s_rules =
    [
        // Supplies.
        R(@"VIN\d*|VCC\d*|VDD\d*|VDDD|DVDD|DVCC|VBAT|VBATT|VSUP|VSUPPLY|VS|VPWR|PVIN\d*|PVDD\d*|AVIN|V\+|VCORE|VDD_?CORE|VDDQ|VPP|VM|VMOT|VBUS|VCCINT|VCCAUX|VDDC|VDDE", "power.in", 0.9),
        R(@"VDD_?\w+|VCC_?\w+|VIN_?\w+|VBAT_?\w+", "power.in", 0.7),
        R(@"AVDD\d*|VDDA\d*|AVCC|VCCA|VDD_?A|VA|AVDD_?\w+|VDDA_?\w+", "power.in.analog", 0.95),
        R(@"VDDIO\d*|VIO|VCCIO\d*|VDD_?IO\w*|IOVDD\d*|DVDDIO|VL|VLOGIC|VDDIO_?\w+|OVDD", "power.in.io", 0.95),
        R(@"VREF\+?|VREFP|VREFH|REFIN|REF_?IN|VREF_?IN|REF\+|AVRH|AVREF\w*|AREF\+?", "power.ref", 0.9),
        R(@"VREF-|VREFN|VREFL|VREF_?LO|VREF_?L|REF-|REFN|REFL|AVRL|VREFA-|AREF-|ADREFLO|ADREFL|VRL", "power.ref.low", 0.9),
        R(@"REFOUT|REF_?OUT|VREF_?OUT|VZCR|ZCR", "analog.ref.out", 0.85),
        R(@"VCAP\d*|VCAP_\w+|DECOUPLE\d*|VDD_?CAP|LDO_?CAP|VREG_?CAP|VCORE_?CAP|DEC\d", "power.core", 0.9),

        // Grounds.
        R(@"GND\d*|VSS\d*|DGND|GNDD|DVSS|0V|GND_?D", "ground", 0.9),
        R(@"VSS_?\w+|GND_?\w+", "ground", 0.7),
        R(@"AGND\d*|VSSA|AVSS|GNDA|SGND|GND_?A|AGND_?\w+", "ground.analog", 0.95),
        R(@"RF_?VSS\w*|RF_?GND\w*|VSS_?RF\w*|GND_?RF\w*", "ground", 0.95),
        R(@"PGND\d*|GND_?P|PWRGND|PWR_?GND|PGND_?\w+", "ground.power", 0.95),
        R(@"VEE|V-|VNEG|VCC-|VSS-|VN|-VS|VS-|-V|VEE\d|V_?NEG", "power.negative", 0.9),
        R(@"\+VS|VS\+|\+V|VCC\+|VDD\+", "power.in", 0.9),
        R(@"EP|EPAD|E-PAD|PAD|THERMAL|THERMAL_?PAD|TAB|EXP|EXPOSED_?PAD|POWERPAD|DAP|GND_?PAD|PAD_?GND", "thermal", 0.9),

        // Power outputs and switch nodes.
        R(@"VOUT\d*|VO\d*|VREG|LDO_?OUT\d*|VOUT_?\w+|V_OUT|VOUT[+-]", "power.out", 0.9),
        R(@"OUT\d*", "power.out", 0.5),
        R(@"QOD\d*|QOD_?\w+", "power.discharge", 0.9),
        R(@"SW\d*|LX\d*|PH|SW_?[A-Z]|LX_?[A-Z]|VSW|VLX\w*|LX_\w+", "power.switch", 0.85),
        R(@"BST\d*|CB|BOOTSTRAP|VBST|CBOOT|VBOOT|BOOT_?SW", "power.boot", 0.8),
        R(@"FB\d*|VFB\d*|FB[+-]|VSENSE|VOS|VSNS|FBK", "feedback", 0.85),
        R(@"FB_?\w+", "feedback", 0.7),
        R(@"SENSE|SNS", "feedback", 0.6),
        R(@"BYP|BYPASS|NR|NR_?SS|CAP|C_?BYP|CBYP|FILT|CFILT", "power.decouple", 0.8),

        // Controls.
        R(@"EN\d*|ENABLE\d*|CE|ON|ON_?OFF|SHDN|SHUTDOWN|PD|PWDN|POWERDOWN|STBY|STANDBY|SLEEP|ENA|ENB", "control.enable", 0.85),
        R(@"EN_?\w+|SD", "control.enable", 0.7),
        R(@"RST\d*|RESET\d*|NRST|NRESET|NMCLR|MR|RSTB|RESETB|RST_?N|RESET_?N|XRES|MCLR|MCLRB|RESETN|RSTN|POR|SYS_?RST|HW_?RST|INITX", "control.reset", 0.9),
        R(@"WAKE|WAKEUP|LATCH|LE|TRIG|TRIGGER|START|CONVST|LDAC|SYNC_?IN|CNV|HOLD|WP|INH|INHIBIT|DIR|OE|STB|STROBE", "control.other", 0.75),

        // Status outputs.
        R(@"PG|PGOOD|PWRGD|PWR_?GD|POK|PGD|PWR_?GOOD|PWROK|FLT|FAULT\d*|INT\d*|IRQ\d*|ALERT\d*|ALRT|RDY|READY|DRDY|BUSY|DONE|STAT\d*|STATUS\d*|CHG|ERR|ERROR|OTW|WARN|FLAG|DIAG", "status.out", 0.85),
        R(@"PGOOD_?\w+|INT_?\w+|IRQ_?\w+", "status.out", 0.7),

        // Configuration.
        R(@"MODE\d*|MODE_?\w+|MD\d|BOOT\d|BOOT_?SEL|SEL\d*|CFG\d*|CONFIG\d*|MS|FSEL|FREQ_?SEL|PSM|PFM|FPWM|AUTO|PS|MODE/SYNC|TEST\d*|TM", "config.mode", 0.8),
        R(@"ADDR\d*|ADR\d*|A\d|AD\d|ILIM\d*|ISET|IREF|RT|RT_?CT|RT/CLK|RFREQ|FREQ|SS|TR|SS_?TR|SS/TR|COMP\d*|ITH|VC|CT|TIMER|DELAY|CDLY|DLY|RSET|PROG|TS|NTC|IADJ|ADJ|VADJ|TRIM|NULL\d?|OFFSET_?NULL\d?|VSET|CSS|UV|OV|UVLO|OVP|HYS|RLIM|ISNS_?SET|RILIM|CDELAY|TSET|PGM", "config.strap", 0.8),

        // Clocks.
        R(@"XIN|XOUT|XI|XO|X1|X2|XTAL\d*|XTAL_?(IN|OUT|P|N)|OSC_?(IN|OUT)|OSC\d|XTI|XTO|OSCI|OSCO|XC\d|LFXO_?\w*|HFXO_?\w*|XL\d|XTAL_?\d", "clock.xtal", 0.9),
        R(@"CLKIN|CLK_?IN|MCLK|REFCLK|EXTCLK|SYNC|CLKI|EXT_?CLK|TCXO|CLK\d*|REF_?CLK|SYSCLK", "clock.in", 0.75),
        R(@"CLKOUT|CLK_?OUT|MCO\d*|CLKO|SYNC_?OUT", "clock.out", 0.85),

        // Debug.
        R(@"SWDIO|SWCLK|SWO|SWDCLK|TCK|TMS|TDI|TDO|TRST|JTAG_?\w*|SWD_?\w*|DEBUG\w*|DBG\w*|PDI|UPDI|TRACE\w*|SBWTCK|SBWTDIO|C2D|C2CK|SWIM|TCLK", "debug", 0.85),

        // Buses.
        R(@"SCK|SCLK|SPI_?CLK|SPC|SPI_?SCK", "bus.spi.sck", 0.8),
        R(@"MOSI|COPI|SPI_?MOSI|SIMO", "bus.spi.mosi", 0.9),
        R(@"SDI|DIN|SI", "bus.spi.sdi", 0.65),
        R(@"MISO|CIPO|SPI_?MISO|SOMI", "bus.spi.miso", 0.9),
        R(@"SDO|DOUT|SO", "bus.spi.sdo", 0.65),
        R(@"CS\d*|CSB|CSN|CS_?N|SPI_?CS|SPI_?NSS|NSS|SEN|SYNC_?N", "bus.spi.cs", 0.8),
        R(@"SCL|I2C_?SCL|SMBCLK|SMB_?CLK", "bus.i2c.scl", 0.9),
        R(@"SDA|I2C_?SDA|SMBDAT|SMB_?DATA?|SDAT", "bus.i2c.sda", 0.9),
        R(@"TX|TXD|UART_?TX|TXO|TX\d", "bus.uart.tx", 0.8),
        R(@"RX|RXD|UART_?RX|RXI|RX\d", "bus.uart.rx", 0.8),
        R(@"RTS|CTS|DTR|DSR|DCD", "bus.uart", 0.85),
        R(@"D\+|DP|USB_?DP|USB_?D\+|DPLUS|UDP|USBDP|USB_?P", "bus.usb.dp", 0.9),
        R(@"D-|DM|DN|USB_?DM|USB_?DN|USB_?D-|DMINUS|UDM|USBDM|USB_?N", "bus.usb.dm", 0.9),
        R(@"USB_?ID|ID", "bus.usb.id", 0.7),
        R(@"USB_?VBUS", "bus.usb.vbus", 0.9),
        R(@"CANH|CAN_?H", "bus.can.h", 0.95),
        R(@"CANL|CAN_?L", "bus.can.l", 0.95),
        R(@"LIN", "bus.lin.lin", 0.9),
        R(@"BCLK|BCK|LRCLK|LRCK|WCLK|FSYNC|SDOUT|SDIN|ASDOUT|DACDAT|ADCDAT|DACLRC|ADCLRC|I2S_?\w+", "bus.i2s", 0.8),

        // Analog.
        R(@"IP[+-]|IP_?[PN]|IP(?:PLUS|MINUS)", "analog.current", 0.9),
        R(@"AIN\d*|ADC|IN[+-]|INP|INN|INP\d|INN\d|VIN[+-]|AINP|AINN|AIN\d*[+-]|CH\d+|CH\d*[+-]|ISNS\d*|ISENSE|IMON|VMON|SENSE[+-]|SNS[+-]|CSP|CSN|CS[+-]|IN\d+|IN[A-D]", "analog.in", 0.75),
        R(@"AOUT\d*|DAC\d*|DAC_?OUT\d*|IOUT\d*|VOUT[A-H]|OUT[A-H]", "analog.out", 0.8),

        // I/O and general signals.
        R(@"(?:P[A-K]\.?\d{1,2}|P\d{1,2}[._]\d{1,2}|PIO\d{1,2}_\d{1,2}|GPIO_?\d{1,3}|R[A-K]\d|IO\d{1,3}|AN\d{1,2}|ADC\d{1,2})(?:[-\s(].*)?", "io.port", 0.95),
        R(@"D\d{1,2}|DQ\d{1,2}|DB\d{1,2}|DATA\d{1,2}", "signal.bidir", 0.7),
        R(@"IN", "power.in", 0.5),
        R(@"\w+_IN|\w+IN", "signal.in", 0.55),
        R(@"\w+_OUT|\w+OUT", "signal.out", 0.55),

        // RF.
        R(@"RFIN|RF_?IN|LNA_?IN|RF_?INP|RF_?INN", "rf.in", 0.9),
        R(@"ANT\d*|RF\d*|RFOUT|RF_?OUT|RF_?P|RF_?N|LNA_?IN|PA_?OUT|RF_?\w+|RFIO", "rf", 0.85),

        // Not connected.
        R(@"NC\d*|N/C|N\.C\.|DNC|NU|RSVD\d*|RESERVED\d*|NIC|DO_?NOT_?CONNECT|RFU", "nc", 0.95),
    ];

    /// <summary>The rules' role ids (for tests that every rule's role exists).</summary>
    public static IEnumerable<string> RuleRoles => s_rules.Select(r => r.Role).Distinct();

    /// <summary>
    /// Classifies one pin by name, given every pin name of the part for context. For a logic part
    /// (<paramref name="logic"/>) gate names are read as such: A to F, 1A, A2 are inputs, Y, Q, 2Y
    /// outputs, OE an output enable.
    /// </summary>
    public static Classification Classify(string name, IReadOnlyCollection<string> partNames, bool logic = false)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(partNames);
        string n = PinNames.WithoutMarker(name).ToUpperInvariant();
        var names = partNames.Select(p => PinNames.WithoutMarker(p).ToUpperInvariant()).ToHashSet(StringComparer.Ordinal);

        if (logic && Logic(n) is Classification gate)
        {
            return gate;
        }

        if (Context(n, names) is Classification settled)
        {
            return settled;
        }

        var scores = new Dictionary<string, (double Score, string Pattern)>(StringComparer.Ordinal);
        foreach (Rule rule in s_rules)
        {
            if (rule.Pattern.IsMatch(n) && (!scores.TryGetValue(rule.Role, out var s) || s.Score < rule.Score))
            {
                scores[rule.Role] = (rule.Score, rule.Pattern.ToString());
            }
        }

        if (scores.Count == 0)
        {
            return new Classification(null, 0, $"no rule matches '{name}'");
        }

        var ranked = scores.OrderByDescending(s => s.Value.Score).ThenBy(s => s.Key, StringComparer.Ordinal).ToList();
        (string role, (double score, string pattern)) = (ranked[0].Key, ranked[0].Value);
        if (ranked.Count > 1 && ranked[0].Value.Score - ranked[1].Value.Score < TieMargin - 1e-9)
        {
            return new Classification(null, score, $"'{name}' could be {ranked[0].Key} or {ranked[1].Key}");
        }

        return new Classification(role, score, $"'{name}' matches {pattern}");
    }

    /// <summary>Gate pin names on a logic part.</summary>
    private static Classification? Logic(string n)
    {
        if (LogicInput().IsMatch(n))
        {
            return new("signal.in", 0.85, $"'{n}' is a gate input on a logic part");
        }

        if (LogicOutput().IsMatch(n))
        {
            return new("signal.out", 0.85, $"'{n}' is a gate output on a logic part");
        }

        return LogicEnable().IsMatch(n) ? new("control.other", 0.85, $"'{n}' is an output enable on a logic part") : null;
    }

    [GeneratedRegex(@"^[1-8]?[A-F][1-8]?$", RegexOptions.CultureInvariant)]
    private static partial Regex LogicInput();

    [GeneratedRegex(@"^[1-8]?(?:Y|Q|QN|QB)[1-8]?$", RegexOptions.CultureInvariant)]
    private static partial Regex LogicOutput();

    [GeneratedRegex(@"^[1-8]?(?:OE|G)[1-8]?$", RegexOptions.CultureInvariant)]
    private static partial Regex LogicEnable();

    [GeneratedRegex(@"^BOOT\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex NumberedBoot();

    /// <summary>Names whose meaning depends on the part's other pins.</summary>
    private static Classification? Context(string n, HashSet<string> names)
    {
        bool spi = names.Overlaps(["SCK", "SCLK", "MOSI", "MISO", "SDI", "SDO", "COPI", "CIPO"]);
        bool regulator = names.Overlaps(["SW", "LX", "SW1", "LX1", "SW2", "LX2", "PH", "FB", "FB1", "VFB", "PGND"]);
        bool can = names.Overlaps(["CANH", "CANL"]);
        bool lin = names.Contains("LIN");
        bool ldo = names.Contains("IN") && names.Contains("OUT") && !names.Overlaps(["VIN", "VOUT", "VDD", "VCC"]);
        bool i2s = names.Overlaps(["LRCLK", "LRCK", "BCLK", "BCK", "WCLK"]);

        // A switching controller drives external FETs (request 20261214-0600): its gate drives and
        // current-sense inputs are recognised by name beside a feedback or compensation pin.
        bool loop = names.Overlaps(["FB", "VFB", "COMP", "VC", "EA_OUT"]);
        bool highGate = names.Overlaps(["HO", "HDRV", "UG", "HG", "DRVH", "HGATE", "TG"]);
        bool lowGate = names.Overlaps(["LO", "LDRV", "LG", "DRVL", "LGATE", "BG"]);
        bool sense = names.Overlaps(["ISENSE", "ISEN", "ISNS", "CS", "CSP", "CSN", "CS+", "CS-", "ISEN+", "ISEN-"]);
        bool singleGate = names.Overlaps(["PGATE", "NGATE", "GATE", "DR", "DRV"]) || (sense && names.Overlaps(["OUT", "OUTPUT"]));
        bool controller = loop && (highGate || lowGate || singleGate);
        return n switch
        {
            "HO" or "HDRV" or "UG" or "HG" or "DRVH" or "HGATE" or "TG" when controller => new("power.gate", 0.85, "the high-side gate drive of a switching controller"),
            "LO" or "LDRV" or "LG" or "DRVL" or "LGATE" or "BG" when controller && highGate => new("power.gate.low", 0.85, "the low-side gate drive of a synchronous controller"),
            "PGATE" or "NGATE" or "GATE" or "DR" or "DRV" when controller => new("power.gate", 0.85, "the gate drive of a switching controller"),
            "OUT" or "OUTPUT" when controller && sense && !ldo => new("power.gate", 0.8, "OUT beside a current-sense input and feedback is a controller's gate drive"),
            "ISENSE" or "ISEN" or "ISNS" or "CS" or "CSP" or "CSN" or "CS+" or "CS-" or "CSG" or "ISEN+" or "ISEN-" when controller => new("power.sense", 0.85, "a switching controller's current-sense input"),
            "SS" or "NSS" when spi => new("bus.spi.cs", 0.9, "SS beside SPI pins is the chip select"),
            "SS" => new("config.strap", 0.85, "SS on a part without SPI is soft-start"),
            "CLK" or "SCLK" when spi => new("bus.spi.sck", 0.9, "the clock beside SPI pins"),
            "SCLK" when i2s => new("bus.i2s", 0.85, "the serial clock beside I²S pins"),
            "SDI" or "DIN" when spi => new("bus.spi.sdi", 0.9, "data in beside SPI pins"),
            "SDO" or "DOUT" when spi => new("bus.spi.sdo", 0.9, "data out beside SPI pins"),
            "TXD" or "TX" when can => new("bus.can.tx", 0.9, "TXD on a CAN transceiver"),
            "RXD" or "RX" when can => new("bus.can.rx", 0.9, "RXD on a CAN transceiver"),
            "TXD" or "TX" when lin => new("bus.lin.tx", 0.9, "TXD on a LIN transceiver"),
            "RXD" or "RX" when lin => new("bus.lin.rx", 0.9, "RXD on a LIN transceiver"),
            "INH" when lin => new("bus.lin.inh", 0.9, "INH on a LIN transceiver"),
            "WAKE" or "WK" when lin => new("bus.lin.wake", 0.85, "WAKE on a LIN transceiver"),
            "IN" when ldo => new("power.in", 0.85, "IN beside OUT on a regulator"),
            "OUT" when ldo => new("power.out", 0.85, "OUT beside IN on a regulator"),
            "IN" => new("signal.in", 0.6, "IN as a plain input"),
            "OUT" => new("signal.out", 0.6, "OUT as a plain output"),
            "BOOT" or "BS" or "CB" when regulator => new("power.boot", 0.9, "the bootstrap pin of a switching regulator"),
            _ when regulator && NumberedBoot().IsMatch(n) => new("power.boot", 0.9, "a numbered bootstrap pin (BOOT1) of a multi-channel switching regulator, not a boot-mode strap"),
            "BOOT" when names.Any(n => PinNames.Port(n) is not null) => new("config.mode", 0.75, "BOOT on a part with I/O ports is a boot-mode strap"),
            "BOOT" => new("power.boot", 0.8, "BOOT on a part without I/O ports is a bootstrap capacitor pin (as all 220 in v2)"),
            "SENSE" when regulator => new("feedback", 0.85, "SENSE on a regulator is the output sense"),
            _ => null,
        };
    }

    /// <summary>
    /// A transceiver pin's signal on a line bus (CAN, RS-485/RS-422, RS-232), from its name: the
    /// signal, whether it is on the logic side (the controller's: CAN TXD and RXD; RS-485 RO, RE,
    /// DE and DI; RS-232 TxIN and RxOUT) rather than the line side (CANH and CANL; A, B, Y and Z;
    /// TxOUT and RxIN), and its direction. Each '/'-alternative is tried in turn, an active-low
    /// marker ignored. Null when the name gives none.
    /// </summary>
    public static (string Signal, bool Logic, PinElectrical Electrical)? TransceiverSignal(string bus, string name)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(name);
        foreach (string alternative in PinNames.WithoutMarker(name).ToUpperInvariant().Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            string t = alternative.Replace("_", "", StringComparison.Ordinal);
            if (bus is "rs485" or "lvds" or "can")
            {
                // A channel's number before or after the signal: 1D, 2Y, RO1.
                t = t.Trim(['0', '1', '2', '3', '4', '5', '6', '7', '8', '9']);
            }

            (string, bool, PinElectrical)? found = bus switch
            {
                "can" => t switch
                {
                    "TXD" or "TX" or "D" or "TXD1" => ("tx", true, PinElectrical.Input),
                    "RXD" or "RX" or "R" or "RXD1" => ("rx", true, PinElectrical.Output),
                    "CANH" or "H" => ("h", false, PinElectrical.Bidirectional),
                    "CANL" or "L" => ("l", false, PinElectrical.Bidirectional),
                    _ => null,
                },
                "lin" => t switch
                {
                    "TXD" or "TX" => ("tx", true, PinElectrical.Input),
                    "RXD" or "RX" => ("rx", true, PinElectrical.Output),
                    "LIN" or "BUS" => ("lin", false, PinElectrical.Bidirectional),
                    "INH" => ("inh", false, PinElectrical.Output),
                    "WAKE" or "WK" or "NWAKE" => ("wake", true, PinElectrical.Input),
                    _ => null,
                },
                "rs485" or "lvds" => t switch
                {
                    "RO" or "R" or "RXD" => ("ro", true, PinElectrical.Output),
                    "RE" or "NRE" or "REN" or "REB" => ("re", true, PinElectrical.Input),
                    "DE" => ("de", true, PinElectrical.Input),
                    "DI" or "D" or "TXD" => ("di", true, PinElectrical.Input),
                    "A" => ("a", false, PinElectrical.Bidirectional),
                    "B" => ("b", false, PinElectrical.Bidirectional),
                    "Y" => ("y", false, PinElectrical.Bidirectional),
                    "Z" => ("z", false, PinElectrical.Bidirectional),
                    _ => null,
                },
                "rs232" => Rs232().Match(t) is { Success: true } m
                    ? (m.Groups["d"].Value, m.Groups["io"].Value) switch
                    {
                        ("T" or "D", "IN") => ("tin", true, PinElectrical.Input),
                        ("R", "OUT") => ("rout", true, PinElectrical.Output),
                        ("T" or "D", "OUT") => ("tout", false, PinElectrical.Output),
                        _ => ("rin", false, PinElectrical.Input),
                    }
                    : null,
                _ => null,
            };
            if (found is { } f)
            {
                return f;
            }
        }

        return null;
    }

    // RS-232 driver and receiver pins: T1IN, T1OUT, R2IN, R2OUT, DIN1, ROUT2 (Maxim and TI names).
    [GeneratedRegex(@"^(?:(?<d>[TR])\d*(?<io>IN|OUT)|(?<d>[DR])(?<io>IN|OUT)\d*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Rs232();

    /// <summary>
    /// An SPI pin's signal and port, read from its name (without its active-low marker): the
    /// signal is that of the first name part, of a dual-function name's alternatives (SDO/SA0),
    /// that names one; the port is what else the alternative says, less "SPI" and an active-low
    /// suffix (N, B, L, BAR) (OCS_Aux and SDO_Aux
    /// are port "AUX", CS and SCLK port ""), so a second port stays together. A select may be
    /// named CS, CSB, nCS, CS_N, OCS (ST's auxiliary select), SS, NSS, SEN, or the frame sync that
    /// serves as one on converters (FS, SYNC). Returns a null signal when no part names one.
    /// </summary>
    public static (string? Signal, string Port) SpiSignal(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        foreach (string alternative in PinNames.WithoutMarker(name).ToUpperInvariant().Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            string[] tokens = alternative.Split(['_', ' ', '-'], StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tokens.Length; i++)
            {
                string? signal = SpiToken(tokens[i]);
                if (signal is not null)
                {
                    string port = string.Join("_", tokens.Where((t, j) => j != i && t is not ("SPI" or "N" or "B" or "L" or "BAR")));
                    return (signal, port);
                }
            }
        }

        return (null, "");
    }

    private static string? SpiToken(string t) => t switch
    {
        _ when SpiSelect().IsMatch(t) => "cs",
        _ when SpiClock().IsMatch(t) => "sck",
        _ when SpiMosi().IsMatch(t) => "mosi",
        _ when SpiSdi().IsMatch(t) => "sdi",
        _ when SpiMiso().IsMatch(t) => "miso",
        _ when SpiSdo().IsMatch(t) => "sdo",
        _ => null,
    };

    // LE: MICROWIRE's latch enable, its select (TI LMK03806); read so only on a pin given the SPI role.
    [GeneratedRegex(@"^(?:N|O)?CS(?:B|N)?\d*$|^N?SS\d*$|^NSS\d*$|^SEN$|^F?SYNC(?:N)?$|^FS$|^LE$", RegexOptions.CultureInvariant)]
    private static partial Regex SpiSelect();

    // SCL: a dual I2C/SPI part's clock (Si5327), read so only on a pin given the SPI role.
    [GeneratedRegex(@"^(?:SCK|SCLK|SPC|CLK|SCL)\d*$", RegexOptions.CultureInvariant)]
    private static partial Regex SpiClock();

    [GeneratedRegex(@"^(?:MOSI|COPI|SIMO)\d*$", RegexOptions.CultureInvariant)]
    private static partial Regex SpiMosi();

    // DATA: MICROWIRE's data in.
    [GeneratedRegex(@"^(?:SDI|DIN|SI|DATA)\d*$", RegexOptions.CultureInvariant)]
    private static partial Regex SpiSdi();

    [GeneratedRegex(@"^(?:MISO|CIPO|SOMI)\d*$", RegexOptions.CultureInvariant)]
    private static partial Regex SpiMiso();

    [GeneratedRegex(@"^(?:SDO|DOUT|SO)\d*$", RegexOptions.CultureInvariant)]
    private static partial Regex SpiSdo();
}
