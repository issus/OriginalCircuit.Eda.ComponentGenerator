using System.Globalization;
using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages;

/// <summary>A dimension a family reads.</summary>
/// <param name="Name">Its key in <c>package.dims</c> (the JEDEC/datasheet letter).</param>
/// <param name="Description">What it measures, as an extraction guide.</param>
/// <param name="Required">Whether it must be given.</param>
public sealed record DimensionSpec(string Name, string Description, bool Required = true);

/// <summary>The type of a family parameter.</summary>
public enum ParameterType
{
    /// <summary>A whole number.</summary>
    Integer,

    /// <summary>A string (one of <see cref="ParameterSpec.Allowed"/> when given).</summary>
    String,

    /// <summary>A true/false flag.</summary>
    Boolean,

    /// <summary>A list of whole numbers.</summary>
    IntegerList,

    /// <summary>A list of strings.</summary>
    StringList,

    /// <summary>A number that is not a length (an angle in degrees, say), so never in mils.</summary>
    Number,
}

/// <summary>A non-dimension parameter a family reads.</summary>
/// <param name="Name">Its key in <c>package.params</c>.</param>
/// <param name="Type">Its type.</param>
/// <param name="Description">What it means.</param>
/// <param name="Required">Whether it must be given.</param>
/// <param name="Allowed">For strings, the allowed values.</param>
public sealed record ParameterSpec(string Name, ParameterType Type, string Description, bool Required = false, IReadOnlyList<string>? Allowed = null);

/// <summary>
/// A package family: the dimensions it reads from a definition and how they become the package
/// geometry in IPC zero orientation. Each family is one entry of the closed, versioned list the
/// definition's <c>package.family</c> chooses from.
/// </summary>
public abstract class PackageFamily
{
    /// <summary>The family id ("chip-resistor", "soic").</summary>
    public abstract string Id { get; }

    /// <summary>A short title ("Chip resistor").</summary>
    public abstract string Title { get; }

    /// <summary>The title for one package: <see cref="Title"/>, unless its parameters make it another kind of part (a chip-resistor kind fuse is a chip fuse).</summary>
    public virtual string TitleFor(PackageDefinition package) => Title;

    /// <summary>What the family covers and how to read its drawing, for agents and people.</summary>
    public abstract string Description { get; }

    /// <summary>The dimensions the family reads.</summary>
    public abstract IReadOnlyList<DimensionSpec> Dimensions { get; }

    /// <summary>The parameters the family reads.</summary>
    public virtual IReadOnlyList<ParameterSpec> Parameters => [];

    /// <summary>The usual reference designator prefix ("R", "C", "U").</summary>
    public virtual string DesignatorPrefix => "U";

    /// <summary>Whether the family has exactly two terminals (pin 1 is placed by side, not corner).</summary>
    public virtual bool IsTwoTerminal => false;

    /// <summary>
    /// Whether this package has exactly two terminals. Most families have one answer for all their
    /// packages (<see cref="IsTwoTerminal"/>); a family whose packages may list more terminals, such
    /// as a multi-colour chip LED, answers per package.
    /// </summary>
    public virtual bool HasTwoTerminals(PackageDefinition package) => IsTwoTerminal;

    /// <summary>
    /// Whether pin 1 sits on a side of the package rather than at a corner, so orientation.pin1 names a
    /// side: a two-terminal part's, or one lead out of each side (Micro-X).
    /// </summary>
    public virtual bool Pin1OnSide(PackageDefinition package) => HasTwoTerminals(package);

    /// <summary>
    /// Why IPC-7351 gives the family no land pattern (through-hole parts, connectors), so its only
    /// footprint is the manufacturer's; null for families with IPC density levels.
    /// </summary>
    public virtual string? ManufacturerOnly => null;

    /// <summary>Whether the family takes exposed pads (D2 and E2, or the package's exposedPads list).</summary>
    public virtual bool TakesExposedPads => false;

    /// <summary>Whether the family takes terminals placed one by one (the package's terminals list).</summary>
    public virtual bool TakesPlacedTerminals => false;

    /// <summary>
    /// Whether a family with only a manufacturer's land pattern (<see cref="ManufacturerOnly"/>) has the
    /// profile's house rule to fall back on when none is given (dip: the through-hole rule).
    /// </summary>
    public virtual bool HasHouseLandPattern => false;

    /// <summary>Whether the family takes a hole cut through the board (package.boardHole).</summary>
    public virtual bool TakesBoardHole => false;

    /// <summary>Whether the family takes non-plated peg holes (package.holes).</summary>
    public virtual bool TakesHoles => false;

