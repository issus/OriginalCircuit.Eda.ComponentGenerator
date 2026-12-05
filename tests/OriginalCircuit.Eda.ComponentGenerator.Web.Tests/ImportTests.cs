using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace OriginalCircuit.Eda.ComponentGenerator.Web.Tests;

public sealed class ImportTests : IClassFixture<WebFactory>
{
    private const string Table = "Pin,Name\n1,VIN\n2,GND\n3,EN\n4,NC\n5,VOUT\n";

    private readonly WebFactory _factory;

    public ImportTests(WebFactory factory) => _factory = factory;

    private static MultipartFormDataContent Form(string name, string fileName, string content)
    {
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return new MultipartFormDataContent { { file, name, fileName } };
    }

    [Fact]
    public async Task Imports_a_pin_table_into_definitions_that_validate()
    {
        HttpClient client = _factory.CreateClient();
        HttpResponseMessage response = await client.PostAsync("/api/v1/import", Form("file", "LDO1.csv", Table));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("csv", body.GetProperty("importer").GetString());
        JsonElement part = Assert.Single(body.GetProperty("parts").EnumerateArray());
        Assert.Equal("LDO1.json", part.GetProperty("fileName").GetString());
        Assert.Equal(5, part.GetProperty("pins").GetInt32());

        string definition = part.GetProperty("definition").GetRawText();
        HttpResponseMessage valid = await client.PostAsync("/api/v1/validate", new StringContent(definition, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);

        JsonElement importers = await client.GetFromJsonAsync<JsonElement>("/api/v1/importers");
        Assert.Contains(importers.EnumerateArray(), i => i.GetProperty("id").GetString() == "cubemx");
    }

    [Fact]
    public async Task Bad_import_requests_are_refused_with_reasons()
    {
        HttpClient client = _factory.CreateClient();
        HttpResponseMessage unknown = await client.PostAsync("/api/v1/import", Form("file", "x.bin", "nothing"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
        Assert.Contains("not a file any importer recognises", await unknown.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        HttpResponseMessage wrongPart = await client.PostAsync("/api/v1/import", Form("definition", "x.csv", Table));
        Assert.Equal(HttpStatusCode.BadRequest, wrongPart.StatusCode);

        HttpResponseMessage json = await client.PostAsync("/api/v1/import", new StringContent("{}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, json.StatusCode);

        HttpResponseMessage noName = await client.PostAsync("/api/v1/import", new MultipartFormDataContent { { new StringContent(Table), "file" } });
        Assert.Equal(HttpStatusCode.BadRequest, noName.StatusCode);
        Assert.Contains("file name", await noName.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_import_over_the_limit_is_refused()
    {
        using var factory = new WebFactory(("Limits:MaxImportBytes", "1024"));
        HttpClient client = factory.CreateClient();
        HttpResponseMessage response = await client.PostAsync("/api/v1/import", Form("file", "big.csv", "Pin,Name\n" + string.Concat(Enumerable.Repeat("1,VIN\n", 400))));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("larger than the limit", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_MCP_tool_imports_text_and_base64_files()
    {
        HttpClient http = _factory.CreateClient();
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(http.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
            http,
            null,
            ownsHttpClient: true);
        await using McpClient client = await McpClient.CreateAsync(transport);

        CallToolResult text = await client.CallToolAsync("import_pins", new Dictionary<string, object?>
        {
            ["file"] = new { fileName = "LDO1.csv", content = Table },
        });
        Assert.NotEqual(true, text.IsError);
        string output = string.Join("\n", text.Content.OfType<TextContentBlock>().Select(t => t.Text));
        Assert.Contains("Read 1 part(s)", output, StringComparison.Ordinal);
        Assert.Contains("\"partNumber\": \"LDO1\"", output, StringComparison.Ordinal);

        CallToolResult b64 = await client.CallToolAsync("import_pins", new Dictionary<string, object?>
        {
            ["file"] = new { fileName = "LDO1.csv", contentBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(Table)) },
        });
        Assert.NotEqual(true, b64.IsError);

        CallToolResult empty = await client.CallToolAsync("import_pins", new Dictionary<string, object?> { ["file"] = new { fileName = "x.csv" } });
        Assert.True(empty.IsError);
    }
}
