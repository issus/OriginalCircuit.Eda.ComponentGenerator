using System.Net;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Web.Ui;

namespace OriginalCircuit.Eda.ComponentGenerator.Web.Tests;

public sealed class DefinitionDraftTests
{
    private static JsonNode Json(DefinitionDraft d) => JsonNode.Parse(d.ToJson())!;

    [Fact]
    public void An_import_replaces_the_pins_and_sets_the_part_keeping_the_package()
    {
        DefinitionDraft d = DefinitionDraft.Parse(Repo.Example("ti-tlv75533p-dbv.json")).Draft!;
        d.SetOutput("schlib", false);
        var imported = JsonNode.Parse("""{"part":{"manufacturer":"Example","partNumber":"P1","parameters":{"Package":"SOT-23"}},"pins":[{"number":"1","name":"PA0","alternateFunctions":["TX"]}]}""")!.AsObject();
        d.ApplyImport(imported);
        JsonNode j = Json(d);
        Assert.Equal("P1", (string?)j["part"]!["partNumber"]);
        Assert.Equal("SOT-23", (string?)j["part"]!["parameters"]!["Package"]);
        Assert.Equal("PA0", (string?)Assert.Single(j["pins"]!.AsArray())!["name"]);
        Assert.Equal("TX", (string?)j["pins"]![0]!["alternateFunctions"]![0]);
        Assert.Equal("sot-23", (string?)j["package"]!["family"]);
        Assert.True(d.HasOutput("schlib"));
        Assert.True(d.HasOutput("pcblib"));

        var fresh = new DefinitionDraft();
        fresh.ApplyImport(imported);
        Assert.Equal(["schlib"], Json(fresh)["outputs"]!.AsArray().Select(n => (string?)n));
    }

    [Fact]
    public void A_new_draft_is_a_minimal_definition()
    {
        JsonNode j = Json(new DefinitionDraft());
        Assert.Equal("1.0", (string?)j["schemaVersion"]);
        Assert.Equal(["schlib", "pcblib", "step"], j["outputs"]!.AsArray().Select(n => (string?)n));
    }

    [Fact]
    public void Outputs_keep_their_canonical_order()
    {
        var d = new DefinitionDraft();
        d.SetOutput("schlib", false);
        d.SetOutput("schlib", true);
        Assert.Equal(["schlib", "pcblib", "step"], Json(d)["outputs"]!.AsArray().Select(n => (string?)n));
        d.SetOutput("pcblib", false);
        Assert.False(d.HasOutput("pcblib"));
    }

    [Fact]
    public void Dimensions_are_written_as_a_number_or_an_object()
    {
        var d = new DefinitionDraft();
        d.SetFamily("soic");
        Assert.Null(d.SetDimension("e", new DimensionText("", "1.27", "")));
        Assert.Null(d.SetDimension("D", new DimensionText("4.8", "", "5.0")));
        JsonNode dims = Json(d)["package"]!["dims"]!;
        Assert.Equal(1.27, (double)dims["e"]!);
        Assert.Equal(4.8, (double)dims["D"]!["min"]!);
        Assert.Equal(5.0, (double)dims["D"]!["max"]!);
        Assert.Null(dims["D"]!["nom"]);
        Assert.Equal(new DimensionText("4.8", "", "5"), d.Dimension("D"));

        Assert.Contains("not a number", d.SetDimension("b", new DimensionText("0,3", "", "")), StringComparison.Ordinal);
        Assert.Null(d.SetDimension("D", DimensionText.Empty));
        Assert.Null(Json(d)["package"]!["dims"]!["D"]);
    }

    [Fact]
    public void Nominal_and_tolerance_are_shown_as_limits()
    {
        (DefinitionDraft? d, _) = DefinitionDraft.Parse("""{"package":{"family":"soic","dims":{"A":{"nom":1.6,"tol":0.1}}}}""");
        Assert.Equal(new DimensionText("1.5", "1.6", "1.7"), d!.Dimension("A"));
    }

    [Fact]
    public void Changing_family_drops_what_the_new_family_does_not_read()
    {
        var d = new DefinitionDraft();
        d.SetFamily("qfn");
        d.SetDimension("D2", new DimensionText("", "1.5", ""));
        d.SetDimension("e", new DimensionText("", "0.5", ""));
        d.SetParameter("nd", ParameterType.Integer, "4");
        d.SetFamily("sot-23");
        JsonNode package = Json(d)["package"]!;
        Assert.Equal("sot-23", (string?)package["family"]);
        Assert.Null(package["dims"]!["D2"]);
        Assert.Equal(0.5, (double)package["dims"]!["e"]!);
        Assert.Null(package["params"]!["nd"]);
    }

