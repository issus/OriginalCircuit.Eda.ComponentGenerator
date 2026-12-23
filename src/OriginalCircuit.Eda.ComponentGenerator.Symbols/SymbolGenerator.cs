using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Symbols;

/// <summary>A generated symbol and what the generator decided on the way.</summary>
/// <param name="Symbol">The symbol.</param>
/// <param name="Notes">Report lines: classifications, part splits.</param>
public sealed record SymbolResult(Symbol Symbol, IReadOnlyList<string> Notes);

/// <summary>
/// Builds a rectangular schematic symbol from a definition's pins: each pin gets a role (given,
/// or classified from its name), the house placement table puts it on a side and zone, pins are
/// ordered within zones and separated into groups, large parts are split, and the body is sized
/// to the measured pin names. Grounds and other lower-zone pins sit at the bottom of the body.
/// </summary>
public static class SymbolGenerator
{
    /// <summary>A pin with everything placement needs.</summary>
    internal sealed record PlacedPin(int Index, PinDefinition Pin, PinRole Role, string RoleId, string DrawnName, SymbolSide Side, SymbolZone Zone, int? Part, int? Order, PortBit? Port)
    {
        /// <summary>
        /// Pins in one group sit together; a gap separates groups. A bootstrap pin sits with the
        /// switch node it charges from, and a discharge pin with its output, so no gap parts them.
        /// </summary>
        public string GroupKey => JoinKey ?? (Port is PortBit p ? $"port:{p.Group}" : Pin.Group is { Length: > 0 } g ? $"group:{g}" : Role.Id == BootRole ? $"role:{SwitchRole}" : Role.Id == DischargeRole ? $"role:{OutputRole}" : $"role:{Role.Id}");

        /// <summary>A bank supply moved to its outputs' part: the pins it supplies, which it sits above, a blank row between (see <see cref="OutputSupplies"/>).</summary>
        public IReadOnlyList<int>? Bank { get; init; }

        /// <summary>A group key given by a move: the whole-chip enables' under the supplies, a bank's supplies' above it.</summary>
        public string? JoinKey { get; init; }

        /// <summary>The pin's entry in symbol.controlPins, for a control pin the logic layout draws in that order.</summary>
        public ControlEntry? Control { get; init; }

        /// <summary>The supply (its pin index) whose bank holds the pin, so a split keeps the bank on one part.</summary>
        public int? BankOf { get; init; }

        /// <summary>The first group of the pin's bank, which its other groups sort with, so the bank is one block.</summary>
        public string? BankLead { get; init; }

        /// <summary>An SPI pin's port, so each port stays together; "" for others and for the device's main port (see <see cref="SpiPorts"/>).</summary>
        public string BusPort { get; init; } = "";

        /// <summary>
        /// Whether the pin sorts as a port pin, with its port's other bits: a port pin (PA19, or
        /// PA19/SWDIO) that sits where the ports go (the port role's side, middle zone) and was not
        /// placed by hand, whatever role it has there (debug, analog, clock).
        /// </summary>
        public bool JoinsPort => Port is not null && Pin.Placement?.Places != true && Side == PortRole.Side && Zone == PortRole.Zone;

        /// <summary>
        /// The role a group's block sorts by (see <see cref="Bind"/>): its leading pin's, so the
        /// block's pins sort as one; null for a pin in no block.
        /// </summary>
        public PinRole? BlockRole { get; init; }

        /// <summary>Whether the pin keeps its side when the sides are balanced: placed on a side by hand, or an SPI peripheral's bus pin.</summary>
        public bool SideFixed { get; init; }

        /// <summary>Whether balancing may not move the pin to the other side.</summary>
        public bool Pinned => SideFixed || Pin.Placement?.Side is not null;

        /// <summary>The role the pin sorts by: its block's, else the port role when it joins its port.</summary>
        public PinRole SortRole => BlockRole ?? (JoinsPort ? PortRole : Role);

        /// <summary>
        /// Whether the ordering passes may move the pin (a bootstrap above its switch node, a
        /// discharge below its output): not when placed or ordered by hand, nor in a block whose
        /// pins have indices (their order is the definition's).
        /// </summary>
        public bool Movable => Pin.Placement?.Places != true && Order is null && !(BlockRole is not null && Pin.Index is not null);

        /// <summary>Whether two pins are in the same block.</summary>
        public bool SameBlock(PlacedPin other) => BlockRole is not null && other.BlockRole is not null && string.Equals(Pin.Group, other.Pin.Group, StringComparison.Ordinal);

        private static PinRole PortRole => Roles.Find("io.port")!;
    }

    /// <summary>A place in symbol.controlPins: the whole list, and which entry.</summary>
    internal sealed record ControlEntry(IReadOnlyList<string> List, int At)
    {
        /// <summary>The blank rows the list gives between this entry and a later one (null: the end of the list): its longest run of "|" between them, so a pin the device lacks adds none.</summary>
        public int RowsTo(ControlEntry? next)
        {
            int most = 0, run = 0;
            for (int i = At + 1; i < (next?.At ?? List.Count); i++)
            {
                run = List[i] == BlankRow ? run + 1 : 0;
                most = Math.Max(most, run);
            }

            return most;
        }
    }

    /// <summary>The entry of symbol.controlPins that is a blank row.</summary>
    internal const string BlankRow = "|";

    /// <summary>The most entries symbol.controlPins takes.</summary>
    private const int MaxControlPins = 64;

    /// <summary>
    /// Marks each pin symbol.controlPins names with its place in the list: by name first, whole or
    /// without its channel's number at either end, then by role. Null, with errors, for a list that
    /// can't be read.
    /// </summary>
    private static List<PlacedPin>? WithControls(List<PlacedPin> placed, List<string>? given, string layout, IssueList issues)
    {
        if (given is null)
        {
            return placed;
        }

        const string Path = "symbol.controlPins";
        List<string> list = [.. given.Select(e => PinNames.Plain(e ?? "").Trim())];
        var names = list.Where(e => e != BlankRow).ToList();
        if (layout != "logic")
        {
            issues.Error(Path, "controlPins orders the control pins above the logic layout's channel rows: set symbol.layout to \"logic\", or place the pins with placement.");
            return null;
        }

        if (names.Count == 0 || list.Count > MaxControlPins || names.Any(string.IsNullOrEmpty) || names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count)
        {
            issues.Error(Path, $"Give the control pins' names or roles in order, each once, with \"{BlankRow}\" for a blank row (at most {MaxControlPins} entries).");
            return null;
        }

        int Find(Func<string, bool> match) => list.FindIndex(e => e != BlankRow && match(e));
        int At(PlacedPin p)
        {
            string name = PinNames.Plain(p.Pin.Name).Trim();
            bool Is(string e, string n) => n.Length > 0 && string.Equals(e, n, StringComparison.OrdinalIgnoreCase);
            foreach (string n in new[] { name, name.TrimStart("0123456789".ToCharArray()), name.TrimEnd("0123456789".ToCharArray()) })
            {
                if (Find(e => Is(e, n)) is int at and >= 0)
                {
                    return at;
                }
            }

            return Find(e => Is(e, p.RoleId));
        }

        List<PlacedPin> marked = [.. placed.Select(p => !p.Pin.Hidden && p.Side == SymbolSide.Left && At(p) is int at and >= 0 ? p with { Control = new ControlEntry(list, at) } : p)];
        if (marked.All(p => p.Control is null))
        {
            issues.Warning(Path, "No pin on the left has any of these names or roles, so the list changes nothing: check the names.");
        }

        return marked;
    }

    /// <summary>Generates the symbol, or returns null with errors in <paramref name="issues"/>.</summary>
    public static SymbolResult? Generate(ComponentDefinition definition, StyleProfile profile, IssueList issues)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(issues);
        SymbolStyle style = profile.Symbol;
        var notes = new List<string>();
        List<PinDefinition> pins = definition.Pins ?? [];
        if (pins.Count == 0)
        {
            issues.Error("pins", "A symbol needs pins.");
            return null;
        }

        string? name = Names.Symbol(definition, profile.Naming);
        if (string.IsNullOrWhiteSpace(name))
        {
            issues.Error("part.partNumber", "The symbol needs a name: give part.partNumber (with part.manufacturer) or symbol.name.");
            return null;
        }

        string layout = (definition.Symbol?.Layout ?? "auto").Trim().ToLowerInvariant();
        if (layout is not ("auto" or "rectangle" or "logic" or "opamp" or "comparator"))
        {
            issues.Error("symbol.layout", $"Unknown layout '{definition.Symbol?.Layout}'. Layouts: auto, rectangle, logic, opamp, comparator.");
            return null;
        }

        string prefix = definition.Symbol?.DesignatorPrefix is { Length: > 0 } given ? given : style.DefaultDesignatorPrefix;
        var parameters = (definition.Part.Parameters ?? []).OrderBy(p => p.Key, StringComparer.Ordinal).ToList();
        Symbol Make(IReadOnlyList<SymbolPart> parts) => new(name, prefix, style.Comment, parts)
        {
            Description = definition.Part.Description,
            Parameters = parameters,
        };

        if (layout is "opamp" or "comparator")
        {
            IReadOnlyList<SymbolPart>? amplifier = AmplifierLayout.Generate(pins, style, issues, notes);
            WarnDroppedGaps(pins, layout, issues);
            return amplifier is null ? null : new SymbolResult(Make(amplifier), notes);
        }

        Dictionary<string, int>? channelParts = ChannelParts(pins, issues);
        if (channelParts is null)
        {
            return null;
        }

        List<PlacedPin>? placed = Resolve(pins, Enumerable.Range(0, pins.Count), style, issues, notes, logic: layout == "logic", spiPeripheral: definition.Symbol?.Spi == SpiBusRole.Peripheral, channelParts: channelParts);
        if (placed is null)
        {
            return null;
        }

        placed = WithControls(placed, definition.Symbol?.ControlPins, layout, issues);
        if (placed is null)
        {
            return null;
        }

        (placed, channelParts) = SuppliesOnFirstChannel(placed, channelParts, notes);
        placed = ChipEnablesUnderSupplies(placed, notes);

        // Channels on their own rows, each input level with its output: the logic layout, and a line
        // transceiver's automatic one (T1IN level with T1OUT, R1OUT with R1IN; request 20261211-0220).
        // Only where the bus pins are a good share of the signals: a microcontroller's MIPI DSI lanes
        // (bus.lvds) or CAN controller pins don't make it a transceiver (request 20261211-0710).
        bool channelRows = layout == "logic" || (layout == "auto" && placed.Any(Transceiver) && TransceiverShare(placed) >= MinTransceiverShare);
        if (channelRows && layout == "auto")
        {
            notes.Add("symbol: a line transceiver: each channel's logic pins level with its line pins");
        }

        if (channelRows)
        {
            WarnSplitChannels(placed, issues);
        }

        int maxPerSide = definition.Symbol?.MaxPinsPerSide ?? style.MaxPinsPerSide;
        if (maxPerSide < 4)
        {
            issues.Error("symbol.maxPinsPerSide", "maxPinsPerSide must be at least 4.");
            return null;
        }

        double maxHeight = definition.Symbol?.MaxPartHeight ?? style.MaxPartHeightMils;
        double least = ((style.BodyMarginGrids * 2) + 3) * style.GridMils * style.PinPitchGrids;
        if (!(maxHeight >= least))
        {
            issues.Error(definition.Symbol?.MaxPartHeight is null ? "symbol" : "symbol.maxPartHeight", FormattableString.Invariant($"The tallest part ({maxHeight} mil) must be at least {least} mil: room for four pins and the body's margins."));
            return null;
        }

        // A supply's bank of outputs is one block: its groups sort together and a split keeps them on
        // one part (requests 20261213-1300 and 1900).
        Dictionary<int, IReadOnlyList<int>> banks = channelRows ? [] : OutputSupplies.Banks(placed, issues, notes);
        placed = OutputSupplies.Marked(placed, banks);
        IReadOnlyDictionary<int, int> bankRows = OutputSupplies.Rows(placed, banks);
        bool handBanks = placed.Any(p => p.BankOf is not null && p.Pin.Placement?.Part is not null);

        // Split by pins a side, then put fewer on a side until every part's body fits the height
        // (gaps between groups make a side taller than its pin count). Pins given a part keep it.
        var visible = placed.Where(p => !p.Pin.Hidden).ToList();
        bool canSplit = visible.Any(p => p.Part is null);

        // Before any split: one part, with whole groups moved to the shorter side while the body as
        // laid out gets shorter. Only a part still over the height after that is split.
        if (channelParts.Count == 0 && visible.All(p => p.Part is null))
        {
            var hidden = placed.Where(p => p.Pin.Hidden).ToList();
            double Height(List<PlacedPin> ps) => Layout(1, ps, hidden, style, channelRows, 0).Body.Height;
            if (Height(visible) > maxHeight + 1e-6)
            {
                var moves = new List<string>();
                List<PlacedPin> balanced = BalanceLaidOut(visible, Height, maxHeight, moves);
                if (Height(balanced) <= maxHeight + 1e-6)
                {
                    visible = balanced;
                    placed = [.. placed.Where(p => p.Pin.Hidden), .. balanced];
                    notes.AddRange(moves);
                }
            }
        }

