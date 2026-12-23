using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>What a chip component is.</summary>
public enum ChipComponentKind
{
    /// <summary>A thick- or thin-film chip resistor.</summary>
    Resistor,

    /// <summary>A multilayer ceramic capacitor.</summary>
    Capacitor,

    /// <summary>A multilayer chip inductor or ferrite bead.</summary>
    Inductor,
}

/// <summary>
/// Rectangular two-terminal chip components (EIA 01005 to 2512): L × W × H with a termination
/// at each end. IPC zero orientation: terminals along X, pin 1 on the left.
/// </summary>
public sealed class ChipFamily : PackageFamily
{
    private static readonly Dictionary<string, string> s_imperial = new(StringComparer.Ordinal)
    {
        ["0402"] = "01005", ["0603"] = "0201", ["1005"] = "0402", ["1608"] = "0603", ["2012"] = "0805",
        ["2520"] = "1008", ["3216"] = "1206", ["3225"] = "1210", ["4532"] = "1812", ["4564"] = "1825",
        ["5025"] = "2010", ["5750"] = "2220", ["6332"] = "2512",
    };

    /// <summary>Creates the family for one kind of chip component.</summary>
    public ChipFamily(ChipComponentKind kind) => Kind = kind;

    /// <summary>The kind of component.</summary>
    public ChipComponentKind Kind { get; }

    /// <inheritdoc/>
    public override string Id => Kind switch
    {
        ChipComponentKind.Resistor => "chip-resistor",
        ChipComponentKind.Capacitor => "chip-capacitor",
        _ => "chip-inductor",
    };

    /// <inheritdoc/>
    public override string Title => Kind switch
    {
        ChipComponentKind.Resistor => "Chip resistor",
        ChipComponentKind.Capacitor => "Chip capacitor (MLCC)",
        _ => "Chip inductor / ferrite bead",
    };

    /// <inheritdoc/>
    public override string TitleFor(PackageDefinition package) => IsFuse(package) ? "Chip fuse" : Title;

    /// <summary>
    /// Whether a chip-resistor is a fuse (params.kind fuse; request 20261221-1800: Bel Fuse C1T to C1H
    /// and the 2410 and 3912 square end-block fuses): it is described as a chip fuse, named FUSE, and
    /// its body is the STEP library's ceramic fuse, a white block rounded on every edge with flush
    /// silver ends (STEP 58f9c26).
    /// </summary>
    public static bool IsFuse(PackageDefinition package) =>
        package.Family == "chip-resistor" && package.Params is not null && package.Params.TryGetValue("kind", out System.Text.Json.JsonElement kind)
        && kind.ValueKind == System.Text.Json.JsonValueKind.String && kind.GetString() == "fuse";

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters => Kind == ChipComponentKind.Resistor
        ? [new("kind", ParameterType.String, "What the chip is: resistor (the default) or fuse, a ceramic chip fuse or square end-block fuse (Bel 0680L 2410, 0678L 3912), described as a chip fuse, named FUSE and drawn as a white ceramic block with flush silver ends", Allowed: ["resistor", "fuse"]), ChipSize.Parameter]
        : [ChipSize.Parameter];

    /// <inheritdoc/>
    public override string Description =>
        "Rectangular two-terminal chip (EIA 01005 to 2512). Drawn with the terminals at the left and right ends, pin 1 on the left. " +
        "Take L, W, H and the termination length T from the manufacturer's dimension table, with their tolerances.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions => Kind == ChipComponentKind.Resistor ? s_resistorDimensions : s_dimensions;

    private static readonly DimensionSpec[] s_dimensions =
    [
        new("L", "Length over the terminations, along the terminal axis"),
        new("W", "Width, across the terminal axis"),
        new("H", "Height above the board (T on some datasheets)"),
        new("T", "Termination length from each end, on the underside (a, l1 or L2 on some datasheets)"),
        TwoTerminal.GapSpec("T"),
    ];

    private static readonly DimensionSpec[] s_resistorDimensions =
    [
        .. s_dimensions,
        new("T1", "The top electrode's length from each end, when it differs from the underside's T (c on KOA drawings, where T is d): for the 3D body", Required: false),
    ];