    /// <summary>Whether the family takes package.outline, the part's plan view for its 2D layers (request 20261217-1520).</summary>
    public virtual bool TakesOutline => false;

    /// <summary>Whether the family is an LED whose 3D lens takes its emitters' colours (package.emitters).</summary>
    public virtual bool TakesEmitters => false;

    /// <summary>
    /// The pinout the family gives a package that names none (an LED's K and A), or null to keep
    /// the pads numbered. Applied before the footprints are named, so the name carries it.
    /// </summary>
    /// <param name="package">The package.</param>
    public virtual Dictionary<string, string>? DefaultPinout(PackageDefinition package) => null;

    /// <summary>
    /// Whether the package is a polarised capacitor, pin 1 its positive terminal (IPC-7351's zero
    /// orientation), whose pads the house style may name A and K, as a diode's.
    /// </summary>
    /// <param name="package">The package.</param>
    public virtual bool IsPolarisedCapacitor(PackageDefinition package) => false;

    /// <summary>
    /// Reads the package and builds its geometry. Problems are reported to the reader's issue
    /// list; the result is null when an error makes the geometry impossible.
    /// </summary>
    public PackageGeometry? Describe(PackageDefinition package, IssueList issues, string path = "package")
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(issues);
        var reader = new PackageReader(this, package, issues, path);
        int before = issues.All.Count(i => i.Severity == IssueSeverity.Error);
        reader.CheckUnknownKeys();
        if (package.ExposedPads is { Count: > 0 } && !TakesExposedPads)
        {
            issues.Error($"{path}.exposedPads", $"The {Id} family has no exposed pads.");
        }

        if (package.Terminals is { Count: > 0 } && !TakesPlacedTerminals)
        {
            issues.Error($"{path}.terminals", $"The {Id} family doesn't take terminals placed one by one: only dfn and chip-led do.");
        }

        if (package.Terminals?.FindIndex(t => t.Numbers is not null) is int fused && fused >= 0 && Id is not ("dfn" or "qfn"))
        {
            issues.Error($"{path}.terminals[{fused}].numbers", $"The {Id} family has no fused leads: only dfn and qfn terminals take numbers.");
        }

        if (package.Terminals?.FindIndex(t => t.BodyWidth is not null || t.BodyLength is not null || t.InnerTolerance is not null || t.StandOut is not null) is int widened && widened >= 0 && Id != "flat-lead")
        {
            issues.Error($"{path}.terminals[{widened}]", $"Only flat-lead terminals take bodyWidth, bodyLength, innerTolerance and standOut: the {Id} family's do not.");
        }

        if (package.Bumps is { Count: > 0 } && Id != "die")
        {
            issues.Error($"{path}.bumps", $"The {Id} family takes no bumps: only die does.");
        }

        if (package.BoardHole is not null && !TakesBoardHole)
        {
            issues.Error($"{path}.boardHole", $"The {Id} family takes no board hole: only a reverse-mount chip-led, custom, soic and sop do.");
        }

        if (package.Emitters is { } emitters)
        {
            if (!TakesEmitters)
            {
                issues.Error($"{path}.emitters", $"The {Id} family has no lens to colour: only chip-led, plcc-led and radial take emitters.");
            }
            else if (emitters.Count is 0 or > 8)
            {
                issues.Error($"{path}.emitters", $"Give one colour for each emitter, 1 to 8 (got {emitters.Count}).");
            }
        }

        if (package.EmitterAxis is not null && package.Emitters is null)
        {
            issues.Error($"{path}.emitterAxis", "The band axis needs package.emitters: without emitters the lens has no bands.");
        }

        IReadOnlyList<NonPlatedHole> holes = ReadHoles(package, path, issues);
        IReadOnlyList<Geometry.Vec2>? outline = ReadOutline(package, path, issues);
        IReadOnlyList<Keepout> keepouts = ReadKeepouts(package, path, issues);
        BoardEdge? boardEdge = ReadBoardEdge(package, path, issues);
        IReadOnlyList<InnerOutline> inner = ReadInnerOutlines(package, path, issues);
        if (package.SilkscreenClipping is not null && !TakesOutline)
        {
            issues.Error($"{path}.silkscreenClipping", $"The {Id} family clips its own silkscreen: only custom and pin-header take silkscreenClipping.");
        }

        if (package.SilkscreenOutline is not null && !TakesOutline)
        {
            issues.Error($"{path}.silkscreenOutline", $"The {Id} family draws its own silkscreen: only custom and pin-header take silkscreenOutline.");
        }