        var hiddenPins = placed.Where(p => p.Pin.Hidden).ToList();
        double PartHeight(int i, List<PlacedPin> ps) => Layout(i + 1, ps, i == 0 ? hiddenPins : [], style, channelRows, 0).Body.Height;
        List<SymbolPart> symbolParts;

        // The first split that fits only with the bank supplies left with the other supplies: used
        // only when no tighter split, however many parts, fits with them drawn with their outputs
        // (request 20261214-0030).
        (List<SymbolPart> Parts, List<string> Tried, int PerSide)? plainFit = null;
        for (int perSide = maxPerSide; ; perSide--)
        {
            var tried = new List<string>();
            List<List<PlacedPin>> parts = Split(visible, perSide, tried, bankRows);
            if (channelParts.Count == 0 && parts.Count > 1)
            {
                parts = Consolidate(parts, PartHeight, maxHeight, perSide, tried);
            }

            parts = SpreadPlacedBanks(parts, perSide, bankRows, tried);

            // A supply dedicated to a bank of outputs goes with them (request 20261213-1300), unless only
            // the parts without that fit the height (request 20261213-1900), even split tighter.
            var bankNotes = new List<string>();
            List<List<PlacedPin>> banked = OutputSupplies.WithBanks(parts, banks, bankNotes);
            bool Fits(List<SymbolPart> laid) => laid.All(p => p.Body.Height <= maxHeight + 1e-6);
            symbolParts = LayoutParts(banked, placed.Where(p => p.Pin.Hidden).ToList(), style, channelRows, channelParts);
            bool fits = Fits(symbolParts);
            bool last = !canSplit || perSide <= 4;
            if (fits)
            {
                tried.AddRange(bankNotes);
            }
            else if (bankNotes.Count > 0 && plainFit is null && LayoutParts(parts, placed.Where(p => p.Pin.Hidden).ToList(), style, channelRows, channelParts) is var plain && Fits(plain))
            {
                tried.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: the bank supplies stay with the other supplies: drawn with their outputs, a part would be over {maxHeight} mil{(handBanks ? "; their outputs are placed on parts by hand (placement.part), which a split keeps: without it the banks would be spread over parts" : "")}"));
                plainFit = (plain, tried, perSide);
                if (!last)
                {
                    continue;
                }

                symbolParts = plain;
                fits = true;
            }
            else if (last && plainFit is { } earlier)
            {
                (symbolParts, tried, perSide) = earlier;
                fits = true;
            }
            else
            {
                tried.AddRange(bankNotes);
            }

            if (fits || last)
            {
                notes.AddRange(tried);
                if (symbolParts.Count > 1)
                {
                    notes.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: {visible.Count} pins split into {symbolParts.Count} parts (at most {perSide} pins a side)"));
                }

                if (perSide < maxPerSide)
                {
                    notes.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: at most {perSide} pins a side, so that every part is within {maxHeight} mil"));
                }

                break;
            }
        }

        foreach (SymbolPart part in symbolParts.Where(p => p.Body.Height > maxHeight + 1e-6))
        {
            issues.Warning("symbol", FormattableString.Invariant(
                $"Part {part.Id} is {Math.Round(part.Body.Height)} mil tall, over the {maxHeight} mil limit (symbol.maxPartHeight): split it with fewer pins a side, channels or placement.part."));
        }

