using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Altium.Models.Sch;
using OriginalCircuit.Eda.Models.Pcb;
using OriginalCircuit.Eda.Models.Sch;
using OriginalCircuit.Eda.Primitives;

namespace OriginalCircuit.Eda.ComponentGenerator.Altium;

/// <summary>
/// Writes an Altium library as deterministic, human-readable text: every component and every
/// primitive with its public scalar properties (coordinates in millimetres). Used to inspect
/// existing libraries and as the structural form of golden-file tests, so a regression shows up
/// as a readable diff rather than a changed binary.
/// </summary>
public static class AltiumTextDump
{
    /// <summary>Properties never written: volatile identifiers and raw/opaque round-trip data.</summary>
    private static readonly HashSet<string> s_skipped = new(StringComparer.Ordinal)
    {
        "UniqueId", "Owner", "RawData", "AdditionalParameters", "Bounds", "StepData", "Diagnostics",
        "SnapPoints", "Area", "ItemGUID", "ItemRevisionGUID", "Identifier",
    };

    /// <summary>Options controlling a dump.</summary>
    /// <param name="IncludeDefaults">Write properties whose value equals the type's default (false, 0, null).</param>
    public sealed record Options(bool IncludeDefaults = false);

    /// <summary>Dumps a PcbLib.</summary>
    public static string Dump(PcbLibrary library, Options? options = null)
    {
        ArgumentNullException.ThrowIfNull(library);
        options ??= new Options();
        var sb = new StringBuilder();
        sb.Append("PcbLib components=").Append(library.Components.Count).Append(" models=").Append(library.Models.Count).Append('\n');
        foreach (PcbMechanicalLayer layer in library.MechanicalLayers.Layers.Where(l => l.Enabled || l.KindText is not null))
        {
            sb.Append("mechanical ").Append(layer.Number).Append(" name=\"").Append(layer.Name).Append("\" enabled=").Append(layer.Enabled)
                .Append(" kind=").Append(layer.KindText ?? "none").Append('\n');
        }

        foreach (PcbMechanicalLayerPair pair in library.MechanicalLayers.Pairs)
        {
            sb.Append("pair ").Append(pair.TopNumber).Append('/').Append(pair.BottomNumber).Append('\n');
        }

        foreach (PcbModel model in library.Models)
        {
            sb.Append("model");
            AppendScalars(sb, model, options);
            sb.Append(" stepBytes=").Append(Encoding.UTF8.GetByteCount(model.StepData)).Append('\n');
        }

        foreach (IPcbComponent component in library.Components)
        {
            sb.Append("\ncomponent");
            AppendScalars(sb, component, options);
            sb.Append('\n');
            if (component is PcbComponent pc)
            {
                AppendList(sb, "pad", pc.Pads, options);
                AppendList(sb, "track", pc.Tracks, options);
                AppendList(sb, "arc", pc.Arcs, options);
                AppendList(sb, "fill", pc.Fills, options);
                AppendList(sb, "region", pc.Regions, options);
                AppendList(sb, "text", pc.Texts, options);
                AppendList(sb, "via", pc.Vias, options);
                AppendList(sb, "body", pc.ComponentBodies, options);
            }
        }

        return sb.ToString();
    }

    /// <summary>Dumps a SchLib.</summary>
    public static string Dump(SchLibrary library, Options? options = null)
    {
        ArgumentNullException.ThrowIfNull(library);
        options ??= new Options();
        var sb = new StringBuilder();
        sb.Append("SchLib components=").Append(library.Components.Count).Append('\n');
        foreach (ISchComponent component in library.Components)
        {
            sb.Append("\ncomponent");
            AppendScalars(sb, component, options);
            sb.Append('\n');
            if (component is SchComponent sc)
            {
                AppendList(sb, "pin", sc.Pins, options);
                AppendList(sb, "rectangle", sc.Rectangles, options);
                AppendList(sb, "line", sc.Lines, options);
                AppendList(sb, "polyline", sc.Polylines, options);
                AppendList(sb, "polygon", sc.Polygons, options);
                AppendList(sb, "arc", sc.Arcs, options);
                AppendList(sb, "ellipse", sc.Ellipses, options);
                AppendList(sb, "label", sc.Labels, options);
                AppendList(sb, "parameter", sc.Parameters, options);
                AppendList(sb, "implementation", sc.Implementations, options);
            }
        }

        return sb.ToString();
    }

    private static void AppendList<T>(StringBuilder sb, string kind, IReadOnlyList<T> items, Options options)
    {
        foreach (T item in items)
        {
            sb.Append("  ").Append(kind);
            AppendScalars(sb, item!, options);
            AppendOutline(sb, item!);
            sb.Append('\n');
        }
    }

    private static void AppendOutline(StringBuilder sb, object item)
    {
        PropertyInfo? outline = item.GetType().GetProperty("Outline", BindingFlags.Public | BindingFlags.Instance)
            ?? item.GetType().GetProperty("Vertices", BindingFlags.Public | BindingFlags.Instance);
        if (outline?.GetValue(item) is IEnumerable points)
        {
            sb.Append(" outline=[");
            bool first = true;
            foreach (object? p in points)
            {
                if (!first)
                {
                    sb.Append(' ');
                }

                first = false;
                sb.Append(Format(p));
            }

            sb.Append(']');
        }
    }

    private static void AppendScalars(StringBuilder sb, object item, Options options)
    {
        foreach (PropertyInfo p in item.GetType()
                     .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                     .Where(p => p.GetIndexParameters().Length == 0 && !s_skipped.Contains(p.Name))
                     .OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            if (!IsScalar(p.PropertyType))
            {
                continue;
            }

            object? value;
            try
            {
                value = p.GetValue(item);
            }
            catch (TargetInvocationException)
            {
                continue;
            }

            if (!options.IncludeDefaults && IsDefault(value))
            {
                continue;
            }

            sb.Append(' ').Append(p.Name).Append('=').Append(Format(value));
        }
    }

    private static bool IsScalar(Type t)
    {
        t = Nullable.GetUnderlyingType(t) ?? t;
        return t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal)
            || t == typeof(Coord) || t == typeof(CoordPoint);
    }

    private static bool IsDefault(object? value) => value switch
    {
        null => true,
        string s => s.Length == 0,
        bool b => !b,
        Coord c => c.ToRaw() == 0,
        CoordPoint p => p.X.ToRaw() == 0 && p.Y.ToRaw() == 0,
        Enum => false,
        IConvertible c when value.GetType().IsPrimitive => Convert.ToDouble(c, CultureInfo.InvariantCulture) == 0,
        _ => false,
    };

    private static string Format(object? value) => value switch
    {
        null => "null",
        string s => s.Contains(' ', StringComparison.Ordinal) || s.Length == 0 ? "\"" + s + "\"" : s,
        Coord c => Mm(c),
        CoordPoint p => "(" + Mm(p.X) + "," + Mm(p.Y) + ")",
        double d => d.ToString("0.######", CultureInfo.InvariantCulture),
        float f => f.ToString("0.######", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };

    private static string Mm(Coord c) => c.ToMm().ToString("0.####", CultureInfo.InvariantCulture);
}