        IReadOnlyList<IReadOnlyList<Geometry.Vec2>> clearAreas = ReadSilkscreenClearAreas(package, path, issues);

        PackageGeometry? geometry = Build(reader);
        if (geometry is not null && holes.Count > 0)
        {
            geometry = geometry with { Holes = holes };
        }

        if (geometry is not null && outline is { } given)
        {
            Geometry.Rect2 reach = Geometry.Rect2.Bounding(given);
            geometry = geometry with { Outline = given, Extent = geometry.Extent is Geometry.Rect2 extent ? extent.Union(reach) : reach };
        }

        if (geometry is not null && (keepouts.Count > 0 || boardEdge is not null))
        {
            geometry = geometry with { Keepouts = keepouts, BoardEdge = boardEdge };
        }

        if (geometry is not null && (package.SilkscreenOutline == false || clearAreas.Count > 0))
        {
            geometry = geometry with { SilkscreenOutline = package.SilkscreenOutline != false, SilkscreenClearAreas = clearAreas };
        }

        if (geometry is not null && (package.SilkscreenPin1Dot is not null || package.SilkscreenPin1Triangle is not null))
        {
            geometry = WithPin1Marks(package, geometry, path, issues);
        }

        if (geometry is not null && package.SilkscreenClipping == SilkscreenClipping.Shape)
        {
            geometry = geometry with { ClipToShapes = true };
        }

        if (geometry is not null && inner.Count > 0)
        {
            // A shape standing out past the part takes its reach, and the courtyard, with it.
            Geometry.Rect2 reach = inner.Select(o => o.Shape.Bounds).Aggregate((a, b) => a.Union(b));
            Geometry.Rect2 part = geometry.Extent ?? geometry.BodyMaxRect;
            geometry = geometry with { InnerOutlines = inner, Extent = part.Union(reach) == part ? geometry.Extent : part.Union(reach) };
        }

        if (geometry is not null && ManufacturerOnly is string reason)
        {
            geometry = geometry with { ManufacturerOnly = reason };
        }

