using OriginalCircuit.Altium.Models.Sch;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.Enums;
using OriginalCircuit.Eda.Primitives;
using PinElectricalType = OriginalCircuit.Altium.Models.Sch.PinElectricalType;

namespace OriginalCircuit.Eda.ComponentGenerator.Altium;

/// <summary>A footprint a symbol links to.</summary>
/// <param name="Name">The footprint name.</param>
/// <param name="Current">Whether it is the symbol's current footprint.</param>
public sealed record SymbolFootprintLink(string Name, bool Current);

/// <summary>
/// Builds an Altium SchLib from a neutral symbol, in the Celestial v2 house style as read from
/// v2 libraries (STM32C031 LQFP48, TPS62000): a light yellow body (fill 0xB0FFFF = 11599871)
/// with a dark red outline (128) of the smallest line width, 300 mil pins whose
/// <see cref="SchPin.Location"/> is at the body edge and which point away from the body, a
/// visible designator "IC?" and a hidden comment, both in navy (8388608).
/// </summary>
public static class SchLibWriter
{
    /// <summary>Altium's navy, the colour of v2 designator and comment text.</summary>
    public const int ParameterColour = 8388608;

    /// <summary>Altium's dark red, the colour of v2 body outlines.</summary>
    public const int BodyLineColour = 128;

    /// <summary>The v2 body fill (0xB0FFFF in Altium's BGR order: light yellow).</summary>
    public const int BodyFillColour = 11599871;

    /// <summary>Builds the library holding one symbol.</summary>
    /// <param name="symbol">The symbol (coordinates in mils).</param>
    /// <param name="footprints">Footprints to link the symbol to, if any.</param>
    /// <param name="ids">Deterministic ids.</param>
    public static SchLibrary Build(Symbol symbol, IReadOnlyList<SymbolFootprintLink> footprints, DeterministicIds ids)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        ArgumentNullException.ThrowIfNull(footprints);
        ArgumentNullException.ThrowIfNull(ids);
        // The seed makes AltiumSharp derive its own ids (storage CLSIDs, parameter ids) and write fixed
        // times, so the same symbol writes the same bytes.
        var library = new SchLibrary { DeterministicSeed = ids.Seed, UniqueId = ids.UniqueId("schlib") };
        var component = new SchComponent
        {
            Name = symbol.Name,
            Description = symbol.Description,
            DesignatorPrefix = symbol.DesignatorPrefix,
            Comment = symbol.Comment,
            PartCount = symbol.Parts.Count,
            UniqueId = ids.UniqueId("component"),
        };

        foreach (SymbolPart part in symbol.Parts)
        {
            if (part.Outline is { Count: >= 3 } outline)
            {
                // An amplifier's triangle: a filled polygon in the body colours, the smallest line (v2 LMV358B).
                PolygonBuilder builder = SchPolygon.Create().LineWidth(0).Color(BodyLineColour).FillColor(BodyFillColour).Filled().Transparent(false);
                foreach (var v in outline)
                {
                    builder.AddVertex(Coord.FromMils(v.X), Coord.FromMils(v.Y));
                }

                SchPolygon polygon = builder.Build();
                polygon.OwnerPartId = part.Id;
                polygon.UniqueId = ids.UniqueId($"body:{part.Id}");
                component.AddPolygon(polygon);
            }
            else
            {
                component.AddRectangle(new SchRectangle
                {
                    OwnerPartId = part.Id,
                    Corner1 = Point(part.Body.Min.X, part.Body.Min.Y),
                    Corner2 = Point(part.Body.Max.X, part.Body.Max.Y),
                    Color = BodyLineColour,
                    FillColor = BodyFillColour,
                    IsFilled = true,
                    IsTransparent = false,
                    UniqueId = ids.UniqueId($"body:{part.Id}"),
                });
            }

            foreach (SymbolPin pin in part.Pins)
            {
                var p = new SchPin
                {
                    OwnerPartId = part.Id,
                    Designator = pin.Number,
                    Name = pin.Name,
                    Description = pin.Description,
                    Location = Point(pin.Location.X, pin.Location.Y),
                    Length = Coord.FromMils(pin.Length),
                    Orientation = Orientation(pin.Side),
                    ElectricalType = Electrical(pin.Electrical),
                    IsHidden = pin.Hidden,
                    ShowName = pin.ShowName,
                    UniqueId = ids.UniqueId($"pin:{pin.Number}"),
                };
                if (pin.NameMarginMils is double margin)
                {
                    // Custom name position (as v2's LMV358B pins): the name sits this far in from the
                    // body edge, turning with the pin.
                    p.NamePositionMode = 1;
                    p.NameCustomPositionMargin = Coord.FromMils(margin);
                }

                if (pin.NameBold)
                {
                    // Custom name font: Times New Roman 10 bold, added to the library's font table.
                    p.NameFontMode = 1;
                    p.NameCustomFontId = library.AddFont("Times New Roman", 10, bold: true);
                }

                p.Functions.AddRange(pin.Functions);
                component.AddPin(p);
            }
        }

