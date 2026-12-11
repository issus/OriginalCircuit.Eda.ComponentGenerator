using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Core;

/// <summary>
/// Drawing codes written short in names (request 20261211-0515): MaxLinear's POD-00000098 made
/// "MAXLINEAR SOT-223-3 POD-00000098" 32 characters before the density suffix, past the 31 Altium
/// keeps. Names drop a long number's leading zeros; the description and report keep the code whole.
/// </summary>
public class DrawingCodeNameTests
{
    [Theory]
    [InlineData("POD-00000098", "POD-98")]
    [InlineData("POD-00000025", "POD-25")]
    [InlineData("PO-00009", "PO-9")]
    [InlineData("POD-00000000", "POD-0")]
    [InlineData("C04-00094_A", "C04-94_A")]
    [InlineData("MS-001", "MS-001")]
    [InlineData("MO-220", "MO-220")]
    [InlineData("0015988", "0015988")]
    [InlineData("DRC0010K", "DRC0010K")]
    [InlineData("SOT108-1", "SOT108-1")]
    [InlineData("A019", "A019")]
    public void A_long_number_after_a_separator_loses_its_leading_zeros(string code, string expected) =>
        Assert.Equal(expected, Names.ShortCode(code));

    private static JsonObject Sot223(Action<JsonObject>? edit = null)
    {
        var definition = (JsonObject)JsonNode.Parse(File.ReadAllText(TestPaths.Example("aos-to-252.json")))!;
        definition["outputs"] = new JsonArray("pcblib");
        definition["part"]!["manufacturer"] = "MaxLinear";
        definition["package"]!["name"] = "SOT-223-3";
        definition["package"]!["code"] = "POD-00000098";
        edit?.Invoke((JsonObject)definition["package"]!);
        return definition;
    }

    private static string Report(GenerationResult result) => System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content);

    [Fact]
    public async Task Names_write_the_code_short_and_the_description_and_report_keep_it_whole()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Sot223().ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Contains("MAXLINEAR SOT-223-3 POD-98", result.File(GeneratedFileKind.PcbLib)!.Name, StringComparison.Ordinal);
        Assert.Contains("drawing code POD-00000098 written POD-98", Report(result), StringComparison.Ordinal);

        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        PcbComponent nominal = library.Components.Cast<PcbComponent>().Single(c => c.Name == "MAXLINEAR SOT-223-3 POD-98-N");
        Assert.True(nominal.Name.Length <= Names.MaxFootprintNameLength);
        Assert.EndsWith(", drawing POD-00000098", nominal.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Code_verbatim_keeps_the_code_as_given()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Sot223(p =>
        {
            p["code"] = "PO-00009";
            p["codeVerbatim"] = true;
        }).ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Contains("SOT-223-3 PO-00009", result.File(GeneratedFileKind.PcbLib)!.Name, StringComparison.Ordinal);
        Assert.DoesNotContain("written", Report(result), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_profile_can_keep_codes_as_given()
    {
        var profile = new StyleProfile();
        profile.Naming.ShortenCodes = false;
        GenerationResult result = await new ComponentGenerator(profile).GenerateAsync(Sot223(p => p["code"] = "PO-00009").ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Contains("SOT-223-3 PO-00009", result.File(GeneratedFileKind.PcbLib)!.Name, StringComparison.Ordinal);
    }

    /// <summary>
    /// A code the package name already says is left out (request 20261211-0640: Toshiba's WCSP4F
    /// is named and coded "WCSP4F", which made "TOSHIBA WCSP4F WCSP4F").
    /// </summary>
    [Theory]
    [InlineData("WCSP4F", "WCSP4F", "MAXLINEAR WCSP4F-N")]
    [InlineData("wcsp4f", "WCSP4F", "MAXLINEAR wcsp4f-N")]
    [InlineData("SOT-89-5", "SOT-89-5", "MAXLINEAR SOT-89-5-N")]
    [InlineData("TO-252 PO-00009", "PO-00009", "MAXLINEAR TO-252 PO-00009-N")]
    [InlineData("TO-252 PO-9", "PO-00009", "MAXLINEAR TO-252 PO-9-N")]
    [InlineData("SOT-223-3", "POD-00000098", "MAXLINEAR SOT-223-3 POD-98-N")]
    [InlineData("XWCSP4F", "WCSP4F", "MAXLINEAR XWCSP4F WCSP4F-N")]
    public async Task A_code_the_package_name_already_says_is_not_repeated(string name, string code, string expected)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Sot223(p =>
        {
            p["name"] = name;
            p["code"] = code;
        }).ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Contains(library.Components.Cast<PcbComponent>(), c => c.Name == expected);
    }
}
