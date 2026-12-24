namespace OriginalCircuit.Eda.ComponentGenerator.Model;

/// <summary>
/// A logical footprint layer. Exporters map these to concrete layers (Altium layer numbers,
/// KiCad layer names) through the style profile, so the generators never name a format's layer.
/// </summary>
public enum FootprintLayer
{
    /// <summary>Top copper (SMD pads, copper shapes).</summary>
    TopCopper,

    /// <summary>Top solder paste (stencil apertures beyond the pads' own).</summary>
    TopPaste,

    /// <summary>Top solder mask openings beyond the pads' own.</summary>
    TopSolderMask,

    /// <summary>Top silkscreen (legend).</summary>
    TopSilkscreen,

    /// <summary>Top assembly drawing: body outline and pin-1 mark.</summary>
    TopAssembly,

    /// <summary>Top designator: the reference designator for assembly drawings.</summary>
    TopDesignator,

    /// <summary>Top courtyard: the component's keep-out boundary.</summary>
    TopCourtyard,

    /// <summary>Top 3D body: the STEP model and its footprint outline.</summary>
    TopBody3D,

    /// <summary>Top component centre: the pick-and-place centroid mark.</summary>
    TopComponentCenter,

    /// <summary>Top component outline: the body's outline seen from above.</summary>
    TopComponentOutline,

    /// <summary>A hole cut through the board (a board cutout region), such as a reverse-mount LED's lens hole.</summary>
    BoardCutout,

    /// <summary>A keep-out area: no tracks, vias, copper or pads on any layer (an Altium keep-out region).</summary>
    KeepOut,

    /// <summary>A keep-out area on the top copper layer alone.</summary>
    TopKeepOut,

    /// <summary>A keep-out area on the bottom copper layer alone.</summary>
    BottomKeepOut,

    /// <summary>Bottom solder paste, for a bottom pad whose opening is drawn separately.</summary>
    BottomPaste,

    /// <summary>Bottom solder mask openings, for a bottom pad whose opening is drawn separately.</summary>
    BottomSolderMask,
}