    [Fact]
    public void Parameters_are_typed()
    {
        var d = new DefinitionDraft();
        d.SetFamily("sot-23");
        Assert.Null(d.SetParameter("pinsPerSide", ParameterType.Integer, "3"));
        Assert.Null(d.SetParameter("omit", ParameterType.IntegerList, "5, 6"));
        Assert.NotNull(d.SetParameter("pinsPerSide", ParameterType.Integer, "three"));
        JsonNode p = Json(d)["package"]!["params"]!;
        Assert.Equal(3, (int)p["pinsPerSide"]!);
        Assert.Equal([5, 6], p["omit"]!.AsArray().Select(n => (int)n!));
        Assert.Equal("5, 6", d.Parameter("omit"));

        d.SetFamily("bga");
        Assert.Null(d.SetParameter("omit", ParameterType.StringList, "E5, D4:K11"));
        Assert.Equal(["E5", "D4:K11"], Json(d)["package"]!["params"]!["omit"]!.AsArray().Select(n => (string)n!));
        Assert.Equal("E5, D4:K11", d.Parameter("omit"));
    }

    [Fact]
    public void Fields_the_form_does_not_know_survive_an_edit()
    {
        (DefinitionDraft? d, _) = DefinitionDraft.Parse(Repo.Example("ti-vson-10-drc0010k.json"));
        d!.SetPart("description", "changed");
        JsonNode j = Json(d);
        Assert.NotNull(j["landPatterns"]!["manufacturer"]);
        Assert.Equal("changed", (string?)j["part"]!["description"]);
    }

    [Fact]
    public void Pins_and_roles_are_edited()
    {
        var d = new DefinitionDraft();
        d.SetPins([new PinRow("1", "VIN", "power.in", null), new PinRow("2", "GND", null, "Ground")]);
        Assert.Equal([("1", "VIN", "power.in"), ("2", "GND", "")], d.Pins);
        d.SetPinRole(1, "ground");
        d.SetPinRole(0, "");
        Assert.Equal([("1", "VIN", ""), ("2", "GND", "ground")], d.Pins);
        Assert.Equal("Ground", (string?)Json(d)["pins"]![1]!["description"]);
    }

    [Fact]
    public void Bad_json_is_reported()
    {
        Assert.NotNull(DefinitionDraft.Parse("{ nope").Error);
        Assert.NotNull(DefinitionDraft.Parse("[1, 2]").Error);
    }
}

public sealed class PinListParserTests
{
    [Fact]
    public void Reads_tab_comma_and_space_separated_lines()
    {
        (IReadOnlyList<PinRow> pins, IReadOnlyList<string> errors) = PinListParser.Parse(
            "Pin\tName\tRole\n1\tVIN\tpower.in\n2, GND, ground, Ground pin\n3 EN control.enable Enable input\n\n# comment\n4\tNC");
        Assert.Empty(errors);
        Assert.Equal(
            [
                new PinRow("1", "VIN", "power.in", null),
                new PinRow("2", "GND", "ground", "Ground pin"),
                new PinRow("3", "EN", "control.enable", "Enable input"),
                new PinRow("4", "NC", null, null),
            ],
            pins);
    }

    [Fact]
    public void A_column_that_is_not_a_role_is_a_description()
    {
        PinRow pin = Assert.Single(PinListParser.Parse("7\tSW\tSwitch node").Pins);
        Assert.Null(pin.Role);
        Assert.Equal("Switch node", pin.Description);
    }

    [Fact]
    public void Lines_without_a_name_are_reported()
    {
        (IReadOnlyList<PinRow> pins, IReadOnlyList<string> errors) = PinListParser.Parse("1\tVIN\n2");
        Assert.Single(pins);
        Assert.Contains("Line 2", Assert.Single(errors), StringComparison.Ordinal);
    }
}

public sealed class PackageDiagramTests
{
    [Fact]
    public void Diagrams_label_only_dimensions_their_family_reads()
    {
        foreach (PackageFamily family in PackageFamilies.All)
        {
            if (PackageDiagrams.Svg(family.Id) is not string svg)
            {
                continue;
            }

            XDocument doc = XDocument.Parse(svg);
            var names = family.Dimensions.Select(d => d.Name).ToHashSet(StringComparer.Ordinal);
            var labels = doc.Descendants().Where(e => e.Name.LocalName == "text").Select(e => e.Value)
                .Where(t => t is not ("top" or "side" or "D2×E2")).ToList();
            Assert.NotEmpty(labels);
            Assert.All(labels, l => Assert.True(names.Contains(l), $"{family.Id}: the diagram labels {l}, which the family does not read"));
            if (doc.Descendants().Any(e => e.Name.LocalName == "text" && e.Value == "D2×E2"))
            {
                Assert.Contains("D2", names);
            }
        }

        Assert.NotNull(PackageDiagrams.Svg("soic"));
        Assert.Null(PackageDiagrams.Svg("sod"));
    }
}

public sealed class UiPageTests : IClassFixture<WebFactory>
{
    private readonly WebFactory _factory;

    public UiPageTests(WebFactory factory) => _factory = factory;

    [Fact]
    public async Task The_editor_is_served_with_an_example_loaded()
    {
        HttpResponseMessage response = await _factory.CreateClient().GetAsync("/?example=ti-tlv75533p-dbv.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<title>Component generator</title>", html, StringComparison.Ordinal);
        Assert.Contains("TLV75533PDBV", html, StringComparison.Ordinal);
        Assert.Contains("_framework/blazor.web.js", html, StringComparison.Ordinal);
        Assert.Contains("action=\"api/v1/generate\"", html, StringComparison.Ordinal);
    }
}
