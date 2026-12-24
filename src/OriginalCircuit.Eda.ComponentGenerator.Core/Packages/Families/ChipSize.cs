using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// Which of IPC-7351's two chip tables a wrap-round chip takes. Their headings draw the line by size
/// code: Table 3-5 is for components "equal to or larger than 1608 (0603)", Table 3-6 for "smaller
/// than 1608 (0603)".
/// </summary>
internal static class ChipSize
{
    /// <summary>
    /// The least nominal length (mm) taken as a 1608 where no size code is given. Makers give an 0603 a
    /// nominal length from 1.52 (0.06 in) up: 1.55 for Stackpole RMCF0603 and Vishay RCS0603, 1.6 for
    /// most. The next size down, the 0505, is 1.27 to 1.4 long. The standard gives no length, so this is a house
    /// value between them (1.6 until profile 113).
    /// </summary>
    private const double Length1608 = 1.5;

    /// <summary>How far a chip's nominal length may be from its code's: a wire-wound 0603 is 1.8 mm against 1.52.</summary>
    private const double Tolerance = 0.3;

    /// <summary>The size code parameter of the chip families.</summary>
    public static ParameterSpec Parameter { get; } = new("sizeCode", ParameterType.String,
        "The maker's EIA inch size code, such as \"0603\" (1608 metric), which picks IPC-7351's chip table by the standard's own line: 0603 and larger take Table 3-5, smaller ones Table 3-6. Left out, a nominal length of 1.5 mm or more takes Table 3-5, which covers every usual 0603; give the code for a part its length would put on the wrong side");

    /// <summary>The chip lead type for a component of nominal length <paramref name="l"/>, by its size code where given.</summary>
    public static LeadType Type(PackageReader reader, Dimension l)
    {
        if (reader.String("sizeCode") is not { } given)
        {
            return l.Nominal >= Length1608 - 1e-9 ? LeadType.Chip : LeadType.ChipSmall;
        }

        // A four-digit code's first half is the length in hundredths of an inch (0603: 0.06 in). The
        // two smallest sizes have longer codes: 01005 is 0.4 mm long, 008004 0.25.
        string code = given.Trim();
        double length = code switch
        {
            "01005" => 0.4,
            "008004" => 0.25,
            _ => code.Length == 4 && code.All(char.IsAsciiDigit) ? int.Parse(code.AsSpan(0, 2), CultureInfo.InvariantCulture) * 0.254 : 0,
        };
        if (!(length > 0))
        {
            reader.Issues.Error(reader.ParamPath("sizeCode"), $"'{given}' is not an EIA inch size code: give its four digits, length then width (\"0603\"), or 01005 or 008004.");
            return LeadType.Chip;
        }

        if (l.Nominal > 0 && Math.Abs(l.Nominal - length) > Tolerance * length)
        {
            reader.Issues.Error(reader.ParamPath("sizeCode"), FormattableString.Invariant($"An inch {code} is about {Math.Round(length, 2)} mm long, and L is {l.Nominal}: give the EIA inch code, not the metric one (metric 1608 is 0603, and metric 0603 is 0201)."));
        }

        return length >= (6 * 0.254) - 1e-9 ? LeadType.Chip : LeadType.ChipSmall;
    }
}
