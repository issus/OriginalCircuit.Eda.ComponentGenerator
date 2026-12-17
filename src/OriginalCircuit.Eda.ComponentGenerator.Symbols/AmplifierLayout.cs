using System.Globalization;
using System.Text.RegularExpressions;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Symbols;

/// <summary>
/// The op amp and comparator layout, as v2 draws them (3PEAK LMV321B/LMV358B, Microchip
/// MCP6541R): one triangle per amplifier with the vertices (−200, 400), (400, 0), (−200, −400)
/// mil, the non-inverting input at (−200, 200) above the inverting input at (−200, −200), named
/// "+" and "-", and the output at the apex with its name hidden. The supplies sit on the first
/// part's slopes at x = 0, pointing up and down to rows 200 mil beyond the triangle; a second
/// supply pin goes 100 mil toward the apex, beside the first and away from the inputs. Where the
/// supply names don't fit between the slopes, the triangle grows (half-height 600, 800... mil, the
/// apex as far out again in proportion). Each amplifier is a part; not-connected pins are hidden,
/// one other pin goes on its amplifier's (or the first) triangle at the left edge between the
/// inputs, and any more go on a last, rectangular part.
/// </summary>
public static partial class AmplifierLayout
{
    private const double Left = -200, BaseHalf = 400, InputY = 200, SupplyReach = 200, MaxHalf = 2000;

    // v2 (LMV358B) draws the + and - in bold 30 mil in from the edge, and the supply names 50 mil in.
    private const double InputNameMargin = 30, SupplyNameMargin = 50;

    // The least space between two names meeting across the middle (mil): VCC over GND, 3 characters
    // each, fit v2's triangle with 17 to spare.
    private const double NameGap = 10;

    // Half a 10 pt name's cap height (mil): a supply's name, drawn up its pin, reaches this far either side.
    private const double HalfTextHeight = 35;

    private enum Kind
    {
        Plus,
        Minus,
        Output,
    }

    /// <summary>A triangle: its half-height and apex; the slope runs from (Left, ±Half) to (Apex, 0).</summary>
    private readonly record struct Triangle(double Half)
    {
        public double Apex => Left + (1.5 * Half);

        public double SupplyRow => Half + SupplyReach;

        /// <summary>The slope's height at <paramref name="x"/>, on the 10 mil grid.</summary>
        public double Slope(double x) => Snap.Nearest(Half * (Apex - x) / (Apex - Left), 10);
    }

    /// <summary>Lays out the parts, or returns null with errors in <paramref name="issues"/>.</summary>
    internal static IReadOnlyList<SymbolPart>? Generate(List<PinDefinition> pins, SymbolStyle style, IssueList issues, List<string> notes)
    {
        // Amplifier pins are found by name; everything else gets a role as usual. A pin's channel
        // (or else its group) says which amplifier it belongs to (request 20261217-0100).
        var names = pins.Select(p => p.Name).ToList();
        var channelPins = new List<(int Index, string Channel, Kind Kind)>();
        var others = new List<int>();
        for (int i = 0; i < pins.Count; i++)
        {
            if (!IsSupply(pins[i], names) && KindOf(pins[i]) is Kind kind)
            {
                channelPins.Add((i, ChannelKey(pins[i]) ?? ChannelOf(pins[i].Name), kind));
            }
            else
            {
                others.Add(i);
            }
        }

        var channels = channelPins.GroupBy(c => c.Channel, StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key, NaturalComparer.Instance).ToList();
        if (channels.Count == 0)
        {
            issues.Error("symbol.layout", "The amplifier layout found no inputs or outputs: name the inputs with + and - (+INA, IN1-, VIN+, INP, INN) and the outputs OUT (OUTA, 1OUT).");
            return null;
        }

        bool ok = true;
        foreach (var channel in channels)
        {
            foreach (Kind kind in Enum.GetValues<Kind>())
            {
                int count = channel.Count(c => c.Kind == kind);
                if (count != 1)
                {
                    string which = kind switch { Kind.Plus => "non-inverting (+) input", Kind.Minus => "inverting (-) input", _ => "output" };
                    string label = channel.Key.Length == 0 ? "The amplifier" : $"Amplifier {channel.Key}";
                    issues.Error("symbol.layout", $"{label} has {count} {which}s; each amplifier needs one (pins {string.Join(", ", channel.Select(c => pins[c.Index].Number))}). Give pins a group to say which amplifier they belong to.");
                    ok = false;
                }
            }
        }

        List<SymbolGenerator.PlacedPin>? rest = SymbolGenerator.Resolve(pins, others, style, issues, notes);
        if (!ok || rest is null)
        {
            return null;
        }

        var positive = rest.Where(p => p.Role.Id is "power.in" or "power.in.analog" or "power.in.io" or "power.ref").ToList();
        var negative = rest.Where(p => p.Role.Id is "ground" or "ground.analog" or "ground.power" or "power.negative" or "thermal").ToList();
        var hidden = rest.Where(p => p.Role.Id == "nc").ToList();
        var extra = rest.Except(positive).Except(negative).Except(hidden).ToList();
        if (positive.Count > 2 || negative.Count > 2)
        {
            issues.Error("symbol.layout", "The amplifier layout takes at most two positive and two negative supply pins; use the rectangle layout.");
            return null;
        }

        // One other pin (a comparator's chip select or shutdown) goes on its amplifier's triangle, or
        // the first, at the left edge between the inputs; more than one go on a rectangular part.
        int Home(SymbolGenerator.PlacedPin p) =>
            ChannelKey(p.Pin) is string key && channels.FindIndex(g => string.Equals(g.Key, key, StringComparison.OrdinalIgnoreCase)) is int k and >= 0 ? k : 0;
        var edge = extra.GroupBy(Home).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single());
        extra = [.. extra.Except(edge.Values)];

