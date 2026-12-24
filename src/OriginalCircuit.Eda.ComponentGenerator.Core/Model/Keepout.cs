using OriginalCircuit.Eda.ComponentGenerator.Geometry;

namespace OriginalCircuit.Eda.ComponentGenerator.Model;

/// <summary>What a keep-out area keeps out.</summary>
[Flags]
public enum KeepoutBars
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>Vias.</summary>
    Vias = 1,

    /// <summary>Tracks and arcs.</summary>
    Tracks = 2,

    /// <summary>Copper areas: polygon pours, fills and regions.</summary>
    Copper = 4,

    /// <summary>Surface-mount pads.</summary>
    SmdPads = 8,

    /// <summary>Through-hole pads.</summary>
    ThroughHolePads = 16,

    /// <summary>All of them.</summary>
    All = Vias | Tracks | Copper | SmdPads | ThroughHolePads,
}

/// <summary>A keep-out area under a part.</summary>
/// <param name="Outline">The area's corners, anticlockwise.</param>
/// <param name="Bars">What it keeps out.</param>
/// <param name="Layer">The layer it is on: the keep-out layer, which is every layer, or one of <see cref="FootprintLayer.TopKeepOut"/> and <see cref="FootprintLayer.BottomKeepOut"/>.</param>
public sealed record Keepout(IReadOnlyList<Vec2> Outline, KeepoutBars Bars = KeepoutBars.All, FootprintLayer Layer = FootprintLayer.KeepOut)
{
    /// <summary>The one copper layer it is on, in words, or nothing for every layer.</summary>
    public string LayerText => Layer switch
    {
        FootprintLayer.TopKeepOut => ", on the top copper layer only",
        FootprintLayer.BottomKeepOut => ", on the bottom copper layer only",
        _ => "",
    };

    /// <summary>What it keeps out, in words: "vias only", "vias and tracks".</summary>
    public string BarsText
    {
        get
        {
            List<string> names = [];
            foreach ((KeepoutBars bar, string name) in new[]
            {
                (KeepoutBars.Vias, "vias"), (KeepoutBars.Tracks, "tracks"), (KeepoutBars.Copper, "copper"),
                (KeepoutBars.SmdPads, "surface-mount pads"), (KeepoutBars.ThroughHolePads, "through-hole pads"),
            })
            {
                if (Bars.HasFlag(bar))
                {
                    names.Add(name);
                }
            }

            return names.Count == 1 ? $"{names[0]} only" : $"{string.Join(", ", names.SkipLast(1))} and {names[^1]}";
        }
    }
}
