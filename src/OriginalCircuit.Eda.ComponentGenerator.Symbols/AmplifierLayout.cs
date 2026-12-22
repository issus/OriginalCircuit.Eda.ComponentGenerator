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
/// supply pin goes 100 mil toward the apex, beside the first and away from the inputs. The
/// triangle stays 800 mil tall; long supply names come closer to the slopes. Each amplifier is a
/// part; not-connected pins are hidden. One other pin goes on its amplifier's (or the first)
/// triangle: a shutdown, enable or select on the upper slope beside the positive supply, anything
/// else at the left edge between the inputs. Offset-null, balance and trim pins (or pins placed
/// on the bottom), up to three, go on the lower slope left of the negative supplies, names hidden.
/// Any more go on a last, rectangular part.
/// </summary>
public static partial class AmplifierLayout
{
    private const double Left = -200, InputY = 200, SupplyReach = 200;

    /// <summary>v2's triangle, 800 mil tall, kept whatever the names (request 20261217-1510).</summary>
    private static readonly Triangle Shape = new(400);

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
        var negative = rest.Where(p => p.Role.Id is "ground" or "ground.analog" or "ground.power" or "power.negative" or "power.ref.low" or "thermal").ToList();
        var hidden = rest.Where(p => p.Role.Id == "nc").ToList();
        var extra = rest.Except(positive).Except(negative).Except(hidden).ToList();
        if (positive.Count > 2 || negative.Count > 2)
        {
            issues.Error("symbol.layout", "The amplifier layout takes at most two positive and two negative supply pins; use the rectangle layout.");
            return null;
        }