        return new SymbolResult(Make(symbolParts), notes);
    }

    /// <summary>
    /// Lays out the parts: hidden pins on the first, at its body edge. Channel parts with the same
    /// pins are drawn alike, so each takes the widest one's body width.
    /// </summary>
    private static List<SymbolPart> LayoutParts(List<List<PlacedPin>> parts, List<PlacedPin> hidden, SymbolStyle style, bool channelRows, Dictionary<string, int> channelParts)
    {
        // Channels with the same pins (by side and role) are drawn alike: each such set takes its
        // widest part's body width. A channel with other pins is sized on its own. So are parts
        // carrying alike output banks with their supplies (request 20261214-0030).
        var channelIds = channelParts.Values.ToHashSet();
        channelIds.UnionWith(Enumerable.Range(0, parts.Count).Where(i => parts[i].Any(p => p.Bank is not null)).Select(i => i + 1));
        string PinSet(int i) => string.Join("|", parts[i].Where(p => channelParts.Count == 0 || !string.IsNullOrWhiteSpace(p.Pin.Channel)).Select(p => $"{p.Side}:{p.RoleId}").Order(StringComparer.Ordinal));
        SymbolPart Lay(int i, double minWidth) => Layout(i + 1, parts[i], i == 0 ? hidden : [], style, channelRows, minWidth);
        var laid = Enumerable.Range(0, parts.Count).Select(i => Lay(i, 0)).ToList();
        var widest = Enumerable.Range(0, parts.Count).Where(i => channelIds.Contains(i + 1))
            .GroupBy(PinSet, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Max(i => laid[i].Body.Width), StringComparer.Ordinal);
        return Enumerable.Range(0, parts.Count).Select(i => channelIds.Contains(i + 1) && laid[i].Body.Width < widest[PinSet(i)] ? Lay(i, widest[PinSet(i)]) : laid[i]).ToList();
    }

    /// <summary>
    /// The part each channel takes: channels in natural order after the device's parts, which are
    /// part 1 for the pins that name neither a channel nor a part, and each part a pin names with
    /// placement.part (from part 1 when there are none). Empty when no pin names a channel; null,
    /// with errors, when a pin names both.
    /// </summary>
    internal static Dictionary<string, int>? ChannelParts(List<PinDefinition> pins, IssueList issues)
    {
        var channels = pins.Where(p => !string.IsNullOrWhiteSpace(p.Channel)).Select(p => p.Channel!.Trim())
            .Distinct(StringComparer.Ordinal).Order(NaturalComparer.Instance).ToList();
        if (channels.Count == 0)
        {
            return [];
        }

        bool ok = true;
        for (int i = 0; i < pins.Count; i++)
        {
            if (pins[i].Placement?.Part is not null && !string.IsNullOrWhiteSpace(pins[i].Channel))
            {
                issues.Error($"pins[{i}].placement.part", "A pin in a channel goes on its channel's part: give it a channel or placement.part, not both.");
                ok = false;
            }
        }

        var device = pins.Where(p => !p.Hidden && string.IsNullOrWhiteSpace(p.Channel)).ToList();
        int last = Math.Max(device.Any(p => p.Placement?.Part is null) ? 1 : 0, device.Select(p => p.Placement?.Part ?? 0).DefaultIfEmpty(0).Max());
        return ok ? channels.Select((c, i) => (c, i)).ToDictionary(x => x.c, x => last + 1 + x.i, StringComparer.Ordinal) : null;
    }

    /// <summary>
    /// When the pins that name no channel are only supplies and grounds (a dual transceiver's VCC and
    /// GND), they go on the first channel's part rather than a part of their own, and the channels
    /// are numbered from part 1 (request 20261213-2330). Not when a pin names its part.
    /// </summary>
    internal static (List<PlacedPin> Placed, Dictionary<string, int> ChannelParts) SuppliesOnFirstChannel(List<PlacedPin> placed, Dictionary<string, int> channelParts, List<string> notes)
    {
        static bool Device(PlacedPin p) => string.IsNullOrWhiteSpace(p.Pin.Channel);
        static bool SupplyOnly(PlacedPin p) => p.Role.Id.StartsWith("power.in", StringComparison.Ordinal) || p.Role.Id is "power.core" or "power.negative" or "thermal"
            || p.Role.Id.StartsWith("ground", StringComparison.Ordinal);
        var device = placed.Where(p => !p.Pin.Hidden && Device(p)).ToList();
        if (channelParts.Count == 0 || device.Count == 0 || device.Any(p => p.Pin.Placement?.Part is not null) || !device.All(SupplyOnly))
        {
            return (placed, channelParts);
        }

        var parts = channelParts.ToDictionary(c => c.Key, c => c.Value - 1, StringComparer.Ordinal);
        string first = channelParts.MinBy(c => c.Value).Key;
        notes.Add($"symbol: the pins in no channel are only supplies and grounds, so they go on channel {first}'s part, part 1");
        return ([.. placed.Select(p => p with { Part = Device(p) ? 1 : p.Part - 1 })], parts);
    }


    /// <summary>
    /// Warns of each placement.gapBefore the op amp and comparator layouts drop: they place each pin
    /// by its role (request 20261222-0030: a placement field the layout doesn't use says so).
    /// </summary>
    private static void WarnDroppedGaps(List<PinDefinition> pins, string layout, IssueList issues)
    {
        for (int i = 0; i < pins.Count; i++)
        {
            if (pins[i].Placement?.GapBefore is not null)
            {
                issues.Warning($"pins[{i}].placement.gapBefore", $"{pins[i].Name}'s gapBefore is not used: the {layout} layout places each pin by its role.");
            }
        }
    }
    /// <summary>Gives each pin its role, drawn name and placement.</summary>
    internal static List<PlacedPin>? Resolve(List<PinDefinition> pins, IEnumerable<int> indices, SymbolStyle style, IssueList issues, List<string> notes, bool logic = false, bool spiPeripheral = false, IReadOnlyDictionary<string, int>? channelParts = null)
    {
        // Names may carry Altium overbar markers (PA1/N\R\S\T\): classify and parse them without.
        var names = pins.Select(p => PinNames.Plain(p.Name)).ToList();
        // A transceiver's line buses: CAN when a CAN pin is CANH or CANL (a controller's CAN pins
        // are only TX and RX), RS-485 and RS-232 when any pin has their role.
        var transceiver = new HashSet<string>(StringComparer.Ordinal);
        foreach (PinDefinition p in pins)
        {
            // A pin without a role counts by the role its name gives (TXD, RXD and LIN on a LIN transceiver).
            string r = (string.IsNullOrWhiteSpace(p.Role) ? PinClassifier.Classify(PinNames.Plain(p.Name), names, logic).Role ?? "" : p.Role).Trim();
            if (r.Split('.') is ["bus", string bus, ..]
                && (bus is "rs485" or "rs232" or "lvds" || (bus is "can" or "lin" && TransceiverSignal(bus, r, PinNames.Plain(p.Name)) is { Logic: false })))
            {
                transceiver.Add(bus);
            }
        }

        var result = new List<PlacedPin>();
        bool ok = true;
        foreach (int i in indices)
        {
            PinDefinition pin = pins[i];
            string path = $"pins[{i}]";
            string roleId;
            if (!string.IsNullOrWhiteSpace(pin.Role))
            {
                roleId = pin.Role.Trim();
                if (Roles.Find(roleId) is null)
                {
                    issues.Error($"{path}.role", $"Unknown role '{roleId}'. Roles: {string.Join(", ", Roles.All.Select(r => r.Id))} (bus roles may name the signal, as bus.spi.sck).");
                    ok = false;
                    continue;
                }
            }
            else
            {
                Classification c = PinClassifier.Classify(PinNames.Plain(pin.Name), names, logic);
                if (c.Role is null || c.Confidence < style.ClassifierMinConfidence)
                {
                    issues.Error($"{path}.role", $"Pin {pin.Number} '{pin.Name}' has no role and cannot be classified from its name ({c.Reason}); give its role from the datasheet's pin description.");
                    ok = false;
                    continue;
                }

                roleId = c.Role;
                notes.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: pin {pin.Number} {pin.Name} classified as {c.Role} ({c.Confidence:0.00}: {c.Reason})"));
            }

            if (roleId == SpiRole && PinClassifier.SpiSignal(PinNames.Plain(pin.Name)).Signal is string signal)
            {
                // A plain SPI pin sorts by the signal its name gives (CS, FS, SYNC as the select).
                roleId = $"{SpiRole}.{signal}";
                notes.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: pin {pin.Number} {pin.Name} sorted as SPI {signal} (from its name)"));
            }

            PinRole role = Roles.Find(roleId)!;

            bool transceiverPin = false;
            if (roleId.Split('.') is ["bus", string bus, ..] && transceiver.Contains(bus)
                && TransceiverSignal(bus, roleId, names[i]) is { } line)
            {
                // A transceiver reads from the controller on the left to the line on the right: the
                // logic side (TXD, RXD; RO, RE, DE, DI; TxIN, RxOUT) left, each in its direction.
                roleId = $"bus.{bus}.{line.Signal}";
                role = Roles.Find(roleId)! with { Side = line.Logic ? SymbolSide.Left : SymbolSide.Right, Electrical = line.Electrical };
                transceiverPin = true;
            }
            if (spiPeripheral && roleId.StartsWith(SpiRole + ".", StringComparison.Ordinal))
            {
                // A peripheral takes its select, clock and data in (inputs) and drives data out (an
                // output), the whole port together on the left in bus order: data out isn't pulled
                // across to the outputs (request 20261213-1000). A signal its name doesn't give stays
                // as it is.
                role = role with
                {
                    Side = SymbolSide.Left,
                    Electrical = roleId[(SpiRole.Length + 1)..] is "miso" or "sdo" ? PinElectrical.Output : PinElectrical.Input,
                };
            }

            SymbolSide side = pin.Placement?.Side ?? role.Side;
            // A placement that names no side (only a part or an order) keeps the role's side and zone.
            SymbolZone zone = pin.Placement?.Zone ?? (pin.Placement?.Side is null ? role.Zone : SymbolZone.Middle);
            PortBit? port = pin.Group is { Length: > 0 } g ? new PortBit(g, pin.Index ?? 0) : PinNames.Port(PinNames.Plain(pin.Name));
            // In a symbol drawn in channels, each channel's pins go on its part and the rest on part 1.
            int? part = pin.Placement?.Part ?? (channelParts is not { Count: > 0 } ? null : pin.Channel is { } channel && channelParts.TryGetValue(channel.Trim(), out int n) ? n : 1);
            result.Add(new PlacedPin(i, pin, role, roleId, DrawnName(pin, names, style), side, zone, part, pin.Placement?.Order, port)
            {
                // A peripheral's or transceiver's bus is drawn where its signals put it: balancing
                // doesn't move it.
                SideFixed = transceiverPin || (spiPeripheral && roleId.StartsWith(SpiRole, StringComparison.Ordinal)),
            });
        }

        return ok ? Bind(SpiPorts(result)) : null;
    }

    /// <summary>
    /// Each SPI pin's port: its <c>group</c> when given, else the rest of its name (OCS_Aux and
    /// SDO_Aux are port "AUX"), but only where two or more SPI pins share that name. A port no
    /// other pin names is no port: the Si5327's A2_SS (I2C address bit A2, or SPI select) is the
    /// select of the device's one port, and sorts with SCL, SDI and SDO.
    /// </summary>
    internal static List<PlacedPin> SpiPorts(List<PlacedPin> pins)
    {
        bool Spi(PlacedPin p) => p.RoleId.StartsWith(SpiRole, StringComparison.Ordinal);
        string Named(PlacedPin p) => PinClassifier.SpiSignal(PinNames.Plain(p.Pin.Name)).Port;
        var shared = pins.Where(p => Spi(p) && p.Pin.Group is not { Length: > 0 }).GroupBy(Named, StringComparer.Ordinal)
            .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.Ordinal);
        return [.. pins.Select(p => !Spi(p) ? p : p with
        {
            BusPort = p.Pin.Group is { Length: > 0 } group ? group.Trim().ToUpperInvariant() : shared.Contains(Named(p)) ? Named(p) : "",
        })];
    }

    /// <summary>
    /// Binds each group (the pins sharing a <c>group</c>) whose pins on one side of one part have
    /// different roles into a block, as a half-bridge phase (BST, GH, SH, GL): the block sits
    /// where its leading pin's role puts it (the highest zone, then the lowest rank), its pins
    /// together in index order (else role order) with no gaps between them, whatever their roles.
    /// Each role still sets its pin's side and electrical type. A pin placed by hand keeps its zone.
    /// </summary>
    internal static List<PlacedPin> Bind(List<PlacedPin> pins)
    {
        var result = new List<PlacedPin>(pins);
        var blocks = Enumerable.Range(0, pins.Count).Where(i => pins[i].Pin.Group is { Length: > 0 })
            .GroupBy(i => (Group: pins[i].Pin.Group!, pins[i].Side, pins[i].Part));
        foreach (var block in blocks)
        {
            if (block.Select(i => pins[i].SortRole.Id).Distinct(StringComparer.Ordinal).Count() < 2)
            {
                continue;
            }

            PlacedPin leader = block.Select(i => pins[i]).OrderBy(p => p.Zone).ThenBy(p => p.SortRole.Rank).First();
            foreach (int i in block)
            {
                result[i] = pins[i] with { Zone = pins[i].Pin.Placement?.Places != true ? leader.Zone : pins[i].Zone, BlockRole = leader.SortRole };
            }
        }

        return result;
    }

    /// <summary>
    /// The name as drawn: overbarred when active low, with alternate functions when the profile
    /// shows them. A name that already carries Altium overbar markers (a backslash after each
    /// barred character, as PA1/N\R\S\T\) is drawn as written: its markers say what is barred.
    /// </summary>
    internal static string DrawnName(PinDefinition pin, IReadOnlyCollection<string> allNames, SymbolStyle style)
    {
        bool marked = pin.Name.Contains('\\', StringComparison.Ordinal);
        bool activeLow = !marked && (pin.ActiveLow ?? PinNames.LooksActiveLow(pin.Name, allNames));
        string main = activeLow ? PinNames.Overbar(PinNames.WithoutMarker(pin.Name)) : pin.Name.Trim();
        if (style.AlternateFunctionsInName && pin.AlternateFunctions is { Count: > 0 } functions)
        {
            main += style.AlternateFunctionSeparator + string.Join(style.AlternateFunctionSeparator, functions.Select(f => f.Trim()));
        }

        return main;
    }

    /// <summary>
    /// Splits the pins into parts. Everything fits one part unless a side would carry more than
    /// <paramref name="maxPerSide"/> pins; then the system pins (power, ground, configuration,
    /// control, clocks, buses) stay on part 1 and I/O ports fill part 1's right side and further
    /// parts, right side first, keeping each port together where it fits. Pins given a part keep it.
    /// </summary>
    internal static List<List<PlacedPin>> Split(List<PlacedPin> pins, int maxPerSide, List<string> notes, IReadOnlyDictionary<int, int>? bankRows = null)
    {
        // A side's rows, counting the rows each bank's supplies take above it once drawn with their
        // outputs (their pins and the blank row under them), so a part holds whole banks with their
        // supplies (request 20261214-0030).
        int R(IEnumerable<PlacedPin> ps) => BankedRows(ps, bankRows);
        int Count(IEnumerable<PlacedPin> ps, SymbolSide side) => ps.Count(p => p.Side == side);
        bool fixedParts = pins.Any(p => p.Part is not null);
        if (!fixedParts && Count(pins, SymbolSide.Left) <= maxPerSide && Count(pins, SymbolSide.Right) <= maxPerSide)
        {
            return [pins];
        }

        var parts = new List<List<PlacedPin>>();
        List<PlacedPin> Part(int n)
        {
            while (parts.Count < n)
            {
                parts.Add([]);
            }

            return parts[n - 1];
        }

        foreach (PlacedPin p in pins.Where(p => p.Part is not null))
        {
            Part(p.Part!.Value).Add(p);
        }

        var free = pins.Where(p => p.Part is null).ToList();
        var system = free.Where(p => (p.Role.System && !p.JoinsPort) || p.Pin.Placement?.Places == true).ToList();
        var ports = free.Except(system).ToList();

        // System pins go a whole group at a time, as the layout draws them (a port, a named group,
        // one role's pins in a zone; pins of one name, one net, are one group). Before another
        // part is added, groups move from the taller side of part 1 to the shorter. Then each side
        // fills its parts: power and ground first so they stay on part 1, then the other groups in
        // side order, each on the first part with room for it, counting a gap row between groups.
        // A group taller than a part on its own is split, and noted.
        system = Balance(system, parts.Count > 0 ? parts[0] : [], maxPerSide, notes);

        // The sides a role spread over parts has to itself.
        var reserved = new HashSet<(int Part, SymbolSide Side)>();
        foreach (SymbolSide side in new[] { SymbolSide.Left, SymbolSide.Right })
        {
            // A role's groups go together (TI LMK03806: twelve clock outputs in pairs), on the
            // first part with room for them all. A role too tall for any one part starts on a part
            // of its own; spread evenly over as few sides as hold it, whole groups, each side its own
            // (TI LMK04828: 28 clock outputs in fours). Supplies start on part 1 and fill on: the main
            // supplies and grounds first, so they stay together, then the secondary ones (VCAP, VDDA,
            // VSSA, VDDIO), which move on first when part 1 is full (STM32F779: VSS had gone to part 2
            // while VCAP stayed; request 20261211-0710).
            var sets = Groups(system.Where(p => p.Side == side)).OrderBy(g => !g.Any(p => Supply(p) || p.JoinKey == ChipEnableKey) ? 2 : g.All(p => p.Role.Id is "power.in" or "ground" || p.JoinKey == ChipEnableKey) ? 0 : 1)
                .GroupBy(g => g[0].JoinKey == ChipEnableKey ? ChipEnableKey : g[0].SortRole.Id, StringComparer.Ordinal).Select(s => s.ToList()).ToList();
            foreach (List<List<PlacedPin>> set in sets)
            {
                var all = set.SelectMany(g => g).ToList();
                int start = 1;
                if (set.Count > 1)
                {
                    if (R(all) <= maxPerSide)
                    {
                        while (reserved.Contains((start, side)) || R(Part(start).Where(p => p.Side == side).Concat(all)) > maxPerSide)
                        {
                            start++;
                        }

                        Part(start).AddRange(all);
                        continue;
                    }

                    if (!all.Any(Supply) && Spread(set, maxPerSide, R) is { } pieces)
                    {
                        foreach (List<PlacedPin> piece in pieces)
                        {
                            while (Part(start).Any(p => p.Side == side))
                            {
                                start++;
                            }

                            Part(start).AddRange(piece);
                            reserved.Add((start, side));
                        }

                        notes.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: the {all.Count} {all[0].SortRole.Id} pins are more than one part holds, so they are spread over {pieces.Count} parts, whole groups"));
                        continue;
                    }

                    while (!all.Any(Supply) && Part(start).Any(p => p.Side == side))
                    {
                        start++;
                    }
                }

                int n = start;
                foreach (List<PlacedPin> group in set)
                {
                    if (set.Count == 1)
                    {
                        n = 1;
                    }

                    if (group.Count > maxPerSide)
                    {
                        while (Part(n).Any(p => p.Side == side))
                        {
                            n++;
                        }

                        int first = n;
                        foreach (List<PlacedPin> chunk in Chunks(group, maxPerSide))
                        {
                            Part(n++).AddRange(chunk);
                        }

                        n--;
                        notes.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: the {Label(group)} group's {group.Count} pins are more than the {maxPerSide} a side, so it is split over parts {first} to {n}"));
                        continue;
                    }

                    while (reserved.Contains((n, side)) || Rows(Part(n).Where(p => p.Side == side).Concat(group)) > maxPerSide)
                    {
                        n++;
                    }

                    Part(n).AddRange(group);
                }
            }
        }

        Part(1).AddRange(system.Where(p => p.Side is SymbolSide.Top or SymbolSide.Bottom));

        // Ports: whole groups, filling right then left of each part from part 1 on.
        var groups = ports.GroupBy(p => p.GroupKey)
            .OrderBy(g => g.First().BankLead is { } lead && g.Key.IndexOf(':') is int colon and > 0 ? $"{g.Key[..colon]}:{lead}" : g.Key, NaturalComparer.Instance).ThenBy(g => g.Key, NaturalComparer.Instance)
            .Select(g => g.OrderBy(p => p.Port?.Index ?? 0).ThenBy(p => p.Pin.Number, NaturalComparer.Instance).ToList()).ToList();
        int part = 1;
        SymbolSide fill = SymbolSide.Right;
        int Room(int n, SymbolSide side) => maxPerSide - Part(n).Count(p => p.Side == side) - (Part(n).Any(p => p.Side == side) ? 1 : 0);
        void MoveOn()
        {
            // The right side, then the left, then the next part's right side; part 1's left side
            // carries the system pins.
            (part, fill) = fill == SymbolSide.Right ? (part, SymbolSide.Left) : (part + 1, SymbolSide.Right);
            if (fill == SymbolSide.Left && part == 1)
            {
                (part, fill) = (2, SymbolSide.Right);
            }
        }

        // The groups of one role other than a port's (TI LMK03806: twelve clock outputs in pairs) go
        // on one side together where they fit one: the side moves on before the first of them if it
        // hasn't room for all. Too many for one part (TI LMK04828: 28 clock outputs in fours), they
        // are spread evenly, whole groups, over right sides of their own. A group with inputs or
        // outputs only goes on their side (inputs left, outputs right).
        string SetRole(List<PlacedPin> g) => g[0].Role.Id == PortRoleId ? "" : g[0].Role.Id;
        int RoomFor(int n, SymbolSide side, List<PlacedPin> g) =>
            reserved.Contains((n, side)) || (Needs(g) is SymbolSide need && need != side) ? 0 : Room(n, side);
        for (int k = 0; k < groups.Count; k++)
        {
            List<PlacedPin> group = groups[k];
            string role = SetRole(group);
            if (role.Length > 0 && (k == 0 || SetRole(groups[k - 1]) != role))
            {
                var set = groups.Skip(k).TakeWhile(g => SetRole(g) == role).ToList();
                var all = set.SelectMany(g => g).ToList();
                int total = all.Count;
                if (total > group.Count && R(all) <= maxPerSide)
                {
                    while (RoomFor(part, fill, all) < total)
                    {
                        MoveOn();
                    }
                }
                else if (set.Count > 1 && R(all) > maxPerSide && Needs(all) != SymbolSide.Left && Spread(set, maxPerSide, R) is { } pieces)
                {
                    int n = 2;
                    foreach (List<PlacedPin> piece in pieces)
                    {
                        while (Part(n).Any(p => p.Side == SymbolSide.Right))
                        {
                            n++;
                        }

                        Part(n).AddRange(piece.Select(p => p with { Side = SymbolSide.Right, Zone = SymbolZone.Middle }));
                        reserved.Add((n, SymbolSide.Right));
                    }

                    notes.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: the {total} {role} pins are more than one part holds, so they are spread over {pieces.Count} parts, whole groups"));
                    k += set.Count - 1;
                    continue;
                }
            }

            var rest = group;
            while (rest.Count > 0)
            {
                int room = RoomFor(part, fill, group);
                if (room < Math.Min(rest.Count, maxPerSide))
                {
                    MoveOn();
                    continue;
                }

                int take = Math.Min(room, rest.Count);
                Part(part).AddRange(rest.Take(take).Select(p => p with { Side = fill, Zone = SymbolZone.Middle }));
                rest = rest.Skip(take).ToList();
            }
        }

        parts.RemoveAll(p => p.Count == 0);

        return parts;
    }

    /// <summary>
    /// Tidies an automatic split by the parts' heights as laid out, which the pin counts only
    /// estimate: the device's control interface (buses, status and control pins) joins part 1
    /// where part 1 stays within the height, and a last part whose groups all fit the parts before
    /// it is folded into them (TI LMK05028: the mode pins alone on a third part). A group goes on
    /// its own side, or else, for a system group other than a supply, the other side. No side
    /// takes more than <paramref name="maxPerSide"/> pins. Pins given a part, and the sides of
    /// pinned pins, stay.
    /// A last part of one role that also has pins on an earlier part, a role spread over parts, stays.
    /// </summary>
    private static List<List<PlacedPin>> Consolidate(List<List<PlacedPin>> parts, Func<int, List<PlacedPin>, double> height, double maxHeight, int maxPerSide, List<string> notes)
    {
        bool Fits(int i, IEnumerable<PlacedPin> ps)
        {
            var pins = ps.ToList();
            return pins.Count(p => p.Side == SymbolSide.Left) <= maxPerSide && pins.Count(p => p.Side == SymbolSide.Right) <= maxPerSide
                && height(i, pins) <= maxHeight + 1e-6;
        }
        static bool Free(List<PlacedPin> unit) => unit.All(p => p.Part is null);
        static bool Control(List<PlacedPin> unit) => unit.All(p =>
            p.Role.Id.StartsWith("bus.", StringComparison.Ordinal) || p.Role.Id.StartsWith("status.", StringComparison.Ordinal) || p.Role.Id.StartsWith("control.", StringComparison.Ordinal));
        static SymbolSide Other(SymbolSide side) => side == SymbolSide.Left ? SymbolSide.Right : SymbolSide.Left;
        static string SideName(SymbolSide side) => side.ToString().ToLowerInvariant();

        // A part's groups, a side at a time, with those of one key joined: a bus with pins on both
        // sides moves whole.
        static List<List<PlacedPin>> Units(List<PlacedPin> part)
        {
            var units = new List<List<PlacedPin>>();
            foreach (List<PlacedPin> group in Groups(part.Where(p => p.Side == SymbolSide.Left)).Concat(Groups(part.Where(p => p.Side == SymbolSide.Right))))
            {
                List<PlacedPin>? same = units.Find(u => u[0].GroupKey == group[0].GroupKey);
                if (same is null)
                {
                    units.Add(group);
                }
                else
                {
                    same.AddRange(group);
                }
            }

            return units;
        }

        var result = parts.Select(p => p.ToList()).ToList();
        for (int i = 1; i < result.Count; i++)
        {
            foreach (List<PlacedPin> unit in Units(result[i]).Where(u => Free(u) && Control(u)))
            {
                if (Fits(0, result[0].Concat(unit)))
                {
                    var moving = unit.Select(p => p.Index).ToHashSet();
                    result[0].AddRange(unit);
                    result[i].RemoveAll(p => moving.Contains(p.Index));
                    notes.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: the {Label(unit)} pins go on part 1 with the device's other control pins"));
                }
            }
        }

        result.RemoveAll(p => p.Count == 0);
        while (result.Count > 1)
        {
            int last = result.Count - 1;
            List<List<PlacedPin>> units = Units(result[last]);
            if (units.Sum(u => u.Count) != result[last].Count || !units.All(Free)
                || (result[last].All(p => p.Role.Id == result[last][0].Role.Id) && result.Take(last).Any(part => part.Any(p => p.Role.Id == result[last][0].Role.Id))))
            {
                break;
            }

            var trial = result.Take(last).Select(p => p.ToList()).ToList();
            var moves = new List<string>();
            bool all = true;
            foreach (List<PlacedPin> unit in units)
            {
                bool done = false;
                foreach (bool flip in unit.All(p => !Supply(p) && !p.Pinned && p.Role.System && !p.JoinsPort && EitherSide(p)) ? new[] { false, true } : [false])
                {
                    for (int m = 0; m < last && !done; m++)
                    {
                        var moved = flip ? unit.Select(p => p with { Side = Other(p.Side) }).ToList() : unit;
                        if (Fits(m, trial[m].Concat(moved)))
                        {
                            trial[m].AddRange(moved);
                            moves.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: the {Label(unit)} pins go on part {m + 1}'s {SideName(moved[0].Side)} side rather than a part of their own"));
                            done = true;
                        }
                    }
                }

                if (!done)
                {
                    all = false;
                    break;
                }
            }

            if (!all)
            {
                break;
            }

            result = trial;
            notes.AddRange(moves);
        }

        return result;
    }

    /// <summary>
    /// Whether balancing may draw the pin on either side: an input reads on the left and an output
    /// (open collector and emitter too) on the right, so only a pin of neither direction
    /// (bidirectional, passive, power, high impedance) changes side (TI LMK04828: clock inputs had
    /// been moved to the output side).
    /// </summary>
    private static bool EitherSide(PlacedPin p) =>
        (p.Pin.Electrical ?? p.Role.Electrical) is not (PinElectrical.Input or PinElectrical.Output or PinElectrical.OpenCollector or PinElectrical.OpenEmitter);

    /// <summary>Whether the pin is a line transceiver's (RS-485, LVDS, RS-232, or CAN's CANH and CANL), which draws the part in channel rows.</summary>
    private static bool Transceiver(PlacedPin p) =>
        p.RoleId.StartsWith("bus.rs485", StringComparison.Ordinal) || p.RoleId.StartsWith("bus.lvds", StringComparison.Ordinal) || p.RoleId.StartsWith("bus.rs232", StringComparison.Ordinal) || p.RoleId is "bus.can.h" or "bus.can.l" or "bus.lin.lin";

    /// <summary>The share of a part's signal pins that must be line-bus pins for it to be drawn as a line transceiver.</summary>
    internal const double MinTransceiverShare = 1.0 / 3;

    /// <summary>
    /// The share of the signal pins (not supplies or grounds) that are line-bus pins: about half or
    /// more on a transceiver (CAN: TXD, RXD, CANH, CANL of six), a few percent on a microcontroller.
    /// </summary>
    private static double TransceiverShare(IReadOnlyList<PlacedPin> placed)
    {
        int signals = placed.Count(p => !Supply(p));
        return signals == 0 ? 0 : (double)placed.Count(p => !Supply(p) && (Transceiver(p) || TransceiverPin(p))) / signals;
    }

    /// <summary>Whether the pin is a line transceiver's logic or line pin, placed by its signal.</summary>
    private static bool TransceiverPin(PlacedPin p) => p.SideFixed
        && (p.RoleId.StartsWith("bus.can", StringComparison.Ordinal) || p.RoleId.StartsWith("bus.lin", StringComparison.Ordinal) || p.RoleId.StartsWith("bus.rs485", StringComparison.Ordinal) || p.RoleId.StartsWith("bus.lvds", StringComparison.Ordinal) || p.RoleId.StartsWith("bus.rs232", StringComparison.Ordinal));

    /// <summary>
    /// A line-bus pin's signal: the one its role names (bus.can.rx), else its name's (CAN TXD is
    /// tx), with the side it belongs to on a transceiver. Null when neither gives one.
    /// </summary>
    private static (string Signal, bool Logic, PinElectrical Electrical)? TransceiverSignal(string bus, string roleId, string name)
    {
        (string Signal, bool Logic, PinElectrical Electrical)? byName = PinClassifier.TransceiverSignal(bus, name);
        if (roleId.Split('.') is not [_, _, string named])
        {
            return byName;
        }

        // The role names the signal: its side and direction are those of the same signal by name.
        string[] probe = bus switch
        {
            "can" => ["TXD", "RXD", "CANH", "CANL"],
            "lin" => ["TXD", "RXD", "LIN", "INH", "WAKE"],
            "rs485" or "lvds" => ["RO", "RE", "DE", "DI", "A", "B", "Y", "Z"],
            "rs232" => ["T1IN", "R1OUT", "T1OUT", "R1IN"],
            _ => [],
        };
        return probe.Select(p => PinClassifier.TransceiverSignal(bus, p)).FirstOrDefault(x => x?.Signal == named);
    }

    /// <summary>
    /// The side a group's pins must take: left for inputs, right for outputs; null when they have
    /// no direction, or both.
    /// </summary>
    private static SymbolSide? Needs(List<PlacedPin> group)
    {
        var sides = group.Where(p => !EitherSide(p))
            .Select(p => (p.Pin.Electrical ?? p.Role.Electrical) == PinElectrical.Input ? SymbolSide.Left : SymbolSide.Right)
            .Distinct().ToList();
        return sides.Count == 1 ? sides[0] : null;
    }

    /// <summary>
    /// A role's groups too many for one part's side, spread evenly over as few sides as hold them:
    /// whole groups in order, each piece within <paramref name="maxPerSide"/> rows. Null when a
    /// group alone is too tall.
    /// </summary>
    private static List<List<PlacedPin>>? Spread(List<List<PlacedPin>> set, int maxPerSide, Func<IEnumerable<PlacedPin>, int> rows)
    {
        // A bank's groups, together in the order, go as one: a supply's outputs on one part (request
        // 20261213-1900). Where a bank alone is too tall for a side, its groups go singly.
        var units = new List<List<PlacedPin>>();
        foreach (List<PlacedPin> group in set)
        {
            if (units.Count > 0 && group[0].BankOf is int bank && units[^1][^1].BankOf == bank)
            {
                units[^1].AddRange(group);
            }
            else
            {
                units.Add([.. group]);
            }
        }

        return (units.Count < set.Count ? Pieces(units, maxPerSide, rows) : null) ?? Pieces(set, maxPerSide, rows);
    }

    private static List<List<PlacedPin>>? Pieces(List<List<PlacedPin>> set, int maxPerSide, Func<IEnumerable<PlacedPin>, int> rows)
    {
        int total = set.Sum(g => g.Count);
        for (int count = 2; count <= set.Count; count++)
        {
            int target = (total + count - 1) / count;
            var pieces = new List<List<PlacedPin>> { new() };
            foreach (List<PlacedPin> group in set)
            {
                if (pieces[^1].Count >= target && pieces.Count < count)
                {
                    pieces.Add([]);
                }

                pieces[^1].AddRange(group);
            }

            if (pieces.All(p => rows(p) <= maxPerSide))
            {
                return pieces;
            }
        }

        return null;
    }

    /// <summary>Whether the pin is a supply or a ground, which stays on part 1 where it can.</summary>
    private static bool Supply(PlacedPin p) => p.Role.Id.StartsWith("power.", StringComparison.Ordinal) || p.Role.Id.StartsWith("ground", StringComparison.Ordinal);

    /// <summary>The net a pin's name gives: pins of one name are one net, never split over parts.</summary>
    private static string Net(PlacedPin p) => PinNames.Plain(p.Pin.Name).ToUpperInvariant();

    /// <summary>
    /// The groups the layout draws with gaps between them (zone and <see cref="PlacedPin.GroupKey"/>),
    /// in side order, with the groups that share a pin name (one net) joined.
    /// </summary>
    internal static List<List<PlacedPin>> Groups(IEnumerable<PlacedPin> pins)
    {
        var groups = Order(pins).GroupBy(p => (p.Zone, p.GroupKey)).Select(g => g.ToList()).ToList();
        for (bool joined = true; joined;)
        {
            joined = false;
            for (int i = 0; i < groups.Count && !joined; i++)
            {
                var nets = groups[i].Select(Net).ToHashSet(StringComparer.Ordinal);
                int j = groups.FindIndex(i + 1, g => g.Any(p => nets.Contains(Net(p))));
                if (j > i)
                {
                    groups[i].AddRange(groups[j]);
                    groups.RemoveAt(j);
                    joined = true;
                }
            }
        }

        return groups;
    }

    /// <summary>The rows a side's pins take: one each, and a gap between groups.</summary>
    private static int Rows(IEnumerable<PlacedPin> pins)
    {
        var list = pins.ToList();
        return list.Count == 0 ? 0 : list.Count + Groups(list).Count - 1;
    }

    /// <summary>A side's rows with the rows its banks' supplies take above them once drawn with their outputs.</summary>
    private static int BankedRows(IEnumerable<PlacedPin> pins, IReadOnlyDictionary<int, int>? bankRows)
    {
        var list = pins.ToList();
        return Rows(list) + (bankRows is null ? 0 : list.Select(p => p.BankOf).OfType<int>().Distinct().Sum(b => bankRows.GetValueOrDefault(b)));
    }

    /// <summary>
    /// A side of a part given by hand whose output banks, with their supplies, are more than
    /// <paramref name="maxPerSide"/> rows: its banks are spread over parts inserted after it, whole
    /// banks in order, the first staying on the part (request 20261214-0030: SKY63104's outputs all
    /// placed on part 2 become parts 2 and 3). Unchanged where a bank alone is too tall.
    /// </summary>
    internal static List<List<PlacedPin>> SpreadPlacedBanks(List<List<PlacedPin>> parts, int maxPerSide, IReadOnlyDictionary<int, int> bankRows, List<string> notes)
    {
        if (bankRows.Count == 0)
        {
            return parts;
        }

        var result = parts.Select(p => p.ToList()).ToList();
        for (int i = 0; i < result.Count; i++)
        {
            foreach (SymbolSide side in new[] { SymbolSide.Left, SymbolSide.Right })
            {
                var banked = Order(result[i].Where(p => p.Side == side && p.BankOf is not null && p.Pin.Placement?.Part is not null)).ToList();
                if (banked.Count == 0 || BankedRows(result[i].Where(p => p.Side == side), bankRows) <= maxPerSide)
                {
                    continue;
                }

                var units = banked.GroupBy(p => p.BankOf).Select(g => g.ToList()).ToList();
                var others = result[i].Where(p => p.Side == side && !banked.Contains(p)).ToList();
                int room = maxPerSide - (others.Count > 0 ? Rows(others) + 1 : 0);
                if (units.Count < 2 || EvenPieces(units, room, maxPerSide, ps => BankedRows(ps, bankRows)) is not { } pieces)
                {
                    continue;
                }

                var moving = pieces.Skip(1).SelectMany(p => p).Select(p => p.Index).ToHashSet();
                result[i].RemoveAll(p => moving.Contains(p.Index));
                result.InsertRange(i + 1, pieces.Skip(1).Select(p => p.ToList()));
                notes.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: the output banks placed on part {i + 1} are more than it holds with their supplies, so they go on parts {i + 1} to {i + pieces.Count}, whole banks"));
            }
        }

        return result;
    }

    /// <summary>
    /// Units in order, cut into as few pieces as fit (the first within <paramref name="firstRoom"/> rows,
    /// the rest within <paramref name="room"/>), the cuts that make the tallest piece shortest, so
    /// the pieces are even (SKY63104: VDDO1 and VDDO2's banks, then VDDO3 and VDDO4's). Null when none fit.
    /// </summary>
    private static List<List<PlacedPin>>? EvenPieces(List<List<PlacedPin>> units, int firstRoom, int room, Func<IEnumerable<PlacedPin>, int> rows)
    {
        for (int count = 2; count <= units.Count; count++)
        {
            List<List<PlacedPin>>? best = null;
            int bestTallest = int.MaxValue;
            void Cut(int from, List<List<PlacedPin>> pieces)
            {
                if (pieces.Count == count - 1)
                {
                    var piece = units.Skip(from).SelectMany(u => u).ToList();
                    var all = pieces.Append(piece).ToList();
                    var heights = all.Select(p => rows(p)).ToList();
                    if (heights[0] <= firstRoom && heights.Skip(1).All(h => h <= room) && heights.Max() < bestTallest)
                    {
                        (best, bestTallest) = (all, heights.Max());
                    }

                    return;
                }

                for (int to = from + 1; to <= units.Count - (count - 1 - pieces.Count); to++)
                {
                    Cut(to, [.. pieces, units.Skip(from).Take(to - from).SelectMany(u => u).ToList()]);
                }
            }

            Cut(0, []);
            if (best is not null)
            {
                return best;
            }
        }

        return null;
    }

    /// <summary>A group too tall for a part, in pieces of at most <paramref name="size"/> pins, each net whole.</summary>
    private static IEnumerable<List<PlacedPin>> Chunks(List<PlacedPin> group, int size)
    {
        var chunk = new List<PlacedPin>();
        foreach (List<PlacedPin> net in group.GroupBy(Net, StringComparer.Ordinal).Select(g => g.ToList()))
        {
            if (chunk.Count > 0 && chunk.Count + net.Count > size)
            {
                yield return chunk;
                chunk = [];
            }

            chunk.AddRange(net);
        }

        if (chunk.Count > 0)
        {
            yield return chunk;
        }
    }

    /// <summary>A group's name in notes: its port or group, else its pins' names.</summary>
    private static string Label(List<PlacedPin> group)
    {
        PlacedPin first = group[0];
        if (first.Port is PortBit port)
        {
            return $"port {port.Group}";
        }

        if (first.Pin.Group is { Length: > 0 } name)
        {
            return name;
        }

        var names = group.Select(p => PinNames.Plain(p.Pin.Name)).Distinct(StringComparer.Ordinal).ToList();
        return names.Count <= 4 ? string.Join(", ", names) : $"{names[0]} to {names[^1]}";
    }

    /// <summary>
    /// One part's pins with whole groups moved from side to side (left and right) while that makes
    /// the body as laid out shorter, until it is within <paramref name="limit"/>: what a split
    /// would otherwise do with a second part (TI LMX2571: LE, CLK, DATA and MUXout fit beside the
    /// supplies). Only system groups move (controls, buses, clocks, status); I/O ports keep
    /// part 1's right side, as the split leaves them. Supplies, grounds and pins placed on a
    /// side by hand stay.
    /// </summary>
    private static List<PlacedPin> BalanceLaidOut(List<PlacedPin> pins, Func<List<PlacedPin>, double> height, double limit, List<string> notes)
    {
        var result = pins;
        double current = height(result);
        while (current > limit + 1e-6)
        {
            (List<PlacedPin> Pins, List<PlacedPin> Group, SymbolSide To, double Height)? best = null;
            foreach (SymbolSide from in new[] { SymbolSide.Left, SymbolSide.Right })
            {
                SymbolSide to = from == SymbolSide.Left ? SymbolSide.Right : SymbolSide.Left;
                foreach (List<PlacedPin> group in Groups(result.Where(p => p.Side == from)).Where(g => g.All(p => !Supply(p) && !p.Pinned && p.Role.System && !p.JoinsPort && EitherSide(p))))
                {
                    var moving = group.Select(p => p.Index).ToHashSet();
                    var moved = result.Select(p => moving.Contains(p.Index) ? p with { Side = to } : p).ToList();
                    double h = height(moved);
                    if (h < (best?.Height ?? current) - 1e-6)
                    {
                        best = (moved, group, to, h);
                    }
                }
            }

            if (best is not { } b)
            {
                break;
            }

            result = b.Pins;
            current = b.Height;
            notes.Add($"symbol: the {Label(b.Group)} pins are moved to the {b.To.ToString().ToLowerInvariant()} so that the symbol fits one part");
        }

        return result;
    }

    /// <summary>
    /// Moves whole groups of system pins from part 1's taller side to the shorter while that makes
    /// the taller side shorter, until both fit <paramref name="maxPerSide"/> rows: a symbol that
    /// fits one part balanced is not split. The moves stand only if part 1 then fits: a part is
    /// added anyway otherwise, and the groups keep the sides their roles give. Supplies, grounds
    /// and pinned pins (placed on a side by hand, an SPI peripheral's bus) stay.
    /// </summary>
    private static List<PlacedPin> Balance(List<PlacedPin> system, List<PlacedPin> fixedOnPart1, int maxPerSide, List<string> notes)
    {
        var moves = new List<string>();
        int Worst(List<PlacedPin> pins) => Math.Max(
            Rows(fixedOnPart1.Concat(pins).Where(p => p.Side == SymbolSide.Left)),
            Rows(fixedOnPart1.Concat(pins).Where(p => p.Side == SymbolSide.Right)));

        var result = system;
        for (int worst = Worst(result); worst > maxPerSide;)
        {
            SymbolSide tall = Rows(fixedOnPart1.Concat(result).Where(p => p.Side == SymbolSide.Left)) >= Rows(fixedOnPart1.Concat(result).Where(p => p.Side == SymbolSide.Right)) ? SymbolSide.Left : SymbolSide.Right;
            SymbolSide other = tall == SymbolSide.Left ? SymbolSide.Right : SymbolSide.Left;
            (List<PlacedPin> Pins, List<PlacedPin> Group, int Worst)? best = null;
            foreach (List<PlacedPin> group in Groups(result.Where(p => p.Side == tall)).Where(g => g.All(p => !Supply(p) && !p.Pinned && EitherSide(p))))
            {
                var moving = group.Select(p => p.Index).ToHashSet();
                var moved = result.Select(p => moving.Contains(p.Index) ? p with { Side = other } : p).ToList();
                int after = Worst(moved);
                if (after < (best?.Worst ?? worst))
                {
                    best = (moved, group, after);
                }
            }

            if (best is not { } b)
            {
                break;
            }

            result = b.Pins;
            worst = b.Worst;
            moves.Add($"symbol: the {Label(b.Group)} pins are moved to the {other.ToString().ToLowerInvariant()} to balance the sides");
        }

        if (Worst(result) > maxPerSide)
        {
            return system;
        }

        notes.AddRange(moves);
        return result;
    }

    /// <summary>
    /// The order of pins within a side: zone, then explicit order, role rank, port, group, bus
    /// order, bit and number. Port pins with another role sort with their port (<see cref="PlacedPin.JoinsPort"/>),
    /// so a port reads in bit order down its side: PA0, PA19 (SWDIO), PA20 (SWCLK), PA24.
    /// </summary>
    internal static IEnumerable<PlacedPin> Order(IEnumerable<PlacedPin> pins)
    {
        // Pins of one name stay together, at their name's first number: STM32U5 VDDSMPS (H1-H4) had
        // landed between the VDDCORE balls G7 and H6 (request 20261211-2215).
        List<PlacedPin> list = [.. pins];
        Dictionary<string, string> first = list.GroupBy(p => p.Pin.Name ?? "", StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(p => p.Pin.Number).Min(NaturalComparer.Instance)!, StringComparer.Ordinal);

        // Supplies and grounds sort by name: a family (VddRF1-VddRF5) together, its numbers in natural
        // order, the families at their first pin number (VddRF before VddIF; request 20261213-1800).
        Dictionary<string, string> family = list.Where(SupplyByName).GroupBy(p => Family(p.Pin.Name), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(p => p.Pin.Number).Min(NaturalComparer.Instance)!, StringComparer.Ordinal);
        string FirstNumber(PlacedPin p) => SupplyByName(p) ? family[Family(p.Pin.Name)] : first[p.Pin.Name ?? ""];
        return OutputSupplies.AboveBank(DischargeBesideOutput(SenseReturnBelow(GatesAroundSwitch(BootAboveSwitch(BootReturnFirst(Pairs(list
        .OrderBy(p => p.Zone)
        .ThenBy(p => p.Order ?? int.MaxValue)
        .ThenBy(p => p.SortRole.Rank)
        .ThenBy(p => p.Port is null ? "" : p.BankLead ?? p.Port.Value.Group, NaturalComparer.Instance)
        .ThenBy(p => p.Port is null ? "" : p.Port.Value.Group, NaturalComparer.Instance)
        .ThenBy(p => p.Port is null ? p.BankLead ?? p.Pin.Group ?? "" : "", NaturalComparer.Instance)
        .ThenBy(p => p.Port is null ? p.Pin.Group ?? "" : "", NaturalComparer.Instance)
        .ThenBy(p => p.JoinsPort || p.BlockRole is not null ? "" : p.BusPort, NaturalComparer.Instance)
        .ThenBy(p => p.JoinsPort || p.BlockRole is not null ? 0 : Roles.BusOrder(p.RoleId))
        // An indexed pin comes before its unindexed fellows (VBAT given index 1 heads the supplies;
        // request 20261222-0230 item 12).
        .ThenBy(p => p.Port?.Index ?? p.Pin.Index ?? int.MaxValue)
        .ThenBy(p => p.BlockRole is null ? 0 : p.Role.Rank)
        .ThenBy(FirstNumber, NaturalComparer.Instance)
        .ThenBy(p => SupplyByName(p) ? p.Pin.Name ?? "" : "", NaturalComparer.Instance)
        .ThenBy(p => p.Pin.Number, NaturalComparer.Instance)
        .ToList())))))));
    }

    /// <summary>
    /// Supply and ground pins, which sort by name within their role: inputs, core, reference,
    /// negative and decoupling supplies and grounds; not outputs, switch nodes, bootstraps,
    /// discharges or pumps, which follow their channel.
    /// </summary>
    private static bool SupplyByName(PlacedPin p) => p.Role.Id is "power.in" or "power.core" or "power.ref" or "power.ref.low" or "power.negative" or "power.decouple"
        || p.Role.Id.StartsWith("power.in.", StringComparison.Ordinal) || p.Role.Id == "ground" || p.Role.Id.StartsWith("ground.", StringComparison.Ordinal);

    /// <summary>A supply name's family: the name without its trailing number (VddRF3 is VddRF, VDD_1 is VDD_).</summary>
    private static string Family(string? name) => (name ?? "").TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');

    /// <summary>The group key of the whole-chip enables moved under the supplies: one group, a gap above it.</summary>
    private const string ChipEnableKey = "chip-enable";

    /// <summary>Whether the pin is an RS-485 transceiver's receiver or driver enable (RE, DE).</summary>
    private static bool Rs485Enable(PlacedPin p) => p.RoleId is "bus.rs485.re" or "bus.rs485.de";

    /// <summary>The names of pins that enable, sleep or shut down the whole chip, without an active-low N or B.</summary>
    private static readonly HashSet<string> s_chipEnables = new(StringComparer.Ordinal) { "EN", "ENABLE", "CE", "CHIPENABLE", "SHDN", "SHUTDOWN", "STB", "STBY", "STANDBY", "SLP", "SLEEP", "PD", "PWDN", "POWERDOWN" };

    /// <summary>
    /// Whether the pin enables, sleeps or shuts down the whole chip: a <c>control.enable.chip</c>, or a
    /// <c>control.enable</c> named EN, CE, SHDN, STB, SLP, SLEEP, PD or ENABLE (nSLEEP, STB_N, SHDN_N,
    /// ENB and PDN too). Not a numbered or function enable (EN1, ENOSC, DE).
    /// </summary>
    internal static bool ChipEnable(PlacedPin p)
    {
        if (p.RoleId == "control.enable.chip")
        {
            return true;
        }

        if (p.RoleId != "control.enable")
        {
            return false;
        }

        foreach (string alternative in PinNames.WithoutMarker(PinNames.Plain(p.Pin.Name)).ToUpperInvariant().Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            string n = alternative.Replace("_", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
            if (s_chipEnables.Contains(n) || (n.Length > 1 && n[0] == 'N' && s_chipEnables.Contains(n[1..])) || (n.Length > 1 && n[^1] is 'N' or 'B' && s_chipEnables.Contains(n[..^1])))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Puts each whole-chip enable first below the supplies on the left, one blank row under them and
    /// above everything else on that side, several together (requests 20261213-2000 and 2300). A pin
    /// placed by hand stays where it was put; on an RS-485 transceiver the enables join its RE and DE
    /// on top of the logic side instead (MAX13487's SHDN under RE).
    /// </summary>
    private static List<PlacedPin> ChipEnablesUnderSupplies(List<PlacedPin> placed, List<string> notes)
    {
        if (placed.Any(Rs485Enable))
        {
            return placed;
        }

        var supplies = placed.Where(p => p.Side == SymbolSide.Left && p.Zone == SymbolZone.Upper && Supply(p) && !p.Pin.Hidden).ToList();
        if (supplies.Count == 0)
        {
            return placed;
        }

        PlacedPin last = Order(supplies).Last();
        var moving = placed.Where(p => ChipEnable(p) && p.Control is null && p.Pin.Placement?.Places != true && !p.Pin.Hidden && (p.Part is null || p.Part == last.Part)).Select(p => p.Index).ToHashSet();
        foreach (PlacedPin p in placed.Where(p => moving.Contains(p.Index)))
        {
            notes.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: pin {p.Pin.Number} {p.Pin.Name} enables the whole chip, so it goes first below the supplies"));
        }

        return [.. placed.Select(p => moving.Contains(p.Index) ? p with { Side = SymbolSide.Left, Zone = last.Zone, Part = p.Part ?? last.Part, JoinKey = ChipEnableKey } : p)];
    }

    private const string GateRole = "power.gate", LowGateRole = "power.gate.low", SenseRole = "power.sense", OutputSenseRole = "feedback.sense", FeedbackRole = "feedback";

    private const string BootRole = "power.boot", SwitchRole = "power.switch", DischargeRole = "power.discharge", OutputRole = "power.out", SpiRole = "bus.spi", PortRoleId = "io.port";

    /// <summary>
    /// Puts each quick-output-discharge pin (QOD) directly below the output of its channel that it
    /// discharges (after the last pin of that output), so the resistor between them is a short
    /// connection, as the library owner draws a load switch. A pin placed or ordered by hand stays
    /// where it was put.
    /// </summary>
    internal static List<PlacedPin> DischargeBesideOutput(List<PlacedPin> ordered)
    {
        var result = new List<PlacedPin>(ordered);
        foreach (PlacedPin qod in ordered.Where(p => p.Role.Id == DischargeRole && p.Movable))
        {
            PlacedPin? output = result.LastOrDefault(o => o.Role.Id == OutputRole && o.Side == qod.Side && o.Zone == qod.Zone && o.Part == qod.Part && Channel(o) == Channel(qod));
            if (output is null)
            {
                continue;
            }

            result.Remove(qod);
            result.Insert(result.IndexOf(output) + 1, qod);
        }

        return result;
    }

    /// <summary>
    /// Puts a channel's bootstrap-return switch node (PHASE, BOOT_RTN, BST_RTN) ahead of its other
    /// switch-node pins (SW, LX), so it sits directly below the bootstrap pin with the switch node
    /// below it: BOOT, PHASE, two rows, SW (request 20261214-1310, SiC461 #1436). Only a channel with
    /// switch-node pins of two names moves; a pin placed or ordered by hand stays where it was put.
    /// </summary>
    internal static List<PlacedPin> BootReturnFirst(List<PlacedPin> ordered)
    {
        var result = new List<PlacedPin>(ordered);
        foreach (IGrouping<(SymbolSide, SymbolZone, int?, string), PlacedPin> node in ordered.Where(p => p.Role.Id == SwitchRole && p.Movable).GroupBy(p => (p.Side, p.Zone, p.Part, Channel(p))))
        {
            var returns = node.Where(BootReturn).ToList();
            if (returns.Count == 0 || returns.Count == node.Count())
            {
                continue;
            }

            int at = result.IndexOf(node.First());
            foreach (PlacedPin p in returns)
            {
                result.Remove(p);
            }

            result.InsertRange(at, returns);
        }

        return result;
    }

    /// <summary>Whether a switch-node pin is the bootstrap return: PHASE, BOOT_RTN, BST_RTN, or described as the bootstrap return.</summary>
    private static bool BootReturn(PlacedPin p)
    {
        string name = p.Pin.Name.Trim().ToUpperInvariant().TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        return name == "PHASE" || s_bootReturn.IsMatch(name)
            || p.Pin.Description?.Contains("bootstrap return", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static readonly System.Text.RegularExpressions.Regex s_bootReturn = new(@"^(BOOT|BST|CB)[_-]?(RTN|RET|RETURN)$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>
    /// Puts each bootstrap pin (BOOT, BST, VBST) directly above the switch node of its channel
    /// (SW, LX, PH; BOOT1 above SW1), so the bootstrap capacitor sits straight across the two pins,
    /// as a buck regulator is drawn. A pin placed or ordered by hand stays where it was put.
    /// </summary>
    internal static List<PlacedPin> BootAboveSwitch(List<PlacedPin> ordered)
    {
        var result = new List<PlacedPin>(ordered);
        var boots = ordered.Where(p => p.Role.Id == BootRole && p.Movable).ToList();
        foreach (PlacedPin sw in ordered.Where(p => p.Role.Id == SwitchRole && p.Movable))
        {
            PlacedPin? boot = boots.FirstOrDefault(b => b.Side == sw.Side && b.Zone == sw.Zone && b.Part == sw.Part && Channel(b) == Channel(sw));
            if (boot is null)
            {
                continue;
            }

            boots.Remove(boot);
            result.Remove(boot);
            result.Insert(result.IndexOf(sw), boot);
        }

        return result;
    }

    /// <summary>
    /// A switching controller's power stage, drawn as its FETs are (request 20261214-0600): each high-side
    /// gate drive (HO, HDRV) directly above the switch node of its channel, below its bootstrap pin,
    /// and each low-side drive (LO, LDRV) directly below it: BOOT, HO, SW, LO. A drive with no switch
    /// node (PGATE, DR, OUT) keeps its place at the top of the group. A pin placed or ordered by hand
    /// stays where it was put.
    /// </summary>
    internal static List<PlacedPin> GatesAroundSwitch(List<PlacedPin> ordered)
    {
        var result = new List<PlacedPin>(ordered);
        var highs = ordered.Where(p => p.Role.Id == GateRole && p.Movable).ToList();
        var lows = ordered.Where(p => p.Role.Id == LowGateRole && p.Movable).ToList();
        foreach (IGrouping<(SymbolSide, SymbolZone, int?, string), PlacedPin> node in ordered.Where(p => p.Role.Id == SwitchRole && p.Movable).GroupBy(p => (p.Side, p.Zone, p.Part, Channel(p))))
        {
            PlacedPin first = node.First();
            bool Beside(PlacedPin g) => g.Side == first.Side && g.Zone == first.Zone && g.Part == first.Part && Channel(g) == Channel(first);
            if (highs.FirstOrDefault(Beside) is PlacedPin high)
            {
                highs.Remove(high);
                result.Remove(high);
                result.Insert(result.IndexOf(first), high);
            }

            if (lows.FirstOrDefault(Beside) is PlacedPin low)
            {
                lows.Remove(low);
                result.Remove(low);
                result.Insert(result.IndexOf(node.Last()) + 1, low);
            }
        }

        return result;
    }

    /// <summary>
    /// Puts a current-sense ground return (CSG) directly below the sense pin it returns (CS), as a
    /// controller's sense resistor is drawn (request 20261214-0600). A pin placed or ordered by hand
    /// stays where it was put.
    /// </summary>
    internal static List<PlacedPin> SenseReturnBelow(List<PlacedPin> ordered)
    {
        var result = new List<PlacedPin>(ordered);
        foreach (PlacedPin ret in ordered.Where(p => p.Role.Id == SenseRole && p.Movable && p.Pin.Name.Trim().Length > 1 && p.Pin.Name.Trim().EndsWith('G')))
        {
            string sense = ret.Pin.Name.Trim()[..^1];
            PlacedPin? of = result.FirstOrDefault(p => p.Role.Id == SenseRole && p.Side == ret.Side && p.Zone == ret.Zone && p.Part == ret.Part && string.Equals(p.Pin.Name.Trim(), sense, StringComparison.OrdinalIgnoreCase));
            if (of is null)
            {
                continue;
            }

            result.Remove(ret);
            result.Insert(result.IndexOf(of) + 1, ret);
        }

        return result;
    }

    /// <summary>The roles of a switching controller's power stage, drawn together and followed by the switch-node gap.</summary>
    private static bool Stage(PlacedPin p) => p.Role.Id is SwitchRole or GateRole or LowGateRole or SenseRole;

    /// <summary>The suffixes that mark the two halves of a differential pair, positive first.</summary>
    private static readonly (string Positive, string Negative)[] s_pairSuffixes = [("_P", "_N"), ("+", "-"), ("DP", "DM"), ("P", "N")];

    /// <summary>
    /// Keeps differential pairs together, positive then negative (TX_P before TX_N, D+ before
    /// D-): where both halves of a pair have the same role and zone, the second is moved to follow
    /// the first.
    /// </summary>
    internal static List<PlacedPin> Pairs(List<PlacedPin> ordered)
    {
        var byName = ordered.GroupBy(p => Key(p), StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        static string Key(PlacedPin p) => p.Pin.Name.Trim().ToUpperInvariant();
        List<PlacedPin>? Partner(PlacedPin p, out bool positive)
        {
            string n = Key(p);
            foreach ((string pos, string neg) in s_pairSuffixes)
            {
                if (n.Length > pos.Length && n.EndsWith(pos, StringComparison.Ordinal) && byName.TryGetValue(n[..^pos.Length] + neg, out List<PlacedPin>? other))
                {
                    positive = true;
                    return other;
                }

                if (n.Length > neg.Length && n.EndsWith(neg, StringComparison.Ordinal) && byName.TryGetValue(n[..^neg.Length] + pos, out other))
                {
                    positive = false;
                    return other;
                }
            }

            positive = false;
            return null;
        }

        var result = new List<PlacedPin>(ordered.Count);
        var placed = new HashSet<PlacedPin>(ReferenceEqualityComparer.Instance);
        bool Fellow(PlacedPin p, PlacedPin o) => !placed.Contains(o) && o.Role == p.Role && o.Zone == p.Zone && (p.BlockRole is null && o.BlockRole is null || p.SameBlock(o));
        foreach (PlacedPin p in ordered)
        {
            if (placed.Contains(p))
            {
                continue;
            }

            // A pair's halves may each be repeated (a current sensor's IP+, IP-, IP+, IP-; request
            // 20261221-1830 item 1): every pin of the positive name, then every pin of the
            // negative, so the repeats are not interleaved.
            if (Partner(p, out bool positive) is { } others && others.Where(o => Fellow(p, o)).ToList() is { Count: > 0 } partners)
            {
                List<PlacedPin> mine = [.. byName[Key(p)].Where(o => ReferenceEquals(o, p) || Fellow(p, o))];
                foreach (PlacedPin q in positive ? mine.Concat(partners) : partners.Concat(mine))
                {
                    result.Add(q);
                    placed.Add(q);
                }

                continue;
            }

            result.Add(p);
            placed.Add(p);
        }

        return result;
    }

    /// <summary>
    /// Whether two gate-drive pins are one drive's split source and sink outputs (OUTH/OUTL,
    /// OUT1H/OUT1L, OUTPH/OUTNL, GATE_H/GATE_L), or are described as its source and sink. They stay
    /// together like a sense pair (request 20261214-1110).
    /// </summary>
    public static bool SplitDrive(PinDefinition a, PinDefinition b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        static bool Says(PinDefinition p, string word) => p.Description?.Contains(word, StringComparison.OrdinalIgnoreCase) == true;
        if ((Says(a, "source") && Says(b, "sink")) || (Says(a, "sink") && Says(b, "source")))
        {
            return true;
        }

        static (string Stem, char End)? Split(string name)
        {
            string n = name.Trim().ToUpperInvariant();
            return n.Length < 2 || n[^1] is not ('H' or 'L') ? null : (n[..^1].TrimEnd('_', '-'), n[^1]);
        }

        // OUTPH/OUTNL: the P and N say the same as the H and L.
        static string Plain(string stem, char end) =>
            stem.Length > 1 && stem[^1] == (end == 'H' ? 'P' : 'N') ? stem[..^1] : stem;

        return Split(a.Name) is { } x && Split(b.Name) is { } y && x.End != y.End && x.Stem.Length > 0
            && (x.Stem == y.Stem || Plain(x.Stem, x.End) == Plain(y.Stem, y.End));
    }

    /// <summary>A side's slots from the top: pins, with null for a gap. Returns the top block and the bottom (lower zone) block.</summary>
    internal static (List<PlacedPin?> Top, List<PlacedPin?> Bottom) Column(IEnumerable<PlacedPin> pins, int gap, int bootGap = 0, int switchGap = 0)
    {
        var ordered = Order(pins).ToList();

        // The channels with a gate drive: a controller's synchronous stage rather than an
        // integrated regulator's BOOT and SW (request 20261214-1200).
        var gated = ordered.Where(p => p.Role.Id is GateRole or LowGateRole).Select(Channel).ToHashSet(StringComparer.Ordinal);

        // A bootstrap pin and its switch node are drawn apart (bootGap) so the bootstrap capacitor
        // fits across them, and the switch node clears the next pin (switchGap) for the inductor
        // and the parts that join there.
        int Gap(PlacedPin previous, PlacedPin p)
        {
            bool sameStage = Channel(previous) == Channel(p) || Channel(previous).Length == 0 || Channel(p).Length == 0;
            bool together = previous.SameBlock(p) || sameStage;

            // The owner's rules (request 20261214-1200): a controller's synchronous stage leaves two
            // rows between each of BOOT, HO, SW and LO (TPS40305: "BOOT/HDRV/SW/LDRV need 2 grid gap
            // between each of them"); an integrated regulator keeps BOOT, a row, SW. Two switch-node
            // pins of different names (SiC461 PHASE and SW) stand two rows apart, the pins of each
            // name together.
            static bool Power(PlacedPin x) => x.Role.Id is BootRole or GateRole or LowGateRole or SwitchRole;
            if (together && Power(previous) && Power(p))
            {
                if (previous.Role.Id == SwitchRole && p.Role.Id == SwitchRole)
                {
                    if (!string.Equals(previous.Pin.Name.Trim(), p.Pin.Name.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        return switchGap;
                    }
                }
                else if (gated.Contains(Channel(previous)) || gated.Contains(Channel(p)))
                {
                    return previous.Role.Id == GateRole && p.Role.Id == GateRole && SplitDrive(previous.Pin, p.Pin) ? 0 : switchGap;
                }
            }

            // A block's pins (a phase: BST, GH, SH, GL) sit together; a bootstrap pin directly
            // above its switch node still leaves room for the capacitor.
            if (previous.SameBlock(p))
            {
                return previous.Role.Id == BootRole && p.Role.Id == SwitchRole ? bootGap : 0;
            }

            int between = previous.Zone != p.Zone || previous.GroupKey != p.GroupKey ? gap : 0;
            if (previous.Role.Id == BootRole && p.Role.Id == SwitchRole && Channel(previous) == Channel(p))
            {
                return bootGap;
            }

            // An output sense (feedback.sense) stands one row below the switch node or output, and
            // feedback two rows below it (request 20261214-1200: BD95841 "VOUT can have a single grid
            // gap between SW, and FB needs a two grid gap between VOUT and FB"). A remote-sense pair
            // stays together.
            if (p.Role.Id == OutputSenseRole && previous.Role.Id != OutputSenseRole)
            {
                return Math.Max(between, gap);
            }

            if (previous.Role.Id == OutputSenseRole && p.Role.Id == FeedbackRole)
            {
                return Math.Max(between, switchGap);
            }

            // A controller's power stage (BOOT, HO, SW, LO, then its sense pins) is drawn as one
            // stage, and the switch-node gap follows its last pin (request 20261214-0600). A plain
            // regulator's switch node is a stage of one, as before.
            // A pin of no channel (a single CS) belongs to whichever stage it follows.
            // The owner's rules (request 20261214-1100): two rows between a gate drive or switch node
            // and the sense pins below it, and between two separate gate drives; a sense pair stays
            // together.
            bool drive = previous.Role.Id is GateRole or LowGateRole or SwitchRole;
            if (sameStage && ((drive && p.Role.Id == SenseRole) || (previous.Role.Id == GateRole && p.Role.Id == GateRole && !SplitDrive(previous.Pin, p.Pin))))
            {
                return Math.Max(between, switchGap);
            }

            if ((Stage(previous) || previous.Role.Id == BootRole) && Stage(p) && sameStage && !(previous.Role.Id == SwitchRole && p.Role.Id == SwitchRole))
            {
                return 0;
            }

            if (Stage(previous) && Stage(p) && !sameStage && !(previous.Role.Id == SwitchRole && p.Role.Id == SwitchRole))
            {
                return Math.Max(between, switchGap);
            }

            // The sense pins already stand clear of the switch node, so feedback follows them at the
            // ordinary gap (LT1618: ISP, ISN, a row, FB).
            return Stage(previous) && !Stage(p) && previous.Role.Id != SenseRole ? Math.Max(between, switchGap) : between;
        }

        List<PlacedPin?> Block(IEnumerable<PlacedPin> ps)
        {
            var slots = new List<PlacedPin?>();
            PlacedPin? previous = null;
            foreach (PlacedPin p in ps)
            {
                if (previous is not null)
                {
                    slots.AddRange(Enumerable.Repeat<PlacedPin?>(null, p.Pin.Placement?.GapBefore ?? Gap(previous, p)));
                }
                else if (p.Pin.Placement?.GapBefore is int top)
                {
                    // The first pin starts that many rows lower: a system-side pin level with its
                    // connector-side partner (request 20261222-0100 item 4).
                    slots.AddRange(Enumerable.Repeat<PlacedPin?>(null, top));
                }

                slots.Add(p);
                previous = p;
            }

            return slots;
        }

        return (Block(ordered.Where(p => p.Zone != SymbolZone.Lower)), Block(ordered.Where(p => p.Zone == SymbolZone.Lower)));
    }

    /// <summary>
    /// The logic layout's columns (v2 draws multi-gate logic this way, e.g. MC74HC125): supplies
    /// at the top, then each channel on its own rows, its inputs on the left level with its
    /// outputs on the right, channels separated by a gap; grounds at the bottom as usual. A pin's
    /// channel is its group, or else the number in its name (1A, A1 and 1Y are channel 1).
    /// </summary>
    internal static Dictionary<SymbolSide, (List<PlacedPin?> Top, List<PlacedPin?> Bottom)> ChannelColumns(List<PlacedPin> pins, int gap)
    {
        // A gate's inputs read by name, A above B, whatever their pin numbers (TI RSE0008A's
        // SN74AUP2G08 has 1B before 1A; request 20261221-2100): the digital inputs without a
        // placement order take their own places in name order. placement.order still wins.
        static List<PlacedPin> ByName(List<PlacedPin> side)
        {
            static bool Input(PlacedPin p) => p.Role.Id == "signal.in" && p.Order is null;
            List<int> at = [.. Enumerable.Range(0, side.Count).Where(i => Input(side[i]))];
            List<PlacedPin> named = [.. at.Select(i => side[i]).OrderBy(p => PinNames.Plain(p.Pin.Name), NaturalComparer.Instance)];
            for (int k = 0; k < at.Count; k++)
            {
                side[at[k]] = named[k];
            }

            return side;
        }

        // A block's outputs in name order too, each true output above its inverted one (Q, Q-bar), so
        // that each stands level with its input (under symbol.controlPins only: request 20261223-0905).
        static List<PlacedPin> OutputsByName(List<PlacedPin> side)
        {
            static bool Output(PlacedPin p) => p.Role.Id == "signal.out" && p.Order is null;
            List<int> at = [.. Enumerable.Range(0, side.Count).Where(i => Output(side[i]))];
            List<PlacedPin> named = [.. at.Select(i => side[i]).OrderBy(p => PinNames.Plain(p.Pin.Name), NaturalComparer.Instance).ThenBy(p => p.DrawnName.Contains('\\', StringComparison.Ordinal) ? 1 : 0)];
            for (int k = 0; k < at.Count; k++)
            {
                side[at[k]] = named[k];
            }

            return side;
        }

        // A flip-flop's data (D, or J and K) and its one output, true and inverted (Q and Q-bar, QN or
        // nQ). Its outputs start at the top, level with its first control pin, as the approved symbols
        // draw them (SN74HC74); a register's stand level with their inputs.
        static bool OneBit(List<PlacedPin> block)
        {
            List<PlacedPin> outputs = [.. block.Where(p => p.Side == SymbolSide.Right)];
            if (outputs.Any(p => p.Role.Id != "signal.out") || block.Count(p => p.Role.Id == "signal.in") > 2)
            {
                return false;
            }

            string[] names = [.. outputs.Select(p => PinNames.Plain(p.Pin.Name).ToUpperInvariant()).OrderBy(n => n.Length)];
            return names is [_] || (names is [string q, string inverted] && (inverted == q || inverted == q + "N" || inverted == q + "B" || inverted == "N" + q));
        }

        var left = new List<PlacedPin?>();
        var right = new List<PlacedPin?>();

        // The control pins symbol.controlPins puts in order (request 20261223-0905), and the blank
        // rows above the next block, which that list can close.
        List<PlacedPin> controls = [.. pins.Where(p => p.Control is not null && p.Side == SymbolSide.Left)];
        int above = gap;
        int? head = null; // the row of the first control pin above the next block
        void Level()
        {
            while (left.Count < right.Count)
            {
                left.Add(null);
            }

            while (right.Count < left.Count)
            {
                right.Add(null);
            }
        }

        // top: the row of the control pins heading this block alone, where a flip-flop's Q stands.
        void Block(IEnumerable<PlacedPin> block, int? top = null)
        {
            var b = block.ToList();
            if (b.Count == 0)
            {
                return;
            }

            Level();
            if (left.Count > 0)
            {
                left.AddRange(Enumerable.Repeat<PlacedPin?>(null, above));
                right.AddRange(Enumerable.Repeat<PlacedPin?>(null, above));
            }

            above = gap;
            if (top is int first && OneBit(b))
            {
                right.RemoveRange(first, right.Count - first);
            }

            static string Signal(PlacedPin p) => TransceiverPin(p) && p.RoleId.Split('.') is [_, _, string s] ? s : "";

            // A transceiver's own pins, its pair: not a LIN transceiver's INH and WAKE, which follow
            // a gap like the side's other pins (request 20261213-2000).
            static bool Own(PlacedPin p) => TransceiverPin(p) && Signal(p) is not ("inh" or "wake");
            void Gap(List<PlacedPin?> side) => side.AddRange(Enumerable.Repeat<PlacedPin?>(null, gap));

            // A channel's enables (RE, DE) go on top of its logic side, a gap below them, then its data
            // pins: an LVDS channel's (request 20261213-2000) and an RS-485 transceiver's, RE above DE
            // (request 20261213-2300). An RS-485 transceiver's whole-chip enable joins them (MAX13487:
            // SHDN under RE). A pin placed by hand stays in the flow.
            static bool Enable(PlacedPin p) => p.Side == SymbolSide.Left && TransceiverPin(p) && p.Pin.Placement?.Places != true
                && (p.RoleId.StartsWith("bus.rs485", StringComparison.Ordinal) || p.RoleId.StartsWith("bus.lvds", StringComparison.Ordinal)) && Signal(p) is "re" or "de";
            var enables = Order(b.Where(Enable)).ToList();
            if (enables.Any(p => p.RoleId.StartsWith("bus.rs485", StringComparison.Ordinal)))
            {
                enables.AddRange(Order(b.Where(p => p.Side == SymbolSide.Left && p.Pin.Placement?.Places != true && ChipEnable(p))));
            }

            bool lvds = enables.Any(p => p.RoleId.StartsWith("bus.lvds", StringComparison.Ordinal));
            if (enables.Count > 0)
            {
                var moved = enables.Select(p => p.Index).ToHashSet();
                b = [.. b.Where(p => !moved.Contains(p.Index))];
                Level();
                left.AddRange(enables);
                Gap(left);
                Level();
            }

            // A full-duplex channel (LVDS, RS-422: Y and Z driven, A and B received): the driver's
            // input level with the pair it drives (D with Y, Z below), the receiver's output with
            // the pair it receives (R with A, B below). Below enables the data pins go together:
            // an LVDS channel's D and R level with Y and Z, A and B below; an RS-485 transceiver's
            // RO and DI level with A and B, Y and Z below. The channel's other pins follow.
            bool data = false, line = false;
            if (b.Any(p => p.Side == SymbolSide.Right && Signal(p) is "y" or "z"))
            {
                var used = new HashSet<int>();
                (string[] Logic, string[] Line)[] rows = enables.Count == 0 ? [(["di"], ["y", "z"]), (["ro"], ["a", "b"])]
                    : lvds ? [(["di", "ro"], ["y", "z", "a", "b"])]
                    : [(["ro", "di"], ["a", "b", "y", "z"])];
                foreach ((string[] logic, string[] lines) in rows)
                {
                    var l = Order(b.Where(p => p.Side == SymbolSide.Left && logic.Contains(Signal(p)))).OrderBy(p => Array.IndexOf(logic, Signal(p))).ToList();
                    var r = Order(b.Where(p => p.Side == SymbolSide.Right && lines.Contains(Signal(p)))).OrderBy(p => Array.IndexOf(lines, Signal(p))).ToList();
                    if (l.Count + r.Count > 0)
                    {
                        Level();
                        left.AddRange(l);
                        right.AddRange(r);
                        used.UnionWith(l.Concat(r).Select(p => p.Index));
                        data |= l.Count > 0;
                        line |= r.Count > 0;
                    }
                }

                Level();
                b = [.. b.Where(p => !used.Contains(p.Index))];
            }

            // A transceiver's own pins lead, so its logic and line pins pair row for row (TXD with
            // CANH, RXD with CANL; request 0230). The side's other pins follow a gap: VREF and SPLIT
            // below CANH and CANL, WAKE below TXD and RXD (request 20261213-2000). Whole-chip enables
            // moved under the supplies follow them after a gap (request 20261213-2300).
            var leftPins = ByName(Order(b.Where(p => p.Side == SymbolSide.Left)).OrderBy(p => Own(p) ? 0 : p.JoinKey == ChipEnableKey ? 2 : 1).ToList());
            int own = leftPins.Count(Own), chips = leftPins.Count(p => p.JoinKey == ChipEnableKey);
            left.AddRange(leftPins.Take(own));
            bool before = data || own > 0;
            foreach (List<PlacedPin> rest in new[] { leftPins.Skip(own).SkipLast(chips).ToList(), leftPins.TakeLast(chips).ToList() }.Where(r => r.Count > 0))
            {
                if (before)
                {
                    Gap(left);
                }

                left.AddRange(rest);
                before = true;
            }

            var rightPins = Order(b.Where(p => p.Side == SymbolSide.Right)).OrderBy(p => Own(p) ? 0 : 1).ToList();
            if (controls.Count > 0)
            {
                rightPins = OutputsByName(rightPins);
            }

            int ownRight = rightPins.Count(Own);
            right.AddRange(rightPins.Take(ownRight));
            if (rightPins.Count > ownRight)
            {
                if (line || ownRight > 0)
                {
                    Gap(right);
                }

                right.AddRange(rightPins.Skip(ownRight));
            }
        }

        // Control pins in their list's order, with its blank rows; the next block follows them at once,
        // or after the blank rows that end the list.
        void Controls(IEnumerable<PlacedPin> block)
        {
            var b = block.OrderBy(p => p.Control!.At).ThenBy(p => PinNames.Plain(p.Pin.Name), NaturalComparer.Instance).ThenBy(p => p.Pin.Number, NaturalComparer.Instance).ToList();
            if (b.Count == 0)
            {
                return;
            }

            Level();
            if (left.Count > 0)
            {
                left.AddRange(Enumerable.Repeat<PlacedPin?>(null, above));
            }

            head = left.Count;
            for (int i = 0; i < b.Count; i++)
            {
                left.AddRange(Enumerable.Repeat<PlacedPin?>(null, i == 0 ? 0 : b[i - 1].Control!.RowsTo(b[i].Control)));
                left.Add(b[i]);
            }

            above = b[^1].Control!.RowsTo(null);
        }

        var sides = pins.Where(p => p.Side is SymbolSide.Left or SymbolSide.Right && !controls.Contains(p)).ToList();
        Block(sides.Where(p => p.Zone == SymbolZone.Upper));
        var middle = sides.Where(p => p.Zone == SymbolZone.Middle).ToList();
        List<IGrouping<string, PlacedPin>> channels = [.. middle.GroupBy(Channel).OrderBy(g => g.Key, NaturalComparer.Instance)];

        // An entry that every channel has a pin of (1CLK and 2CLK on a dual flip-flop) heads each
        // channel's rows; any other (an octal register's CLK, or its OE1 and OE2) heads them all.
        var numbered = channels.Select(c => c.Key).Where(k => k.Length > 0).ToHashSet(StringComparer.Ordinal);
        var own = controls.GroupBy(p => p.Control!.At).Where(e => numbered.Count > 0 && numbered.IsSubsetOf(e.Select(Channel))).SelectMany(e => e).ToHashSet();
        bool shared = false, single = false, alone = numbered.Count == 1 || (numbered.Count == 0 && channels.Count == 1);
        foreach (IGrouping<string, PlacedPin> channel in channels)
        {
            if (!shared && (channel.Key.Length > 0 || numbered.Count == 0))
            {
                Controls(controls.Where(p => !own.Contains(p)));
                shared = true;
            }

            // Channels of one row each (an octal register's bits) stand together under the controls.
            var heads = own.Where(p => Channel(p) == channel.Key).ToList();
            bool row = controls.Count > 0 && heads.Count == 0 && channel.Count(p => p.Side == SymbolSide.Left) <= 1 && channel.Count(p => p.Side == SymbolSide.Right) <= 1;
            above = row && single ? 0 : above;
            single = row;
            int? start = alone && (channel.Key.Length > 0 || numbered.Count == 0) ? head : null;
            head = null;
            Controls(heads);
            Block(channel, start ?? head);
            head = null;
        }

        if (!shared)
        {
            Controls(controls);
        }

        return new()
        {
            [SymbolSide.Left] = (OpenGaps(left), Column(sides.Where(p => p.Side == SymbolSide.Left && p.Zone == SymbolZone.Lower), gap).Bottom),
            [SymbolSide.Right] = (OpenGaps(right), Column(sides.Where(p => p.Side == SymbolSide.Right && p.Zone == SymbolZone.Lower), gap).Bottom),
        };
    }

    /// <summary>
    /// A channel-row column with each placement.gapBefore opened: at least that many blank rows above
    /// the pin, more where the rows already give more (request 20261222-0100 item 4: a system-side
    /// pin started lower, level with its connector-side partner). The channel rows' own gaps can't be
    /// closed: lining a channel up is what the layout is for.
    /// </summary>
    private static List<PlacedPin?> OpenGaps(List<PlacedPin?> column)
    {
        var result = new List<PlacedPin?>(column.Count);
        int blanks = 0;
        foreach (PlacedPin? slot in column)
        {
            if (slot is null)
            {
                blanks++;
            }
            else
            {
                if (slot.Pin.Placement?.GapBefore is int rows && rows > blanks)
                {
                    result.AddRange(Enumerable.Repeat<PlacedPin?>(null, rows - blanks));
                }

                blanks = 0;
            }

            result.Add(slot);
        }

        return result;
    }

    /// <summary>
    /// Warns where the pins' groups split a transceiver's channels so that some hold only logic pins and
    /// others only line pins: the line pins are then drawn apart from the logic pins they pair with
    /// (BL3085 with group LOGIC on RO, RE, DE, DI and BUS on A, B; request 20261213-1700).
    /// </summary>
    private static void WarnSplitChannels(List<PlacedPin> placed, IssueList issues)
    {
        var own = placed.Where(p => TransceiverPin(p) && p.Side is SymbolSide.Left or SymbolSide.Right && !p.Pin.Hidden).ToList();
        var channels = own.GroupBy(Channel).ToList();
        bool logicOnly = channels.Any(c => c.All(p => p.Side == SymbolSide.Left)), lineOnly = channels.Any(c => c.All(p => p.Side == SymbolSide.Right));
        var grouped = own.Where(p => p.Pin.Group is { Length: > 0 }).ToList();
        if (logicOnly && lineOnly && grouped.Count > 0)
        {
            string groups = string.Join(", ", grouped.Select(p => p.Pin.Group!.Trim()).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
            issues.Warning($"pins[{grouped[0].Index}].group", $"The groups ({groups}) split the transceiver's logic pins from its line pins: a group is a channel here, so the line pins are drawn apart from the logic pins they pair with. Leave the groups out, or give each channel's logic and line pins one group.");
        }
    }

    /// <summary>A logic pin's channel: its group, or the first number in its name.</summary>
    internal static string Channel(PlacedPin p)
    {
        if (p.Pin.Group is { Length: > 0 } g)
        {
            return g;
        }

        string digits = new(p.Pin.Name.SkipWhile(c => !char.IsAsciiDigit(c)).TakeWhile(char.IsAsciiDigit).ToArray());
        return digits;
    }

    /// <summary>Lays out one part: rows on the pin pitch, body width from the measured names.</summary>
    internal static SymbolPart Layout(int id, List<PlacedPin> pins, List<PlacedPin> hidden, SymbolStyle style, bool channelRows = false, double minWidth = 0)
    {
        double grid = style.GridMils, pitch = style.GridMils * style.PinPitchGrids, length = style.PinLengthMils;
        double em = style.FontSizePoints * style.FontEmMilsPerPoint;
        double TextWidth(string drawn) => TextMetrics.TimesNewRoman.Ems(PinNames.Plain(drawn)) * em;

        var columns = channelRows
            ? ChannelColumns(pins, style.GroupGapSlots)
            : new Dictionary<SymbolSide, (List<PlacedPin?> Top, List<PlacedPin?> Bottom)>
            {
                [SymbolSide.Left] = Column(pins.Where(p => p.Side == SymbolSide.Left), style.GroupGapSlots, style.BootSwitchGapSlots, style.SwitchGapSlots),
                [SymbolSide.Right] = Column(pins.Where(p => p.Side == SymbolSide.Right), style.GroupGapSlots, style.BootSwitchGapSlots, style.SwitchGapSlots),
            };
        int Height((List<PlacedPin?> Top, List<PlacedPin?> Bottom) c) => c.Top.Count + c.Bottom.Count + (c.Top.Count > 0 && c.Bottom.Count > 0 ? style.GroupGapSlots : 0);
        int rows = Math.Max(1, columns.Values.Max(Height));

        var top = Order(pins.Where(p => p.Side == SymbolSide.Top)).ToList();
        var bottom = Order(pins.Where(p => p.Side == SymbolSide.Bottom)).ToList();

        // Width: the widest names on each side, their margins and the gap between them; room for top and bottom pins.
        double Widest(SymbolSide side) => pins.Where(p => p.Side == side).Select(p => TextWidth(p.DrawnName)).DefaultIfEmpty(0).Max();
        double left = Widest(SymbolSide.Left), right = Widest(SymbolSide.Right);
        double needed = (left > 0 ? left + style.NameMarginMils : 0) + (right > 0 ? right + style.NameMarginMils : 0) + style.CentreGapMils;
        needed = Math.Max(needed, (Math.Max(top.Count, bottom.Count) + 1) * pitch);
        double step = grid * style.BodyWidthStepGrids;
        double width = Math.Max(Math.Max(style.MinBodyWidthGrids * grid, Math.Ceiling((needed - 1e-6) / step) * step), minWidth);
        double half = width / 2;

        // Height: the rows, the margins, and the vertical names of top and bottom pins.
        double topRoom = top.Count > 0 ? Math.Ceiling((Widest(SymbolSide.Top) + style.NameMarginMils) / grid) * grid : 0;
        double bottomRoom = bottom.Count > 0 ? Math.Ceiling((Widest(SymbolSide.Bottom) + style.NameMarginMils) / grid) * grid : 0;
        double bodyTop = (style.BodyMarginGrids * grid) + topRoom;
        double lastRow = -(rows - 1) * pitch;
        double bodyBottom = lastRow - (style.BodyMarginGrids * grid) - bottomRoom;

        var result = new List<SymbolPin>();
        SymbolPin Make(PlacedPin p, SymbolSide side, Vec2 at) => new(p.Pin.Number, p.DrawnName, Electrical(p, style), side, at, length)
        {
            Hidden = p.Pin.Hidden,
            Functions = p.Pin.AlternateFunctions ?? [],
            Description = p.Pin.Description,
        };

        foreach ((SymbolSide side, (List<PlacedPin?> topBlock, List<PlacedPin?> bottomBlock)) in columns)
        {
            double x = side == SymbolSide.Left ? -half : half;
            for (int r = 0; r < topBlock.Count; r++)
            {
                if (topBlock[r] is PlacedPin p)
                {
                    result.Add(Make(p, side, new Vec2(x, -r * pitch)));
                }
            }

            // The lower zone sits at the bottom of the body.
            for (int r = 0; r < bottomBlock.Count; r++)
            {
                if (bottomBlock[r] is PlacedPin p)
                {
                    result.Add(Make(p, side, new Vec2(x, lastRow + ((bottomBlock.Count - 1 - r) * pitch))));
                }
            }
        }

        void Across(List<PlacedPin> ps, SymbolSide side, double y)
        {
            double start = -((ps.Count - 1) * pitch / 2);
            start = Math.Floor(start / grid) * grid;
            for (int i = 0; i < ps.Count; i++)
            {
                result.Add(Make(ps[i], side, new Vec2(start + (i * pitch), y)));
            }
        }

        Across(top, SymbolSide.Top, bodyTop);
        Across(bottom, SymbolSide.Bottom, bodyBottom);
        foreach (PlacedPin p in hidden)
        {
            result.Add(Make(p, SymbolSide.Left, new Vec2(-half, 0)));
        }

        return new SymbolPart(id, new Rect2(new Vec2(-half, bodyBottom), new Vec2(half, bodyTop)), result);
    }

    private static PinElectrical Electrical(PlacedPin p, SymbolStyle style) =>
        style.PinElectricalTypes == "role" ? p.Pin.Electrical ?? p.Role.Electrical : PinElectrical.Passive;
}
