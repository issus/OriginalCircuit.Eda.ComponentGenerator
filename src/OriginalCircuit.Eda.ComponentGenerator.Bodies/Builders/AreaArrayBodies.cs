using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using OriginalCircuit.Mech.STEP.Components;
using StepDim = OriginalCircuit.Mech.STEP.Components.Dim;

namespace OriginalCircuit.Eda.ComponentGenerator.Bodies.Builders;

/// <summary>
/// Ball grid array bodies, from the STEP library's <see cref="OriginalCircuit.Mech.STEP.Components.Bga"/>
/// template. It names and places the balls as the <c>bga</c> family does (JEDEC row letters, A1 at
/// the top left seen from above, D along Y and E along X), so the definition maps across directly.
/// </summary>
internal static class AreaArrayBodies
{
    /// <summary>The template for a <c>bga</c> definition.</summary>
    /// <exception cref="ArgumentException">The definition does not describe a ball grid.</exception>
    public static PackageTemplate Bga(PackageDefinition p, string name, Palette palette)
    {
        // The family supplies the ball height when the drawing gives none (0.6 × b), and reports it.
        var issues = new IssueList();
        BallGrid grid = new BgaFamily().Describe(p, issues)?.Grid
            ?? throw new ArgumentException("The ball grid could not be read: " + string.Join("; ", issues.All.Select(i => i.Message)));
        StepDim a1 = p.Dims.TryGetValue("A1", out Dimension given)
            ? BodyGenerator.ToDim(given)
            : StepDim.Assumed(grid.BallHeight, "0.6 × the ball diameter");

        // A wafer-level die with balls takes A3 as its backside coating, over the die's A2: the
        // template's A2 is the die and its coat together (request 20261221-2300 item 1).
        bool wafer = Str(p, "kind") == "wafer-level";
        bool pillars = Str(p, "terminals") is "pillar" or "bump";
        Dimension? coat = wafer && !pillars && p.Dims.TryGetValue("A3", out Dimension c) ? c : null;
        StepDim? body = p.Dims.TryGetValue("A2", out Dimension a2)
            ? coat is { } over ? new StepDim(Math.Round(a2.Nominal + over.Nominal, 6), Math.Round(a2.Min + over.Nominal, 6), Math.Round(a2.Max + over.Nominal, 6)) : BodyGenerator.ToDim(a2)
            : null;

        // ST draws the substrate (A2) and the mould cap over it (A4) apart (request 20261222-0230
        // item 11): the template's A2 is the two together, its substrate A2 alone.
        Dimension? substrate = null;
        if (!wafer && p.Dims.TryGetValue("A4", out Dimension mould) && p.Dims.TryGetValue("A2", out Dimension laminate))
        {
            substrate = laminate;
            body = new StepDim(Math.Round(laminate.Nominal + mould.Nominal, 6), Math.Round(laminate.Min + mould.Min, 6), Math.Round(laminate.Max + mould.Max, 6));
        }

        return new Bga
        {
            Name = name,
            Construction = Str(p, "kind") switch { "wafer-level" => BgaConstruction.WaferLevel, "lidded" => BgaConstruction.Lidded, "bare-die" => BgaConstruction.BareDie, _ => BgaConstruction.Moulded },

            // The cap, lid or die on the substrate and a window BGA's underside strip (requests
            // 20261219-2300 item 1, 20261221-2230; STEP 8137f9c).
            CapD = Opt(p, "Dc"), CapE = Opt(p, "Ec") ?? Opt(p, "Dc"), CapCornerRadius = Opt(p, "Rc"),
            CapDraft = Num(p, "capDraft") is double capDraft ? new StepDim(capDraft) : null,
            LidFlangeThickness = Opt(p, "Tf"), LidTopD = Opt(p, "Dt"), LidTopE = Opt(p, "Et") ?? Opt(p, "Dt"),
            UndersideStripWidth = Opt(p, "Ws"), UndersideStripHeight = Opt(p, "Hs"), UndersideStripLength = Opt(p, "Ls"), UndersideStripX = Opt(p, "Xs"),
            D = BodyGenerator.ToDim(p.Dims["D"]),
            E = BodyGenerator.ToDim(p.Dims["E"]),
            A = BodyGenerator.ToDim(p.Dims["A"]),
            A1 = a1,
            A2 = body,
            CoatingThickness = coat is { } backside ? BodyGenerator.ToDim(backside) : null,
            SubstrateThickness = substrate is { } s ? BodyGenerator.ToDim(s) : null,
            BallDiameter = BodyGenerator.ToDim(p.Dims["b"]),
            Pitch = BodyGenerator.ToDim(p.Dims["e"]),
            RowPitch = p.Dims.TryGetValue("eD", out Dimension rowPitch) ? BodyGenerator.ToDim(rowPitch) : null,
            Rows = Int(p, "rows"),
            Columns = Int(p, "columns"),
            // The template's chequerboard starts at A1; one starting at A2 (ST B0KC) is the plain grid
            // with the A1 phase's places omitted.
            Omit = Omitted(p) is { Count: > 0 } omit ? omit : null,
            Staggered = Staggered(p) && Str(p, "staggerStart") != "A2",
            // A flat bump (EPC's dies) is drawn as a round post: the pillar template with its corners
            // rounded to half its side, a cylinder b wide and A1 high.
            // A domed bump (bumpShape ball; request 20261215-0100) is a ball b across cut off at A1.
            TerminalShape = Str(p, "terminals") is "pillar" || (Str(p, "terminals") == "bump" && Str(p, "bumpShape") != "ball") ? BgaTerminalShape.Pillar : BgaTerminalShape.Ball,
            PillarCornerRadius = Str(p, "terminals") == "bump" && Str(p, "bumpShape") != "ball" ? StepDim.Derived(p.Dims["b"].Nominal / 2, "a round bump: half its width")
                : p.Dims.TryGetValue("R", out Dimension radius) ? BodyGenerator.ToDim(radius) : null,
            PillarCapHeight = coat is null && p.Dims.TryGetValue("A3", out Dimension capHeight) ? BodyGenerator.ToDim(capHeight) : null,
            PillarCapDiameter = p.Dims.TryGetValue("b1", out Dimension capDiameter) ? BodyGenerator.ToDim(capDiameter) : null,
            FirstColumnOffset = p.Dims.TryGetValue("F", out Dimension f) ? BodyGenerator.ToDim(f) : null,
            FirstRowOffset = p.Dims.TryGetValue("G", out Dimension g) ? BodyGenerator.ToDim(g) : null,
        };
    }

