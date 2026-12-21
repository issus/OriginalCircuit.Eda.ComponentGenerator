using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Gull-wing lead forms and a two-draft moulding on the dual-row bodies: Coto's wide shoulder (b1)
/// and 10° / 2° drafts (request 20261219-2100), and Toshiba's LF4 sloped lead (20261219-2030 item 1).
/// </summary>
public class GullWingFormTests
{
    private static (string? Step, IssueList Issues) Build(Action<PackageDefinition>? change)
    {
        PackageDefinition p = PackageFamilyTests.So14();
        change?.Invoke(p);
        var issues = new IssueList();
        _ = OriginalCircuit.Eda.ComponentGenerator.Packages.PackageFamilies.Find(p.Family)!.Describe(p, issues);
        if (issues.HasErrors)
        {
            return (null, issues);
        }

        return (BodyGenerator.Generate(p, "X", issues)?.StepText, issues);
    }

    private static void Param(PackageDefinition p, string name, double value) => p.Params![name] = JsonSerializer.SerializeToElement(value);

    public static TheoryData<string> Forms => ["b1", "draftBelow", "leadAngle"];

    [Theory]
    [MemberData(nameof(Forms))]
    public void Each_form_changes_the_body(string form)
    {
        (string? plain, _) = Build(null);
        (string? formed, IssueList issues) = Build(p =>
        {
            switch (form)
            {
                case "b1": p.Dims["b1"] = 0.8; break;
                case "draftBelow": Param(p, "draft", 10); Param(p, "draftBelow", 2); break;
                default: Param(p, "leadAngle", 60); break;
            }
        });
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        // A sloped drop can shorten the foot, which the template reports; nothing warns about the option.
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path != "package");
        Assert.NotEqual(plain, formed);
    }

    [Theory]
    [InlineData("b1", 0.4, "package.dims.b1")]
    [InlineData("leadAngle", 10, "package.params.leadAngle")]
    [InlineData("draftBelow", 45, "package.params.draftBelow")]
    public void Out_of_range_forms_are_errors_at_their_path(string form, double value, string path)
    {
        (_, IssueList issues) = Build(p =>
        {
            if (form == "b1")
            {
                p.Dims["b1"] = value;
            }
            else
            {
                Param(p, form, value);
            }
        });
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }
}
