using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Footprints;

/// <summary>One generated land pattern variant, with how it was calculated.</summary>
/// <param name="Footprint">The footprint, in the machine frame.</param>
/// <param name="Notes">How the lands were derived (IPC calculation lines or the manufacturer source).</param>
public sealed record FootprintResult(Footprint Footprint, IReadOnlyList<string> Notes);

/// <summary>
/// Generates a package's footprints: the manufacturer's recommended land pattern when the
/// definition gives one, and the IPC-7351 least, nominal and most density levels, each drawn in
/// IPC zero orientation and then turned so pin 1 sits where the definition says.
/// </summary>
public static class FootprintGenerator
{
    /// <summary>Generates every variant.</summary>
    /// <param name="package">The package geometry.</param>
    /// <param name="baseName">The footprint name before the variant suffix.</param>
    /// <param name="manufacturer">The manufacturer land pattern, if any.</param>
    /// <param name="rotation">The rotation into the machine frame.</param>
    /// <param name="body">The 3D body in IPC zero orientation, attached to every variant, or null.</param>
    /// <param name="profile">The style profile.</param>
    /// <param name="issues">Collects problems.</param>
    public static IReadOnlyList<FootprintResult> Generate(PackageGeometry package, string baseName, ManufacturerLandPattern? manufacturer, Rotation rotation, StyleProfile profile, IssueList issues, FootprintBody? body = null)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(baseName);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(issues);
        FootprintStyle style = profile.Footprint;
        IpcDataSet data = IpcDataSet.Get(style.IpcDataSet);
        var results = new List<FootprintResult>();

        if (manufacturer is not null)
        {
            LandPattern lands = LandPatterns.FromManufacturer(package, manufacturer, style, issues);
            if (lands.Pads.Count > 0)
            {
                // The manufacturer gives no courtyard: use the nominal density level's excess.
                double excess = IpcCalculator.Calculate(package, FootprintVariant.IpcNominal, style, data, new IssueList()).CourtyardExcess;
                string note = $"Manufacturer land pattern{(manufacturer.Source is { Length: > 0 } s ? $" ({s})" : "")}; courtyard excess {excess} (IPC nominal).";
                results.Add(Assemble(package, baseName, FootprintVariant.Manufacturer, lands, excess, rotation, profile, body, [note]));
            }
        }

        foreach (FootprintVariant variant in new[] { FootprintVariant.IpcLeast, FootprintVariant.IpcNominal, FootprintVariant.IpcMost })
        {
            IpcLandPattern pattern = IpcCalculator.Calculate(package, variant, style, data, issues);
            LandPattern lands = LandPatterns.FromIpc(package, pattern, style, issues);
            var notes = pattern.Rows.Select(r => $"{variant.Id()} {r.Row.Side.ToString().ToLowerInvariant()}: {r.Explanation}").ToList();
            results.Add(Assemble(package, baseName, variant, lands, pattern.CourtyardExcess, rotation, profile, body, notes));
        }

        CheckClearances(results, style, issues);
        return results;
    }

    private static FootprintResult Assemble(PackageGeometry package, string baseName, FootprintVariant variant, LandPattern lands, double courtyardExcess, Rotation rotation, StyleProfile profile, FootprintBody? body, IReadOnlyList<string> notes)
    {
        var graphics = FootprintGraphics.Draw(package, lands.Pads, courtyardExcess, profile.Footprint).Concat(lands.PasteApertures).ToList();
        string suffix = profile.Naming.VariantSuffixes.GetValueOrDefault(variant.Id(), "");
        var footprint = new Footprint(baseName + suffix, variant)
        {
            Height = package.Height,
            Pads = lands.Pads,
            Graphics = graphics,
            Body = body,
        };
        return new FootprintResult(footprint.Rotated(rotation), notes);
    }

    private static void CheckClearances(IReadOnlyList<FootprintResult> results, FootprintStyle style, IssueList issues)
    {
        foreach (Footprint fp in results.Select(r => r.Footprint))
        {
            IReadOnlyList<Pad> pads = fp.Pads;
            for (int i = 0; i < pads.Count; i++)
            {
                for (int j = i + 1; j < pads.Count; j++)
                {
                    if (pads[i].Designator == pads[j].Designator)
                    {
                        // Lands of one terminal (a lead and its tab) may touch.
                        continue;
                    }

                    Rect2 a = pads[i].Bounds, b = pads[j].Bounds;
                    double gap = Math.Max(Math.Max(b.Min.X - a.Max.X, a.Min.X - b.Max.X), Math.Max(b.Min.Y - a.Max.Y, a.Min.Y - b.Max.Y));
                    if (gap < style.MinPadSpacing - 1e-6)
                    {
                        issues.Warning("package", $"{fp.Name}: pads {pads[i].Designator} and {pads[j].Designator} are {Snap.Clean(gap)} mm apart, less than the {style.MinPadSpacing} mm minimum.");
                    }
                }
            }
        }
    }
}