    /// <summary>
    /// Builds a die family body: a plain silicon block on its bumps and bars, each placed as the
    /// definition gives it (request 20261214-1000). The die's thickness is A2, or A − A1.
    /// </summary>
    public static PackageTemplate Die(PackageDefinition p, string name, Palette palette)
    {
        List<DieBumpDefinition> bumps = p.Bumps ?? [];
        IReadOnlyList<string> names = DieTerminalNames(p);
        Dimension a = p.Dims["A"], a1 = p.Dims["A1"];
        StepDim thickness = p.Dims.TryGetValue("A2", out Dimension a2)
            ? BodyGenerator.ToDim(a2)
            : StepDim.Derived(Math.Round(a.Max - a1.Nominal, 6), "A − A1");
        return new BumpedDie
        {
            Name = name,
            D = BodyGenerator.ToDim(p.Dims["D"]),
            E = BodyGenerator.ToDim(p.Dims["E"]),
            DieThickness = thickness,
            BumpHeight = BodyGenerator.ToDim(a1),
            BumpShape = Str(p, "bumpShape") == "ball" ? DieBumpShape.Spherical : DieBumpShape.Flat,
            Terminals = [.. bumps.Select((bump, i) => bump.Length is double length
                ? DieTerminal.Bar(names[i], bump.X, bump.Y, length, bump.Width, bump.Rotation ?? 0)
                : DieTerminal.Bump(names[i], bump.X, bump.Y, bump.Width))],
        };
    }

    /// <summary>
    /// The 3D model's name for each of a die's bumps, in order: its pad number, or for a second or
    /// later bump of one number the number and its count ("S#2"), as the template's terminals each
    /// need a name of their own.
    /// </summary>
    public static IReadOnlyList<string> DieTerminalNames(PackageDefinition p)
    {
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var names = new List<string>();
        foreach (DieBumpDefinition bump in p.Bumps ?? [])
        {
            int n = seen[bump.Number] = seen.GetValueOrDefault(bump.Number) + 1;
            names.Add(n == 1 ? bump.Number : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{bump.Number}#{n}"));
        }

        return names;
    }

    /// <summary>
    /// The 3D model's name for the bump a die's orientation dot marks (params.markPad, default pad
    /// 1; request 20261215-0100): its first bump of that number, or null (the top-left corner) when
    /// there is none.
    /// </summary>
    public static string? DieMarkTerminal(PackageDefinition p)
    {
        string pad = Str(p, "markPad") ?? "1";
        int index = (p.Bumps ?? []).FindIndex(b => b.Number == pad);
        return index < 0 ? null : DieTerminalNames(p)[index];
    }

    private static bool Staggered(PackageDefinition p) =>
        p.Params is not null && p.Params.TryGetValue("staggered", out JsonElement staggered) && staggered.ValueKind == JsonValueKind.True;

    private static List<string> Omitted(PackageDefinition p)
    {
        List<string> omit = Strings(p, "omit");
        if (Staggered(p) && Str(p, "staggerStart") == "A2")
        {
            int rows = Int(p, "rows"), columns = Int(p, "columns");
            omit.AddRange(Enumerable.Range(0, rows).SelectMany(r => Enumerable.Range(0, columns).Where(c => (r + c) % 2 == 0)
                .Select(c => BgaFamily.RowName(r) + (c + 1).ToString(System.Globalization.CultureInfo.InvariantCulture))));
        }

        return omit;
    }

    private static int Int(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.TryGetInt32(out int v) ? v : 0;

    private static string? Str(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;

    private static StepDim? Opt(PackageDefinition p, string key) => p.Dims.TryGetValue(key, out Dimension d) ? BodyGenerator.ToDim(d) : null;

    private static double? Num(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.Number && e.TryGetDouble(out double v) ? v : null;

    private static List<string> Strings(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.Array
            ? [.. e.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!)]
            : [];
}
