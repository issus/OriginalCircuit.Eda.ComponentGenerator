using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Core;

public class DefinitionJsonTests
{
    [Theory]
    [InlineData("0.8", 0.8, 0.8, 0.8)]
    [InlineData("{\"min\":0.3,\"max\":0.5}", 0.3, 0.4, 0.5)]
    [InlineData("{\"nom\":1.6,\"tol\":0.1}", 1.5, 1.6, 1.7)]
    [InlineData("{\"min\":1.5,\"nom\":1.55,\"max\":1.7}", 1.5, 1.55, 1.7)]
    [InlineData("{\"max\":0.55}", 0.55, 0.55, 0.55)]
    [InlineData("{\"basic\":1.0}", 1.0, 1.0, 1.0)]
    public void Dimension_reads_every_form(string json, double min, double nom, double max)
    {
        var issues = new IssueList();
        ComponentDefinition? d = DefinitionJson.Parse($"{{\"package\":{{\"family\":\"chip-resistor\",\"dims\":{{\"L\":{json}}}}}}}", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Dimension l = d!.Package!.Dims["L"];
        Assert.Equal(min, l.Min, 9);
        Assert.Equal(nom, l.Nominal, 9);
        Assert.Equal(max, l.Max, 9);
    }

    /// <summary>A value of the wrong kind names what is accepted (request 20261222-0100 item 5).</summary>
    [Theory]
    [InlineData("""{"pins":[{"number":"1","name":"A","electrical":"openCollector"}]}""", "pins[0].electrical", "open-collector")]
    [InlineData("""{"package":{"family":"soic","body":{"pin1Dot":"yes"}}}""", "package.body.pin1Dot", "true or false")]
    [InlineData("""{"package":{"family":"soic","body":{"pin1MarkDiameter":"big"}}}""", "package.body.pin1MarkDiameter", "a number")]
    public void A_wrong_value_names_what_is_accepted(string json, string path, string named)
    {
        var issues = new IssueList();
        Assert.Null(DefinitionJson.Parse(json, issues));
        Issue issue = Assert.Single(issues.All);
        Assert.Equal(path, issue.Path);
        Assert.Contains(named, issue.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("System.", issue.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Dimension_round_trips()
    {
        var d = new ComponentDefinition { Package = new PackageDefinition { Family = "chip-resistor" } };
        d.Package.Dims["L"] = Dimension.Range(1.5, 1.7);
        d.Package.Dims["W"] = Dimension.Exact(0.8);
        d.Package.Dims["D"] = Dimension.BasicValue(1.0);
        var issues = new IssueList();
        ComponentDefinition back = DefinitionJson.Parse(DefinitionJson.Write(d), issues)!;
        Assert.Equal(d.Package.Dims["L"], back.Package!.Dims["L"]);
        Assert.Equal(d.Package.Dims["W"], back.Package.Dims["W"]);
        Assert.True(back.Package.Dims["D"].Basic);
        Assert.False(back.Package.Dims["W"].Basic);
    }

    [Fact]
    public void Unknown_property_is_reported_with_its_path()
    {
        var issues = new IssueList();
        Assert.Null(DefinitionJson.Parse("{\"part\":{\"partNumbr\":\"X\"}}", issues));
        Issue issue = Assert.Single(issues.All);
        Assert.Equal(IssueSeverity.Error, issue.Severity);
        Assert.Equal("part.partNumbr", issue.Path);
    }

    [Fact]
    public void Bad_enum_is_reported_with_its_path()
    {
        var issues = new IssueList();
        Assert.Null(DefinitionJson.Parse("{\"outputs\":[\"pcblib\",\"gerber\"]}", issues));
        Assert.StartsWith("outputs", Assert.Single(issues.All).Path, StringComparison.Ordinal);
    }

    [Fact]
    public void Bad_dimension_is_reported()
    {
        var issues = new IssueList();
        Assert.Null(DefinitionJson.Parse("{\"package\":{\"family\":\"x\",\"dims\":{\"L\":{\"mid\":1}}}}", issues));
        Issue issue = Assert.Single(issues.All);
        Assert.Contains("mid", issue.Message, StringComparison.Ordinal);
        Assert.StartsWith("package.dims", issue.Path, StringComparison.Ordinal);
    }

    [Fact]
    public void Comments_and_trailing_commas_are_allowed()
    {
        var issues = new IssueList();
        ComponentDefinition? d = DefinitionJson.Parse("{ // a resistor\n \"outputs\": [\"pcblib\",], }", issues);
        Assert.NotNull(d);
        Assert.True(d.Wants(OutputKind.PcbLib));
    }

    [Fact]
    public void Oversized_input_is_rejected()
    {
        var issues = new IssueList();
        Assert.Null(DefinitionJson.Parse(new string(' ', DefinitionJson.MaxBytes + 1), issues));
        Assert.True(issues.HasErrors);
    }

    [Fact]
    public void Deeply_nested_input_is_rejected_not_thrown()
    {
        var issues = new IssueList();
        string json = "{\"part\":{\"parameters\":" + new string('[', 100) + new string(']', 100) + "}}";
        Assert.Null(DefinitionJson.Parse(json, issues));
        Assert.True(issues.HasErrors);
    }
}