        double em = style.FontSizePoints * style.FontEmMilsPerPoint;
        double Width(string drawn) => TextMetrics.TimesNewRoman.Ems(PinNames.Plain(drawn)) * em;
        Triangle shape = Fit(positive, negative, edge.TryGetValue(0, out SymbolGenerator.PlacedPin? first) ? Width(first.DrawnName) : null, Width);
        if (shape.Half > BaseHalf)
        {
            notes.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: the triangles are {2 * shape.Half} mil tall (not 800), for the supply names to fit between the slopes"));
        }

        var parts = new List<SymbolPart>();
        double length = style.PinLengthMils;
        PinElectrical Electrical(PinElectrical byRole) => style.PinElectricalTypes == "role" ? byRole : PinElectrical.Passive;
        for (int c = 0; c < channels.Count; c++)
        {
            int id = c + 1;
            var result = new List<SymbolPin>();
            foreach ((int index, _, Kind kind) in channels[c])
            {
                PinDefinition pin = pins[index];
                (string name, Vec2 at, SymbolSide side, PinElectrical electrical) = kind switch
                {
                    Kind.Plus => ("+", new Vec2(Left, InputY), SymbolSide.Left, PinElectrical.Input),
                    Kind.Minus => ("-", new Vec2(Left, -InputY), SymbolSide.Left, PinElectrical.Input),
                    _ => (pin.Name, new Vec2(shape.Apex, 0), SymbolSide.Right, PinElectrical.Output),
                };
                result.Add(new SymbolPin(pin.Number, name, pin.Electrical ?? Electrical(electrical), side, at, length)
                {
                    ShowName = kind != Kind.Output,
                    NameMarginMils = kind == Kind.Output ? null : InputNameMargin,
                    NameBold = kind != Kind.Output,
                    Description = pin.Description,
                    Functions = pin.AlternateFunctions ?? [],
                });
            }

            if (edge.TryGetValue(c, out SymbolGenerator.PlacedPin? other))
            {
                result.Add(new SymbolPin(other.Pin.Number, other.DrawnName, style.PinElectricalTypes == "role" ? other.Pin.Electrical ?? other.Role.Electrical : PinElectrical.Passive, SymbolSide.Left, new Vec2(Left, 0), length)
                {
                    NameMarginMils = InputNameMargin,
                    Description = other.Pin.Description,
                    Functions = other.Pin.AlternateFunctions ?? [],
                });
            }

            if (id == 1)
            {
                // The supplies meet the slopes and reach the rows 200 mil beyond the triangle.
                for (int i = 0; i < positive.Count; i++)
                {
                    result.Add(Supply(positive[i], i, top: true, shape, style));
                }

                for (int i = 0; i < negative.Count; i++)
                {
                    result.Add(Supply(negative[i], i, top: false, shape, style));
                }

                result.AddRange(hidden.Select(p => new SymbolPin(p.Pin.Number, p.DrawnName, PinElectrical.Passive, SymbolSide.Left, new Vec2(Left, 0), length) { Hidden = true }));
            }

            parts.Add(new SymbolPart(id, new Rect2(new Vec2(Left, -shape.Half), new Vec2(shape.Apex, shape.Half)), result)
            {
                Outline = [new Vec2(Left, shape.Half), new Vec2(shape.Apex, 0), new Vec2(Left, -shape.Half)],
            });
        }

        if (extra.Count > 0)
        {
            parts.Add(SymbolGenerator.Layout(parts.Count + 1, extra, [], style));
            notes.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: pins {string.Join(", ", extra.Select(p => p.Pin.Number))} are on part {parts.Count}, beside the amplifiers"));
        }

