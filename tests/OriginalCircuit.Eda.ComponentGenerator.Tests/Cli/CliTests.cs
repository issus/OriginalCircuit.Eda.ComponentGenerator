using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Cli;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Cli;

public sealed class CliTests : IDisposable
{
    private const string Ambiguous = """{"schemaVersion":"1.0","outputs":["schlib"],"part":{"manufacturer":"X","partNumber":"Y"},"pins":[{"number":"1","name":"CSN"},{"number":"2","name":"GND"}]}""";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ocgen-cli-" + Guid.NewGuid().ToString("N"));

    public CliTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static async Task<(int Exit, string Out, string Err)> RunAsync(params string[] args)
    {
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        int exit = await CliApp.RunAsync(args, stdout, stderr);
        return (exit, stdout.ToString(), stderr.ToString());
    }

    private string Write(string relative, string content)
    {
        string path = Path.Combine(_dir, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public async Task Validate_reports_what_generation_would()
    {
        string bad = Write("bad.json", Ambiguous);
        (int exit, string output, _) = await RunAsync("validate", bad, TestPaths.Example("ti-tlv9002-opamp.json"));
        Assert.Equal(CliApp.Invalid, exit);
        Assert.Contains("bad.json: invalid", output, StringComparison.Ordinal);
        Assert.Contains("pins[0].role", output, StringComparison.Ordinal);
        Assert.Contains("ti-tlv9002-opamp.json: valid", output, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(_dir, "*.SchLib"));
    }

    [Fact]
    public async Task Batch_regenerates_a_folder_into_the_same_structure()
    {
        Write("defs/power/ldo.json", File.ReadAllText(TestPaths.Example("ti-tlv75533p-dbv.json")));
        Write("defs/amps/tlv9002.json", File.ReadAllText(TestPaths.Example("ti-tlv9002-opamp.json")));
        Write("defs/amps/broken.json", Ambiguous);
        string output = Path.Combine(_dir, "out");

        (int exit, string text, _) = await RunAsync("batch", Path.Combine(_dir, "defs"), "-o", output, "--jobs", "2");
        Assert.Equal(CliApp.Invalid, exit);
        Assert.Contains("2 of 3 definitions generated, 1 failed.", text, StringComparison.Ordinal);
        Assert.Single(Directory.GetFiles(Path.Combine(output, "power"), "*.PcbLib"));
        Assert.Single(Directory.GetFiles(Path.Combine(output, "power"), "*.step"));
        Assert.Single(Directory.GetFiles(Path.Combine(output, "amps"), "*.SchLib"));

        // Results come back in file order, whatever order the jobs finished in.
        (_, string json, _) = await RunAsync("batch", Path.Combine(_dir, "defs"), "-o", output, "--json");
        string[] files = JsonDocument.Parse(json).RootElement.EnumerateArray().Select(e => Path.GetFileName(e.GetProperty("file").GetString()!)).ToArray();
        Assert.Equal(["broken.json", "tlv9002.json", "ldo.json"], files);
    }

    [Fact]
    public async Task Batch_needs_a_folder()
    {
        (int exit, _, string err) = await RunAsync("batch", Path.Combine(_dir, "missing"));
        Assert.Equal(CliApp.Usage, exit);
        Assert.Contains("folder", err, StringComparison.Ordinal);
        Assert.Equal(CliApp.Usage, (await RunAsync("batch", _dir, "--jobs", "0")).Exit);
    }

    [Fact]
    public async Task Preview_writes_pictures()
    {
        (int exit, _, _) = await RunAsync("preview", TestPaths.Example("ti-tlv9002-opamp.json"), "-o", _dir);
        Assert.Equal(CliApp.Ok, exit);
        Assert.Equal(["TI TLV9002IDR part 1 symbol.svg", "TI TLV9002IDR part 2 symbol.svg"], Directory.GetFiles(_dir, "*.svg").Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }
}
