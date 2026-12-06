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

    [Fact]
    public async Task Import_writes_a_definition_per_package_that_generates()
    {
        string table = Write("LDO1.tsv", "Name\tSOT-23\tSC-70\nVIN\t1\t4\nGND\t2\t2\nEN\t3\t1\nVOUT\t5\t3\n");
        string output = Path.Combine(_dir, "defs");
        (int exit, string text, string err) = await RunAsync("import", table, "-o", output, "--manufacturer", "Example");
        Assert.True(exit == CliApp.Ok, text + err);
        Assert.Contains("read as Pin table", text, StringComparison.Ordinal);
        string[] files = [.. Directory.GetFiles(output, "*.json").Select(Path.GetFileName).Order(StringComparer.Ordinal)!];
        Assert.Equal(["LDO1 SC-70.json", "LDO1 SOT-23.json"], files);
        Assert.Contains("\"manufacturer\": \"Example\"", File.ReadAllText(Path.Combine(output, files[0])), StringComparison.Ordinal);

        (exit, text, _) = await RunAsync("validate", Path.Combine(output, files[1]));
        Assert.True(exit == CliApp.Ok, text);
    }

    [Fact]
    public async Task Import_reads_companions_from_beside_the_file_and_reports_as_JSON()
    {
        string device = Write("sim/EFR32X.device", """
            <?xml version="1.0"?>
            <device:Device xmlns:device="http://www.silabs.com/ss/hwconfig/device.ecore">
              <mcu label="EFR32X"><pinOut description="QFN8"><pin number="1" defaultLabel="PC0" portBankIndex="2" pinIndex="0"/><pin number="2" defaultLabel="VDD"/></pinOut></mcu>
            </device:Device>
            """);
        Write("sim/PORTIO.portio", """
            <?xml version="1.0"?>
            <portio:Portio xmlns:portio="http://www.silabs.com/ss/hwconfig/portio.ecore"><module name="USART0"><selector><route name="TX"><location portBankIndex="2" pinIndex="0"/></route></selector></module></portio:Portio>
            """);
        string output = Path.Combine(_dir, "out");
        (int exit, string json, _) = await RunAsync("import", device, "-o", output, "--json");
        Assert.Equal(CliApp.Ok, exit);
        using JsonDocument report = JsonDocument.Parse(json);
        Assert.Equal("simplicity", report.RootElement.GetProperty("importer").GetString());
        Assert.Empty(report.RootElement.GetProperty("issues").EnumerateArray());
        Assert.Contains("USART0_TX", File.ReadAllText(Path.Combine(output, "EFR32X.json")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Import_of_an_unknown_file_fails_and_importers_lists_the_formats()
    {
        (int exit, string text, _) = await RunAsync("import", Write("x.bin", "nothing"), "-o", _dir);
        Assert.Equal(CliApp.Invalid, exit);
        Assert.Contains("not a file any importer recognises", text, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(_dir, "*.json"));

        (exit, text, _) = await RunAsync("importers");
        Assert.Equal(CliApp.Ok, exit);
        Assert.Contains("cubemx", text, StringComparison.Ordinal);
        Assert.Contains("sysconfig", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Generate_reads_the_body_model_relative_to_the_definition()
    {
        string definition = Write("parts/r0603.json", Generation.ExternalBodyTests.Definition("models/r0603.step"));
        byte[] model = Generation.ExternalBodyTests.Fitting;
        Directory.CreateDirectory(Path.Combine(_dir, "parts", "models"));
        File.WriteAllBytes(Path.Combine(_dir, "parts", "models", "r0603.step"), model);
        string output = Path.Combine(_dir, "out");

        (int exit, string text, _) = await RunAsync("generate", definition, "-o", output);
        Assert.True(exit == 0, text);
        string step = Assert.Single(Directory.GetFiles(output, "*.step"));
        Assert.Equal(OriginalCircuit.Mech.STEP.Core.StepFile.ParseBytes(model).ToText(), File.ReadAllText(step));

        File.Delete(Path.Combine(_dir, "parts", "models", "r0603.step"));
        (int missing, string missingText, _) = await RunAsync("generate", definition, "-o", output);
        Assert.Equal(CliApp.Invalid, missing);
        Assert.Contains("package.body.model", missingText, StringComparison.Ordinal);
    }
}
