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
/// part's slopes at x = 0, pointing up and down to the 600 mil rows. Each amplifier is a part;
/// not-connected pins are hidden, and any other pin goes on a last, rectangular part.
/// </summary>
public static partial class AmplifierLayout
{
    private const double Left = -200, Apex = 400, Half = 400, InputY = 200, SupplyRow = 600;

    // v2 (LMV358B) draws the + and - in bold 30 mil in from the edge, and the supply names 50 mil in.
    private const double InputNameMargin = 30, SupplyNameMargin = 50;

    private enum Kind
    {
        Plus,
        Minus,
        Output,
    }

    /// <summary>Lays out the parts, or returns null with errors in <paramref name="issues"/>.</summary>
    internal static IReadOnlyList<SymbolPart>? Generate(List<PinDefinition> pins, SymbolStyle style, IssueList issues, List<string> notes)
    {
        // Amplifier pins are found by name; everything else gets a role as usual.
        var names = pins.Select(p => p.Name).ToList();
        var channelPins = new List<(int Index, string Channel, Kind Kind)>();
        var others = new List<int>();
        for (int i = 0; i < pins.Count; i++)
        {
            if (!IsSupply(pins[i], names) && KindOf(pins[i]) is Kind kind)
            {
                channelPins.Add((i, pins[i].Group is { Length: > 0 } g ? g : ChannelOf(pins[i].Name), kind));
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
                    _ => (pin.Name, new Vec2(Apex, 0), SymbolSide.Right, PinElectrical.Output),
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

            if (id == 1)
            {
                // The supplies meet the slopes and reach the 600 mil rows above and below.
                for (int i = 0; i < positive.Count; i++)
                {
                    result.Add(Supply(positive[i], i, top: true, style));
                }

                for (int i = 0; i < negative.Count; i++)
                {
                    result.Add(Supply(negative[i], i, top: false, style));
                }

                result.AddRange(hidden.Select(p => new SymbolPin(p.Pin.Number, p.DrawnName, PinElectrical.Passive, SymbolSide.Left, new Vec2(Left, 0), length) { Hidden = true }));
            }

            parts.Add(new SymbolPart(id, new Rect2(new Vec2(Left, -Half), new Vec2(Apex, Half)), result)
            {
                Outline = [new Vec2(Left, Half), new Vec2(Apex, 0), new Vec2(Left, -Half)],
            });
        }

        if (extra.Count > 0)
        {
            parts.Add(SymbolGenerator.Layout(parts.Count + 1, extra, [], style));
            notes.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: pins {string.Join(", ", extra.Select(p => p.Pin.Number))} are on part {parts.Count}, beside the amplifiers"));
        }

        return parts;
    }

    /// <summary>A supply pin on the triangle's upper or lower slope, the second one 100 mil left of the first.</summary>
    private static SymbolPin Supply(SymbolGenerator.PlacedPin p, int i, bool top, SymbolStyle style)
    {
        double x = -100 * i;
        double slope = Snap.Nearest(Half * (Apex - x) / (Apex - Left), 10);
        double y = top ? slope : -slope;
        PinElectrical electrical = style.PinElectricalTypes == "role" ? p.Pin.Electrical ?? PinElectrical.Power : PinElectrical.Passive;
        return new SymbolPin(p.Pin.Number, p.DrawnName, electrical, top ? SymbolSide.Top : SymbolSide.Bottom, new Vec2(x, y), SupplyRow - slope)
        {
            Description = p.Pin.Description,
            NameMarginMils = SupplyNameMargin,
        };
    }

    /// <summary>Whether a pin is a supply (V+, V-, VS+, VCC, VEE...): its role says so, or the classifier does.</summary>
    private static bool IsSupply(PinDefinition pin, IReadOnlyCollection<string> names)
    {
        string? role = pin.Role is { Length: > 0 } r ? r.Trim() : PinClassifier.Classify(pin.Name, names).Role;
        return role is not null && (role.StartsWith("power.in", StringComparison.Ordinal) || role.StartsWith("ground", StringComparison.Ordinal) || role is "power.ref" or "power.negative" or "thermal" or "nc");
    }

    /// <summary>Whether a pin is an amplifier input (and which) or output, from its name.</summary>
    private static Kind? KindOf(PinDefinition pin)
    {
        string n = pin.Name.Trim().ToUpperInvariant();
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

    /// <summary>The amplifier a pin belongs to, from its name: +INA, OUTA → A; 1IN+, 1OUT → 1; IN+, OUT → "".</summary>
    public static string ChannelOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        string n = name.Trim().ToUpperInvariant().Replace("+", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal).Replace("−", "", StringComparison.Ordinal);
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
