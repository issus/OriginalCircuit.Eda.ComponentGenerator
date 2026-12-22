using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

/// <summary>
/// A current sensor's current path (request 20261221-1830 item 1, Allegro ACS series): IP+ and IP−
/// take the analog.current role, at the top of the left side, and repeated halves stay together,
/// every IP+ then every IP−, rather than interleaving as pairs.
/// </summary>
public class CurrentPathTests
{
    private static SymbolPart One(bool roles, params (string Number, string Name)[] path)
    {
        var pins = path.Select(p => roles ? (object)new { number = p.Number, name = p.Name, role = "analog.current" } : new { number = p.Number, name = p.Name }).ToList();
        pins.Add(new { number = "5", name = "GND", role = "ground" });
        pins.Add(new { number = "6", name = "FILTER", role = "power.decouple" });
        pins.Add(new { number = "7", name = "VIOUT", role = "analog.out" });
        pins.Add(new { number = "8", name = "VCC", role = "power.in" });
        var issues = new IssueList();
        SymbolResult? r = SymbolGenerator.Generate(SymbolGeneratorTests.Definition(pins, null), new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return Assert.Single(r!.Symbol.Parts);
    }

    private static List<string> Left(SymbolPart part) =>
        [.. part.Pins.Where(p => p.Location.X < 0).OrderByDescending(p => p.Location.Y).Select(p => p.Number)];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Repeated_halves_stay_together(bool roles)
    {
        // Pin order 1 IP+, 2 IP-, 3 IP+, 4 IP-: drawn 1, 3 (IP+) then 2, 4 (IP-).
        SymbolPart part = One(roles, ("1", "IP+"), ("2", "IP-"), ("3", "IP+"), ("4", "IP-"));
        List<string> left = Left(part);
        Assert.Equal(["1", "3", "2", "4"], left.Where(n => n is "1" or "2" or "3" or "4"));

        // Below the supply, above the ground.
        Assert.True(left.IndexOf("8") < left.IndexOf("1") && left.IndexOf("4") < left.IndexOf("5"), string.Join(",", left));
    }

    [Fact]
    public void Ascending_halves_keep_their_order()
    {
        SymbolPart part = One(false, ("1", "IP+"), ("2", "IP+"), ("3", "IP-"), ("4", "IP-"));
        Assert.Equal(["1", "2", "3", "4"], Left(part).Where(n => n is "1" or "2" or "3" or "4"));
    }

    [Fact]
    public void A_plain_pair_is_unchanged()
    {
        SymbolPart part = One(false, ("1", "IP+"), ("2", "IP-"));
        Assert.Equal(["1", "2"], Left(part).Where(n => n is "1" or "2"));
    }
}
