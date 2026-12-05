namespace OriginalCircuit.Eda.ComponentGenerator.Import;

/// <summary>
/// Tidies imported pins, as CelestialPinArranger's CheckPinNames did: alternate functions written
/// into the name ("PA9/USART1_TX") are split off, a GPIO function becomes the name where the
/// source used another one, duplicates and functions that repeat the name are dropped, and pins
/// listed twice (one per symbol part or body style) are merged.
/// </summary>
public static class PinCleanup
{
    /// <summary>Tidies the pins.</summary>
    public static IReadOnlyList<ImportedPin> Apply(IEnumerable<ImportedPin> pins)
    {
        ArgumentNullException.ThrowIfNull(pins);
        var result = new List<ImportedPin>();
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (ImportedPin source in pins)
        {
            string number = source.Number.Trim();
            string name = source.Name.Trim();
            if (number.Length == 0 || name.Length == 0)
            {
                continue;
            }

            var functions = new List<string>();
            if (name.Contains('/', StringComparison.Ordinal) && name.Length > 1)
            {
                string[] parts = name.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 1)
                {
                    name = parts[0];
                    functions.AddRange(parts.Skip(1));
                }
            }

            functions.AddRange(source.AlternateFunctions.Select(f => f.Trim()).Where(f => f.Length > 0));

            // A GPIO function names the pin when the source used, say, its pad name.
            if (!name.Contains("GPIO", StringComparison.OrdinalIgnoreCase) && functions.FirstOrDefault(f => f.Contains("GPIO", StringComparison.OrdinalIgnoreCase)) is string gpio)
            {
                functions[functions.IndexOf(gpio)] = name;
                name = gpio;
            }

            string prefix = name.Contains('_', StringComparison.Ordinal) ? name[..name.IndexOf('_', StringComparison.Ordinal)] : "";
            var distinct = functions
                .Where(f => !string.Equals(f, name, StringComparison.Ordinal) && !string.Equals(f, prefix, StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            ImportedPin pin = source with { Number = number, Name = name, AlternateFunctions = distinct };
            if (seen.TryGetValue(number, out int index))
            {
                // The same pad again (another part or body style): keep the first, add any new functions.
                ImportedPin first = result[index];
                result[index] = first with { AlternateFunctions = [.. first.AlternateFunctions.Union(distinct, StringComparer.Ordinal)] };
                continue;
            }

            seen[number] = result.Count;
            result.Add(pin);
        }

        return result;
    }
}
