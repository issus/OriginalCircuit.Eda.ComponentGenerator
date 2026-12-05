using System.Globalization;
using System.Text;
using System.Text.Json;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Sch;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.Enums;
using OriginalCircuit.Eda.Models.Sch;

// usage: SymbolCorpus <folder of SchLibs> <corpus.json> [min occurrences, default 5]
if (args.Length < 2)
{
    Console.Error.WriteLine("usage: SymbolCorpus <folder> <corpus.json> [min-occurrences]");
    return 1;
}

int minCount = args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 5;
var files = Directory.EnumerateFiles(args[0], "*", SearchOption.AllDirectories)
    .Where(f => f.EndsWith(".schlib", StringComparison.OrdinalIgnoreCase) && !f.Contains("History", StringComparison.OrdinalIgnoreCase))
    .Order(StringComparer.Ordinal).ToList();

// name → side → count; and the classifier's verdicts against them.
var sides = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
int pins = 0, classified = 0, sideAgree = 0, sideCompared = 0, zoneAgree = 0, zoneCompared = 0, failed = 0;
var disagreements = new Dictionary<string, int>(StringComparer.Ordinal);
var unclassified = new Dictionary<string, int>(StringComparer.Ordinal);

foreach (string file in files)
{
    ISchLibrary library;
    try
    {
        library = await AltiumLibrary.OpenSchLibAsync(file);
    }
    catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException or NotSupportedException or ArgumentException)
    {
        failed++;
        continue;
    }

    foreach (SchComponent component in library.Components.OfType<SchComponent>())
    {
        var all = component.Pins.OfType<SchPin>().Where(p => !p.IsHidden).ToList();
        var names = all.Select(p => Main(p.Name)).ToList();
        foreach (var part in all.GroupBy(p => p.OwnerPartId))
        {
            foreach (var side in part.GroupBy(p => p.Orientation))
            {
                var column = side.OrderByDescending(p => p.Location.Y.ToMils()).ToList();
                for (int i = 0; i < column.Count; i++)
                {
                    SchPin pin = column[i];
                    string name = Main(pin.Name);
                    if (name.Length == 0)
                    {
                        continue;
                    }

                    pins++;
                    string drawn = Side(pin.Orientation);
                    var counts = sides.TryGetValue(name, out var c) ? c : sides[name] = new Dictionary<string, int>(StringComparer.Ordinal);
                    counts[drawn] = counts.GetValueOrDefault(drawn) + 1;

                    Classification verdict = PinClassifier.Classify(name, names);
                    if (verdict.Role is null || verdict.Confidence < 0.6)
                    {
                        unclassified[name] = unclassified.GetValueOrDefault(name) + 1;
                        continue;
                    }

                    classified++;
                    PinRole role = Roles.Find(verdict.Role)!;
                    if (drawn is "left" or "right")
                    {
                        sideCompared++;
                        bool agree = role.Side.ToString().Equals(drawn, StringComparison.OrdinalIgnoreCase);
                        if (agree)
                        {
                            sideAgree++;
                        }
                        else
                        {
                            string key = $"{name} → {verdict.Role} ({role.Side}), v2 {drawn}";
                            disagreements[key] = disagreements.GetValueOrDefault(key) + 1;
                        }

                        // Zone: a pin in the top or bottom third of a column of six or more.
                        if (agree && column.Count >= 6 && role.Zone != SymbolZone.Middle)
                        {
                            double at = i / (double)(column.Count - 1);
                            zoneCompared++;
                            if ((role.Zone == SymbolZone.Upper && at <= 0.4) || (role.Zone == SymbolZone.Lower && at >= 0.6))
                            {
                                zoneAgree++;
                            }
                        }
                    }
                }
            }
        }
    }
}

static string Main(string? name)
{
    // The name before any alternate functions, without overbar markers.
    string n = (name ?? "").Replace("\\", "", StringComparison.Ordinal).Trim();
    int slash = n.IndexOf('/', StringComparison.Ordinal);
    return (slash > 0 ? n[..slash] : n).Trim().Trim('"');
}

static string Side(PinOrientation o) => o switch
{
    PinOrientation.Left => "left",
    PinOrientation.Right => "right",
    PinOrientation.Up => "top",
    _ => "bottom",
};

string Pct(int a, int b) => b == 0 ? "-" : (100.0 * a / b).ToString("0.0", CultureInfo.InvariantCulture) + "%";
var report = new StringBuilder();
report.AppendLine(CultureInfo.InvariantCulture, $"{files.Count} libraries ({failed} unreadable), {pins} visible pins");
report.AppendLine(CultureInfo.InvariantCulture, $"classified {classified} ({Pct(classified, pins)})");
report.AppendLine(CultureInfo.InvariantCulture, $"side agrees with v2: {sideAgree}/{sideCompared} ({Pct(sideAgree, sideCompared)})");
report.AppendLine(CultureInfo.InvariantCulture, $"zone agrees with v2: {zoneAgree}/{zoneCompared} ({Pct(zoneAgree, zoneCompared)})");
report.AppendLine("\ncommonest disagreements:");
foreach (var d in disagreements.OrderByDescending(d => d.Value).Take(60))
{
    report.AppendLine(CultureInfo.InvariantCulture, $"  {d.Value,5}  {d.Key}");
}

report.AppendLine("\ncommonest unclassified names:");
foreach (var u in unclassified.OrderByDescending(u => u.Value).Take(80))
{
    report.AppendLine(CultureInfo.InvariantCulture, $"  {u.Value,5}  {u.Key}");
}

Console.Write(report);

// The corpus: names drawn at least minCount times, with how often on each side.
var corpus = sides.Where(s => s.Value.Values.Sum() >= minCount)
    .OrderBy(s => s.Key, StringComparer.Ordinal)
    .ToDictionary(s => s.Key, s => new SortedDictionary<string, int>(s.Value, StringComparer.Ordinal));
await File.WriteAllTextAsync(args[1], JsonSerializer.Serialize(new
{
    source = "Pin sides counted from the Celestial Altium Library v2 symbols by tools/SymbolCorpus",
    minOccurrences = minCount,
    names = corpus,
}, new JsonSerializerOptions { WriteIndented = true }) + "\n");
return 0;
