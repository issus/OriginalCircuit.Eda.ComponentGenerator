using System.Security.Cryptography;
using System.Text;

namespace OriginalCircuit.Eda.ComponentGenerator.Altium;

/// <summary>
/// Identifiers derived from a seed (a hash of the input) so the same definition always writes the
/// same GUIDs and unique ids, instead of fresh random ones.
/// </summary>
public sealed class DeterministicIds
{
    private readonly string _seed;

    /// <summary>Creates ids from a seed.</summary>
    public DeterministicIds(string seed) => _seed = seed ?? throw new ArgumentNullException(nameof(seed));

    /// <summary>The seed, which the library writers also take for the ids and times they make themselves.</summary>
    public string Seed => _seed;

    /// <summary>A GUID for <paramref name="label"/>.</summary>
    public Guid Guid(string label)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes(_seed + "\n" + label), hash);
        Span<byte> bytes = hash[..16];
        bytes[7] = (byte)((bytes[7] & 0x0F) | 0x50); // version 5 style (name-based)
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80); // RFC 4122 variant
        return new Guid(bytes);
    }

    /// <summary>A GUID for <paramref name="label"/> in Altium's text form, "{XXXXXXXX-…}".</summary>
    public string GuidText(string label) => "{" + Guid(label).ToString("D").ToUpperInvariant() + "}";

    /// <summary>An eight-letter Altium unique id for <paramref name="label"/>.</summary>
    public string UniqueId(string label)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes(_seed + "\nuid\n" + label), hash);
        var chars = new char[8];
        for (int i = 0; i < 8; i++)
        {
            chars[i] = (char)('A' + (hash[i] % 26));
        }

        return new string(chars);
    }

    /// <summary>A seed from some text (a definition's JSON).</summary>
    public static string SeedFrom(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text ?? "")))[..32];
}
