using System.Globalization;
using System.Text;

namespace OriginalCircuit.Eda.ComponentGenerator.Web.Ui;

/// <summary>
/// Labelled top-view sketches showing what a family's dimension letters measure, drawn in IPC
/// zero orientation. Only for the families whose letters these sketches match exactly; the
/// letters mean different things in other families (SOD's E1 is its body length), and there the
/// form shows each dimension's description alone.
/// </summary>
public static class PackageDiagrams
{
    private const string Body = "#3b3b3b", Lead = "#b8b8b8", Foot = "#8a8a8a", Dim = "#1f5fbf";

    /// <summary>The sketch for a family as SVG, or null when there is none.</summary>
    public static string? Svg(string family) => family switch
    {
        "chip-resistor" or "chip-capacitor" or "chip-inductor" => Chip(),
        "soic" or "sop" or "sot-23" or "sot-flat-lead" => DualRow(),
        "qfp" => Quad(leaded: true),
        "qfn" => Quad(leaded: false),
        _ => null,
    };

    private static string Chip()
    {
        var s = Start(300, 240);
        Rect(s, 60, 60, 180, 80, Body);
        Rect(s, 60, 60, 35, 80, Lead);
        Rect(s, 205, 60, 35, 80, Lead);
        Text(s, 150, 105, "top", "#ffffff", 11);
        Horizontal(s, 60, 240, 40, "L");
        Vertical(s, 60, 140, 265, "W");
        Horizontal(s, 60, 95, 160, "T");

        // Side view for the height.
        Rect(s, 60, 190, 180, 30, Body);
        Rect(s, 60, 190, 35, 30, Lead);
        Rect(s, 205, 190, 35, 30, Lead);
        Vertical(s, 190, 220, 265, "H");
        Text(s, 150, 235, "side", Dim, 10);
        return End(s);
    }

    private static string DualRow()
    {
        var s = Start(300, 230);
        double[] rows = [65, 95, 125, 155];
        foreach (double y in rows)
        {
            Rect(s, 70, y - 6, 40, 12, Lead);
            Rect(s, 70, y - 6, 18, 12, Foot);
            Rect(s, 190, y - 6, 40, 12, Lead);
            Rect(s, 212, y - 6, 18, 12, Foot);
        }

        Rect(s, 110, 40, 80, 140, Body);
        Circle(s, 122, 54, 4, "#ffffff");
        Horizontal(s, 110, 190, 22, "E1");
        Horizontal(s, 70, 230, 210, "E");
        Vertical(s, 40, 180, 270, "D");
        Vertical(s, 65, 95, 45, "e");
        Vertical(s, 149, 161, 245, "b");
        Horizontal(s, 70, 88, 185, "L");
        return End(s);
    }

    private static string Quad(bool leaded)
    {
        var s = Start(300, 250);
        double[] at = [-25, 0, 25];
        double bx0 = 100, bx1 = 200, by0 = 60, by1 = 160, cx = 150, cy = 110;
        if (leaded)
        {
            foreach (double d in at)
            {
                Rect(s, 70, cy + d - 5, 30, 10, Lead);
                Rect(s, 70, cy + d - 5, 14, 10, Foot);
                Rect(s, 200, cy + d - 5, 30, 10, Lead);
                Rect(s, 216, cy + d - 5, 14, 10, Foot);
                Rect(s, cx + d - 5, 30, 10, 30, Lead);
                Rect(s, cx + d - 5, 30, 10, 14, Foot);
                Rect(s, cx + d - 5, 160, 10, 30, Lead);
                Rect(s, cx + d - 5, 176, 10, 14, Foot);
            }
        }

        Rect(s, bx0, by0, bx1 - bx0, by1 - by0, Body);
        if (!leaded)
        {
            // No-lead terminals lie inside the body outline, at its edges.
            foreach (double d in at)
            {
                Rect(s, bx0, cy + d - 5, 14, 10, Lead);
                Rect(s, bx1 - 14, cy + d - 5, 14, 10, Lead);
                Rect(s, cx + d - 5, by0, 10, 14, Lead);
                Rect(s, cx + d - 5, by1 - 14, 10, 14, Lead);
            }
        }

        s.Append(CultureInfo.InvariantCulture, $"<rect x=\"128\" y=\"88\" width=\"44\" height=\"44\" fill=\"none\" stroke=\"#ffffff\" stroke-dasharray=\"3 2\"/>");
        Text(s, 150, 114, "D2×E2", "#ffffff", 9);
        Circle(s, bx0 + 22, by0 + 22, 4, "#ffffff");

        if (leaded)
        {
            Horizontal(s, bx0, bx1, 205, "E1");
            Horizontal(s, 70, 230, 228, "E");
            Vertical(s, by0, by1, 248, "D1");
            Vertical(s, 30, 190, 272, "D");
            Horizontal(s, 70, 84, 152, "L");
        }
        else
        {
            Horizontal(s, bx0, bx1, 205, "E");
            Vertical(s, by0, by1, 248, "D");
            Horizontal(s, bx0, bx0 + 14, 152, "L");
        }

        Horizontal(s, cx - 25, cx, leaded ? 16 : 40, "e");
        Horizontal(s, cx + 20, cx + 30, leaded ? 16 : 40, "b");
        return End(s);
    }

    private static StringBuilder Start(int width, int height) =>
        new StringBuilder().Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {width} {height}\" width=\"{width}\" height=\"{height}\" font-family=\"sans-serif\">")
            .Append("<defs><marker id=\"a\" viewBox=\"0 0 10 10\" refX=\"10\" refY=\"5\" markerWidth=\"6\" markerHeight=\"6\" orient=\"auto-start-reverse\"><path d=\"M0 0L10 5L0 10z\" fill=\"").Append(Dim).Append("\"/></marker></defs>");

    private static string End(StringBuilder s) => s.Append("</svg>").ToString();

    private static void Rect(StringBuilder s, double x, double y, double w, double h, string fill) =>
        s.Append(CultureInfo.InvariantCulture, $"<rect x=\"{x}\" y=\"{y}\" width=\"{w}\" height=\"{h}\" fill=\"{fill}\"/>");

    private static void Circle(StringBuilder s, double x, double y, double r, string fill) =>
        s.Append(CultureInfo.InvariantCulture, $"<circle cx=\"{x}\" cy=\"{y}\" r=\"{r}\" fill=\"{fill}\"/>");

    private static void Text(StringBuilder s, double x, double y, string text, string fill, int size) =>
        s.Append(CultureInfo.InvariantCulture, $"<text x=\"{x}\" y=\"{y}\" fill=\"{fill}\" font-size=\"{size}\" text-anchor=\"middle\">{text}</text>");

    private static void Horizontal(StringBuilder s, double x0, double x1, double y, string label)
    {
        s.Append(CultureInfo.InvariantCulture, $"<line x1=\"{x0}\" y1=\"{y}\" x2=\"{x1}\" y2=\"{y}\" stroke=\"{Dim}\" marker-start=\"url(#a)\" marker-end=\"url(#a)\"/>");
        Text(s, (x0 + x1) / 2, y - 4, label, Dim, 13);
    }

    private static void Vertical(StringBuilder s, double y0, double y1, double x, string label)
    {
        s.Append(CultureInfo.InvariantCulture, $"<line x1=\"{x}\" y1=\"{y0}\" x2=\"{x}\" y2=\"{y1}\" stroke=\"{Dim}\" marker-start=\"url(#a)\" marker-end=\"url(#a)\"/>");
        Text(s, x + 12, ((y0 + y1) / 2) + 4, label, Dim, 13);
    }
}
