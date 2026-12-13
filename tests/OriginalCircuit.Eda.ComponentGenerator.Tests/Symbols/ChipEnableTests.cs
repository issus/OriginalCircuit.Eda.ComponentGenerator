using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

/// <summary>
/// A pin that enables, sleeps or shuts down the whole chip is the next pin below the supplies, on
/// the left, one blank row under them (requests 20261213-2000 and 2300). Function and channel
/// enables keep their places. MODE is ordered first among the middle pins by hand, so a chip enable
/// (above the middle zone) is above it and any other enable below it.
/// </summary>
public class ChipEnableTests
{
    private static SymbolPart One(IEnumerable<object> pins)
    {
        var issues = new IssueList();
        SymbolResult? r = SymbolGenerator.Generate(SymbolGeneratorTests.Definition(pins), new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return Assert.Single(r!.Symbol.Parts);
    }

    private static SymbolPin P(SymbolPart part, string number) => part.Pins.Single(p => p.Number == number);

    private static object[] Regulator(string enableName, string enableRole, object? placement = null) =>
    [
        new { number = "1", name = "VIN", role = "power.in" },
        new { number = "2", name = "GND", role = "ground" },
        placement is null ? new { number = "3", name = enableName, role = enableRole } : new { number = "3", name = enableName, role = enableRole, placement },
        new { number = "4", name = "NR", role = "config.strap" },
        new { number = "5", name = "OUT", role = "power.out" },
        new { number = "6", name = "MODE", role = "control.other", placement = new { side = "left", zone = "middle", order = 1 } },
    ];

    [Theory]
    [InlineData("EN")]
    [InlineData("CE")]
    [InlineData("SHDN_N")]
    [InlineData("nSLEEP")]
    [InlineData("STB_N")]
    [InlineData("PDN")]
    [InlineData("EN/UVLO")]
    public void A_whole_chip_enable_is_the_next_pin_below_the_supply(string name)
    {
        SymbolPart part = One(Regulator(name, "control.enable"));
        Assert.Equal(SymbolSide.Left, P(part, "3").Side);
        Assert.Equal(200, P(part, "1").Location.Y - P(part, "3").Location.Y, 6);
        Assert.True(P(part, "3").Location.Y > P(part, "6").Location.Y, "the enable is above the side's other pins");
    }

    [Fact]
    public void Several_chip_enables_sit_together()
    {
        // NXP TJA1043: EN and STB_N, one blank row under the supplies, no gap between them (request 20261213-2300).
        SymbolPart part = One(
        [
            new { number = "3", name = "VCC", role = "power.in" },
            new { number = "10", name = "VBAT", role = "power.in" },
            new { number = "6", name = "EN", role = "control.enable" },
            new { number = "14", name = "STB_N", role = "control.enable" },
            new { number = "9", name = "WAKE", role = "control.other" },
            new { number = "2", name = "GND", role = "ground" },
            new { number = "8", name = "ERR_N", role = "status.out" },
        ]);
        Assert.Equal(200, P(part, "10").Location.Y - P(part, "6").Location.Y, 6);
        Assert.Equal(100, P(part, "6").Location.Y - P(part, "14").Location.Y, 6);
        Assert.True(P(part, "14").Location.Y > P(part, "9").Location.Y);
    }

    [Fact]
    public void A_chip_enable_role_needs_no_particular_name()
    {
        SymbolPart part = One(Regulator("ON_OFF", "control.enable.chip"));
        Assert.Equal(200, P(part, "1").Location.Y - P(part, "3").Location.Y, 6);
    }

    [Theory]
    [InlineData("ENOSC")]
    [InlineData("EN1")]
    public void A_function_or_channel_enable_keeps_its_place(string name)
    {
        SymbolPart part = One(Regulator(name, "control.enable"));
        Assert.True(P(part, "6").Location.Y > P(part, "3").Location.Y, "the enable sorts with the other controls, below MODE");
    }

    [Fact]
    public void A_placed_enable_stays_where_it_was_put()
    {
        SymbolPart part = One(Regulator("EN", "control.enable", new { side = "left", zone = "middle", order = 9 }));
        Assert.True(P(part, "6").Location.Y > P(part, "3").Location.Y, "the placed enable stays in the middle zone, below MODE");
    }
}
