using System.Text;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Altium.Models.Sch;
using OriginalCircuit.Altium.Rendering;
using OriginalCircuit.Altium.Rendering.Svg;
using OriginalCircuit.Eda.ComponentGenerator.Altium;
using OriginalCircuit.Eda.Rendering;
using OriginalCircuit.Eda.Rendering.Svg;
using OriginalCircuit.Mech.STEP.Render;
using OriginalCircuit.Mech.STEP.Schema;
using OriginalCircuit.Mech.STEP.Tessellation;
using ColorHelper = OriginalCircuit.Eda.Rendering.ColorHelper;
using AltiumRenderOptions = OriginalCircuit.Eda.Rendering.RenderOptions;
using StepRenderOptions = OriginalCircuit.Mech.STEP.Render.RenderOptions;

namespace OriginalCircuit.Eda.ComponentGenerator.Preview;

/// <summary>What a preview shows.</summary>
public enum PreviewKind
{
    /// <summary>One part of a schematic symbol (SVG).</summary>
    Symbol,

    /// <summary>A footprint (SVG).</summary>
    Footprint,

    /// <summary>The 3D model (PNG).</summary>
    Model,
}

/// <summary>A preview picture.</summary>
/// <param name="Kind">What it shows.</param>
/// <param name="Name">The symbol or footprint name, or the model's file name.</param>
/// <param name="Part">The symbol part, for a multi-part symbol.</param>
/// <param name="MediaType">image/svg+xml or image/png.</param>
/// <param name="Content">The picture.</param>
public sealed record PreviewImage(PreviewKind Kind, string Name, int? Part, string MediaType, byte[] Content)
{
    /// <summary>
    /// Whether this is a footprint's second picture, of its bottom side as seen through the board from
    /// the top: made only for a footprint with pads on the bottom, which its top pads may hide.
    /// </summary>
    public bool Bottom { get; init; }
}

/// <summary>Preview settings.</summary>
public sealed class PreviewOptions
{
    /// <summary>Whether to draw the 3D model (the slowest preview).</summary>
    public bool Model { get; init; } = true;

    /// <summary>The 3D picture's width in pixels.</summary>
    public int ModelWidth { get; init; } = 480;

    /// <summary>The 3D picture's height in pixels.</summary>
    public int ModelHeight { get; init; } = 360;

    /// <summary>
    /// What footprints show in place of the .Designator special string, as a board would (the
    /// library editor shows the string itself, which is far longer than a designator). When null,
    /// each footprint shows the first designator of the generated symbol that uses it (IC? becomes
    /// IC1), or <see cref="FallbackDesignator"/> when no generated symbol gives one.
    /// </summary>
    public string? Designator { get; init; }

    /// <summary>What footprints show for .Designator when <see cref="Designator"/> is null and no symbol gives one.</summary>
    public string FallbackDesignator { get; init; } = "U1";
}