        int after = issues.All.Count(i => i.Severity == IssueSeverity.Error);
        return after > before ? null : geometry;
    }

    /// <summary>
    /// package.innerOutlines (request 20261223-0305): each one of a rectangle (rounded or not), a
    /// circle or a simple polygon of 3 to 256 corners; at most 32, within 1000 mm of the body centre.
    /// </summary>
    private static IReadOnlyList<InnerOutline> ReadInnerOutlines(PackageDefinition package, string path, IssueList issues)
    {
        if (package.InnerOutlines is not { Count: > 0 } list)
        {
            return [];
        }

        if (list.Count > 32)
        {
            issues.Error($"{path}.innerOutlines", "At most 32 inner outlines are supported.");
            return [];
        }

        static bool Size(double? v) => v is > 0 and <= 1000;
        var shapes = new List<InnerOutline>();
        for (int i = 0; i < list.Count; i++)
        {
            InnerOutlineDefinition o = list[i];
            string at = $"{path}.innerOutlines[{i}]";
            if (!double.IsFinite(o.X) || !double.IsFinite(o.Y) || Math.Abs(o.X) > 1000 || Math.Abs(o.Y) > 1000)
            {
                issues.Error(at, "The shape's x and y must be finite, within 1000 mm of the body centre.");
                continue;
            }

            bool rectangle = o.Width is not null || o.Height is not null;
            if ((rectangle ? 1 : 0) + (o.Diameter is null ? 0 : 1) + (o.Points is null ? 0 : 1) != 1)
            {
                issues.Error(at, "Give each shape one of width and height (a rectangle), diameter (a circle) or points (a polygon).");
                continue;
            }

            if (o.CornerRadius is double r && (!rectangle || !(r >= 0) || !(r <= Math.Min(o.Width ?? 0, o.Height ?? 0) / 2 + 1e-9)))
            {
                issues.Error($"{at}.cornerRadius", "cornerRadius rounds a rectangle's corners: from 0 to half its shorter side.");
                continue;
            }

            var centre = new Geometry.Vec2(o.X, o.Y);
            Geometry.RoundedShape shape;
            if (rectangle)
            {
                if (!Size(o.Width) || !Size(o.Height))
                {
                    issues.Error(at, "A rectangle needs a width and a height greater than zero (at most 1000).");
                    continue;
                }

                shape = Geometry.RoundedShape.Rectangle(Geometry.Rect2.Centred(centre, o.Width!.Value, o.Height!.Value), o.CornerRadius ?? 0);
            }
            else if (o.Diameter is double diameter)
            {
                if (!Size(diameter))
                {
                    issues.Error($"{at}.diameter", "The diameter must be greater than zero (at most 1000).");
                    continue;
                }

                shape = Geometry.RoundedShape.Circle(centre, diameter / 2);
            }
            else
            {
                List<double[]> corners = o.Points!;
                if (corners.Count is < 3 or > 256 || corners.Any(p => p is not { Length: 2 } || !double.IsFinite(p[0]) || !double.IsFinite(p[1]) || Math.Abs(p[0] + o.X) > 1000 || Math.Abs(p[1] + o.Y) > 1000))
                {
                    issues.Error($"{at}.points", "A polygon has 3 to 256 corners, each [x, y] in mm within 1000 mm of the body centre.");
                    continue;
                }

                List<Geometry.Vec2> points = [.. corners.Select(p => new Geometry.Vec2(Geometry.Snap.Clean(p[0] + o.X), Geometry.Snap.Clean(p[1] + o.Y)))];
                if (!Geometry.Polygon2.IsSimple(points) || Math.Abs(Geometry.Polygon2.SignedArea(points)) < 1e-6)
                {
                    issues.Error($"{at}.points", "The points must make a simple polygon with area: its edges may not cross or double back.");
                    continue;
                }

                if (Geometry.Polygon2.SignedArea(points) < 0)
                {
                    points.Reverse();
                }

                shape = new Geometry.RoundedShape(points, 0);
            }

            shapes.Add(new InnerOutline(shape, o.Silkscreen ?? true));
        }

        return shapes;
    }

    /// <summary>
    /// package.keepouts (request 20261222-0846): each a rectangle (width × height about x, y) or an
    /// outline of 3 to 256 corners from x, y, a simple polygon with area, turned anticlockwise; at
    /// most 32, within 1000 mm of the body centre. Each keeps out everything, or what its bars names
    /// (request 20261224-0558), on every layer or on one copper layer (request 20261224-0740).
    /// </summary>
    private static IReadOnlyList<Keepout> ReadKeepouts(PackageDefinition package, string path, IssueList issues)
    {
        if (package.Keepouts is not { Count: > 0 } list)
        {
            return [];
        }

        if (list.Count > 32)
        {
            issues.Error($"{path}.keepouts", "At most 32 keep-out areas are supported.");
            return [];
        }

        var areas = new List<Keepout>();
        for (int i = 0; i < list.Count; i++)
        {
            KeepoutDefinition k = list[i];
            string at = $"{path}.keepouts[{i}]";
            KeepoutBars bars = k.Bars is null ? KeepoutBars.All : k.Bars.Aggregate(KeepoutBars.None, (sum, b) => sum | b switch
            {
                KeepoutObject.Vias => KeepoutBars.Vias,
                KeepoutObject.Tracks => KeepoutBars.Tracks,
                KeepoutObject.Copper => KeepoutBars.Copper,
                KeepoutObject.SmdPads => KeepoutBars.SmdPads,
                _ => KeepoutBars.ThroughHolePads,
            });
            if (bars == KeepoutBars.None)
            {
                issues.Error($"{at}.bars", "The area keeps nothing out: name at least one of vias, tracks, copper, smd-pads and through-hole-pads, or leave bars out for all of them.");
                continue;
            }

            if (ReadArea(k.Width, k.Height, k.X, k.Y, k.Outline, at, issues) is { } points)
            {
                areas.Add(new Keepout(points, bars, k.Layer switch { PadSide.Top => FootprintLayer.TopKeepOut, PadSide.Bottom => FootprintLayer.BottomKeepOut, _ => FootprintLayer.KeepOut }));
            }
        }

        return areas;
    }

    /// <summary>
    /// package.silkscreenPin1Dot and silkscreenPin1Triangle (requests 20261224-0716 and 0722): where the
    /// definition puts the silkscreen's pin-1 marks. Refused for a family that places its own, and for a
    /// part without them.
    /// </summary>
    private PackageGeometry WithPin1Marks(PackageDefinition package, PackageGeometry geometry, string path, IssueList issues)
    {
        foreach (string name in new[] { package.SilkscreenPin1Dot is null ? null : "silkscreenPin1Dot", package.SilkscreenPin1Triangle is null ? null : "silkscreenPin1Triangle" }.OfType<string>())
        {
            string? why = !TakesOutline ? $"The {Id} family places its own pin-1 marks: only custom and pin-header take {name}."
                : !geometry.Polarised ? $"The part has no pin-1 mark (params.polarised is false): leave out {name}."
                : geometry.PolarityBar ? $"The part is marked with a cathode bar (params.polarityMark), not a dot and triangle: leave out {name}."
                : null;
            if (why is not null)
            {
                issues.Error($"{path}.{name}", why);
                return geometry;
            }
        }

        Geometry.Vec2? dot = null;
        if (package.SilkscreenPin1Dot is { } at)
        {
            if (at.X is not double x || at.Y is not double y || !double.IsFinite(x) || !double.IsFinite(y) || Math.Abs(x) > 1000 || Math.Abs(y) > 1000)
            {
                issues.Error($"{path}.silkscreenPin1Dot", "Give the dot's x and y, both within 1000 mm of the body centre.");
                return geometry;
            }

            dot = new Geometry.Vec2(x, y);
        }

        return geometry with { SilkscreenPin1Dot = dot, SilkscreenPin1Triangle = package.SilkscreenPin1Triangle };
    }

    /// <summary>package.silkscreenClearAreas (request 20261224-0650): areas as package.keepouts gives them, at most 32. Refused for a family that draws its own silkscreen.</summary>
    private IReadOnlyList<IReadOnlyList<Geometry.Vec2>> ReadSilkscreenClearAreas(PackageDefinition package, string path, IssueList issues)
    {
        if (package.SilkscreenClearAreas is not { Count: > 0 } list)
        {
            return [];
        }

        if (!TakesOutline)
        {
            issues.Error($"{path}.silkscreenClearAreas", $"The {Id} family draws its own silkscreen: only custom and pin-header take silkscreenClearAreas.");
            return [];
        }

        if (list.Count > 32)
        {
            issues.Error($"{path}.silkscreenClearAreas", "At most 32 areas are supported.");
            return [];
        }

        return [.. list.Select((a, i) => ReadArea(a.Width, a.Height, a.X, a.Y, a.Outline, $"{path}.silkscreenClearAreas[{i}]", issues)).OfType<List<Geometry.Vec2>>()];
    }

    /// <summary>
    /// An area: a rectangle (width × height about x, y) or an outline of 3 to 256 corners from x, y, a
    /// simple polygon with area, turned anticlockwise, within 1000 mm of the body centre. Null after an error.
    /// </summary>
    private static List<Geometry.Vec2>? ReadArea(double width, double height, double x, double y, List<double[]>? outline, string at, IssueList issues)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || Math.Abs(x) > 1000 || Math.Abs(y) > 1000)
        {
            issues.Error(at, "The area's x and y must be finite, within 1000 mm of the body centre.");
            return null;
        }

        if (outline is not { } corners)
        {
            if (!(width > 0) || !(height > 0) || width > 1000 || height > 1000)
            {
                issues.Error(at, "The area needs a width and height greater than zero (at most 1000), or an outline.");
                return null;
            }

            return [.. Geometry.Rect2.Centred(new Geometry.Vec2(x, y), width, height).Corners.Select(v => new Geometry.Vec2(Geometry.Snap.Clean(v.X), Geometry.Snap.Clean(v.Y)))];
        }

        if (width != 0 || height != 0)
        {
            issues.Error(at, "An area's outline replaces its width and height: give the corners only.");
            return null;
        }

        if (corners.Count is < 3 or > 256 || corners.Any(p => p is not { Length: 2 } || !double.IsFinite(p[0]) || !double.IsFinite(p[1]) || Math.Abs(p[0] + x) > 1000 || Math.Abs(p[1] + y) > 1000))
        {
            issues.Error($"{at}.outline", "The outline is 3 to 256 corners, each [x, y] in mm within 1000 mm of the body centre.");
            return null;
        }

        List<Geometry.Vec2> points = [.. corners.Select(p => new Geometry.Vec2(Geometry.Snap.Clean(p[0] + x), Geometry.Snap.Clean(p[1] + y)))];
        if (!Geometry.Polygon2.IsSimple(points) || Math.Abs(Geometry.Polygon2.SignedArea(points)) < 1e-6)
        {
            issues.Error($"{at}.outline", "The outline must be a simple polygon with area: its edges may not cross or double back.");
            return null;
        }

        if (Geometry.Polygon2.SignedArea(points) < 0)
        {
            points.Reverse();
        }

        return points;
    }

    /// <summary>package.boardEdge (request 20261222-0846): one of x or y, finite, within 1000 mm of the body centre.</summary>
    private static BoardEdge? ReadBoardEdge(PackageDefinition package, string path, IssueList issues)
    {
        if (package.BoardEdge is not { } edge)
        {
            return null;
        }

        if ((edge.X is null) == (edge.Y is null))
        {
            issues.Error($"{path}.boardEdge", "Give the board edge one of x (a vertical edge) or y (a horizontal edge).");
            return null;
        }

        double at = edge.X ?? edge.Y!.Value;
        if (!double.IsFinite(at) || Math.Abs(at) > 1000)
        {
            issues.Error($"{path}.boardEdge", "The board edge must be finite, within 1000 mm of the body centre.");
            return null;
        }

        return new BoardEdge(edge.X is not null, at);
    }
    /// <summary>
    /// package.outline (request 20261217-1520): 3 to 1024 finite corners within 1000 mm of the body
    /// centre, a simple polygon with area, turned anticlockwise. Refused for a family that takes none.
    /// The cap was 256 until a header outlined round every pin needed more (request 20261222-0230
    /// item 4); the simplicity check is quadratic, about half a million edge pairs at the cap.
    /// </summary>
    private IReadOnlyList<Geometry.Vec2>? ReadOutline(PackageDefinition package, string path, IssueList issues)
    {
        if (package.Outline is not { } list)
        {
            return null;
        }

        if (!TakesOutline)
        {
            issues.Error($"{path}.outline", $"The {Id} family draws its own outline: only custom and pin-header take one.");
            return null;
        }

        if (list.Count is < 3 or > 1024 || list.Any(p => p is not { Length: 2 } || !double.IsFinite(p[0]) || !double.IsFinite(p[1]) || Math.Abs(p[0]) > 1000 || Math.Abs(p[1]) > 1000))
        {
            issues.Error($"{path}.outline", "The outline is 3 to 1024 corners, each [x, y] in mm within 1000 mm of the body centre.");
            return null;
        }

        var points = list.Select(p => new Geometry.Vec2(p[0], p[1])).ToList();
        if (!Geometry.Polygon2.IsSimple(points) || Math.Abs(Geometry.Polygon2.SignedArea(points)) < 1e-9)
        {
            issues.Error($"{path}.outline", "The outline must be a simple polygon with area: its edges may not cross or double back.");
            return null;
        }

        if (Geometry.Polygon2.SignedArea(points) < 0)
        {
            points.Reverse();
        }

        return points;
    }

    /// <summary>
    /// package.holes as non-plated holes (request 20261217-1400): each with a diameter over zero, a
    /// slot longer than its width, at a finite place. Refused for a family that takes none.
    /// </summary>
    private IReadOnlyList<NonPlatedHole> ReadHoles(PackageDefinition package, string path, IssueList issues)
    {
        if (package.Holes is not { Count: > 0 } list)
        {
            return [];
        }

        if (!TakesHoles)
        {
            issues.Error($"{path}.holes", $"The {Id} family takes no non-plated holes: only custom and pin-header do.");
            return [];
        }

        if (list.Count > 64)
        {
            issues.Error($"{path}.holes", "At most 64 non-plated holes are supported.");
            return [];
        }

        var holes = new List<NonPlatedHole>();
        for (int i = 0; i < list.Count; i++)
        {
            NonPlatedHoleDefinition h = list[i];
            string at = $"{path}.holes[{i}]";
            double rotation = h.Rotation ?? 0;
            if (!double.IsFinite(h.X) || !double.IsFinite(h.Y) || Math.Abs(h.X) > 1000 || Math.Abs(h.Y) > 1000 || !double.IsFinite(rotation))
            {
                issues.Error(at, "The hole's x, y and rotation must be finite, within 1000 mm of the body centre.");
            }
            else if (!(h.Diameter > 0) || h.Diameter > 100)
            {
                issues.Error($"{at}.diameter", "The hole's diameter must be greater than zero (and at most 100 mm).");
            }
            else if (h.SlotLength is double slot && (!(slot > h.Diameter) || slot > 100))
            {
                issues.Error($"{at}.slotLength", FormattableString.Invariant($"A slot must be longer than its width ({h.Diameter}), and at most 100 mm."));
            }
            else if (h.Peg is { } peg && (h.SlotLength is not null || !(peg.Diameter > 0) || peg.Diameter > h.Diameter + 1e-9 || !(peg.Length > 0) || peg.Length > 20
                || peg.TipChamfer is double ch && (!(ch >= 0) || ch >= peg.Diameter / 2 || ch >= peg.Length)))
            {
                // A pin header's locating peg (request 20261222-0230 item 2, STEP c03a7d3).
                issues.Error($"{at}.peg", "A peg goes in a round hole: its diameter over zero and at most the hole's, its length over zero and at most 20 mm, and any tip chamfer under its radius and its length.");
            }
            else
            {
                if (h.Peg is not null && Id != "pin-header")
                {
                    issues.Warning($"{at}.peg", $"The {Id} 3D body draws no pegs (pin-header only): the peg is ignored.");
                }

                holes.Add(new NonPlatedHole(new Geometry.Vec2(h.X, h.Y), h.Diameter, h.SlotLength, rotation));
            }
        }

        return holes;
    }

    /// <summary>The package name used when the definition gives none (e.g. "RES 0603_1608"), or null.</summary>
    public virtual string? DefaultPackageName(PackageDefinition package) => null;

    /// <summary>Builds the geometry from the reader (report problems through it).</summary>
    protected abstract PackageGeometry? Build(PackageReader reader);
}

