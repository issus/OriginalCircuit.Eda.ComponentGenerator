using System.Text;
using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Import;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Import;

/// <summary>Imported pins become definitions that generate; a generated SchLib imports back.</summary>
public class ImportDefinitionTests
{
    [Fact]
    public async Task A_generated_SchLib_imports_back_with_its_pins()
    {
        GenerationResult generated = await new ComponentGenerator().GenerateAsync(await File.ReadAllTextAsync(TestPaths.Example("ti-tlv75533p-dbv.json")));
        Assert.True(generated.Success, string.Join("\n", generated.Issues));
        var definition = JsonNode.Parse(await File.ReadAllTextAsync(TestPaths.Example("ti-tlv75533p-dbv.json")))!;
        var expected = definition["pins"]!.AsArray().Select(p => (Number: (string)p!["number"]!, Name: (string)p["name"]!)).OrderBy(p => p.Number, StringComparer.Ordinal).ToList();

        ImportResult result = PinImporters.Import(new ImportFile("TLV75533.SchLib", generated.File(GeneratedFileKind.SchLib)!.Content));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Equal("schlib", result.Importer);
        ImportedPart part = Assert.Single(result.Parts);
        Assert.Equal(expected, part.Pins.Select(p => (p.Number, p.Name)).OrderBy(p => p.Number, StringComparer.Ordinal).ToList());
        Assert.All(part.Pins, p => Assert.NotNull(p.Electrical));
    }

    [Fact]
    public async Task An_imported_part_is_a_symbol_only_definition_that_generates()
    {
        const string csv = """
            Pin,Name,Alternate
            1,VDD,
            2,PA0,UART_TX/TIM2_CH1
            3,PA1,UART_RX
            4,NRST,
            5,VSS,
            6,BOOT0,
            """;
        ImportResult result = PinImporters.Import(new ImportFile("MCU1.csv", Encoding.UTF8.GetBytes(csv)));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        JsonObject definition = PinImporters.ToDefinition(result.Parts[0] with { Manufacturer = "Example" });
        Assert.Equal("MCU1", (string?)definition["part"]!["partNumber"]);
        Assert.Equal(["UART_TX", "TIM2_CH1"], definition["pins"]![1]!["alternateFunctions"]!.AsArray().Select(f => (string)f!));

        GenerationResult generated = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(generated.Success, string.Join("\n", generated.Issues));
        Assert.NotNull(generated.File(GeneratedFileKind.SchLib));
        Assert.Null(generated.File(GeneratedFileKind.PcbLib));
    }

    [Fact]
    public void Cleanup_puts_a_GPIO_function_first_and_merges_repeated_pads()
    {
        IReadOnlyList<ImportedPin> pins = PinCleanup.Apply(
        [
            new ImportedPin("1", "P0_1") { AlternateFunctions = ["GPIO1", "SPI_SCK", "SPI_SCK", "P0"] },
            new ImportedPin("2", "VDD"),
            new ImportedPin("2", "VDD") { AlternateFunctions = ["VDDIO"] },
            new ImportedPin(" ", "X"),
        ]);
        Assert.Equal(2, pins.Count);
        Assert.Equal("GPIO1", pins[0].Name);
        Assert.Equal(["P0_1", "SPI_SCK", "P0"], pins[0].AlternateFunctions);
        Assert.Equal(["VDDIO"], pins[1].AlternateFunctions);
    }
}