/// <summary>Draws previews of generated files.</summary>
public static class PreviewRenderer
{
    /// <summary>Draws every symbol part, every footprint and the 3D model among <paramref name="files"/>.</summary>
    public static async Task<IReadOnlyList<PreviewImage>> RenderAsync(IEnumerable<GeneratedFile> files, PreviewOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(files);
        options ??= new PreviewOptions();
        var images = new List<PreviewImage>();
        var svg = new SvgRenderer();
        var render = new AltiumRenderOptions { Width = 600, Height = 450 };

        // The symbols are read first, so a footprint can show the designator of the symbol that uses it.
        IReadOnlyList<GeneratedFile> all = files.ToList();
        var symbols = new Dictionary<GeneratedFile, SchLibrary>();
        foreach (GeneratedFile file in all.Where(f => f.Kind == GeneratedFileKind.SchLib))
        {
            using var stream = new MemoryStream(file.Content, writable: false);
            symbols[file] = (SchLibrary)await AltiumLibrary.OpenSchLibAsync(stream, cancellationToken).ConfigureAwait(false);
        }

        List<SchComponent> components = symbols.Values.SelectMany(l => l.Components.OfType<SchComponent>()).ToList();
        foreach (GeneratedFile file in all)
        {
            switch (file.Kind)
            {
                case GeneratedFileKind.SchLib:
                {
                    foreach (SchComponent component in symbols[file].Components.OfType<SchComponent>())
                    {
                        int parts = Math.Max(1, component.PartCount);
                        for (int part = 1; part <= parts; part++)
                        {
                            component.CurrentPartId = part;
                            images.Add(new PreviewImage(PreviewKind.Symbol, component.Name, parts > 1 ? part : null, "image/svg+xml", await SvgAsync(svg, component, render, cancellationToken).ConfigureAwait(false)));
                        }
                    }

                    break;
                }

                case GeneratedFileKind.PcbLib:
                {
                    using var stream = new MemoryStream(file.Content, writable: false);
                    var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream, cancellationToken).ConfigureAwait(false);
                    foreach (PcbComponent component in library.Components.OfType<PcbComponent>())
                    {
                        string designator = options.Designator ?? DesignatorFor(component.Name, components) ?? options.FallbackDesignator;
                        foreach (PcbText text in component.Texts.OfType<PcbText>().Where(t => t.Text == ".Designator"))
                        {
                            text.Text = designator;
                        }

                        if (component.Pads.Cast<PcbPad>().Any(p => p.Layer == PcbLibWriter.BottomLayer))
                        {
                            images.Add(new PreviewImage(PreviewKind.Footprint, component.Name, null, "image/svg+xml", BothSides(component, render, bottomOnly: false)));
                            images.Add(new PreviewImage(PreviewKind.Footprint, component.Name, null, "image/svg+xml", BothSides(component, render, bottomOnly: true)) { Bottom = true });
                            continue;
                        }

                        images.Add(new PreviewImage(PreviewKind.Footprint, component.Name, null, "image/svg+xml", await SvgAsync(svg, component, render, cancellationToken).ConfigureAwait(false)));
                    }

                    break;
                }

                case GeneratedFileKind.Step when options.Model:
                {
                    StepModel model = StepModel.Parse(Encoding.UTF8.GetString(file.Content));
                    Image image = Renderer.RenderModel(model, new StepRenderOptions
                    {
                        Width = options.ModelWidth,
                        Height = options.ModelHeight,
                        Background = new Rgba(1, 1, 1),
                        Orthographic = true,
                    });
                    images.Add(new PreviewImage(PreviewKind.Model, file.Name, null, "image/png", image.ToPng()));
                    break;
                }
            }
        }

        return images;
    }

    // A footprint with pads on the bottom of the board, seen from the top: both sides together, or the
    // bottom without what is only on the top (copper, overlay, paste and mask), which may hide it. The
    // SvgRenderer's own component view, used for every other footprint, leaves the bottom layers out;
    // this one frames the footprint as it does.
    private static byte[] BothSides(PcbComponent component, AltiumRenderOptions options, bool bottomOnly)
    {
        var context = new SvgRenderContext(options.Width, options.Height);
        context.Clear(ColorHelper.EdaColorToArgb(options.BackgroundColor));
        var transform = new CoordTransform { ScreenWidth = options.Width, ScreenHeight = options.Height, Scale = options.Scale };
        transform.AutoZoom(component.Bounds, 0.9);
        new PcbComponentRenderer(transform)
        {
            ViewSide = PcbViewSide.Both,
            LayerFilter = bottomOnly ? layer => layer is not (PcbLibWriter.TopLayer or PcbLibWriter.TopOverlay or PcbLibWriter.TopPaste or PcbLibWriter.TopSolder) : null,
        }.Render(component, context);
        using var output = new MemoryStream();
        context.WriteTo(output);
        return output.ToArray();
    }

    // The designator a board would give the first instance of the symbol that links this footprint
    // (or, failing a link, of the only symbol generated): "IC?" becomes "IC1". Null when neither gives one.
    private static string? DesignatorFor(string? footprint, IReadOnlyList<SchComponent> symbols)
    {
        SchComponent? symbol = symbols.FirstOrDefault(s => s.Implementations.OfType<SchImplementation>()
                                   .Any(i => string.Equals(i.ModelType, "PCBLIB", StringComparison.OrdinalIgnoreCase) && i.ModelName == footprint))
                               ?? (symbols.Count == 1 ? symbols[0] : null);
        string? designator = symbol?.Designator ?? symbol?.DesignatorPrefix;
        if (string.IsNullOrWhiteSpace(designator))
        {
            return null;
        }

        // An unannotated designator ("IC?") or a bare prefix ("IC") takes the first number.
        designator = designator.Trim().TrimEnd('?');
        return designator.Length == 0 || designator.All(char.IsLetter) ? designator + "1" : designator;
    }

    private static async Task<byte[]> SvgAsync(SvgRenderer renderer, OriginalCircuit.Eda.Models.IComponent component, AltiumRenderOptions options, CancellationToken cancellationToken)
    {
        using var output = new MemoryStream();
        await renderer.RenderAsync(component, output, options, cancellationToken).ConfigureAwait(false);
        return output.ToArray();
    }
}
