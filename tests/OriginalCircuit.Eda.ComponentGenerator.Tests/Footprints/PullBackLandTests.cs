using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// Pulled-back terminals' IPC lands at the terminals' own size on request (pullBackLands: pad;
/// request 20261222-0100 item 2: Bourns TBU-DT's DFN-4 5.0x5.0, "land no larger than the pad").
/// </summary>
public class PullBackLandTests
{
    private static PackageDefinition Tbu(string? lands, bool pulled = true) => System.Text.Json.JsonSerializer.Deserialize<PackageDefinition>($$"""
        { "family": "dfn", "name": "DFN-4",
          "dims": { "D": { "nom": 5.00, "tol": 0.10 }, "E": { "nom": 5.00, "tol": 0.10 }, "A": { "min": 0.80, "max": 1.00 }, "A1": { "min": 0, "max": 0.05 }{{(pulled ? ", \"L1\": 0.30" : "")}} },
          "terminals": [
            { "number": "1", "side": "left", "offset": -1.275, "width": 1.85, "length": 3.05 },
            { "number": "2", "side": "right", "offset": -1.275, "width": 1.85, "length": 0.60 },
            { "number": "3", "side": "right", "offset": 1.275, "width": 1.85, "length": 0.60 },
            { "number": "4", "side": "left", "offset": 1.275, "width": 1.85, "length": 3.05 } ],
          "params": { "kind": "DFN"{{(lands is null ? "" : $", \"pullBackLands\": \"{lands}\"")}} } }
        """, DefinitionJson.Options)!;

    private static IReadOnlyList<Footprint> Ipc(PackageDefinition p)
    {
        var issues = new IssueList();
        PackageGeometry? g = PackageFamilies.Find("dfn")!.Describe(p, issues);
        Assert.NotNull(g);
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(g!, "X", null, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return [.. results.Select(r => r.Footprint).Where(f => f.Variant != FootprintVariant.Manufacturer)];
    }

    [Fact]
    public void Pad_lands_are_the_terminals_at_every_level()
    {
        IReadOnlyList<Footprint> levels = Ipc(Tbu("pad"));
        Assert.Equal(3, levels.Count);
        foreach (Footprint f in levels)
        {
            Pad one = f.Pads.Single(p => p.Designator == "1"), two = f.Pads.Single(p => p.Designator == "2");
            Assert.Equal((3.05, 1.85), (one.Width, one.Height));
            Assert.Equal(-0.675, one.Centre.X, 6);
            Assert.Equal((0.6, 1.85), (two.Width, two.Height));
            Assert.Equal(1.9, two.Centre.X, 6);
        }
    }

    [Fact]
    public void By_default_the_no_lead_goals_make_the_lands_larger()
    {
        Pad one = Ipc(Tbu(null)).Single(f => f.Variant == FootprintVariant.IpcNominal).Pads.Single(p => p.Designator == "1");
        Assert.True(one.Width > 3.05 || one.Height > 1.85, $"{one.Width} x {one.Height}");
    }

    [Fact]
    public void Pad_lands_need_a_pull_back()
    {
        var issues = new IssueList();
        PackageFamilies.Find("dfn")!.Describe(Tbu("pad", pulled: false), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.pullBackLands");
    }
}