        // One other pin per amplifier goes on its triangle (or the first); more than one go on a
        // rectangular part. A shutdown, enable or select (or a pin placed on the top) sits on the
        // upper slope beside the positive supply, on its own amplifier's part (request
        // 20261217-1510: TI TLV4110's SHDN by VDD); any other (a latch) sits at the left edge
        // between the inputs, as does a pin placed on the left.
        int Home(SymbolGenerator.PlacedPin p) =>
            ChannelKey(p.Pin) is string key && channels.FindIndex(g => string.Equals(g.Key, key, StringComparison.OrdinalIgnoreCase)) is int k and >= 0 ? k : 0;
        // Offset-null (balance, trim) pins, or pins placed on the bottom, go on their amplifier's
        // lower slope left of the negative supplies, as datasheets draw the nulling pot between them
        // (request 20261219-1800: TI THS4041 Figure 66, NULL pins 1 and 8), up to three a triangle.
        var lower = extra.GroupBy(Home).Select(g => (g.Key, Pins: g.Where(OnLowerSlope).ToList())).Where(g => g.Pins.Count is > 0 and <= MaxLower).ToDictionary(g => g.Key, g => g.Pins);
        extra = [.. extra.Except(lower.Values.SelectMany(l => l))];
        var own = extra.GroupBy(Home).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single());
        extra = [.. extra.Except(own.Values)];
        double negativeStart = lower.TryGetValue(0, out List<SymbolGenerator.PlacedPin>? firstNulls) ? LowerStart + (100 * firstNulls.Count) : 0;

        double em = style.FontSizePoints * style.FontEmMilsPerPoint;
        double Width(string drawn) => TextMetrics.TimesNewRoman.Ems(PinNames.Plain(drawn)) * em;
        var onSlope = own.Where(o => OnSlope(o.Value)).ToDictionary(o => o.Key, o => o.Value);
        Plan plan = Fit(positive, negative, onSlope, own, Width, negativeStart);
        if (!plan.Fits)
        {
            issues.Warning("symbol.layout", $"The supply names ({string.Join(", ", positive.Concat(negative).Select(p => PinNames.Plain(p.DrawnName)))}) are too long to meet across the middle of the 800 mil triangle without touching: shorter names (V+, V-, VDD, GND) fit.");
        }

        if (plan.EnableX is null && onSlope.Count > 0)
        {
            notes.Add($"symbol: pins {string.Join(", ", onSlope.Values.Select(p => p.Pin.Number))} are at the triangle's left edge: their names don't fit on the slope beside the supply");
        }

        var edge = plan.EnableX is null ? own : own.Where(o => !onSlope.ContainsKey(o.Key)).ToDictionary(o => o.Key, o => o.Value);
        Dictionary<int, SymbolGenerator.PlacedPin> slope = plan.EnableX is null ? [] : onSlope;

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
                    _ => (pin.Name, new Vec2(Shape.Apex, 0), SymbolSide.Right, PinElectrical.Output),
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

            if (slope.TryGetValue(c, out SymbolGenerator.PlacedPin? enable))
            {
                PinElectrical electrical = style.PinElectricalTypes == "role" ? enable.Pin.Electrical ?? enable.Role.Electrical : PinElectrical.Passive;
                result.Add(OnSlopePin(enable, plan.EnableX!.Value, top: true, plan.Margin, electrical));
            }

            if (lower.TryGetValue(c, out List<SymbolGenerator.PlacedPin>? nulls))
            {
                for (int i = 0; i < nulls.Count; i++)
                {
                    PinElectrical electrical = style.PinElectricalTypes == "role" ? nulls[i].Pin.Electrical ?? nulls[i].Role.Electrical : PinElectrical.Passive;
                    result.Add(OnSlopePin(nulls[i], LowerStart + (100 * i), top: false, plan.Margin, electrical) with { ShowName = false });
                }

                notes.Add($"symbol: pins {string.Join(", ", nulls.Select(p => p.Pin.Number))} are on the lower slope of part {id}, left of the negative supply, their names hidden as datasheets draw offset-null pins");
            }

            if (id == 1)
            {
                // The supplies meet the slopes and reach the rows 200 mil beyond the triangle.
                PinElectrical Power(SymbolGenerator.PlacedPin p) => style.PinElectricalTypes == "role" ? p.Pin.Electrical ?? PinElectrical.Power : PinElectrical.Passive;
                for (int i = 0; i < positive.Count; i++)
                {
                    result.Add(OnSlopePin(positive[i], plan.PositiveX[i], top: true, plan.Margin, Power(positive[i])));
                }

                for (int i = 0; i < negative.Count; i++)
                {
                    result.Add(OnSlopePin(negative[i], plan.NegativeX[i], top: false, plan.Margin, Power(negative[i])));
                }

                result.AddRange(hidden.Select(p => new SymbolPin(p.Pin.Number, p.DrawnName, PinElectrical.Passive, SymbolSide.Left, new Vec2(Left, 0), length) { Hidden = true }));
            }

            parts.Add(new SymbolPart(id, new Rect2(new Vec2(Left, -Shape.Half), new Vec2(Shape.Apex, Shape.Half)), result)
            {
                Outline = [new Vec2(Left, Shape.Half), new Vec2(Shape.Apex, 0), new Vec2(Left, -Shape.Half)],
            });
        }

        if (extra.Count > 0)
        {
            parts.Add(SymbolGenerator.Layout(parts.Count + 1, extra, [], style));
            notes.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: pins {string.Join(", ", extra.Select(p => p.Pin.Number))} are on part {parts.Count}, beside the amplifiers"));
        }

        return parts;
    }

    /// <summary>
    /// Where the slope pins go: each supply's and the shutdown's x, and the supply names' margin in
    /// from the slope; <see cref="Fits"/> false where the names still meet.
    /// </summary>
    /// <summary>The lower slope's first pin column, left of the supplies at x = 0, and the most pins a triangle takes there.</summary>
    private const double LowerStart = -100;

    private const int MaxLower = 3;

    /// <summary>
    /// Whether an amplifier's other pin goes on its lower slope: one placed on the bottom, or an
    /// offset-null, balance or trim pin (NULL, OFFSET NULL, BAL1, TRIM) placed nowhere.
    /// </summary>
    private static bool OnLowerSlope(SymbolGenerator.PlacedPin p) => p.Pin.Placement?.Side switch
    {
        SymbolSide.Bottom => true,
        null => NullPattern().IsMatch(Squeezed(p.Pin.Name)),
        _ => false,
    };

    private sealed record Plan(IReadOnlyList<double> PositiveX, IReadOnlyList<double> NegativeX, double? EnableX, double Margin, bool Fits);

    /// <summary>
    /// Whether an amplifier's own other pin goes on the upper slope: a shutdown, enable or chip
    /// select (the low-power select of Microchip MCP6043), or a pin placed on the top; one placed
    /// on the left stays at the edge.
    /// </summary>
    private static bool OnSlope(SymbolGenerator.PlacedPin p) => p.Pin.Placement?.Side switch
    {
        SymbolSide.Top => true,
        null => p.RoleId.StartsWith("control.enable", StringComparison.Ordinal) || p.RoleId == "bus.spi.cs",
        _ => false,
    };

    /// <summary>
    /// The slope pins on v2's 800 mil triangle, which keeps its size whatever the names (request
    /// 20261217-1510; v86 grew it for VDD over GND by 3 mil). Positive supplies run from x = 0
    /// toward the apex 100 mil apart, then the shutdown; negative supplies from x = 0 likewise,
    /// a step further where the shutdown's name would meet theirs. At each x the names above and
    /// below, each its margin in from its slope, keep a gap between them, and keep clear of the
    /// left-edge pin's name across the middle. The supply names' margin narrows from v2's 50 mil
    /// to 30 (the inputs') before the shutdown gives up the slope for the left edge; failing both,
    /// the plan says the names don't fit.
    /// </summary>
    private static Plan Fit(List<SymbolGenerator.PlacedPin> positive, List<SymbolGenerator.PlacedPin> negative, Dictionary<int, SymbolGenerator.PlacedPin> onSlope, Dictionary<int, SymbolGenerator.PlacedPin> own, Func<string, double> width, double negativeStart)
    {
        Plan? Try(bool slope, double margin)
        {
            double? enable = slope && onSlope.Count > 0 ? onSlope.Values.Max(p => width(p.DrawnName)) : null;
            double? edgeName = own.TryGetValue(0, out SymbolGenerator.PlacedPin? first) && !(slope && onSlope.ContainsKey(0)) ? width(first.DrawnName) : null;
            var top = new SortedDictionary<double, double>();
            var positiveX = new List<double>();
            for (int i = 0; i < positive.Count; i++)
            {
                positiveX.Add(100 * i);
                top[100 * i] = margin + width(positive[i].DrawnName);
            }

            double? enableX = enable is null ? null : 100 * positive.Count;
            if (enable is double e)
            {
                top[100 * positive.Count] = margin + e;
            }

            bool ColumnFits(double x, double above, double below)
            {
                double s = Shape.Slope(x);

                // With a name across the middle that reaches this far, each name stops a gap short of it.
                bool crossed = edgeName is double w && Left + InputNameMargin + w > x - HalfTextHeight - NameGap;
                double middle = crossed ? 2 * NameGap : above > 0 && below > 0 ? NameGap : 0;
                return s > 0 && (crossed ? Math.Max(above, below) <= s - NameGap : above + below + middle <= 2 * s);
            }

            var negativeX = new List<double>();
            double next = negativeStart;
            foreach (SymbolGenerator.PlacedPin p in negative)
            {
                double below = margin + width(p.DrawnName);
                double x = next;
                if (x == enableX && !ColumnFits(x, top[x], below))
                {
                    x += 100;
                }

                if (!ColumnFits(x, top.GetValueOrDefault(x), below))
                {
                    return null;
                }

                negativeX.Add(x);
                next = x + 100;
            }

            bool fits = top.All(t => negativeX.Contains(t.Key) || ColumnFits(t.Key, t.Value, 0));
            return fits ? new Plan(positiveX, negativeX, enableX, margin, true) : null;
        }

        double[] margins = [SupplyNameMargin, 40, InputNameMargin];
        foreach (bool slope in onSlope.Count > 0 ? new[] { true, false } : [false])
        {
            foreach (double margin in margins)
            {
                if (Try(slope, margin) is Plan plan)
                {
                    return plan;
                }
            }
        }

        // Nothing fits: the house layout at the narrowest margin, with the names meeting.
        bool onTop = onSlope.Count > 0;
        return new Plan([.. positive.Select((_, i) => 100.0 * i)], [.. negative.Select((_, i) => negativeStart + (100.0 * i))], onTop ? 100 * positive.Count : null, InputNameMargin, false);
    }

    /// <summary>A pin on the triangle's upper or lower slope at <paramref name="x"/>, reaching the row 200 mil beyond the triangle.</summary>
    private static SymbolPin OnSlopePin(SymbolGenerator.PlacedPin p, double x, bool top, double margin, PinElectrical electrical)
    {
        double slope = Shape.Slope(x);
        double y = top ? slope : -slope;
        return new SymbolPin(p.Pin.Number, p.DrawnName, electrical, top ? SymbolSide.Top : SymbolSide.Bottom, new Vec2(x, y), Shape.SupplyRow - slope)
        {
            Description = p.Pin.Description,
            Functions = p.Pin.AlternateFunctions ?? [],
            NameMarginMils = margin,
        };
    }

    /// <summary>The amplifier a pin is given to: its channel, or else its group; null for neither.</summary>
    private static string? ChannelKey(PinDefinition pin) =>
        pin.Channel is { Length: > 0 } channel ? channel.Trim() : pin.Group is { Length: > 0 } group ? group.Trim() : null;

    /// <summary>Whether a pin is a supply (V+, V-, VS+, VCC, VEE...): its role says so, or the classifier does.</summary>
    private static bool IsSupply(PinDefinition pin, IReadOnlyCollection<string> names)
    {
        string? role = pin.Role is { Length: > 0 } r ? r.Trim() : PinClassifier.Classify(pin.Name, names).Role;
        return role is not null && (role.StartsWith("power.in", StringComparison.Ordinal) || role.StartsWith("ground", StringComparison.Ordinal) || role is "power.ref" or "power.ref.low" or "power.negative" or "thermal" or "nc");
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

    [GeneratedRegex(@"^(?:OFFSET)?(?:NULL|BAL(?:ANCE)?|TRIM)[A-D1-4]?$", RegexOptions.CultureInvariant)]
    private static partial Regex NullPattern();
}
