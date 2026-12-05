namespace OriginalCircuit.Eda.ComponentGenerator.Tests;

/// <summary>Locations in the repository, found by walking up from the test binaries to the solution file.</summary>
internal static class TestPaths
{
    private static readonly Lazy<string> s_root = new(() =>
    {
        for (DirectoryInfo? d = new(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            if (d.EnumerateFiles("*.slnx").Any())
            {
                return d.FullName;
            }
        }

        throw new InvalidOperationException("Could not find the repository root (no .slnx above the test binaries).");
    });

    public static string Root => s_root.Value;

    public static string Examples => Path.Combine(Root, "examples");

    public static string Golden => Path.Combine(Root, "tests", "OriginalCircuit.Eda.ComponentGenerator.Tests", "Golden");

    public static string Example(string name) => Path.Combine(Examples, name);

    /// <summary>
    /// Compares text with a committed golden file. Set OCGEN_UPDATE_GOLDEN=1 to rewrite the golden
    /// files from the current output (then review the diff before committing).
    /// </summary>
    public static void AssertGolden(string name, string actual)
    {
        string path = Path.Combine(Golden, name);
        actual = actual.Replace("\r\n", "\n", StringComparison.Ordinal);
        if (Environment.GetEnvironmentVariable("OCGEN_UPDATE_GOLDEN") == "1")
        {
            Directory.CreateDirectory(Golden);
            File.WriteAllText(path, actual);
            return;
        }

        Assert.True(File.Exists(path), $"Golden file {name} is missing. Run the tests with OCGEN_UPDATE_GOLDEN=1 to create it.");
        string expected = File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);
        if (expected != actual)
        {
            // Point at the first differing line so the failure is diagnosable.
            string[] e = expected.Split('\n'), a = actual.Split('\n');
            int line = Enumerable.Range(0, Math.Min(e.Length, a.Length)).FirstOrDefault(i => e[i] != a[i], Math.Min(e.Length, a.Length));
            Assert.Fail($"{name} differs at line {line + 1}:\n  expected: {(line < e.Length ? e[line] : "<end>")}\n  actual:   {(line < a.Length ? a[line] : "<end>")}");
        }
    }
}