    /// <inheritdoc/>
    public override string DesignatorPrefix => Kind switch
    {
        ChipComponentKind.Resistor => "R",
        ChipComponentKind.Capacitor => "C",
        _ => "L",
    };

    /// <inheritdoc/>
    public override bool IsTwoTerminal => true;

    /// <summary>The metric size code from the nominal length and width ("1608").</summary>
    public static string MetricCode(double length, double width) =>
        string.Create(CultureInfo.InvariantCulture, $"{Math.Round(length * 10):00}{Math.Round(width * 10):00}");

    /// <summary>The EIA imperial code for a metric code ("0603" for "1608"), or null if unknown.</summary>
    public static string? ImperialCode(string metric) => s_imperial.GetValueOrDefault(metric);

    /// <inheritdoc/>
    public override string? DefaultPackageName(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (!package.Dims.TryGetValue("L", out Dimension l) || !package.Dims.TryGetValue("W", out Dimension w))
        {
            return null;
        }

        string metric = MetricCode(l.Nominal, w.Nominal);
        string size = ImperialCode(metric) is string imperial ? $"{imperial}_{metric}" : metric;
        string prefix = IsFuse(package) ? "FUSE" : Kind switch { ChipComponentKind.Resistor => "RES", ChipComponentKind.Capacitor => "CAP", _ => "IND" };
        string name = $"{prefix} {size}";
        if (Kind != ChipComponentKind.Resistor && package.Dims.TryGetValue("H", out Dimension h))
        {
            // Capacitors and inductors of one case size come in several heights, each its own body.
            name += string.Create(CultureInfo.InvariantCulture, $" - {h.Max:0.0#}MM");
        }

        return name;
    }

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension l = reader.Positive("L"), w = reader.Positive("W"), h = reader.Positive("H"), t = reader.Positive("T");
        foreach (string name in new[] { "L", "W", "T" })
        {
            reader.WantTolerance(name);
        }

        if (t.Nominal * 2 >= l.Nominal && l.Nominal > 0)
        {
            reader.Issues.Error(reader.DimPath("T"), $"The terminations (2 × T = {PackageReader.F(2 * t.Nominal)}) must be shorter than the length L ({PackageReader.F(l.Nominal)}).");
        }
        else if (t.Max * 2 >= l.Min && l.Min > 0)
        {
            // YAGEO's 0201 BD case (L 0.6 ±0.15, L2 0.10–0.25) states a worst case that cannot happen:
            // the longest terminations on the shortest body would meet. The IPC calculation still runs
            // (Smin is then below zero, and the lands keep the minimum pad spacing).
            reader.Issues.Warning(reader.DimPath("T"), $"The worst case stated is self-inconsistent: 2 × T max ({PackageReader.F(2 * t.Max)}) is not shorter than L min ({PackageReader.F(l.Min)}). The lands are calculated from it as given; check them against the manufacturer's pattern.");
        }

        if (Kind == ChipComponentKind.Resistor)
        {
            // Read so an unknown kind is refused (IsFuse reads it after validation).
            _ = reader.String("kind");
        }

        if (Kind == ChipComponentKind.Resistor && reader.OptionalDim("T1") is { } top && (top.Min <= 0 || top.Nominal * 2 >= l.Nominal))
        {
            reader.Issues.Error(reader.DimPath("T1"), "The top electrodes (2 × T1) must be greater than zero and shorter than the length L.");
        }

        // IPC-7351 Tables 3-5 and 3-6 split chip components at 1608 (0603).
        Dimension? gap = TwoTerminal.StatedGap(reader, l, t, "T", out bool badGap);
        if (badGap)
        {
            return null;
        }

        LeadType type = ChipSize.Type(reader, l);
        Dimension tip = l.Scale(0.5);
        LeadRow left = new(PackageSide.Left, type, tip, t, w, [new Lead("1", 0)]);
        LeadRow right = new(PackageSide.Right, type, tip, t, w, [new Lead("2", 0)]);
        if (gap is not null)
        {
            (left, right) = (left with { InnerGap = gap }, right with { InnerGap = gap });
        }

        return new PackageGeometry(Id, l, w, h.Max, [left, right]) { Polarised = false };
    }
}
