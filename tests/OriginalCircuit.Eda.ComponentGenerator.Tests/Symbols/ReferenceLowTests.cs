using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

/// <summary>
/// A low or negative reference (VREF-, VREFL) sits on the left directly above the ground block,
/// one blank row between: a reference, not a ground (request 20261221-1600, the library owner's
/// rule for STM32U5A9, NXP MKE02Z and MC9S08AC).
/// </summary>
public class ReferenceLowTests
{
    private static SymbolPart One(string low, string? role = null)
    {
        object Pin(string number, string name, string? r = null) => r is null ? new { number, name } : new { number, name, role = r };
        object[] pins =
        [
            Pin("1", "VDD"), Pin("2", "VREF+"), Pin("3", "RESET", "control.reset"), Pin("4", "BOOT0", "config.mode"),
            role is null ? Pin("5", low) : Pin("5", low, role), Pin("6", "VSS"), Pin("7", "VSSA"), Pin("8", "PA0", "io.port"),
        ];
        var issues = new IssueList();
        SymbolResult? r = SymbolGenerator.Generate(SymbolGeneratorTests.Definition(pins, null), new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return Assert.Single(r!.Symbol.Parts);
    }

    [Theory]
    [InlineData("VREF-")]
    [InlineData("VREFL")]
    [InlineData("VREFN")]
    [InlineData("ADREFLO")]
    public void The_low_reference_sits_one_row_above_the_grounds(string low)
    {
        SymbolPart part = One(low);
        var left = part.Pins.Where(p => p.Location.X < 0).OrderByDescending(p => p.Location.Y).ToList();
        int at = left.FindIndex(p => p.Name == low), vss = left.FindIndex(p => p.Name == "VSS");
        Assert.True(at >= 0 && vss == at + 1, string.Join(", ", left.Select(p => p.Name)));

        // One blank row between the reference and the grounds; the positive reference stays with the supplies.
        // The default pin pitch is one 100 mil grid: one blank row is 200 between the pins.
        Assert.Equal(200, left[at].Location.Y - left[vss].Location.Y);
        Assert.True(left.FindIndex(p => p.Name == "VREF+") < left.FindIndex(p => p.Name == "RESET"));
    }

    [Fact]
    public void The_role_places_it_whatever_its_name()
    {
        SymbolPart part = One("ADC_LOREF", "power.ref.low");
        var left = part.Pins.Where(p => p.Location.X < 0).OrderByDescending(p => p.Location.Y).Select(p => p.Name).ToList();
        Assert.Equal(left.IndexOf("ADC_LOREF") + 1, left.IndexOf("VSS"));
    }
}