/// <summary>Reads a package definition's dimensions and parameters for a family, reporting problems by JSON path.</summary>
public sealed class PackageReader
{
    private readonly PackageFamily _family;
    private readonly int _errorsBefore;

    internal PackageReader(PackageFamily family, PackageDefinition package, IssueList issues, string path)
    {
        _family = family;
        Package = package;
        Issues = issues;
        Path = path;
        _errorsBefore = issues.All.Count(i => i.Severity == IssueSeverity.Error);
    }

    /// <summary>Whether reading this package has reported an error (errors reported before it began do not count).</summary>
    public bool Failed => Issues.All.Count(i => i.Severity == IssueSeverity.Error) > _errorsBefore;

    /// <summary>The definition being read.</summary>
    public PackageDefinition Package { get; }

    /// <summary>The issue list.</summary>
    public IssueList Issues { get; }

    /// <summary>The package's JSON path.</summary>
    public string Path { get; }

    /// <summary>The JSON path of a dimension.</summary>
    public string DimPath(string name) => $"{Path}.dims.{name}";

    /// <summary>The JSON path of a parameter.</summary>
    public string ParamPath(string name) => $"{Path}.params.{name}";

    internal void CheckUnknownKeys()
    {
        var dims = _family.Dimensions.Select(d => d.Name).ToHashSet(StringComparer.Ordinal);
        foreach (string key in Package.Dims.Keys.Where(k => !dims.Contains(k)))
        {
            string? hint = dims.FirstOrDefault(d => string.Equals(d, key, StringComparison.OrdinalIgnoreCase));
            Issues.Error(DimPath(key), hint is null
                ? $"'{_family.Id}' has no dimension '{key}'. Its dimensions are: {string.Join(", ", dims)}."
                : $"Dimension names are case-sensitive: did you mean '{hint}'?");
        }

        var parameters = _family.Parameters.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        foreach (string key in (Package.Params?.Keys ?? Enumerable.Empty<string>()).Where(k => !parameters.Contains(k)))
        {
            Issues.Error(ParamPath(key), parameters.Count == 0
                ? $"'{_family.Id}' takes no parameters."
                : $"'{_family.Id}' has no parameter '{key}'. Its parameters are: {string.Join(", ", parameters)}.");
        }

        foreach (DimensionSpec spec in _family.Dimensions.Where(d => d.Required && !Package.Dims.ContainsKey(d.Name)))
        {
            Issues.Error(DimPath(spec.Name), $"Missing required dimension {spec.Name}: {spec.Description}.");
        }

        foreach (ParameterSpec spec in _family.Parameters.Where(p => p.Required && (Package.Params is null || !Package.Params.ContainsKey(p.Name))))
        {
            Issues.Error(ParamPath(spec.Name), $"Missing required parameter {spec.Name}: {spec.Description}.");
        }

        foreach ((string key, Dimension d) in Package.Dims)
        {
            if (d.GivenMin is double min && d.GivenMax is double max && min > max)
            {
                Issues.Error(DimPath(key), $"min ({F(min)}) is greater than max ({F(max)}).");
            }
            else if (d.GivenNom is double nom && ((d.GivenMin is double a && nom < a) || (d.GivenMax is double b && nom > b)))
            {
                Issues.Error(DimPath(key), $"nom ({F(nom)}) lies outside min..max.");
            }
        }
    }

