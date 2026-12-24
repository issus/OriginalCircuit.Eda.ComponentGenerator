using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Web.Tests;

public sealed class ApiTests : IClassFixture<WebFactory>
{
    private readonly WebFactory _factory;

    public ApiTests(WebFactory factory) => _factory = factory;

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    [Fact]
    public async Task Lists_and_describes_families()
    {
        HttpClient client = _factory.CreateClient();
        JsonElement families = await client.GetFromJsonAsync<JsonElement>("/api/v1/families");
        Assert.Contains(families.EnumerateArray(), f => f.GetProperty("id").GetString() == "soic");

        JsonElement soic = await client.GetFromJsonAsync<JsonElement>("/api/v1/families/soic");
        Assert.Contains(soic.GetProperty("dimensions").EnumerateArray(), d => d.GetProperty("name").GetString() == "e");

        HttpResponseMessage missing = await client.GetAsync("/api/v1/families/nope");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains("/api/v1/families", await missing.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Serves_the_schema_reference_guide_roles_and_examples()
    {
        HttpClient client = _factory.CreateClient();
        Assert.Equal(DefinitionSchema.Generate(), await client.GetStringAsync("/api/v1/schema"));
        Assert.Equal(ReferenceDocs.Generate(), await client.GetStringAsync("/api/v1/reference"));
        Assert.StartsWith("# The component definition format", await client.GetStringAsync("/api/v1/guide"), StringComparison.Ordinal);

        JsonElement roles = await client.GetFromJsonAsync<JsonElement>("/api/v1/roles");
        Assert.Contains(roles.EnumerateArray(), r => r.GetProperty("id").GetString() == "power.in" && r.GetProperty("side").GetString() == "left");

        string[] examples = (await client.GetFromJsonAsync<string[]>("/api/v1/examples"))!;
        Assert.Contains("ti-tlv9002-opamp.json", examples);
        Assert.Equal(Repo.Example("ti-tlv9002-opamp.json"), await client.GetStringAsync("/api/v1/examples/ti-tlv9002-opamp.json"));
    }

    [Fact]
    public async Task Validate_reports_generation_errors_with_their_paths()
    {
        HttpClient client = _factory.CreateClient();
        HttpResponseMessage ok = await client.PostAsync("/api/v1/validate", Json(Repo.Example("ti-tlv75533p-dbv.json")));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        // CSN could be an SPI chip select or a current-sense input: the classifier asks for the role.
        const string Ambiguous = """{"schemaVersion":"1.0","outputs":["schlib"],"part":{"manufacturer":"X","partNumber":"Y"},"pins":[{"number":"1","name":"CSN"},{"number":"2","name":"GND"}]}""";
        HttpResponseMessage bad = await client.PostAsync("/api/v1/validate", Json(Ambiguous));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);
        JsonElement body = await bad.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("valid").GetBoolean());
        Assert.Contains(body.GetProperty("issues").EnumerateArray(), i => i.GetProperty("path").GetString() == "pins[0].role" && i.GetProperty("severity").GetString() == "error");

        HttpResponseMessage malformed = await client.PostAsync("/api/v1/validate", Json("{ \"outputs\": [ "));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, malformed.StatusCode);
    }

    [Fact]
    public async Task Generate_returns_the_same_files_as_the_core()
    {
        string json = Repo.Example("ti-tlv75533p-dbv.json");
        GenerationResult core = await new ComponentGenerator().GenerateAsync(json);

        HttpResponseMessage response = await _factory.CreateClient().PostAsync("/api/v1/generate", Json(json));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/zip", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("SCH - POWER - LDO - TI TLV75533PDBV SOT-23-5.zip", response.Content.Headers.ContentDisposition?.FileNameStar);

        using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync(), ZipArchiveMode.Read);
        Assert.Equal(core.Files.Select(f => f.Name), zip.Entries.Select(e => e.FullName));
        foreach (GeneratedFile file in core.Files)
        {
            using var content = new MemoryStream();
            await using (Stream entry = zip.GetEntry(file.Name)!.Open())
            {
                await entry.CopyToAsync(content);
            }

            Assert.Equal(await Repo.ComparableAsync(file.Name, file.Content), await Repo.ComparableAsync(file.Name, content.ToArray()));
        }
    }

    [Fact]
    public async Task Generate_as_json_carries_files_and_previews()
    {
        string json = Repo.Example("ti-tlv9002-opamp.json");
        HttpResponseMessage response = await _factory.CreateClient().PostAsync("/api/v1/generate?format=json&previews=true", Json(json));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("success").GetBoolean());
        JsonElement schlib = Assert.Single(body.GetProperty("files").EnumerateArray(), f => f.GetProperty("kind").GetString() == "schlib");
        Assert.Equal(schlib.GetProperty("size").GetInt32(), Convert.FromBase64String(schlib.GetProperty("content").GetString()!).Length);

        var previews = body.GetProperty("previews").EnumerateArray().ToList();
        Assert.Equal([1, 2], previews.Select(p => p.GetProperty("part").GetInt32()));
        Assert.All(previews, p => Assert.StartsWith("<?xml", p.GetProperty("content").GetString(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task Preview_draws_symbol_footprints_and_model()
    {
        HttpResponseMessage response = await _factory.CreateClient().PostAsync("/api/v1/preview", Json(Repo.Example("ti-tlv75533p-dbv.json")));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var kinds = body.GetProperty("previews").EnumerateArray().Select(p => p.GetProperty("kind").GetString()).ToList();
        Assert.Equal(["symbol", "footprint", "footprint", "footprint", "model"], kinds);
        JsonElement model = body.GetProperty("previews").EnumerateArray().Last();
        Assert.Equal("image/png", model.GetProperty("mediaType").GetString());
        Assert.Equal(0x89, Convert.FromBase64String(model.GetProperty("content").GetString()!)[0]);
    }

    /// <summary>A footprint with pads on the bottom has a second picture, marked as that side's (request 20261224-0509).</summary>
    [Fact]
    public async Task Preview_marks_the_picture_of_the_bottom_side()
    {
        const string definition = """
            { "part": { "manufacturer": "X", "partNumber": "EDGE" }, "outputs": ["pcblib"], "orientation": { "rotation": 0 },
              "package": { "family": "custom", "name": "EDGE", "dims": { "D": 4, "E": 4, "A": 2 } },
              "landPatterns": { "manufacturer": { "pads": [
                { "number": "1", "x": 0, "y": -1, "width": 1, "height": 2 },
                { "number": "2", "x": 0, "y": -1, "width": 1, "height": 2, "side": "bottom" } ] } } }
            """;
        HttpResponseMessage response = await _factory.CreateClient().PostAsync("/api/v1/preview?model=false", Json(definition));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal([null, "bottom"], body.GetProperty("previews").EnumerateArray().Select(p => p.TryGetProperty("side", out JsonElement side) ? side.GetString() : null));
    }

    [Fact]
    public async Task Multipart_takes_the_body_model_a_definition_names()
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(Repo.Example("resistor-0603.json"))!;
        node["package"]!["body"] = new System.Text.Json.Nodes.JsonObject { ["model"] = "r0603.step" };
        string definition = node.ToJsonString();
        var part = new OriginalCircuit.Mech.STEP.Modeling.Part("r0603").Add(
            "body",
            OriginalCircuit.Mech.STEP.Modeling.Primitives.Box(new OriginalCircuit.Mech.STEP.Geometry.Vec3(-0.8, -0.4, 0), new OriginalCircuit.Mech.STEP.Geometry.Vec3(0.8, 0.4, 0.45), "body"),
            OriginalCircuit.Mech.STEP.Modeling.Appearance.FromHex("#202020", "epoxy"));
        byte[] model = Encoding.ASCII.GetBytes(OriginalCircuit.Mech.STEP.Build.StepExporter.Export(part).ToText());
        HttpClient client = _factory.CreateClient();

        async Task<HttpResponseMessage> Post(byte[]? body)
        {
            var form = new MultipartFormDataContent
            {
                { new StringContent(definition, Encoding.UTF8, "application/json"), "definition", "part.json" },
            };
            if (body is not null)
            {
                var file = new ByteArrayContent(body);
                file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                form.Add(file, "bodyModel", "r0603.step");
            }

            return await client.PostAsync("/api/v1/validate", form);
        }

        HttpResponseMessage ok = await Post(model);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        HttpResponseMessage missing = await Post(null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, missing.StatusCode);
        Assert.Contains("\"path\":\"package.body.model\"", await missing.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Multipart_takes_a_footprint_library_to_check_pins_against()
    {
        byte[] library = await Repo.FootprintLibraryAsync();
        HttpClient client = _factory.CreateClient();

        async Task<HttpResponseMessage> Post(string definition)
        {
            var form = new MultipartFormDataContent
            {
                { new StringContent(definition, Encoding.UTF8, "application/json"), "definition", "part.json" },
            };
            var file = new ByteArrayContent(library);
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "footprintLibrary", "lib.PcbLib");
            return await client.PostAsync("/api/v1/validate", form);
        }

        Assert.Equal(HttpStatusCode.OK, (await Post(Repo.SymbolOnly("TI SOT-23-5 DBV0005A-N"))).StatusCode);

        HttpResponseMessage extra = await Post(Repo.SymbolOnly("TI SOT-23-5 DBV0005A-N", extraPin: true));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, extra.StatusCode);
        Assert.Contains("\"path\":\"pins\"", await extra.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rejects_bad_requests_with_a_message()
    {
        HttpClient client = _factory.CreateClient();
        HttpResponseMessage text = await client.PostAsync("/api/v1/generate", new StringContent("hello", Encoding.UTF8, "text/plain"));
        Assert.Equal(HttpStatusCode.BadRequest, text.StatusCode);
        Assert.Contains("application/json", await text.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        HttpResponseMessage format = await client.PostAsync("/api/v1/generate?format=rar", Json("{}"));
        Assert.Equal(HttpStatusCode.BadRequest, format.StatusCode);

        var form = new MultipartFormDataContent { { new StringContent("x"), "other" } };
        HttpResponseMessage part = await client.PostAsync("/api/v1/validate", form);
        Assert.Equal(HttpStatusCode.BadRequest, part.StatusCode);
        Assert.Contains("Unknown part 'other'", await part.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }
}

public sealed class LimitTests
{
    [Fact]
    public async Task A_definition_over_the_size_limit_is_refused()
    {
        using var factory = new WebFactory(("Limits:MaxDefinitionBytes", "1000"));
        string big = "{\"part\":{\"description\":\"" + new string('x', 2000) + "\"}}";
        HttpResponseMessage response = await factory.CreateClient().PostAsync("/api/v1/validate", new StringContent(big, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("limit of 1000 bytes", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Generating_requests_are_rate_limited_per_client()
    {
        using var factory = new WebFactory(("RateLimit:PermitsPerMinute", "2"));
        HttpClient client = factory.CreateClient();
        var statuses = new List<HttpStatusCode>();
        for (int i = 0; i < 3; i++)
        {
            statuses.Add((await client.PostAsync("/api/v1/validate", new StringContent("{}", Encoding.UTF8, "application/json"))).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[2]);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/families")).StatusCode);
    }
}
