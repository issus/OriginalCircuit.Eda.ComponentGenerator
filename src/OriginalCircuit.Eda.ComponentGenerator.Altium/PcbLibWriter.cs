using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.Primitives;
using AltiumPadShape = OriginalCircuit.Altium.Models.Pcb.PadShape;
using ModelPadShape = OriginalCircuit.Eda.ComponentGenerator.Model.PadShape;

namespace OriginalCircuit.Eda.ComponentGenerator.Altium;

/// <summary>
/// Writes neutral footprints as an Altium PcbLib: pads on the top layer, graphics on the
/// silkscreen and the profile's component layer pairs, and each 3D body embedded as a STEP model
/// with a component body that places it.
/// </summary>
public static class PcbLibWriter
{
    /// <summary>Altium's top copper layer id.</summary>
    public const int TopLayer = 1;

    /// <summary>
    /// Altium's bottom copper layer id: a surface pad on the bottom of the board is an ordinary pad on
    /// it, with its own mask and paste expansions, as read from the v2 library's Taoglas
    /// EMPCB.SMAFSTJ.B.HT and Linx CONREVSMA003.062 edge-mount SMA footprints.
    /// </summary>
    public const int BottomLayer = 32;

    /// <summary>Altium's top overlay (silkscreen) layer id.</summary>
    public const int TopOverlay = 33;

    /// <summary>Altium's keep-out layer, which a board cutout region is stored on.</summary>
    public const int KeepOutLayer = 56;

    /// <summary>Altium's top paste layer id.</summary>
    public const int TopPaste = 35;

    /// <summary>Altium's top solder mask layer id.</summary>
    public const int TopSolder = 37;

    /// <summary>Altium's bottom paste layer id.</summary>
    public const int BottomPaste = 36;

    /// <summary>Altium's bottom solder mask layer id.</summary>
    public const int BottomSolder = 38;

    /// <summary>Builds the library.</summary>
    /// <param name="footprints">The footprints, in the order they appear in the library.</param>
    /// <param name="style">The layer assignments.</param>
    /// <param name="ids">Identifier source (seeded from the input for repeatable output).</param>
    public static PcbLibrary Build(IReadOnlyList<Footprint> footprints, AltiumStyle style, DeterministicIds ids)
    {
        ArgumentNullException.ThrowIfNull(footprints);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(ids);
        // The seed makes AltiumSharp derive the ids it makes itself (primitive GUID tables, stack and
        // library GUIDs) and write fixed times, so the same footprints write the same bytes.
        var library = new PcbLibrary { DeterministicSeed = ids.Seed, UniqueId = ids.UniqueId("library") };

        // Component layer pairs, as the newer Altium libraries use them (v2 used the same layers unpaired).
        PcbMechanicalLayers mech = library.MechanicalLayers;
        mech.AddComponentLayerPair(PcbComponentLayerType.Body3D, style.Body3D[0], style.Body3D[1]);
        mech.AddComponentLayerPair(PcbComponentLayerType.ComponentCenter, style.ComponentCenter[0], style.ComponentCenter[1]);
        mech.AddComponentLayerPair(PcbComponentLayerType.ComponentOutline, style.ComponentOutline[0], style.ComponentOutline[1]);
        mech.AddComponentLayerPair(PcbComponentLayerType.Designator, style.Designator[0], style.Designator[1]);
        mech.AddComponentLayerPair(PcbComponentLayerType.Assembly, style.Assembly[0], style.Assembly[1]);
        mech.AddComponentLayerPair(PcbComponentLayerType.Courtyard, style.Courtyard[0], style.Courtyard[1]);

        var models = new Dictionary<string, PcbModel>(StringComparer.Ordinal);
        foreach (Footprint fp in footprints)
        {
            library.Add(BuildComponent(fp, style, ids, library, models));
        }

        return library;
    }

    /// <summary>Saves the library to bytes.</summary>
    public static async Task<byte[]> ToBytesAsync(PcbLibrary library, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(library);
        using var stream = new MemoryStream();
        await library.SaveAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        return stream.ToArray();
    }

