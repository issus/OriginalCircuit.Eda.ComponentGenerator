using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// The reading shared by the ceramic crystal and oscillator families. Dimensions are entered as
/// the datasheet's top view shows them: L across the drawing (the side with pins 1 and 2), W up it,
/// pin 1 at the bottom left. Drawings give each pad's size and the gaps between the pads; the
/// families take the pad size and the centre pitch (the gap plus the pad), as the STEP library's
/// CrystalPackage template does.
/// </summary>
internal static class CrystalReading
{
    private static readonly string[] s_terminations = ["no-lead", "bottom-only", "castellated"];

    public static IReadOnlyList<DimensionSpec> Dimensions(bool four) =>
    [
        new("L", "Body length, across the drawing's top view (the side with pins 1 and 2)"),
        new("W", "Body width, up the drawing's top view"),
        new("A", "Height, from the pads' undersides to the top of the lid (a drawing usually gives only a maximum)"),
        new("A1", "How far the pads stand proud of the ceramic (default 0.02)", Required: false),
        new("Lp", "Pad size along L"),
        new("Wp", "Pad size along W"),
        new("eL", "Pad centre pitch along L: the gap between the pads plus Lp"),
        .. four ? new DimensionSpec[] { new("eW", "Pad centre pitch along W: the gap between the pads plus Wp") } : [],
        new("R", "Radius of the plated quarter-round castellations in the base's corners (0 for none; default proportional, 3D model only)", Required: false),
        new("C", "Chamfer on the index pad's inner corner, seen from below (3D model only; default a quarter of the smaller pad side on four-pad parts; 0 for none)", Required: false),
        new("Ts", "Thickness of the seal ring between the ceramic and the lid (3D model only; default min(0.12, 0.1 A))", Required: false),
        new("Tl", "Thickness of the lid (3D model only; default min(0.10, 0.08 A))", Required: false),
        new("Sl", "How far the lid stops short of the body's edge, all round (3D model only; default 6 % of the smaller body side, 0.12 to 0.35)", Required: false),
        new("Rl", "Radius of the lid's corners in plan (3D model only; default 8 % of the lid's smaller side, or more to clear the castellations; 0 for square)", Required: false),
    ];

    /// <summary>The terminations parameter, whose IPC-7351 table defaults by family: see <see cref="Crystal2Family"/> and <see cref="Crystal4Family"/>.</summary>
    public static ParameterSpec Terminations(string fallback) => new("terminations", ParameterType.String,
        $"Which IPC-7351 fillet goals the lands use: no-lead (Table 3-14: toe only, no heel), bottom-only (Table 3-8: toe and heel) or castellated (Table 3-9). Default {fallback}.", Allowed: s_terminations);

    /// <summary>The body and pad dimensions, checked; null after an error.</summary>
    public static (Dimension L, Dimension W, Dimension A, Dimension Lp, Dimension Wp, Dimension EL, Dimension? EW, LeadType Type)? Read(PackageReader reader, bool four, string fallback)
    {
        Dimension l = reader.Positive("L"), w = reader.Positive("W"), a = reader.Positive("A");
        Dimension lp = reader.Positive("Lp"), wp = reader.Positive("Wp"), el = reader.Positive("eL");
        Dimension? ew = four ? reader.Positive("eW") : null;
        foreach (string optional in new[] { "A1", "R", "C", "Sl", "Rl" })
        {
            if (reader.OptionalDim(optional) is { Min: < 0 })
            {
                reader.Issues.Error(reader.DimPath(optional), $"{optional} must not be negative.");
            }
        }

        foreach (string thickness in new[] { "Ts", "Tl" })
        {
            if (reader.OptionalDim(thickness) is { Min: <= 0 })
            {
                reader.Issues.Error(reader.DimPath(thickness), $"{thickness} must be more than 0.");
            }
        }

        LeadType type = reader.String("terminations", fallback) switch
        {
            "castellated" => LeadType.Castellated,
            "bottom-only" => LeadType.BottomOnly,
            _ => LeadType.SmallOutlineNoLead,
        };
        if (reader.Failed)
        {
            return null;
        }

        // The same checks as the STEP template, reported against the dimensions.
        double smaller = Math.Min(l.Nominal, w.Nominal), inset = reader.OptionalDim("Sl")?.Nominal ?? 0;
        if (2 * inset >= smaller)
        {
            reader.Issues.Error(reader.DimPath("Sl"), $"A lid {PackageReader.F(inset)} in from each edge leaves nothing of the {PackageReader.F(smaller)} side.");
            return null;
        }

        if (reader.OptionalDim("Rl") is { } round && 2 * round.Nominal >= smaller - (2 * inset))
        {
            reader.Issues.Error(reader.DimPath("Rl"), $"Lid corners of radius {PackageReader.F(round.Nominal)} are too large for a lid {PackageReader.F(smaller - (2 * inset))} across.");
            return null;
        }

        if (el.Nominal <= lp.Nominal)
        {
            reader.Issues.Error(reader.DimPath("eL"), $"Pads {PackageReader.F(lp.Nominal)} long overlap at a pitch of {PackageReader.F(el.Nominal)}: eL is the gap plus Lp.");
            return null;
        }

        if (ew is { } pitchW && pitchW.Nominal <= wp.Nominal)
        {
            reader.Issues.Error(reader.DimPath("eW"), $"Pads {PackageReader.F(wp.Nominal)} wide overlap at a pitch of {PackageReader.F(pitchW.Nominal)}: eW is the gap plus Wp.");
            return null;
        }

        if ((el.Nominal + lp.Nominal) / 2 > (l.Nominal / 2) + 1e-9)
        {
            reader.Issues.Error(reader.DimPath("eL"), "The pads reach past the body's ends: check eL and Lp against L.");
            return null;
        }

        if (((ew?.Nominal ?? 0) + wp.Nominal) / 2 > (w.Nominal / 2) + 1e-9)
        {
            reader.Issues.Error(reader.DimPath(four ? "eW" : "Wp"), "The pads reach past the body's sides: check them against W.");
            return null;
        }

        return (l, w, a, lp, wp, el, ew, type);
    }