    /// <summary>A required dimension (missing ones were already reported; returns 0 then).</summary>
    public Dimension Dim(string name) => Package.Dims.TryGetValue(name, out Dimension d) ? d : default;

    /// <summary>An optional dimension.</summary>
    public Dimension? OptionalDim(string name) => Package.Dims.TryGetValue(name, out Dimension d) ? d : null;

    /// <summary>A dimension that must be positive.</summary>
    public Dimension Positive(string name)
    {
        Dimension d = Dim(name);
        if (Package.Dims.ContainsKey(name) && d.Min <= 0)
        {
            Issues.Error(DimPath(name), $"{name} must be greater than zero (got {d}).");
        }

        return d;
    }

    /// <summary>Warns when a dimension IPC's tolerance analysis needs has no tolerance.</summary>
    public void WantTolerance(string name)
    {
        if (!Package.Dims.TryGetValue(name, out Dimension d))
        {
            return;
        }

        if (d.GivenMin is null && d.GivenMax is null && !d.Basic)
        {
            Issues.Warning(DimPath(name), $"{name} has no tolerance; the IPC calculation treats it as exact. Give min and max from the drawing where it shows them.");
        }
        else if (d.GivenNom is null && (d.GivenMin is null) != (d.GivenMax is null))
        {
            // A maximum or minimum alone (Vishay's "max" body sizes; request 20261216-2300) is no
            // range: the calculation can only take it as exact.
            string which = d.GivenMax is not null ? "a maximum" : "a minimum";
            Issues.Warning(DimPath(name), FormattableString.Invariant($"{name} gives only {which} ({d.Nominal}); the IPC calculation treats it as exact at that. Give the other limit, or a nominal, from the drawing where it shows one."));
        }
    }

