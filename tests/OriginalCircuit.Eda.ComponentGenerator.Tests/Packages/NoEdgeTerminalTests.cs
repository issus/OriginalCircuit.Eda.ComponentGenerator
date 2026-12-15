using System.Text;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A flat no-lead part with no edge terminals (request 20261215-0100 item 1): EPC's PQFNs, every
/// pin a bar running edge to edge with necks, or a column with arms to one edge. package.terminals
/// is an empty list and each pin an exposed pad with tabs.
/// </summary>
public class NoEdgeTerminalTests
{
    [Fact]
    public async Task Every_pin_is_one_pad_and_the_body_draws_each_bar()
    {
        string json = await File.ReadAllTextAsync(Path.Combine(TestPaths.Examples, "epc-epc2366-pqfn-bars.json"));
        GenerationResult result = await new ComponentGenerator().GenerateAsync(json);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);

        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        foreach (PcbComponent fp in library.Components.Cast<PcbComponent>())
        {
            // Pins 1 to 5, named by the pinout: G, S, D, S, D.
            Assert.Equal(["D", "D", "G", "S", "S"], fp.Pads.Cast<PcbPad>().Select(p => p.Designator).Order(StringComparer.Ordinal));
        }

        string step = Encoding.UTF8.GetString(result.File(GeneratedFileKind.Step)!.Content);
        Assert.Contains("'pad5'", step, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_terminal_list_needs_exposed_pads()
    {
        PackageDefinition p = PackageFamilyTests.Package("dfn", new() { ["D"] = 2.6, ["E"] = 3.3, ["A"] = 0.7 });
        p.Terminals = [];
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("dfn")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.terminals");
    }

    [Fact]
    public void A_placed_terminal_part_s_kind_is_checked()
    {
        PackageDefinition p = PackageFamilyTests.Package("dfn", new() { ["D"] = 2.6, ["E"] = 3.3, ["A"] = 0.7 }, """{ "kind": "SOIC" }""");
        p.Terminals = [];
        p.ExposedPads = [new ExposedPadDefinition { Width = 0.5, Height = 2.0 }];
        var issues = new IssueList();
        PackageFamilies.Find("dfn")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.kind");
    }

    /// <summary>The vendors' family names the library uses (request 20261215-0200) are allowed.</summary>
    [Theory]
    [InlineData("dfn", "TDSON")]
    [InlineData("dfn", "PowerFLAT")]
    [InlineData("dfn", "LFCSP")]
    [InlineData("dfn", "QFN")]
    [InlineData("qfn", "VFQFPN")]
    public void A_vendor_s_family_name_is_a_kind(string family, string kind)
    {
        PackageDefinition p = PackageFamilyTests.Package(family, new() { ["D"] = 2.6, ["E"] = 3.3, ["A"] = 0.7 }, $$"""{ "kind": "{{kind}}" }""");
        p.Terminals = [];
        p.ExposedPads = [new ExposedPadDefinition { Width = 0.5, Height = 2.0 }];
        var issues = new IssueList();
        PackageFamilies.Find(family)!.Describe(p, issues);
        Assert.DoesNotContain(issues.All, i => i.Path == "package.params.kind");
    }
}