        // The designator and comment as v2 has them, added explicitly so their ids are stable.
        component.AddParameter(new SchParameter
        {
            Name = "Designator",
            Value = symbol.DesignatorPrefix.All(char.IsLetter) ? symbol.DesignatorPrefix + "?" : symbol.DesignatorPrefix,
            Location = Point(symbol.Parts[0].Body.Min.X, symbol.Parts[0].Body.Max.Y + 50),
            Color = ParameterColour,
            FontId = 1,
            IsVisible = true,
            AutoPosition = true,
            ReadOnlyState = SchParameterReadOnlyState.Name,
            IndexInSheet = -1,
            UniqueId = ids.UniqueId("parameter:Designator"),
        });
        component.AddParameter(new SchParameter
        {
            Name = "Comment",
            Value = symbol.Comment,
            Location = Point(symbol.Parts[0].Body.Min.X, symbol.Parts[0].Body.Min.Y - 150),
            Color = ParameterColour,
            FontId = 1,
            IsVisible = false,
            AutoPosition = true,
            IndexInSheet = -1,
            UniqueId = ids.UniqueId("parameter:Comment"),
        });

        foreach (KeyValuePair<string, string> parameter in symbol.Parameters)
        {
            component.AddParameter(new SchParameter
            {
                Name = parameter.Key,
                Value = parameter.Value,
                Location = Point(symbol.Parts[0].Body.Min.X, symbol.Parts[0].Body.Min.Y - 150),
                Color = ParameterColour,
                FontId = 1,
                IsVisible = false,
                UniqueId = ids.UniqueId($"parameter:{parameter.Key}"),
            });
        }

        foreach (SymbolFootprintLink link in footprints)
        {
            SchImplementation implementation = SchImplementation.Footprint(link.Name);
            implementation.IsCurrent = link.Current;
            implementation.UniqueId = ids.UniqueId($"implementation:{link.Name}");
            component.AddImplementation(implementation);
        }

        library.Add(component);
        return library;
    }

    /// <summary>Saves a library to bytes.</summary>
    public static async Task<byte[]> ToBytesAsync(SchLibrary library, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(library);
        using var stream = new MemoryStream();
        await library.SaveAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        return stream.ToArray();
    }

    /// <summary>The Altium pin orientation for a side: the direction the pin points away from the body.</summary>
    public static PinOrientation Orientation(SymbolSide side) => side switch
    {
        SymbolSide.Left => PinOrientation.Left,
        SymbolSide.Right => PinOrientation.Right,
        SymbolSide.Top => PinOrientation.Up,
        _ => PinOrientation.Down,
    };

    /// <summary>The Altium electrical type.</summary>
    public static PinElectricalType Electrical(PinElectrical electrical) => electrical switch
    {
        PinElectrical.Input => PinElectricalType.Input,
        PinElectrical.Output => PinElectricalType.Output,
        PinElectrical.Bidirectional => PinElectricalType.InputOutput,
        PinElectrical.OpenCollector => PinElectricalType.OpenCollector,
        PinElectrical.OpenEmitter => PinElectricalType.OpenEmitter,
        PinElectrical.HiZ => PinElectricalType.HiZ,
        PinElectrical.Power => PinElectricalType.Power,
        _ => PinElectricalType.Passive,
    };

    private static CoordPoint Point(double xMils, double yMils) => new(Coord.FromMils(xMils), Coord.FromMils(yMils));
}
