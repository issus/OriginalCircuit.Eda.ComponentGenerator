using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// SOT-223 style packages: gull-wing leads on the left and a wide tab lead centred on the right
/// (pin <c>pinsPerSide + 1</c>). IPC zero orientation: pin 1 at the top of the left row.
/// </summary>
public sealed class Sot223Family : PackageFamily
{
    /// <inheritdoc/>
    public override string Id => "sot-223";

    /// <inheritdoc/>
    public override string Title => "SOT-223";

    /// <inheritdoc/>
    public override string Description =>
        "Gull-wing leads on one side and a wide tab lead opposite. Draw it with the leads on the left (pin 1 at the top) and the tab on the right; the tab is pin pinsPerSide + 1.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Body length along the leads"),
        new("E1", "Body width (without leads)"),
        new("E", "Overall span from lead tip to tab tip"),
        new("A", "Seated height (maximum)"),
        new("A1", "Standoff", Required: false),
        new("e", "Lead pitch"),
        new("b", "Lead width"),
        new("b2", "Tab lead width"),
        new("c", "Lead thickness (for the 3D body)", Required: false),
        new("L", "Foot length (JEDEC L)"),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("pinsPerSide", ParameterType.Integer, "Leads on the left side (3 for SOT-223, 5 for SOT-223-5)", Required: true),
    ];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e1 = reader.Positive("E1"), e = reader.Positive("E"), a = reader.Positive("A");
        Dimension pitch = reader.Positive("e"), b = reader.Positive("b"), b2 = reader.Positive("b2"), l = reader.Positive("L");
        Dimension a1 = reader.OptionalDim("A1") ?? Dimension.Exact(0.1);
        int perSide = reader.Int("pinsPerSide");
        if (perSide is < 1 or > 16)
        {
            reader.Issues.Error(reader.ParamPath("pinsPerSide"), "pinsPerSide must be between 1 and 16.");
            return null;
        }

        if (e.Nominal <= e1.Nominal)
        {
            reader.Issues.Error(reader.DimPath("E"), $"The lead span E ({e}) must exceed the body width E1 ({e1}).");
            return null;
        }

        var left = LeadLayout.Offsets(PackageSide.Left, perSide, pitch.Nominal).Select((o, i) => new Lead((i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), o)).ToList();
        var tab = new Lead((perSide + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), 0);
        Dimension tip = e.Scale(0.5);
        return new PackageGeometry(Id, e1, d, a.Max,
        [
            new LeadRow(PackageSide.Left, LeadType.GullWing, tip, l, b, left),
            new LeadRow(PackageSide.Right, LeadType.GullWing, tip, l, b2, [tab]),
        ]) { Standoff = a1.Nominal };
    }
}

/// <summary>
/// SOT-143 and SOT-343: four gull-wing leads, one on the left wider than the rest. Pins 1 and 2 on
/// the left (pin 1 at the top), 3 and 4 on the right (4 at the top). The narrow pins sit at ±e/2,
/// the wide one e1 from the other left pin: pin 1 e1 above pin 2 (JEDEC SOT-143, NXP SOT343R), or,
/// with widePin 2, pin 2 e1 below pin 1 (Infineon SOT343, the mirror image).
/// </summary>
public sealed class Sot143Family : PackageFamily
{
    /// <inheritdoc/>
    public override string Id => "sot-143";

    /// <inheritdoc/>
    public override string Title => "SOT-143 / SOT-343";

    /// <inheritdoc/>
    public override string Description =>
        "Four gull-wing leads, one wide. Draw it with pins 1 (top) and 2 on the left, 3 (bottom) and 4 on the right; the narrow pins sit at ±e/2 and the wide one (pin 1, or pin 2 with widePin 2) is e1 from the other left pin.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Body length along the leads"),
        new("E1", "Body width (without leads)"),
        new("E", "Overall span from lead tip to lead tip"),
        new("A", "Seated height (maximum)"),
        new("A1", "Standoff", Required: false),
        new("e", "Pitch between pins 3 and 4 (and between the narrow left pin and the centre line, doubled)"),
        new("e1", "Pitch from the narrow left pin to the wide one (default: the wide lead flush with the outer edge of the lead across from it, e + (b - b1)/2, as SOT343 drawings that give no e1 show it)", Required: false),
        new("b", "Lead width"),
        new("b1", "Width of the wide pin"),
        new("c", "Lead thickness (for the 3D body)", Required: false),
        new("L", "Foot length (JEDEC L)"),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("widePin", ParameterType.Integer, "Which left pin is the wide one: 1 (the default, JEDEC SOT-143) or 2 (Infineon SOT343, whose wide lead is pin 2 at the bottom left)"),
    ];

    /// <summary>The wide pin, 1 or 2, from params.widePin.</summary>
    public static int WidePin(PackageDefinition package) =>
        package is { Params: { } ps } && ps.TryGetValue("widePin", out System.Text.Json.JsonElement v) && v.TryGetInt32(out int n) ? n : 1;

    /// <summary>The pitch from the narrow left pin to the wide one: e1, or the wide lead flush with the outer edge of the lead across from it.</summary>
    public static double Pitch1(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return package.Dims.TryGetValue("e1", out Dimension e1) ? e1.Nominal : Pitch1(package.Dims["e"].Nominal, package.Dims["b"].Nominal, package.Dims["b1"].Nominal);
    }

    private static double Pitch1(double e, double b, double b1) => Math.Round(e + ((b - b1) / 2), 6);

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e1 = reader.Positive("E1"), e = reader.Positive("E"), a = reader.Positive("A");
        Dimension pitch = reader.Positive("e"), b = reader.Positive("b"), b1 = reader.Positive("b1"), l = reader.Positive("L");
        Dimension? given = reader.OptionalDim("e1");
        Dimension a1 = reader.OptionalDim("A1") ?? Dimension.Exact(0.1);
        int wide = reader.Int("widePin", 1);
        if (wide is not (1 or 2))
        {
            reader.Issues.Error(reader.ParamPath("widePin"), "widePin is 1 or 2: the wide lead is one of the left pins.");
            return null;
        }

        if (given is { } g && !(g.Nominal > 0))
        {
            reader.Issues.Error(reader.DimPath("e1"), "e1 must be greater than zero.");
            return null;
        }

        // Without e1 the wide lead's outer edge lines up with the outer edge of the lead across
        // from it (request 20261217-0400: neither SOT343 drawing, Qorvo's nor Infineon's, gives e1).
        double e1Value = given?.Nominal ?? Pitch1(pitch.Nominal, b.Nominal, b1.Nominal);
        if (given is null)
        {
            reader.Issues.Info(reader.DimPath("e1"), FormattableString.Invariant($"e1 is not given: {e1Value} mm, the wide lead flush with the outer edge of the lead across from it (e + (b - b1)/2)."));
        }

        double half = pitch.Nominal / 2;
        Dimension tip = e.Scale(0.5);
        Lead[] left = wide == 1
            ? [new Lead("1", Math.Round(-half + e1Value, 9), b1), new Lead("2", -half)]
            : [new Lead("1", half), new Lead("2", Math.Round(half - e1Value, 9), b1)];
        return new PackageGeometry(Id, e1, d, a.Max,
        [
            new LeadRow(PackageSide.Left, LeadType.GullWing, tip, l, b, left),
            new LeadRow(PackageSide.Right, LeadType.GullWing, tip, l, b, [new Lead("3", -half), new Lead("4", half)]),
        ]) { Standoff = a1.Nominal };
    }
}