    /// <summary>The Altium layer id for a neutral layer.</summary>
    public static int LayerId(FootprintLayer layer, AltiumStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        return layer switch
        {
            FootprintLayer.TopCopper => TopLayer,
            FootprintLayer.TopSilkscreen => TopOverlay,
            FootprintLayer.TopPaste => TopPaste,
            FootprintLayer.TopSolderMask => TopSolder,
            FootprintLayer.BottomPaste => BottomPaste,
            FootprintLayer.BottomSolderMask => BottomSolder,
            FootprintLayer.TopAssembly => PcbMechanicalLayer.LayerIdOf(style.Assembly[0]),
            FootprintLayer.TopDesignator => PcbMechanicalLayer.LayerIdOf(style.Designator[0]),
            FootprintLayer.TopCourtyard => PcbMechanicalLayer.LayerIdOf(style.Courtyard[0]),
            FootprintLayer.TopBody3D => PcbMechanicalLayer.LayerIdOf(style.Body3D[0]),
            FootprintLayer.TopComponentCenter => PcbMechanicalLayer.LayerIdOf(style.ComponentCenter[0]),
            FootprintLayer.TopComponentOutline => PcbMechanicalLayer.LayerIdOf(style.ComponentOutline[0]),
            FootprintLayer.BoardCutout => KeepOutLayer,
            FootprintLayer.KeepOut => KeepOutLayer,
            FootprintLayer.TopKeepOut => TopLayer,
            FootprintLayer.BottomKeepOut => BottomLayer,
            _ => throw new ArgumentOutOfRangeException(nameof(layer), layer, null),
        };
    }

    /// <summary>
    /// Millimetres to Altium coordinates, rounded to the nearest unit (<c>Coord.FromMm</c> truncates,
    /// which turns 0.8 mm into 0.79999 mm).
    /// </summary>
    public static Coord Mm(double mm) => Coord.FromRaw((int)Math.Round(mm * Coord.UnitsPerMm));

    private static CoordPoint P(Vec2 v) => new(Mm(v.X), Mm(v.Y));

    private static PcbComponent BuildComponent(Footprint fp, AltiumStyle style, DeterministicIds ids, PcbLibrary library, Dictionary<string, PcbModel> models)
    {
        var component = new PcbComponent
        {
            Name = fp.Name,
            Description = fp.Description,
            Height = Mm(fp.Height),
        };

        int index = 0;
        var customPads = new List<(PcbPad Pad, IReadOnlyList<Vec2> Outline)>();
        foreach (Pad pad in fp.Pads)
        {
            PcbPad built = BuildPad(pad, ids, $"{fp.Name}/pad/{index++}/{pad.Designator}");
            component.AddPad(built);
            if (pad.PlacedOutline is { } outline)
            {
                customPads.Add((built, outline));
            }
        }

        // A polygon pad is an Altium custom-shape pad: a 1 x 1 mil round pad at the anchor with a
        // shape-based copper region linked to it by PADINDEX (its 1-based position among all the
        // footprint's primitives), as in the v2 library's TI VSON, ADI DFN-14 and Molex MMCX
        // footprints. Altium makes the pad's mask and paste from the region with the pad's own
        // expansions. AltiumSharp's AddCustomPad sets the pad's size and writes the link; the
        // regions follow the pads.
        foreach ((PcbPad pad, IReadOnlyList<Vec2> outline) in customPads)
        {
            var shape = new PcbRegion { Layer = pad.Layer == BottomLayer ? BottomLayer : TopLayer };
            shape.SetOutline(outline.Select(P));
            component.AddCustomPad(pad, shape);
        }

        foreach (FootprintGraphic g in fp.Graphics)
        {
            int layer = LayerId(g.Layer, style);
            switch (g)
            {
                case FootprintLine line:
                    component.AddTrack(new PcbTrack { Start = P(line.Start), End = P(line.End), Width = Mm(line.Width), Layer = layer });
                    break;
                case FootprintArc arc:
                    component.AddArc(new PcbArc
                    {
                        Center = P(arc.Centre),
                        Radius = Mm(arc.Radius),
                        StartAngle = Snap.Clean(arc.StartAngle),
                        EndAngle = Snap.Clean(arc.StartAngle + arc.SweepAngle),
                        Width = Mm(arc.Width),
                        Layer = layer,
                    });
                    break;
                case FootprintPolygon polygon:
                    if (polygon.Layer == FootprintLayer.BoardCutout)
                    {
                        component.AddRegion(BoardCutout(polygon));
                        break;
                    }

                    if (polygon.Layer is FootprintLayer.KeepOut or FootprintLayer.TopKeepOut or FootprintLayer.BottomKeepOut)
                    {
                        component.AddRegion(Keepout(polygon, layer));
                        break;
                    }

                    var region = new PcbRegion { Layer = layer };
                    region.SetOutline(polygon.Points.Select(P));
                    component.AddRegion(region);
                    break;
                case FootprintText text:
                    component.AddText(BuildText(text, layer));
                    break;
            }
        }

        if (fp.Body is FootprintBody body)
        {
            component.AddComponentBody(BuildBody(body, style, ids, library, models));
            foreach (FootprintBody lens in body.Lenses)
            {
                component.AddComponentBody(BuildBody(lens, style, ids, library, models));
            }
        }

        return component;
    }

