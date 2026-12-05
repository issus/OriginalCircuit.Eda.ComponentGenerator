using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using OriginalCircuit.Altium;
using OriginalCircuit.Eda.ComponentGenerator.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Altium.Models.Sch;

namespace OriginalCircuit.Eda.ComponentGenerator.Web.Tests;

/// <summary>The web service hosted in memory, with settings for a test.</summary>
public sealed class WebFactory : WebApplicationFactory<Program>
{
    private readonly (string Key, string Value)[] _settings;

    public WebFactory()
        : this([])
    {
    }

    internal WebFactory(params (string Key, string Value)[] settings) => _settings = settings;

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        foreach ((string key, string value) in _settings)
        {
            builder.UseSetting(key, value);
        }
    }
}

/// <summary>Repository files and comparisons shared by the tests.</summary>
internal static class Repo
{
    private static readonly Lazy<string> s_root = new(() =>
    {
        for (DirectoryInfo? d = new(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            if (d.EnumerateFiles("*.slnx").Any())
            {
                return d.FullName;
            }
        }

        throw new InvalidOperationException("Could not find the repository root.");
    });

    public static string Example(string name) => File.ReadAllText(Path.Combine(s_root.Value, "examples", name));

    /// <summary>The LDO example as a symbol-only definition linked to the named footprint.</summary>
    public static string SymbolOnly(string footprint, bool extraPin = false)
    {
        JsonNode d = JsonNode.Parse(Example("ti-tlv75533p-dbv.json"))!;
        d["outputs"] = new JsonArray("schlib");
        d.AsObject().Remove("package");
        d.AsObject().Remove("orientation");
        if (extraPin)
        {
            d["pins"]!.AsArray().Add(new JsonObject { ["number"] = "6", ["name"] = "NC" });
        }

        d["symbol"] = new JsonObject { ["footprint"] = footprint };
        return d.ToJsonString();
    }

    /// <summary>The LDO example's footprints alone.</summary>
    public static async Task<byte[]> FootprintLibraryAsync()
    {
        JsonNode d = JsonNode.Parse(Example("ti-tlv75533p-dbv.json"))!;
        d["outputs"] = new JsonArray("pcblib");
        d.AsObject().Remove("pins");
        GenerationResult r = await new ComponentGenerator().GenerateAsync(d.ToJsonString());
        Assert.True(r.Success, string.Join("\n", r.Issues));
        return r.File(GeneratedFileKind.PcbLib)!.Content;
    }

    /// <summary>
    /// A file's content in a comparable form: the structural dump for Altium libraries (whose
    /// writer stores a few random internal ids), the bytes themselves otherwise.
    /// </summary>
    public static async Task<string> ComparableAsync(string name, byte[] content)
    {
        using var stream = new MemoryStream(content);
        var options = new AltiumTextDump.Options(IncludeDefaults: true);
        if (name.EndsWith(".SchLib", StringComparison.Ordinal))
        {
            return AltiumTextDump.Dump((SchLibrary)await AltiumLibrary.OpenSchLibAsync(stream), options);
        }

        if (name.EndsWith(".PcbLib", StringComparison.Ordinal))
        {
            return AltiumTextDump.Dump((PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream), options);
        }

        // The manifest records each file's hash, which differs with those ids; compare without it.
        return name.EndsWith(".manifest.json", StringComparison.Ordinal) ? "manifest" : Convert.ToHexString(content);
    }
}
