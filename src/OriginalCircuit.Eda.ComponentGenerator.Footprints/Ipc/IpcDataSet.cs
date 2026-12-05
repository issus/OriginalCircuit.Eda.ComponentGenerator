using System.Reflection;
using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;

namespace OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;

/// <summary>The rounding increments a lead type's table gives for Z, G and X.</summary>
public sealed class IpcRounding
{
    /// <summary>The increment Z (outer extent) is rounded to.</summary>
    public double Outer { get; set; }

    /// <summary>The increment G (inner gap) is rounded to.</summary>
    public double Inner { get; set; }

    /// <summary>The increment X (pad width) is rounded to.</summary>
    public double Side { get; set; }
}

/// <summary>One lead type's solder fillet goals, per density level [least, nominal, most].</summary>
public sealed class IpcLeadTypeData
{
    /// <summary>The table the values come from ("3-5").</summary>
    public string Table { get; set; } = "";

    /// <summary>What the table covers.</summary>
    public string Description { get; set; } = "";

    /// <summary>The fillet that sets Z.</summary>
    public double[] Outer { get; set; } = [];

    /// <summary>The fillet that sets G.</summary>
    public double[] Inner { get; set; } = [];

    /// <summary>The fillet that sets X.</summary>
    public double[] Side { get; set; } = [];

    /// <summary>The courtyard excess.</summary>
    public double[] Courtyard { get; set; } = [];

    /// <summary>The rounding increments.</summary>
    public IpcRounding Round { get; set; } = new();

    /// <summary>For gull-wing leads that reach under the body: the reduced inner (heel) goals.</summary>
    public double[]? InnerWhenLeadsUnderBody { get; set; }

    /// <summary>The note that defines <see cref="InnerWhenLeadsUnderBody"/>.</summary>
    public string? InnerWhenLeadsUnderBodyNote { get; set; }
}

/// <summary>A ball grid array land size row: the land for a nominal ball diameter.</summary>
public sealed class IpcBallLand
{
    /// <summary>The nominal ball diameter.</summary>
    public double Ball { get; set; }

    /// <summary>The land's reduction from the nominal ball diameter (0.25 = 25%).</summary>
    public double Reduction { get; set; }

    /// <summary>The nominal land diameter.</summary>
    public double Land { get; set; }

    /// <summary>The land diameter at maximum material condition.</summary>
    public double LandMmc { get; set; }

    /// <summary>The land diameter at least material condition.</summary>
    public double LandLmc { get; set; }
}

/// <summary>
/// A revision of IPC-7351's solder fillet tables, loaded from a data file, with where every value
/// came from. Adding a revision is adding a data file.
/// </summary>
public sealed class IpcDataSet
{
    private static readonly Lazy<IpcDataSet> s_ipc7351_2005 = new(() => LoadEmbedded("ipc-7351-2005.json"));

    /// <summary>The data set id ("ipc-7351-2005").</summary>
    public string Id { get; set; } = "";

    /// <summary>The standard and revision.</summary>
    public string Title { get; set; } = "";

    /// <summary>Whether the values were checked against a copy of the standard.</summary>
    public bool Verified { get; set; }

    /// <summary>Where the values came from.</summary>
    public string Source { get; set; } = "";

    /// <summary>The fillet goals by lead type key.</summary>
    public Dictionary<string, IpcLeadTypeData> LeadTypes { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Where the ball grid land sizes came from.</summary>
    public string BallLandsSource { get; set; } = "";

    /// <summary>Ball grid array land sizes by nominal ball diameter, largest ball first.</summary>
    public List<IpcBallLand> BallLands { get; set; } = [];

    /// <summary>IPC-7351 (February 2005).</summary>
    public static IpcDataSet Ipc7351_2005 => s_ipc7351_2005.Value;

    /// <summary>The data set with the given id.</summary>
    /// <exception cref="ArgumentException">Unknown id.</exception>
    public static IpcDataSet Get(string id) => id switch
    {
        "ipc-7351-2005" => Ipc7351_2005,
        _ => throw new ArgumentException($"Unknown IPC data set '{id}'. Available: ipc-7351-2005.", nameof(id)),
    };

    /// <summary>The data key for a lead type at a pitch (gull-wing leads split at 0.625 mm).</summary>
    public static string Key(LeadType type, double? pitch) => type switch
    {
        LeadType.GullWing => pitch is double p && p <= 0.625 + 1e-9 ? "gull-wing-fine" : "gull-wing",
        LeadType.JLead => "j-lead",
        LeadType.Chip => "chip",
        LeadType.ChipSmall => "chip-small",
        LeadType.Melf => "melf",
        LeadType.BottomOnly => "bottom-only",
        LeadType.Castellated => "castellated",
        LeadType.Butt => "butt",
        LeadType.InwardL => "inward-l",
        LeadType.FlatLug => "flat-lug",
        LeadType.FlatNoLead => "flat-no-lead",
        _ => "son",
    };

    /// <summary>The goals for a lead type at a pitch.</summary>
    public IpcLeadTypeData For(LeadType type, double? pitch) =>
        LeadTypes.TryGetValue(Key(type, pitch), out IpcLeadTypeData? d)
            ? d
            : throw new InvalidOperationException($"{Id} has no data for lead type '{Key(type, pitch)}'.");

    /// <summary>The index of a density level in the [least, nominal, most] arrays.</summary>
    public static int Index(FootprintVariant variant) => variant switch
    {
        FootprintVariant.IpcLeast => 0,
        FootprintVariant.IpcNominal => 1,
        FootprintVariant.IpcMost => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(variant), variant, "The manufacturer pattern has no IPC density level."),
    };

    private static IpcDataSet LoadEmbedded(string file)
    {
        Assembly assembly = typeof(IpcDataSet).Assembly;
        string name = assembly.GetManifestResourceNames().Single(n => n.EndsWith(file, StringComparison.Ordinal));
        using Stream stream = assembly.GetManifestResourceStream(name)!;
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        return JsonSerializer.Deserialize<IpcDataSet>(stream, options) ?? throw new InvalidOperationException($"Empty IPC data set {file}.");
    }
}