    /// <summary>
    /// A board cutout region. Altium keeps one in a footprint as a region flagged ISBOARDCUTOUT on
    /// the keep-out layer (layer byte 56) with V7_LAYER MULTILAYER, LAYER KEEPOUT, KEEPOUT TRUE and
    /// KIND 0, as read from LiteOn reverse-mount LED footprints (LTST-C230KFKT, LTST-C21KRKT) and a
    /// Soberton speaker footprint in the v2 library.
    /// </summary>
    /// <summary>
    /// A keep-out region over every layer (package.keepouts; request 20261222-0846). Altium writes one
    /// as a region on the keep-out layer (byte 56), flagged keep-out, with V7_LAYER KEEPOUT, NAME " ",
    /// KIND 0 and KEEPOUTRESTRICTIONS 31 (its default: vias, tracks, copper, SMD and through-hole pads
    /// all kept out), as read back from AltiumSharp's KEEPOUT_REGION.PcbLib test data. The bits (via 1,
    /// track 2, copper 4, SMD pad 8, through-hole pad 16) are as two readers of Altium's files have
    /// them: KiCad's importer (altium_parser_pcb.h, ALTIUM_KEEPOUT_VIA to _TH_PAD) and altium_monkey
    /// (altium_record_pcb__arc.py). No file at hand has another value than 31 to check them against.
    /// One on a single copper layer (request 20261224-0740) is the same region on that layer, V7_LAYER
    /// TOP, still flagged keep-out: a region so in the v2 library, and 29 fills there on layer 1.
    /// </summary>
    private static PcbRegion Keepout(FootprintPolygon polygon, int layer)
    {
        var region = new PcbRegion
        {
            Layer = layer,
            IsKeepout = true,
            V7LayerName = layer == TopLayer ? "TOP" : layer == BottomLayer ? "BOTTOM" : "KEEPOUT",
            Name = " ",
            Kind = 0,
            KeepoutRestrictions = Restrictions(polygon.Bars),
        };
        region.SetOutline(polygon.Points.Select(P));
        return region;
    }

    private static int Restrictions(KeepoutBars bars) =>
        (bars.HasFlag(KeepoutBars.Vias) ? 1 : 0) | (bars.HasFlag(KeepoutBars.Tracks) ? 2 : 0) | (bars.HasFlag(KeepoutBars.Copper) ? 4 : 0)
        | (bars.HasFlag(KeepoutBars.SmdPads) ? 8 : 0) | (bars.HasFlag(KeepoutBars.ThroughHolePads) ? 16 : 0);

    private static PcbRegion BoardCutout(FootprintPolygon polygon)
    {
        var region = new PcbRegion
        {
            Layer = KeepOutLayer,
            V7LayerName = "MULTILAYER",
            Name = " ",
            BoardRegionLayer = "KEEPOUT",
            BoardRegionKeepout = true,
            IsBoardCutout = true,
            Kind = 0,
        };
        region.SetOutline(polygon.Points.Select(P));
        return region;
    }