    /// <summary>From the body centre to a pad's outer edge, along a pitch: half the pitch plus half the pad.</summary>
    public static Dimension Tip(Dimension pitch, Dimension pad) => DimensionMath.Sum(pitch, pad).Scale(0.5);
}

/// <summary>
/// Two-pad ceramic SMD crystals (3215 tuning-fork crystals and larger): a pad across each end of a
/// ceramic base under a sealed lid. IPC zero orientation: the pads along X, pin 1 on the left.
/// IPC-7351 (2005) has no table for these packages. Their pads lie under the body with a wide gap
/// between them, so Table 3-8 (bottom only, toe and heel) is the default: at the nominal level its
/// 0.35 heel matches the makers' recommended lands (Abracon ABS07: 1.1 gap for a 1.8 gap between
/// the pads).
/// </summary>
public sealed class Crystal2Family : PackageFamily
{
    /// <inheritdoc/>
    public override string Id => "crystal-2";

    /// <inheritdoc/>
    public override string Title => "Ceramic SMD crystal, two pads";

    /// <inheritdoc/>
    public override string Description =>
        "Ceramic crystal with a pad across each end. Enter the drawing's top view: L along the pads' axis, W across it. " +
        "Lp and Wp are the pad sizes along L and W, eL the pads' centre distance (the gap between them plus Lp).";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } = CrystalReading.Dimensions(four: false);

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } = [CrystalReading.Terminations("bottom-only")];

    /// <inheritdoc/>
    public override string DesignatorPrefix => "Y";

    /// <inheritdoc/>
    public override bool IsTwoTerminal => true;

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        if (CrystalReading.Read(reader, four: false, "bottom-only") is not { } c)
        {
            return null;
        }

        return new PackageGeometry(Id, c.L, c.W, c.A.Max, TwoTerminal.Rows(c.Type, CrystalReading.Tip(c.EL, c.Lp), c.Lp, c.Wp))
        {
            Polarised = false,
            Standoff = 0,
        };
    }
}

/// <summary>
/// Four-pad ceramic SMD crystals and oscillators (2016 to 7050): a pad in each corner of a ceramic
/// base under a sealed lid. Entered as the drawing's top view shows it (pin 1 at the bottom left,
/// pins numbered anticlockwise), then turned a quarter turn clockwise into IPC zero orientation,
/// as the STEP library's template builds it: pin 1 at the top left, pins 1 and 2 down the left,
/// 3 and 4 up the right, L along Y. IPC-7351 (2005) has no table for these packages. The pads sit
/// at the corners, close to the edges and as little as 0.5 apart, so Table 3-8's heel would close
/// the gaps; Table 3-14 (small outline no-lead: toe only) is the default, and at the nominal level
/// its 0.3 toe and zero heel match the makers' recommended lands (Abracon ABM8G).
/// </summary>
public sealed class Crystal4Family : PackageFamily
{
    private static readonly string[] s_marks = ["dot", "none"];

    /// <inheritdoc/>
    public override string Id => "crystal-4";

    /// <inheritdoc/>
    public override string Title => "Ceramic SMD crystal or oscillator, four pads";

    /// <inheritdoc/>
    public override string Description =>
        "Ceramic crystal, oscillator, TCXO or VCXO with a pad in each corner. Enter the drawing's top view: L across it with pins 1 and 2 along the bottom edge, pin 1 at the bottom left, W up it. " +
        "Lp and Wp are the pad sizes along L and W, eL and eW the pads' centre distances (each gap plus the pad). " +
        "The footprint is in IPC zero orientation, the drawing turned a quarter turn clockwise: pin 1 at the top left, L along Y.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } = CrystalReading.Dimensions(four: true);

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        CrystalReading.Terminations("no-lead"),
        new("mark", ParameterType.String, "The pin-1 mark on the lid: dot (default) or none (most four-pad crystals)", Allowed: s_marks),
        new("chamferedPad", ParameterType.Integer, "The pad whose inner corner carries the index chamfer C (default 1; ECS ECX-1637B chamfers pad 4), for the 3D model"),
    ];

    /// <inheritdoc/>
    public override string DesignatorPrefix => "Y";

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        _ = reader.String("mark", "dot");
        if (reader.Int("chamferedPad", 1) is < 1 or > 4)
        {
            reader.Issues.Error(reader.ParamPath("chamferedPad"), "chamferedPad must name one of the four pads, 1 to 4.");
            return null;
        }

        if (CrystalReading.Read(reader, four: true, "no-lead") is not { } c)
        {
            return null;
        }

        // The drawing's bottom edge (pins 1 and 2) turns to the left and its top edge (3 and 4)
        // to the right; along each row, pin 1 and pin 4 move up to +Y (the drawing's −X).
        Dimension tip = CrystalReading.Tip(c.EW!.Value, c.Wp);
        double half = c.EL.Nominal / 2;
        LeadRow[] rows =
        [
            new(PackageSide.Left, c.Type, tip, c.Wp, c.Lp, [new Lead("1", half), new Lead("2", -half)]),
            new(PackageSide.Right, c.Type, tip, c.Wp, c.Lp, [new Lead("3", -half), new Lead("4", half)]),
        ];
        return new PackageGeometry(Id, c.W, c.L, c.A.Max, rows) { Standoff = 0 };
    }
}