        return parts;
    }

    /// <summary>The supply's x: the first at 0, the second 100 mil toward the apex, away from the inputs.</summary>
    private static double SupplyX(int i) => 100 * i;

    /// <summary>
    /// The smallest triangle whose slopes leave room for the supply names (request 20261217-0100):
    /// at each supply's x, the names above and below, each its margin in from its slope, with a gap
    /// between them; and clear of the left-edge pin's name, if there is one, across the middle.
    /// </summary>
    private static Triangle Fit(List<SymbolGenerator.PlacedPin> positive, List<SymbolGenerator.PlacedPin> negative, double? edgeName, Func<string, double> width)
    {
        bool Fits(Triangle t)
        {
            for (int i = 0; i < Math.Max(positive.Count, negative.Count); i++)
            {
                double x = SupplyX(i), slope = t.Slope(x);
                double top = i < positive.Count ? SupplyNameMargin + width(positive[i].DrawnName) : 0;
                double bottom = i < negative.Count ? SupplyNameMargin + width(negative[i].DrawnName) : 0;

                // With a name across the middle that reaches this far, each supply name stops a gap short of it.
                bool crossed = edgeName is double w && Left + InputNameMargin + w > x - HalfTextHeight - NameGap;
                double middle = crossed ? 2 * NameGap : top > 0 && bottom > 0 ? NameGap : 0;
                if (crossed ? Math.Max(top, bottom) > slope - NameGap : top + bottom + middle > 2 * slope)
                {
                    return false;
                }
            }

            return true;
        }

        var t = new Triangle(BaseHalf);
        while (!Fits(t) && t.Half < MaxHalf)
        {
            t = new Triangle(t.Half + 200);
        }

        return t;
    }

    /// <summary>A supply pin on the triangle's upper or lower slope, the second one 100 mil toward the apex.</summary>
    private static SymbolPin Supply(SymbolGenerator.PlacedPin p, int i, bool top, Triangle shape, SymbolStyle style)
    {
        double x = SupplyX(i);
        double slope = shape.Slope(x);
        double y = top ? slope : -slope;
        PinElectrical electrical = style.PinElectricalTypes == "role" ? p.Pin.Electrical ?? PinElectrical.Power : PinElectrical.Passive;
        return new SymbolPin(p.Pin.Number, p.DrawnName, electrical, top ? SymbolSide.Top : SymbolSide.Bottom, new Vec2(x, y), shape.SupplyRow - slope)
        {
            Description = p.Pin.Description,
            NameMarginMils = SupplyNameMargin,
        };
    }

    /// <summary>The amplifier a pin is given to: its channel, or else its group; null for neither.</summary>
    private static string? ChannelKey(PinDefinition pin) =>
        pin.Channel is { Length: > 0 } channel ? channel.Trim() : pin.Group is { Length: > 0 } group ? group.Trim() : null;

    /// <summary>Whether a pin is a supply (V+, V-, VS+, VCC, VEE...): its role says so, or the classifier does.</summary>
    private static bool IsSupply(PinDefinition pin, IReadOnlyCollection<string> names)
    {
        string? role = pin.Role is { Length: > 0 } r ? r.Trim() : PinClassifier.Classify(pin.Name, names).Role;
        return role is not null && (role.StartsWith("power.in", StringComparison.Ordinal) || role.StartsWith("ground", StringComparison.Ordinal) || role is "power.ref" or "power.negative" or "thermal" or "nc");
    }

    /// <summary>Whether a pin is an amplifier input (and which) or output, from its name.</summary>
    private static Kind? KindOf(PinDefinition pin)
    {
        string n = Squeezed(pin.Name);
        if (n.Contains('+', StringComparison.Ordinal) || PlusPattern().IsMatch(n))
        {
            return Kind.Plus;
        }

        if (n.Contains('-', StringComparison.Ordinal) || n.Contains('−', StringComparison.Ordinal) || MinusPattern().IsMatch(n))
        {
            return Kind.Minus;
        }

        return OutputPattern().IsMatch(n) ? Kind.Output : null;
    }

    /// <summary>A name upper-cased without spaces: "Out A" reads as OUTA, "-In A" as -INA (request 20261217-0100).</summary>
    private static string Squeezed(string name) => string.Concat(name.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();

    /// <summary>The amplifier a pin belongs to, from its name: +INA, OUTA → A; 1IN+, 1OUT → 1; IN+, OUT → "".</summary>
    public static string ChannelOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        string n = Squeezed(name).Replace("+", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal).Replace("−", "", StringComparison.Ordinal);
        return ChannelPattern().Replace(n, "");
    }

    [GeneratedRegex(@"^(?:V?IN[A-D1-4]?P|V?INP[A-D1-4]?|[A-D1-4]?INP|NONINV\w*)$", RegexOptions.CultureInvariant)]
    private static partial Regex PlusPattern();

    [GeneratedRegex(@"^(?:V?IN[A-D1-4]?N|V?INN[A-D1-4]?|[A-D1-4]?INN|INV[A-D1-4]?)$", RegexOptions.CultureInvariant)]
    private static partial Regex MinusPattern();

    [GeneratedRegex(@"^(?:V?OUT[A-D1-4]?|[A-D1-4]V?OUT)$", RegexOptions.CultureInvariant)]
    private static partial Regex OutputPattern();

    [GeneratedRegex(@"^V?(?:OUT|IN[PN]?)|V?(?:OUT|IN[PN]?)$", RegexOptions.CultureInvariant)]
    private static partial Regex ChannelPattern();
}
