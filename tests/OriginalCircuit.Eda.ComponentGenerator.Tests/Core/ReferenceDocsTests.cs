namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Core;

public class ReferenceDocsTests
{
    private static string ReferencePath => Path.Combine(TestPaths.Root, "guides", "reference.md");

    [Fact]
    public void Published_reference_matches_the_code()
    {
        string generated = ReferenceDocs.Generate();
        if (Environment.GetEnvironmentVariable("OCGEN_UPDATE_GOLDEN") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ReferencePath)!);
            File.WriteAllText(ReferencePath, generated);
        }

        Assert.True(File.Exists(ReferencePath), "Run 'ocgen reference > guides/reference.md'.");
        Assert.Equal(generated, File.ReadAllText(ReferencePath).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void Reference_covers_every_family_and_role()
    {
        string doc = ReferenceDocs.Generate();
        Assert.All(OriginalCircuit.Eda.ComponentGenerator.Packages.PackageFamilies.All, f => Assert.Contains($"### {f.Id}", doc, StringComparison.Ordinal));
        Assert.All(OriginalCircuit.Eda.ComponentGenerator.Symbols.Roles.All, r => Assert.Contains($"`{r.Id}`", doc, StringComparison.Ordinal));
    }
}
