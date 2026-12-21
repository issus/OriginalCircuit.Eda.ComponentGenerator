using OriginalCircuit.Eda.ComponentGenerator.Profile;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests;

/// <summary>
/// The built-in profile without its through-hole density levels, for tests of the house
/// through-hole rule and of one through-hole land pattern (the levels add -L, -N and -M beside it).
/// </summary>
internal static class HouseRule
{
    public static StyleProfile Profile()
    {
        var profile = new StyleProfile();
        profile.Footprint.ThroughHoleLevels = null;
        return profile;
    }
}
