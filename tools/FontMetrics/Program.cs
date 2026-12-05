using System.Buffers.Binary;
using System.Globalization;
using System.Text;

// Usage: FontMetrics <font.ttf> <family name> > table.json
// Writes the advance width of each printable ASCII character, in thousandths of an em, read from
// the font's cmap (format 4, Windows Unicode) and hmtx tables.
if (args.Length != 2)
{
    Console.Error.WriteLine("usage: FontMetrics <font.ttf> <family name>");
    return 1;
}

byte[] font = File.ReadAllBytes(args[0]);
var tables = new Dictionary<string, int>(StringComparer.Ordinal);
int numTables = U16(4);
for (int i = 0; i < numTables; i++)
{
    int record = 12 + (i * 16);
    tables[Encoding.ASCII.GetString(font, record, 4)] = (int)U32(record + 8);
}

int unitsPerEm = U16(tables["head"] + 18);
int numberOfHMetrics = U16(tables["hhea"] + 34);
int hmtx = tables["hmtx"];
int Advance(int glyph) => U16(hmtx + (4 * Math.Min(glyph, numberOfHMetrics - 1)));

int cmap = tables["cmap"], subtable = -1;
for (int i = 0, n = U16(cmap + 2); i < n; i++)
{
    int platform = U16(cmap + 4 + (i * 8)), encoding = U16(cmap + 6 + (i * 8));
    int offset = (int)U32(cmap + 8 + (i * 8));
    if (platform == 3 && encoding == 1 && U16(cmap + offset) == 4)
    {
        subtable = cmap + offset;
    }
}

if (subtable < 0)
{
    Console.Error.WriteLine("No format 4 Windows Unicode cmap.");
    return 1;
}

int segCount = U16(subtable + 6) / 2;
int ends = subtable + 14, starts = ends + (2 * segCount) + 2, deltas = starts + (2 * segCount), ranges = deltas + (2 * segCount);
int Glyph(int c)
{
    for (int s = 0; s < segCount; s++)
    {
        if (c > U16(ends + (2 * s)))
        {
            continue;
        }

        int start = U16(starts + (2 * s));
        if (c < start)
        {
            return 0;
        }

        int delta = (short)U16(deltas + (2 * s)), rangeOffset = U16(ranges + (2 * s));
        if (rangeOffset == 0)
        {
            return (c + delta) & 0xFFFF;
        }

        int g = U16(ranges + (2 * s) + rangeOffset + (2 * (c - start)));
        return g == 0 ? 0 : (g + delta) & 0xFFFF;
    }

    return 0;
}

var sb = new StringBuilder();
sb.Append("{\n");
sb.Append(CultureInfo.InvariantCulture, $"  \"family\": \"{args[1]}\",\n");
sb.Append("  \"source\": \"Advance widths read from the font's hmtx table by tools/FontMetrics, in thousandths of an em.\",\n");
sb.Append("  \"widths\": {\n");
for (int c = 0x20; c <= 0x7E; c++)
{
    int width = (int)Math.Round(Advance(Glyph(c)) * 1000.0 / unitsPerEm);
    string key = c switch { '"' => "\\\"", '\\' => "\\\\", _ => ((char)c).ToString() };
    sb.Append(CultureInfo.InvariantCulture, $"    \"{key}\": {width}{(c < 0x7E ? "," : "")}\n");
}

sb.Append("  }\n}\n");
Console.Out.Write(sb.ToString());
return 0;

int U16(int at) => BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(at));
uint U32(int at) => BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(at));