    private static PcbPad BuildPad(Pad pad, DeterministicIds ids, string label)
    {
        var size = new CoordPoint(Mm(pad.Width), Mm(pad.Height));
        AltiumPadShape shape = pad.Shape switch
        {
            ModelPadShape.Rectangle => AltiumPadShape.Rectangular,
            ModelPadShape.RoundedRectangle => AltiumPadShape.RoundedRectangle,
            _ => AltiumPadShape.Round, // Altium draws a round pad with unequal sides as an obround.
        };
        var p = new PcbPad
        {
            Designator = pad.Designator,
            Location = P(pad.Centre),
            SizeTop = size,
            SizeMiddle = size,
            SizeBottom = size,
            ShapeTop = shape,
            ShapeMiddle = shape,
            ShapeBottom = shape,
            Rotation = Snap.Clean(pad.Rotation),
            UniqueId = ids.UniqueId(label),
            IdentityGuid = ids.Guid("padstack/" + label),
        };

        // Altium's corner radius is a percentage of half the shorter side; ours is a fraction of the side.
        p.CornerRadiusPercentage = shape == AltiumPadShape.RoundedRectangle ? (int)Math.Round(pad.CornerRatio * 200) : 50;

        if (pad.Drill is PadDrill drill)
        {
            p.Layer = 74; // Multi-layer.
            p.HoleSize = Mm(drill.Diameter);
            p.IsPlated = drill.Plated;
            if (drill.SlotLength is double slot)
            {
                // Altium's slot: HoleSize is its width and HoleSlotLength its overall length, along the
                // pad's X before the pad's rotation (as AltiumSharp's SlottedPad round-trip test writes it).
                p.HoleType = PadHoleType.Slot;
                p.HoleSlotLength = Mm(slot).ToRaw();
            }

            if (drill.Offset is Vec2 offset)
            {
                // A hole off the pad's centre (request 20261217-1540). Altium places a pad at its hole
                // and keeps the copper's offset from the hole per layer (AltiumSharp's
                // OffsetXFromHoleCenter/OffsetYFromHoleCenter, raw coords, 32 layers), in the pad's own
                // frame as its X and Y sizes are, so the offset turns with the pad.
                p.Location = P(pad.HoleCentre);
                int dx = Mm(-offset.X).ToRaw(), dy = Mm(-offset.Y).ToRaw();
                for (int i = 0; i < p.OffsetXFromHoleCenter.Length; i++)
                {
                    p.OffsetXFromHoleCenter[i] = dx;
                    p.OffsetYFromHoleCenter[i] = dy;
                }

                p.PadHasOffsetOnAny = true;
            }
        }
        else
        {
            p.Layer = pad.Bottom ? BottomLayer : TopLayer;
            p.HoleSize = Coord.Zero;
        }

        if (pad.SolderMaskExpansion is double mask)
        {
            p.SolderMaskExpansionMode = 2; // Manual.
            p.SolderMaskExpansion = Mm(mask);
        }

        if (!pad.PasteEnabled)
        {
            // No paste opening: a manual expansion that shrinks the opening to nothing (the PcbLib
            // writer does not write the pad's paste-enable flag).
            p.PasteMaskExpansionMode = 2;
            p.PasteMaskExpansion = Mm(-Math.Ceiling(Math.Max(pad.Width, pad.Height) * 50) / 100);
        }
        else if (pad.PasteExpansion is double paste)
        {
            p.PasteMaskExpansionMode = 2;
            p.PasteMaskExpansion = Mm(paste);
        }

        return p;
    }

    private static PcbText BuildText(FootprintText text, int layer)
    {
        // Altium places stroke text by its bottom-left corner. For centred text, offset by the
        // expected extent: three characters of the default stroke font (its advance is about
        // 0.8 of the height) for a designator.
        Vec2 position = text.Position;
        if (text.Anchor == TextAnchor.Centre)
        {
            int chars = text.Text == FootprintText.DesignatorText ? 3 : text.Text.Length;
            var offset = new Vec2(-(chars * text.Height * 0.8) / 2, -text.Height / 2);
            position += Rotation.FromDegrees(text.Rotation).Apply(offset);
        }

        return new PcbText
        {
            Text = text.Text,
            Location = P(new Vec2(Snap.Clean(position.X), Snap.Clean(position.Y))),
            Height = Mm(text.Height),
            StrokeWidth = Mm(text.StrokeWidth),
            Rotation = Snap.Clean(text.Rotation),
            Layer = layer,
        };
    }

    private static PcbComponentBody BuildBody(FootprintBody body, AltiumStyle style, DeterministicIds ids, PcbLibrary library, Dictionary<string, PcbModel> models)
    {
        string modelName = body.ModelName.EndsWith(".step", StringComparison.OrdinalIgnoreCase) ? body.ModelName : body.ModelName + ".step";
        double rotation = Snap.Clean(Rotation.FromDegrees(body.RotationZ).Degrees);
        if (!models.TryGetValue(modelName, out PcbModel? model))
        {
            model = new PcbModel
            {
                Id = ids.GuidText("model/" + modelName),
                Name = modelName,
                IsEmbedded = true,
                StepData = body.StepText,
                RotationZ = rotation,
            };
            model.RecomputeChecksum();
            models[modelName] = model;
            library.Models.Add(model);
        }

        var b = new PcbComponentBody
        {
            Layer = PcbMechanicalLayer.LayerIdOf(style.Body3D[0]),
            ModelId = model.Id,
            ModelName = model.Name,
            ModelEmbed = true,
            ModelType = 1, // STEP.
            ModelChecksum = unchecked((uint)model.Checksum),
            Model2DLocation = P(body.Offset),
            Model3DRotZ = rotation,
            Model3DDz = Coord.Zero,
            StandoffHeight = Mm(body.StandoffHeight),
            OverallHeight = Mm(body.OverallHeight),
            BodyColor3D = Bgr(body.Colour),
            BodyOpacity3D = body.Opacity,
        };
        b.SetOutline(body.Outline.Select(P));
        return b;
    }

    /// <summary>Altium stores colours as 0xBBGGRR.</summary>
    private static int Bgr(int rgb) => ((rgb & 0xFF) << 16) | (rgb & 0xFF00) | ((rgb >> 16) & 0xFF);
}
