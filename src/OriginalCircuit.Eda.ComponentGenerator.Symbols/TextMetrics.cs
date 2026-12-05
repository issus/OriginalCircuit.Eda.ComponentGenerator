using System.Text.Json;

namespace OriginalCircuit.Eda.ComponentGenerator.Symbols;

/// <summary>
/// Measures text in a schematic font from its advance widths (Data/*.json, written by
/// tools/FontMetrics from the font file), so a symbol's body is sized to its pin names rather
/// than to a character count.
/// </summary>
public sealed class TextMetrics
{
    private readonly Dictionary<char, int> _widths;
    private readonly int _fallback;

    private TextMetrics(string family, Dictionary<char, int> widths)
    {
        Family = family;
        _widths = widths;
        _fallback = widths.TryGetValue('M', out int m) ? m : 1000;
    }

    /// <summary>Times New Roman, Altium's default schematic font.</summary>
    public static TextMetrics TimesNewRoman { get; } = Load("times-new-roman.json");

    /// <summary>The font family.</summary>
    public string Family { get; }

    /// <summary>The advance width of text in ems (a character missing from the table counts as an M).</summary>
    public double Ems(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Sum(c => _widths.TryGetValue(c, out int w) ? w : _fallback) / 1000.0;
    }

    private static TextMetrics Load(string resource)
    {
        using Stream stream = typeof(TextMetrics).Assembly.GetManifestResourceStream($"OriginalCircuit.Eda.ComponentGenerator.Symbols.Data.{resource}")
            ?? throw new InvalidOperationException($"Missing font metrics resource {resource}.");
        using JsonDocument doc = JsonDocument.Parse(stream);
        var widths = doc.RootElement.GetProperty("widths").EnumerateObject().ToDictionary(p => p.Name[0], p => p.Value.GetInt32());
        return new TextMetrics(doc.RootElement.GetProperty("family").GetString()!, widths);
    }
}
