using System.Text;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace OriginalCircuit.Eda.ComponentGenerator.Web.Tests;

public sealed class McpTests : IClassFixture<WebFactory>
{
    private readonly WebFactory _factory;

    public McpTests(WebFactory factory) => _factory = factory;

    private async Task<McpClient> ConnectAsync()
    {
        HttpClient http = _factory.CreateClient();
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(http.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
            http,
            null,
            ownsHttpClient: true);
        return await McpClient.CreateAsync(transport);
    }

    private static Dictionary<string, object?> Definition(string example) =>
        new() { ["definition"] = JsonDocument.Parse(Repo.Example(example)).RootElement };

    private static string Text(CallToolResult result) =>
        string.Join("\n", result.Content.OfType<TextContentBlock>().Select(t => t.Text));

    [Fact]
    public async Task Lists_the_tools_with_descriptions()
    {
        await using McpClient client = await ConnectAsync();
        var tools = await client.ListToolsAsync();
        Assert.Equal(
            ["describe_family", "generate_component", "get_definition_guide", "get_example", "import_pins", "list_families", "preview_component", "validate_component"],
            tools.Select(t => t.Name).Order(StringComparer.Ordinal));
        Assert.All(tools, t => Assert.False(string.IsNullOrWhiteSpace(t.Description)));
        Assert.False(string.IsNullOrWhiteSpace(client.ServerInstructions));
    }

    [Fact]
    public async Task Describes_the_format()
    {
        await using McpClient client = await ConnectAsync();
        Assert.Contains("soic:", Text(await client.CallToolAsync("list_families", new Dictionary<string, object?>())), StringComparison.Ordinal);

        CallToolResult sot = await client.CallToolAsync("describe_family", new Dictionary<string, object?> { ["family"] = "sot-23" });
        Assert.NotEqual(true, sot.IsError);
        Assert.Contains("Example definition (ti-tlv75533p-dbv.json)", Text(sot), StringComparison.Ordinal);

        CallToolResult missing = await client.CallToolAsync("describe_family", new Dictionary<string, object?> { ["family"] = "nope" });
        Assert.True(missing.IsError);

        string guide = Text(await client.CallToolAsync("get_definition_guide", new Dictionary<string, object?>()));
        Assert.Contains("# The component definition format", guide, StringComparison.Ordinal);
        Assert.Contains("# Definition reference", guide, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Validates_an_object_or_a_string()
    {
        await using McpClient client = await ConnectAsync();
        CallToolResult ok = await client.CallToolAsync("validate_component", Definition("ti-tlv9002-opamp.json"));
        Assert.NotEqual(true, ok.IsError);

        const string Ambiguous = """{"schemaVersion":"1.0","outputs":["schlib"],"part":{"manufacturer":"X","partNumber":"Y"},"pins":[{"number":"1","name":"CSN"},{"number":"2","name":"GND"}]}""";
        CallToolResult bad = await client.CallToolAsync("validate_component", new Dictionary<string, object?> { ["definition"] = Ambiguous });
        Assert.True(bad.IsError);
        Assert.Contains("pins[0].role", Text(bad), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Previews_as_svg_text_and_a_png_image()
    {
        await using McpClient client = await ConnectAsync();
        CallToolResult result = await client.CallToolAsync("preview_component", Definition("ti-tlv75533p-dbv.json"));
        Assert.NotEqual(true, result.IsError);
        Assert.Contains("Footprint TI SOT-23-5 DBV0005A - IPC N", Text(result), StringComparison.Ordinal);
        Assert.Contains("<svg", Text(result), StringComparison.Ordinal);
        ImageContentBlock image = Assert.Single(result.Content.OfType<ImageContentBlock>());
        Assert.Equal("image/png", image.MimeType);
    }

    [Fact]
    public async Task Generates_the_files_as_embedded_resources()
    {
        string json = Repo.Example("ti-tlv75533p-dbv.json");
        GenerationResult core = await new ComponentGenerator().GenerateAsync(json);

        await using McpClient client = await ConnectAsync();
        CallToolResult result = await client.CallToolAsync("generate_component", Definition("ti-tlv75533p-dbv.json"));
        Assert.NotEqual(true, result.IsError);
        var resources = result.Content.OfType<EmbeddedResourceBlock>().Select(r => r.Resource).ToList();
        Assert.Equal(core.Files.Select(f => "component://" + Uri.EscapeDataString(f.Name)), resources.Select(r => r.Uri));
        foreach ((GeneratedFile file, ResourceContents resource) in core.Files.Zip(resources))
        {
            byte[] content = resource switch
            {
                BlobResourceContents blob => blob.DecodedData.ToArray(),
                TextResourceContents text => Encoding.UTF8.GetBytes(text.Text),
                _ => [],
            };
            Assert.Equal(await Repo.ComparableAsync(file.Name, file.Content), await Repo.ComparableAsync(file.Name, content));
        }
    }

    [Fact]
    public async Task Generate_checks_pins_against_an_uploaded_footprint_library()
    {
        string library = Convert.ToBase64String(await Repo.FootprintLibraryAsync());
        await using McpClient client = await ConnectAsync();
        CallToolResult bad = await client.CallToolAsync("generate_component", new Dictionary<string, object?>
        {
            ["definition"] = JsonDocument.Parse(Repo.SymbolOnly("TI SOT-23-5 DBV0005A - IPC N", extraPin: true)).RootElement,
            ["footprintLibraryBase64"] = library,
        });
        Assert.True(bad.IsError);
        Assert.Contains("pins:", Text(bad), StringComparison.Ordinal);
    }
}
