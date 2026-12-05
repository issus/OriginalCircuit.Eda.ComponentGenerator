using System.Text;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Altium.Models.Sch;
using OriginalCircuit.Altium.Rendering.Svg;
using OriginalCircuit.Mech.STEP.Render;
using OriginalCircuit.Mech.STEP.Schema;
using OriginalCircuit.Mech.STEP.Tessellation;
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
public sealed record PreviewImage(PreviewKind Kind, string Name, int? Part, string MediaType, byte[] Content);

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
    /// library editor shows the string itself, which is far longer than a designator).
    /// </summary>
    public string Designator { get; init; } = "U1";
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
        foreach (GeneratedFile file in files)
        {
            switch (file.Kind)
            {
                case GeneratedFileKind.SchLib:
                {
                    using var stream = new MemoryStream(file.Content, writable: false);
                    var library = (SchLibrary)await AltiumLibrary.OpenSchLibAsync(stream, cancellationToken).ConfigureAwait(false);
                    foreach (SchComponent component in library.Components.OfType<SchComponent>())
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
                        foreach (PcbText text in component.Texts.OfType<PcbText>().Where(t => t.Text == ".Designator"))
                        {
                            text.Text = options.Designator;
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

    private static async Task<byte[]> SvgAsync(SvgRenderer renderer, OriginalCircuit.Eda.Models.IComponent component, AltiumRenderOptions options, CancellationToken cancellationToken)
    {
        using var output = new MemoryStream();
        await renderer.RenderAsync(component, output, options, cancellationToken).ConfigureAwait(false);
        return output.ToArray();
    }
}
