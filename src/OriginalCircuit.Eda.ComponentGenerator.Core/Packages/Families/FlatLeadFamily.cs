using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// Flat-lead power packages (Diodes PowerDI-123 and PowerDI5, Nexperia CFP3/CFP5, Vishay SMPC):
/// flat leads and tabs standing out of the left and right ends of a moulding, flush with its
/// underside, their exposed undersides running partly in under it; an exposed pad may be one piece
/// with a lead or tab (request 20261212-2230). IPC zero orientation: the leads along X, pin 1 at the
/// top of the left side, numbered down the left and up the right, unless the terminals are placed
/// one by one.
/// </summary>
public sealed class FlatLeadFamily : PackageFamily
{
    /// <summary>The most leads on one side.</summary>
    public const int MaxLeadsPerSide = 32;

    /// <inheritdoc/>
    public override string Id => "flat-lead";

    /// <inheritdoc/>
    public override string Title => "Flat-lead power package (PowerDI, CFP, SMPC)";

    /// <inheritdoc/>
    public override string Description =>
        "Flat leads standing out of the left and right ends of a moulding, flush with its underside, their exposed undersides running in under it. Draw it with the leads at the left and right. " +
        "E1 is the moulding along X, D along Y, E the overall length over the lead tips, L each lead's exposed underside from its tip (so it runs L − (E − E1)/2 in under the moulding). " +
        "Give leftLeads and rightLeads at pitch e (b the left leads' width, b2 the right's), or place the terminals one by one with package.terminals (left and right sides only). " +
        "An exposed pad (D2 and E2, or package.exposedPads) may join a lead or tab it is one piece with.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Moulding length along Y"),
        new("E1", "Moulding length along X, between the lead ends"),
        new("E", "Overall length over the lead tips (X)"),
        new("A", "Seated height (maximum)"),
        new("A1", "Standoff from the seating plane to the moulding's underside (default 0: flush with the leads)", Required: false),
        new("c", "Lead frame thickness (for the 3D body)", Required: false),
        new("L", "Each lead's exposed underside, from its tip (required unless package.terminals is given)", Required: false),
        new("e", "Lead pitch (with more than one lead on a side)", Required: false),
        new("b", "The left leads' width (required unless package.terminals is given)", Required: false),
        new("b2", "The right leads' width, a tab's (default b)", Required: false),
        new("D2", "Exposed pad length along Y, centred", Required: false),
        new("E2", "Exposed pad width along X, centred", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("leftLeads", ParameterType.Integer, "Leads on the left side (required unless package.terminals is given)"),
        new("rightLeads", ParameterType.Integer, "Leads on the right side (required unless package.terminals is given)"),
        QuadReading.ExposedPadNumber,
        new("draft", ParameterType.Number, "The draft of the moulding's sides in degrees, for the 3D body (Diodes PowerDI5: 10)"),
    ];

    /// <inheritdoc/>
    public override bool TakesExposedPads => true;

    /// <inheritdoc/>
    public override bool TakesPlacedTerminals => true;

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e1 = reader.Positive("E1"), e = reader.Positive("E"), a = reader.Positive("A");
        Dimension a1 = reader.OptionalDim("A1") ?? Dimension.Exact(0);
        foreach (string name in new[] { "D", "E1", "E" })
        {
            reader.WantTolerance(name);
        }

        if (reader.Failed)
        {
            return null;
        }

        if (e.Nominal <= e1.Nominal + 1e-9)
        {
            reader.Issues.Error(reader.DimPath("E"), FormattableString.Invariant($"The overall length E ({e.Nominal}) must exceed the moulding E1 ({e1.Nominal}): the leads stand out of it."));
            return null;
        }

        List<(string Number, PackageSide Side, double Offset, Dimension Width, Dimension Length)>? leads = reader.Package.Terminals is { Count: > 0 } placed
            ? Placed(reader, placed)
            : Uniform(reader);
        if (leads is null || reader.Failed)
        {
            return null;
        }

        // Each lead stands out (E − E1)/2, or its own standOut where the drawing gives the two ends
        // different stand-outs (TO-277's cathode tab 0.25, its anodes 0.35; request 20261217-1800),
        // and runs on in under the moulding; its exposed underside must reach the moulding and stop
        // short of the far lead ends.
        double standOut = (e.Nominal - e1.Nominal) / 2;
        Dictionary<string, double> shift = Shifts(reader, standOut);
        double Moved(string number) => shift.GetValueOrDefault(number);
        foreach (var lead in leads)
        {
            if (lead.Length.Nominal < standOut + Moved(lead.Number) - 1e-9)
            {
                reader.Issues.Error(Where(reader, lead.Number, "length", "L"), FormattableString.Invariant($"Lead {lead.Number}'s exposed underside ({lead.Length.Nominal}) is shorter than it stands out of the moulding ({Math.Round(standOut + Moved(lead.Number), 4)}): a flat lead's underside runs at least to the moulding."));
            }
            else
            {
                // A long terminal may run past the middle (a MicroSMP's cathode pad, 1.10–1.50 on a
                // 2.30–2.70 part) so long as it stops short of the leads facing it across the part
                // (request 20261214-1910); with none facing it, short of the far end.
                var facing = leads.Where(o => o.Side == lead.Side.Opposite() && Math.Abs(o.Offset - lead.Offset) < ((o.Width.Max + lead.Width.Max) / 2) - 1e-9).ToList();
                double reach = facing.Count > 0 ? facing.Min(o => e.Nominal + Moved(lead.Number) + Moved(o.Number) - o.Length.Max) : e.Nominal + Moved(lead.Number);
                if (lead.Length.Max >= reach - 1e-9)
                {
                    string what = facing.Count > 0 ? $"meets lead {facing.MinBy(o => Moved(o.Number) - o.Length.Max).Number} across the part" : "reaches the far end of the part";
                    reader.Issues.Error(Where(reader, lead.Number, "length", "L"), FormattableString.Invariant($"Lead {lead.Number}'s exposed underside ({lead.Length.Max}) {what}."));
                }
            }

            if (Math.Abs(lead.Offset) + (lead.Width.Max / 2) > (d.Nominal / 2) + 1e-9)
            {
                reader.Issues.Error(Where(reader, lead.Number, "width", "b"), FormattableString.Invariant($"Lead {lead.Number} ({lead.Width.Max} wide at {lead.Offset}) runs past the moulding's {d.Nominal} length."));
            }
        }

        foreach (var side in leads.GroupBy(l => l.Side))
        {
            var sorted = side.OrderBy(l => l.Offset).ToList();
            for (int i = 1; i < sorted.Count; i++)
            {
                if (sorted[i].Offset - (sorted[i].Width.Nominal / 2) < sorted[i - 1].Offset + (sorted[i - 1].Width.Nominal / 2) - 1e-9)
                {
                    reader.Issues.Error(reader.Package.Terminals is { Count: > 0 } ? $"{reader.Path}.terminals" : reader.DimPath("e"), $"Leads {sorted[i - 1].Number} and {sorted[i].Number} overlap along the {side.Key.ToString().ToLowerInvariant()} side.");
                }
            }
        }

        if (reader.Failed)
        {
            return null;
        }

        // A terminal whose inner end the drawing places better than the E and length tolerance stack
        // (innerTolerance; a long PowerDI123 cathode given as L + L3 + L1, request 20261216-2320):
        // its row's own S, twice the inner end's distance from the centre, at that tolerance.
        var innerTolerance = new Dictionary<string, double>(StringComparer.Ordinal);
        List<TerminalDefinition> terminals = reader.Package.Terminals ?? [];
        for (int i = 0; i < terminals.Count; i++)
        {
            if (terminals[i].InnerTolerance is not double tol)
            {
                continue;
            }

            if (!double.IsFinite(tol) || tol <= 0 || tol > 10)
            {
                reader.Issues.Error($"{reader.Path}.terminals[{i}].innerTolerance", "innerTolerance is the ± tolerance of the terminal's inner end: give a distance above zero.");
                continue;
            }

            innerTolerance[terminals[i].Number ?? (i + 1).ToString(CultureInfo.InvariantCulture)] = tol;
        }

        if (reader.Failed)
        {
            return null;
        }

        Dimension? InnerEnd(Dimension length, double moved, double? tol) => tol is double t
            ? new Dimension(Math.Round(e.Nominal + (2 * moved) - (2 * length.Nominal) - (2 * t), 6), Math.Round(e.Nominal + (2 * moved) - (2 * length.Nominal), 6), Math.Round(e.Nominal + (2 * moved) - (2 * length.Nominal) + (2 * t), 6))
            : null;

        // Flat lug leads: the toe beyond the lead's end, the heel in under the moulding
        // (IPC-7351 (2005) Table 3-12). A lead with its own stand-out has its tip moved from E/2,
        // keeping E's tolerance.
        var rows = leads.GroupBy(l => (l.Side, l.Length, Tolerance: innerTolerance.TryGetValue(l.Number, out double t) ? t : (double?)null, Moved: Moved(l.Number)))
            .OrderBy(g => g.Key.Side)
            .Select(g => new LeadRow(g.Key.Side, LeadType.FlatLug, e.Scale(0.5).Shift(g.Key.Moved), g.Key.Length, g.First().Width, [.. g.Select(l => new Lead(l.Number, l.Offset, l.Width))]) { Placed = true, InnerGap = InnerEnd(g.Key.Length, g.Key.Moved, g.Key.Tolerance) })
            .ToList();
        return new PackageGeometry(Id, e1, d, a.Max, rows)
        {
            Standoff = a1.Nominal,
            // A pad or its tabs may run out of the moulding as lead-frame ears (TO-277A's tie bar;
            // request 20261214-2110): out to the lead tips in X, and out of the sides in Y as far as
            // the leads stand out of the ends.
            ExposedPads = [.. QuadReading.ExposedPads(reader, rows, e1.Nominal, d.Nominal, (e.Nominal, d.Nominal + e.Nominal - e1.Nominal)), .. Widened(reader, e.Nominal, e1.Nominal, d.Nominal, shift)],
        };
    }

    /// <summary>
    /// How far each terminal's tip moves from E/2 for its standOut (request 20261217-1800): the
    /// difference from the centred stand-out (E − E1)/2, by terminal number.
    /// </summary>
    private static Dictionary<string, double> Shifts(PackageReader reader, double centred)
    {
        var shift = new Dictionary<string, double>(StringComparer.Ordinal);
        List<TerminalDefinition> list = reader.Package.Terminals ?? [];
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].StandOut is not double s)
            {
                continue;
            }

            if (!double.IsFinite(s) || s <= 0 || s > 1000)
            {
                reader.Issues.Error($"{reader.Path}.terminals[{i}].standOut", "standOut is how far the terminal's tip stands out of the moulding: give a distance above zero.");
                continue;
            }

            shift[list[i].Number ?? (i + 1).ToString(CultureInfo.InvariantCulture)] = Math.Round(s - centred, 6);
        }

        return shift;
    }

    /// <summary>
    /// The wider parts of the leads under the moulding (terminal bodyWidth; ROHM TUMD2M, Toshiba
    /// US2H; request 20261216-0100): each a pad carrying the lead's number and one piece with it,
    /// from the lead's inner end out bodyLength (default to the moulding), so the body draws it
    /// with the lead and the lands widen over it as one pad.
    /// </summary>
    private static List<ExposedPad> Widened(PackageReader reader, double e, double e1, double d, Dictionary<string, double> shift)
    {
        var pads = new List<ExposedPad>();
        List<TerminalDefinition> list = reader.Package.Terminals ?? [];
        double standOut = (e - e1) / 2;
        for (int i = 0; i < list.Count; i++)
        {
            TerminalDefinition t = list[i];
            if (t.BodyWidth is not Dimension width)
            {
                if (t.BodyLength is not null)
                {
                    reader.Issues.Error($"{reader.Path}.terminals[{i}].bodyLength", "bodyLength places the terminal's wider part: give bodyWidth with it.");
                }

                continue;
            }

            string path = $"{reader.Path}.terminals[{i}]";
            string number = t.Number ?? (i + 1).ToString(CultureInfo.InvariantCulture);
            double moved = shift.GetValueOrDefault(number);
            double under = t.Length.Nominal - standOut - moved;
            if (!(width.Min > 0) || width.Min > width.Nominal + 1e-9 || width.Nominal > width.Max + 1e-9 || width.Nominal <= t.Width.Nominal + 1e-9)
            {
                reader.Issues.Error($"{path}.bodyWidth", FormattableString.Invariant($"The terminal's width under the moulding must be wider than its width b ({t.Width.Nominal}), with min ≤ nom ≤ max (got {width})."));
                continue;
            }

            if (Math.Abs(t.Offset) + (width.Max / 2) > (d / 2) + 1e-9)
            {
                reader.Issues.Error($"{path}.bodyWidth", FormattableString.Invariant($"Lead {number}'s wider part ({width.Max} wide at {t.Offset}) runs past the moulding's {d} length."));
                continue;
            }

            double length = t.BodyLength ?? under;
            if (under <= 1e-9 || !double.IsFinite(length) || length <= 1e-9 || length > under + 1e-9)
            {
                reader.Issues.Error($"{path}.bodyLength", FormattableString.Invariant($"The wider part runs out from the terminal's inner end, within its {Math.Round(Math.Max(under, 0), 4)} mm under the moulding (got {Math.Round(length, 4)})."));
                continue;
            }

            double sign = t.Side == TerminalSide.Left ? -1 : 1;
            double innerEnd = sign * ((e / 2) + moved - t.Length.Nominal);
            var centre = new Vec2(Math.Round(innerEnd + (sign * length / 2), 6), t.Offset);
            pads.Add(new ExposedPad(number, centre, Dimension.Exact(Math.Round(length, 6)), width) { Joins = [number], Widening = true });
        }

        return pads;
    }

    private static string Where(PackageReader reader, string number, string field, string dim)
    {
        if (reader.Package.Terminals is { Count: > 0 } placed)
        {
            int i = placed.FindIndex(t => (t.Number ?? (placed.IndexOf(t) + 1).ToString(CultureInfo.InvariantCulture)) == number);
            return $"{reader.Path}.terminals[{Math.Max(i, 0)}].{field}";
        }

        return reader.DimPath(dim);
    }

    /// <summary>
    /// Leads in uniform rows: leftLeads at pitch e down the left from pin 1, rightLeads up the right,
    /// each row centred on the moulding.
    /// </summary>
    private static List<(string, PackageSide, double, Dimension, Dimension)>? Uniform(PackageReader reader)
    {
        foreach (string name in new[] { "leftLeads", "rightLeads" }.Where(n => reader.Package.Params?.ContainsKey(n) != true))
        {
            reader.Issues.Error(reader.ParamPath(name), $"Missing required parameter {name} (or give package.terminals).");
        }

        foreach (string name in new[] { "b", "L" }.Where(n => !reader.Package.Dims.ContainsKey(n)))
        {
            reader.Issues.Error(reader.DimPath(name), $"Missing required dimension {name} (or give package.terminals).");
        }

        if (reader.Failed)
        {
            return null;
        }

        int left = reader.Int("leftLeads"), right = reader.Int("rightLeads");
        foreach ((string name, int count) in new[] { ("leftLeads", left), ("rightLeads", right) })
        {
            if (count < 1 || count > MaxLeadsPerSide)
            {
                reader.Issues.Error(reader.ParamPath(name), $"{name} must be between 1 and {MaxLeadsPerSide}.");
            }
        }

        Dimension b = reader.Positive("b"), l = reader.Positive("L"), b2 = reader.OptionalDim("b2") is not null ? reader.Positive("b2") : b;
        reader.WantTolerance("b");
        reader.WantTolerance("L");
        double pitch = 0;
        if (Math.Max(left, right) > 1)
        {
            if (!reader.Package.Dims.ContainsKey("e"))
            {
                reader.Issues.Error(reader.DimPath("e"), "Missing required dimension e: the lead pitch, with more than one lead on a side.");
                return null;
            }

            pitch = reader.Positive("e").Nominal;
        }

        if (reader.Failed)
        {
            return null;
        }

        var leads = new List<(string, PackageSide, double, Dimension, Dimension)>();
        int n = 0;
        for (int i = 0; i < left; i++)
        {
            leads.Add(((++n).ToString(CultureInfo.InvariantCulture), PackageSide.Left, Math.Round((((left - 1) / 2.0) - i) * pitch, 6), b, l));
        }

        for (int i = 0; i < right; i++)
        {
            leads.Add(((++n).ToString(CultureInfo.InvariantCulture), PackageSide.Right, Math.Round((i - ((right - 1) / 2.0)) * pitch, 6), b2, l));
        }

        return leads;
    }

    /// <summary>Leads placed one by one (package.terminals), on the left and right sides.</summary>
    private static List<(string, PackageSide, double, Dimension, Dimension)>? Placed(PackageReader reader, List<TerminalDefinition> list)
    {
        string root = $"{reader.Path}.terminals";
        foreach (string name in new[] { "e", "b", "b2", "L" }.Where(reader.Package.Dims.ContainsKey))
        {
            reader.Issues.Error(reader.DimPath(name), $"package.terminals places the leads: leave out {name} (give each terminal's width and length).");
        }

        foreach (string name in new[] { "leftLeads", "rightLeads" }.Where(n => reader.Package.Params?.ContainsKey(n) == true))
        {
            reader.Issues.Error(reader.ParamPath(name), $"package.terminals places the leads: leave out {name}.");
        }

        if (list.Count > 2 * MaxLeadsPerSide)
        {
            reader.Issues.Error(root, $"At most {2 * MaxLeadsPerSide} terminals are supported.");
            return null;
        }

        var numbers = new HashSet<string>(StringComparer.Ordinal);
        var leads = new List<(string, PackageSide, double, Dimension, Dimension)>();
        for (int i = 0; i < list.Count; i++)
        {
            TerminalDefinition t = list[i];
            string path = $"{root}[{i}]";
            string number = t.Number ?? (i + 1).ToString(CultureInfo.InvariantCulture);
            if (t.Side is not (TerminalSide.Left or TerminalSide.Right))
            {
                reader.Issues.Error($"{path}.side", "A flat-lead package's leads stand out of its left and right ends.");
                continue;
            }

            foreach ((string name, Dimension size) in new[] { ("width", t.Width), ("length", t.Length) })
            {
                if (!(size.Min > 0) || size.Min > size.Nominal + 1e-9 || size.Nominal > size.Max + 1e-9 || size.Max > 1000)
                {
                    reader.Issues.Error($"{path}.{name}", $"The terminal's {name} must be greater than zero, with min ≤ nom ≤ max (got {size}).");
                }
            }

            if (!double.IsFinite(t.Offset) || Math.Abs(t.Offset) > 1000)
            {
                reader.Issues.Error($"{path}.offset", "The terminal's offset must be a finite distance from the moulding's centre.");
            }

            if (t.Corners is { Count: > 0 } || t.Castellation is not null)
            {
                reader.Issues.Error(path, "A flat-lead package's leads take no corners or castellations.");
            }

            if (string.IsNullOrWhiteSpace(number) || !numbers.Add(number))
            {
                reader.Issues.Error($"{path}.number", $"Terminal number '{number}' is empty or already used.");
            }

            leads.Add((number, t.Side == TerminalSide.Left ? PackageSide.Left : PackageSide.Right, t.Offset, t.Width, t.Length));
        }

        return reader.Failed ? null : leads;
    }
}