    /// <summary>An integer parameter, or <paramref name="fallback"/> if absent.</summary>
    public int Int(string name, int fallback = 0)
    {
        if (Package.Params is null || !Package.Params.TryGetValue(name, out JsonElement e))
        {
            return fallback;
        }

        if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out int v))
        {
            return v;
        }

        Issues.Error(ParamPath(name), $"{name} must be a whole number.");
        return fallback;
    }

    /// <summary>A number parameter, or null if absent.</summary>
    public double? Number(string name)
    {
        if (Package.Params is null || !Package.Params.TryGetValue(name, out JsonElement e))
        {
            return null;
        }

        if (e.ValueKind == JsonValueKind.Number && e.TryGetDouble(out double v) && double.IsFinite(v))
        {
            return v;
        }

        Issues.Error(ParamPath(name), $"{name} must be a number.");
        return null;
    }

    /// <summary>A string parameter, or <paramref name="fallback"/> if absent.</summary>
    public string? String(string name, string? fallback = null)
    {
        if (Package.Params is null || !Package.Params.TryGetValue(name, out JsonElement e))
        {
            return fallback;
        }

        if (e.ValueKind != JsonValueKind.String)
        {
            Issues.Error(ParamPath(name), $"{name} must be a string.");
            return fallback;
        }

        string s = e.GetString()!;
        ParameterSpec? spec = _family.Parameters.FirstOrDefault(p => p.Name == name);
        if (spec?.Allowed is { } allowed && !allowed.Contains(s, StringComparer.Ordinal))
        {
            Issues.Error(ParamPath(name), $"'{s}' is not one of: {string.Join(", ", allowed)}.");
            return fallback;
        }

        return s;
    }

    /// <summary>A boolean parameter, or <paramref name="fallback"/> if absent.</summary>
    public bool Bool(string name, bool fallback = false)
    {
        if (Package.Params is null || !Package.Params.TryGetValue(name, out JsonElement e))
        {
            return fallback;
        }

        if (e.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return e.GetBoolean();
        }

        Issues.Error(ParamPath(name), $"{name} must be true or false.");
        return fallback;
    }

    /// <summary>An integer-list parameter, or an empty list if absent.</summary>
    public IReadOnlyList<int> IntList(string name)
    {
        if (Package.Params is null || !Package.Params.TryGetValue(name, out JsonElement e))
        {
            return [];
        }

        if (e.ValueKind == JsonValueKind.Array && e.EnumerateArray().All(x => x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out _)))
        {
            return e.EnumerateArray().Select(x => x.GetInt32()).ToList();
        }

        Issues.Error(ParamPath(name), $"{name} must be a list of whole numbers.");
        return [];
    }

    /// <summary>A string-list parameter, or an empty list if absent.</summary>
    public IReadOnlyList<string> StringList(string name)
    {
        if (Package.Params is null || !Package.Params.TryGetValue(name, out JsonElement e))
        {
            return [];
        }

        if (e.ValueKind == JsonValueKind.Array && e.EnumerateArray().All(x => x.ValueKind == JsonValueKind.String))
        {
            return e.EnumerateArray().Select(x => x.GetString()!).ToList();
        }

        Issues.Error(ParamPath(name), $"{name} must be a list of strings.");
        return [];
    }

    /// <summary>Formats a millimetre value for messages.</summary>
    public static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
}
