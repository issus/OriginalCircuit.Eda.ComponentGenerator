using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

/// <summary>
/// Supply and ground pins sort by name, not pin number: a family together in natural order, the
/// families at their first pin number (request 20261213-1800).
/// </summary>
public class SupplyOrderTests
{
    private static SymbolPart One(IEnumerable<object> pins)
    {
        var issues = new IssueList();
        SymbolResult? r = SymbolGenerator.Generate(SymbolGeneratorTests.Definition(pins, null), new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return Assert.Single(r!.Symbol.Parts);
    }

    private static List<string> Names(SymbolPart part, string prefix) =>
        [.. part.Pins.Where(p => p.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).OrderByDescending(p => p.Location.Y).ThenBy(p => p.Location.X).Select(p => p.Name)];

    [Fact]
    public void Supplies_sort_by_name_family_then_number()
    {
        // TI LMX2487 (WQFN-24): VddRF1 3, VddRF2 9, VddRF5 11, VddIF1 14, VddIF2 17, VddRF3 22, VddRF4 24.
        SymbolPart part = One(
        [
            new { number = "3", name = "VddRF1", role = "power.in" },
            new { number = "9", name = "VddRF2", role = "power.in" },
            new { number = "11", name = "VddRF5", role = "power.in" },
            new { number = "14", name = "VddIF1", role = "power.in" },
            new { number = "17", name = "VddIF2", role = "power.in" },
            new { number = "22", name = "VddRF3", role = "power.in" },
            new { number = "24", name = "VddRF4", role = "power.in" },
            new { number = "1", name = "CE", role = "control.enable" },
            new { number = "2", name = "OUT", role = "signal.out" },
            new { number = "4", name = "GND", role = "ground" },
        ]);
        Assert.Equal(["VddRF1", "VddRF2", "VddRF3", "VddRF4", "VddRF5", "VddIF1", "VddIF2"], Names(part, "Vdd"));
    }

    [Fact]
    public void Numbers_sort_naturally_and_shared_names_stay_together()
    {
        SymbolPart part = One(
        [
            new { number = "1", name = "VDD10", role = "power.in" },
            new { number = "2", name = "VDD9", role = "power.in" },
            new { number = "3", name = "VDD", role = "power.in" },
            new { number = "7", name = "VDD9", role = "power.in" },
            new { number = "4", name = "IN", role = "signal.in" },
            new { number = "5", name = "OUT", role = "signal.out" },
            new { number = "6", name = "AGND2", role = "ground.analog" },
            new { number = "8", name = "AGND1", role = "ground.analog" },
        ]);
        Assert.Equal(["VDD", "VDD9", "VDD9", "VDD10"], Names(part, "VDD"));
        Assert.Equal(["AGND1", "AGND2"], Names(part, "AGND"));
    }

    [Fact]
    public void An_indexed_supply_comes_before_its_unindexed_fellows()
    {
        // A BGA's VBAT on a late ball (request 20261222-0230 item 12): index 1 puts it first.
        List<object> pins =
        [
            new { number = "A1", name = "VDD", role = "power.in" },
            new { number = "B2", name = "VDDA", role = "power.in" },
            new { number = "C3", name = "VBAT", role = "power.in", index = 1 },
            new { number = "D1", name = "PA0", role = "io.port" },
            new { number = "D2", name = "VSS", role = "ground" },
        ];
        Assert.Equal(["VBAT", "VDD", "VDDA"], Names(One(pins), "V").Where(n => n != "VSS"));

        // Unindexed, the supplies keep their name and ball order.
        pins[2] = new { number = "C3", name = "VBAT", role = "power.in" };
        Assert.Equal(["VDD", "VDDA", "VBAT"], Names(One(pins), "V").Where(n => n != "VSS"));
    }
}
