using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>Reading of package.boardHole, a hole cut through the board under the part (a reverse-mount LED's lens hole).</summary>
internal static class BoardHoleReading
{
    /// <summary>The board hole's outline, centred where the drawing puts it, or null (with an error) if it is malformed.</summary>
    public static IReadOnlyList<Vec2>? Outline(PackageReader reader, BoardHoleDefinition hole)
    {
        string path = $"{reader.Path}.boardHole";
        if (hole.Outline is not null)
        {
            return Shaped(reader, hole, path);
        }

        double hw = hole.Width / 2, hh = hole.Height / 2;
        if (!(hole.Width > 0) || !(hole.Height > 0) || hole.Width > 100 || hole.Height > 100)
        {
            reader.Issues.Error(path, "The hole needs a width and height greater than zero (and at most 100).");
            return null;
        }

        if (!double.IsFinite(hole.X) || !double.IsFinite(hole.Y) || Math.Abs(hole.X) > 100 || Math.Abs(hole.Y) > 100)
        {
            reader.Issues.Error(path, "The hole's x and y must be finite offsets from the body centre (at most 100).");
            return null;
        }

        var centre = new Vec2(hole.X, hole.Y);
        IEnumerable<Vec2> points = (hole.Shape ?? BoardHoleShape.Rectangle) switch
        {
            // Altium draws a region as a polygon: 64 sides follow a circle within 0.12 % of its radius.
            BoardHoleShape.Round => Enumerable.Range(0, 64).Select(k => new Vec2(hw * Math.Cos(k * Math.PI / 32), hh * Math.Sin(k * Math.PI / 32))),
            BoardHoleShape.Slot => Slot(hw, hh),
            _ => [new Vec2(-hw, -hh), new Vec2(hw, -hh), new Vec2(hw, hh), new Vec2(-hw, hh)],
        };
        return [.. points.Select(v => new Vec2(Snap.Clean(v.X + centre.X), Snap.Clean(v.Y + centre.Y)))];
    }

    /// <summary>
    /// A hole given by its corners (request 20261222-0846: JST's PA bottom-entry headers, a T-shaped
    /// cut-out): one simple polygon, convex or not, counter-clockwise, from (x, y).
    /// </summary>
    private static IReadOnlyList<Vec2>? Shaped(PackageReader reader, BoardHoleDefinition hole, string path)
    {
        if (hole.Shape is not null || hole.Width != 0 || hole.Height != 0)
        {
            reader.Issues.Error(path, "A hole's outline replaces its shape, width and height: give the corners only.");
            return null;
        }

        if (!double.IsFinite(hole.X) || !double.IsFinite(hole.Y) || Math.Abs(hole.X) > 100 || Math.Abs(hole.Y) > 100)
        {
            reader.Issues.Error(path, "The hole's x and y must be finite offsets from the body centre (at most 100).");
            return null;
        }

        List<double[]> corners = hole.Outline!;
        if (corners.Count is < 3 or > 256)
        {
            reader.Issues.Error($"{path}.outline", "The outline needs 3 to 256 corners.");
            return null;
        }

        var points = new List<Vec2>(corners.Count);
        for (int i = 0; i < corners.Count; i++)
        {
            if (corners[i] is not [double x, double y] || !double.IsFinite(x) || !double.IsFinite(y) || Math.Abs(x + hole.X) > 100 || Math.Abs(y + hole.Y) > 100)
            {
                reader.Issues.Error($"{path}.outline[{i}]", "A corner is [x, y], finite and within 100 of the body centre.");
                return null;
            }

            points.Add(new Vec2(Snap.Clean(x + hole.X), Snap.Clean(y + hole.Y)));
        }

        if (!Polygon2.IsSimple(points) || Math.Abs(Polygon2.SignedArea(points)) < 1e-6)
        {
            reader.Issues.Error($"{path}.outline", "The outline must be one simple polygon with some area: no repeated corners, and no edges that cross or touch.");
            return null;
        }

        if (Polygon2.SignedArea(points) < 0)
        {
            points.Reverse();
        }

        return points;
    }

    /// <summary>A slot: a rectangle with semicircular ends across its shorter side, counter-clockwise.</summary>
    private static IEnumerable<Vec2> Slot(double hw, double hh)
    {
        double r = Math.Min(hw, hh);
        bool along = hw >= hh;
        double reach = (along ? hw : hh) - r;
        for (int end = 0; end < 2; end++)
        {
            double sign = end == 0 ? 1 : -1;
            for (int k = 0; k <= 16; k++)
            {
                double angle = (along ? -Math.PI / 2 : 0) + (end * Math.PI) + (k * Math.PI / 16);
                yield return along
                    ? new Vec2((sign * reach) + (r * Math.Cos(angle)), r * Math.Sin(angle))
                    : new Vec2(r * Math.Cos(angle), (sign * reach) + (r * Math.Sin(angle)));
            }
        }
    }
}
