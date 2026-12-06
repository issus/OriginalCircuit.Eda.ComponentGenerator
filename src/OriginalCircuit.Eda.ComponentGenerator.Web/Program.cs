using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics;
using OriginalCircuit.Eda.ComponentGenerator.Web;
using OriginalCircuit.Eda.ComponentGenerator.Web.Api;
using OriginalCircuit.Eda.ComponentGenerator.Web.Mcp;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<WebLimits>(builder.Configuration.GetSection("Limits"));
WebLimits limits = builder.Configuration.GetSection("Limits").Get<WebLimits>() ?? new WebLimits();

// The largest request: a definition and a footprint library, base64-encoded when sent over MCP.
builder.WebHost.ConfigureKestrel(k =>
{
    k.Limits.MaxRequestBodySize = Math.Max(limits.MaxDefinitionBytes + (((long)limits.MaxFootprintLibraryBytes + limits.MaxBodyModelBytes) * 4 / 3), (long)limits.MaxImportBytes * 4 / 3) + (64 * 1024);
    k.AddServerHeader = false;
});

builder.Services.AddSingleton<GeneratorService>();

// The browser UI: interactive server rendering, so it calls the generator directly and needs no
// JavaScript toolchain. Messages from the browser can carry a whole definition.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddHubOptions(o => o.MaximumReceiveMessageSize = limits.MaxDefinitionBytes + (64 * 1024));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<BusyExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    o.SerializerOptions.DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
});

// Each client address gets a budget of generating requests; reading the format is not limited.
int permits = builder.Configuration.GetValue("RateLimit:PermitsPerMinute", 60);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(ApiEndpoints.GenerationPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

builder.Services.AddMcpServer(o =>
    {
        o.ServerInfo = new() { Name = "originalcircuit-component-generator", Version = OriginalCircuit.Eda.ComponentGenerator.ComponentGenerator.Version };
        o.ServerInstructions = """
            Generates Altium component libraries (schematic symbol SchLib, footprint PcbLib with the
            manufacturer and IPC-7351 L/N/M land patterns and embedded 3D bodies, and a STEP model)
            from a JSON component definition. Read get_definition_guide first, then write the
            definition from the datasheet: give every pin its role from the pin-description table, and
            take package dimensions with their tolerances from the package drawing. Check it with
            validate_component, look at it with preview_component, and take the files with
            generate_component. When there is a vendor pin file (CubeMX, SysConfig, MCUXpresso, ATDF,
            a KiCad or Altium library, BXL, IBIS, a CSV pin table), start from import_pins.
            """;
    })
    .WithHttpTransport(o => o.Stateless = true)
    .WithTools<ComponentTools>();

WebApplication app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseAntiforgery();

app.MapGet("/health", () => TypedResults.Ok("ok"));
app.MapComponentApi();
app.MapMcp("/mcp").RequireRateLimiting(ApiEndpoints.GenerationPolicy);
app.MapStaticAssets();
app.MapRazorComponents<OriginalCircuit.Eda.ComponentGenerator.Web.Components.App>()
    .AddInteractiveServerRenderMode();

app.Run();

/// <summary>The web host's entry point (public for the integration tests).</summary>
public partial class Program;

/// <summary>Turns a busy service into 429 and a generation timeout into 503, with a message.</summary>
internal sealed class BusyExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        int? status = exception switch
        {
            ServiceBusyException => StatusCodes.Status429TooManyRequests,
            TimeoutException => StatusCodes.Status503ServiceUnavailable,
            _ => null,
        };
        if (status is null)
        {
            return false;
        }

        httpContext.Response.StatusCode = status.Value;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = { Status = status, Title = exception.Message },
        }).ConfigureAwait(false);
    }
}
