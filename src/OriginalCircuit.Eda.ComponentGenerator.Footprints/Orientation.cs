using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Footprints;

/// <summary>
/// Turns the definition's pin-1 position in the machine frame into the rotation applied to the
/// IPC zero-orientation pattern.
/// </summary>
/// <remarks>
/// IPC zero orientation puts pin 1 at the top left (two-terminal parts: on the left). Turning that
/// counter-clockwise by 90° moves the top-left corner to the bottom left, 180° to the bottom
/// right and 270° to the top right; the sides follow likewise (left → bottom → right → top).
/// The machine frame has X across the machine front with feeders loaded from the front and their
/// sprocket holes on the left, so the footprint at 0° is the part as it sits in its carrier.
/// </remarks>
public static class Orientation
{
    /// <summary>The rotation for an orientation, or null (with an error) when it is missing or does not fit the part.</summary>
    public static Rotation? Resolve(OrientationDefinition? orientation, bool twoTerminal, IssueList issues, string path = "orientation")
    {
        ArgumentNullException.ThrowIfNull(issues);
        if (orientation is null || (orientation.Pin1 is null && orientation.Rotation is null))
        {
            issues.Error(path, twoTerminal
                ? "A footprint needs the orientation: pin1 as \"left\", \"right\", \"top\" or \"bottom\", where pin 1 sits with the part in its tape or tray (X across the machine front, sprocket holes on the left)."
                : "A footprint needs the orientation: pin1 as \"top-left\", \"top-right\", \"bottom-left\" or \"bottom-right\", where pin 1 sits with the part in its tape or tray (X across the machine front, sprocket holes on the left).");
            return null;
        }

        if (orientation.Pin1 is not null && orientation.Rotation is not null)
        {
            issues.Error(path, "Give pin1 or rotation, not both.");
            return null;
        }

        if (orientation.Rotation is double degrees)
        {
            if (!double.IsFinite(degrees))
            {
                issues.Error($"{path}.rotation", "The rotation must be a number of degrees.");
                return null;
            }

            return Rotation.FromDegrees(degrees);
        }

        Pin1Position pin1 = orientation.Pin1!.Value;
        bool side = pin1 is Pin1Position.Left or Pin1Position.Right or Pin1Position.Top or Pin1Position.Bottom;
        if (twoTerminal != side)
        {
            issues.Error($"{path}.pin1", twoTerminal
                ? "A two-terminal part's pin 1 is on a side: \"left\", \"right\", \"top\" or \"bottom\"."
                : "This package's pin 1 is at a corner: \"top-left\", \"top-right\", \"bottom-left\" or \"bottom-right\".");
            return null;
        }

        return Rotation.FromDegrees(pin1 switch
        {
            Pin1Position.TopLeft or Pin1Position.Left => 0,
            Pin1Position.BottomLeft or Pin1Position.Bottom => 90,
            Pin1Position.BottomRight or Pin1Position.Right => 180,
            _ => 270,
        });
    }
}
