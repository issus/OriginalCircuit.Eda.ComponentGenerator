using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Preview;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using OriginalCircuit.Eda.ComponentGenerator.Web.Ui;

namespace OriginalCircuit.Eda.ComponentGenerator.Web.Components.Pages;

/// <summary>
/// The editor: a form over the definition, with the issues and pictures of the result updated
/// as it changes, and the files downloaded through the REST API.
/// </summary>
public sealed partial class Home : IDisposable
{
    private const string NewDefinition = "(new)";
    private const string PinPlaceholder = "1\tVIN\tpower.in\n2\tGND\n3\tEN\tcontrol.enable";

    private static readonly (string Id, string Label)[] Outputs = [("schlib", "Schematic symbol (SchLib)"), ("pcblib", "Footprints (PcbLib)"), ("step", "3D model (STEP)")];
    private static readonly (string Field, string Label)[] PartFields = [("manufacturer", "Manufacturer"), ("partNumber", "Part number"), ("description", "Description"), ("category", "Category"), ("datasheet", "Datasheet URL")];
    private static readonly string[] Corners = ["top-left", "top-right", "bottom-left", "bottom-right"];
    private static readonly string[] Sides = ["left", "right", "top", "bottom"];

    private DefinitionDraft _draft = new();
    private PackageFamily? _family;
    private string _json = "";
    private string? _jsonError;
    private string? _pinText;
    private List<string> _pinErrors = [];
    private readonly Dictionary<string, string> _fieldErrors = new(StringComparer.Ordinal);
    private IReadOnlyList<Issue> _issues = [];
    private IReadOnlyList<PreviewImage> _previews = [];
    private string? _message;
    private bool _busy;
    private bool _success;
    private bool _show3d;
    private CancellationTokenSource? _pending;
    private List<Api.ImportedPartResponse> _imported = [];
    private int _importedIndex;
    private string? _importMessage;
    private bool _importFailed;

    private IEnumerable<string> _formErrors => _fieldErrors.Values;

    private string JsonFileName
    {
        get
        {
            string name = $"{_draft.Part("manufacturer")} {_draft.Part("partNumber")}".Trim();
            char[] invalid = [.. Path.GetInvalidFileNameChars(), '/', '\\', ':', '"'];
            name = string.Concat(name.Select(c => invalid.Contains(c) ? '_' : c));
            return (name.Length == 0 ? "component" : name) + ".json";
        }
    }

    /// <summary>An example to open, by name (?example=ti-tlv9002-opamp.json).</summary>
    [SupplyParameterFromQuery(Name = "example")]
    public string? Example { get; set; }

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        if (Example is { Length: > 0 } name && Catalog.Example(name) is string json && DefinitionDraft.Parse(json).Draft is DefinitionDraft draft)
        {
            _draft = draft;
        }

        Refresh(schedule: false);
    }

    /// <inheritdoc/>
    protected override void OnAfterRender(bool firstRender)
    {
        // Generate once the page is interactive, not while it is prerendered.
        if (firstRender && RendererInfo.IsInteractive && (_draft.Pins.Count > 0 || _draft.Family.Length > 0))
        {
            Schedule();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _pending?.Cancel();
        _pending?.Dispose();
    }

    private static string DataUri(string mediaType, byte[] content) => $"data:{mediaType};base64,{Convert.ToBase64String(content)}";

    private static string Caption(PreviewImage image) => image.Kind switch
    {
        PreviewKind.Symbol => image.Part is int p ? $"{image.Name}, part {p}" : image.Name,
        PreviewKind.Footprint => image.Bottom ? $"{image.Name}, bottom side" : image.Name,
        _ => "3D model",
    };

    private void Change(Action edit)
    {
        edit();
        Refresh(schedule: true);
    }

    private void SetDimension(string name, DimensionText value)
    {
        string key = "dim:" + name;
        if (_draft.SetDimension(name, value) is string error)
        {
            _fieldErrors[key] = error;
            return;
        }

        _fieldErrors.Remove(key);
        Refresh(schedule: true);
    }

    private void SetParameter(ParameterSpec parameter, string? text)
    {
        string key = "param:" + parameter.Name;
        if (_draft.SetParameter(parameter.Name, parameter.Type, text) is string error)
        {
            _fieldErrors[key] = error;
            return;
        }

        _fieldErrors.Remove(key);
        Refresh(schedule: true);
    }

    private void ApplyPins()
    {
        (IReadOnlyList<PinRow> pins, IReadOnlyList<string> errors) = PinListParser.Parse(_pinText ?? "");
        _pinErrors = [.. errors];
        if (pins.Count > 0)
        {
            _draft.SetPins(pins);
            Refresh(schedule: true);
        }
    }

    private void ApplyJson() => Load(_json);

    private void Load(string json)
    {
        (DefinitionDraft? draft, string? error) = DefinitionDraft.Parse(json);
        _jsonError = error;
        if (draft is null)
        {
            return;
        }

        _draft = draft;
        _fieldErrors.Clear();
        _pinErrors = [];
        Refresh(schedule: true);
    }

    private void LoadExampleAsync(ChangeEventArgs e)
    {
        string name = e.Value as string ?? "";
        if (name == NewDefinition)
        {
            _draft = new DefinitionDraft();
            _fieldErrors.Clear();
            Refresh(schedule: true);
        }
        else if (Catalog.Example(name) is string json)
        {
            Load(json);
        }
    }

    private async Task OpenFileAsync(InputFileChangeEventArgs e)
    {
        int limit = Generator.Limits.MaxDefinitionBytes;
        if (e.File.Size > limit)
        {
            _jsonError = $"The file is larger than the limit of {limit} bytes.";
            return;
        }

        await using Stream stream = e.File.OpenReadStream(limit);
        using var reader = new StreamReader(stream);
        Load(await reader.ReadToEndAsync().ConfigureAwait(true));
    }

    private async Task ImportFileAsync(InputFileChangeEventArgs e)
    {
        long remaining = Generator.Limits.MaxImportBytes;
        var files = new List<Import.ImportFile>();
        foreach (IBrowserFile browserFile in e.GetMultipleFiles(1 + Api.ImportRequest.MaxCompanions))
        {
            if (browserFile.Size > remaining)
            {
                Imported(null, $"The files are larger than the limit of {Generator.Limits.MaxImportBytes} bytes.");
                return;
            }

            remaining -= browserFile.Size;
            await using Stream stream = browserFile.OpenReadStream(browserFile.Size);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer).ConfigureAwait(true);
            files.Add(new Import.ImportFile(Path.GetFileName(browserFile.Name), buffer.ToArray()));
        }

        // Files a format reads beside the main one (PORTIO.portio) are companions; the first other file is the one to import.
        var companionNames = Import.PinImporters.All.SelectMany(i => i.Companions).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Import.ImportFile? main = files.FirstOrDefault(f => !companionNames.Contains(f.Name)) ?? files.FirstOrDefault();
        if (main is null)
        {
            return;
        }

        try
        {
            Import.ImportResult result = await Generator.ImportAsync(main, [.. files.Where(f => f != main)], null, CancellationToken.None).ConfigureAwait(true);
            Imported(Api.ImportResponse.From(result), null);
        }
        catch (ServiceBusyException ex)
        {
            Imported(null, ex.Message);
        }
        catch (TimeoutException ex)
        {
            Imported(null, ex.Message);
        }
    }

    private void Imported(Api.ImportResponse? response, string? error)
    {
        _imported = response is { Success: true } ? [.. response.Parts] : [];
        _importedIndex = 0;
        _importFailed = response is not { Success: true };
        string issues = response is null ? "" : string.Join(" ", response.Issues.Select(i => i.Message));
        if (_importFailed)
        {
            _importMessage = error ?? issues;
            return;
        }

        string reader = Import.PinImporters.Find(response!.Importer)?.Name ?? response.Importer!;
        _importMessage = $"Read {_imported.Count} part(s) as {reader}. The roles are classified from the pin names: check them against the datasheet. {issues}".Trim();
        ApplyImported();
    }

    private void ChooseImported(ChangeEventArgs e)
    {
        if (int.TryParse(e.Value as string, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int index) && index >= 0 && index < _imported.Count)
        {
            _importedIndex = index;
            ApplyImported();
        }
    }

    private void ApplyImported()
    {
        _draft.ApplyImport(_imported[_importedIndex].Definition);
        _pinErrors = [];
        Refresh(schedule: true);
    }

    /// <summary>Updates the JSON view and the family, and (after a pause in typing) the results.</summary>
    private void Refresh(bool schedule)
    {
        _json = _draft.ToJson();
        _family = PackageFamilies.Find(_draft.Family);
        if (schedule)
        {
            Schedule();
        }
    }

    private void Schedule()
    {
        _pending?.Cancel();
        _pending?.Dispose();
        _pending = new CancellationTokenSource();
        _ = UpdateAsync(_json, _show3d, _pending.Token);
    }

    private async Task UpdateAsync(string json, bool model, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(400, cancellationToken).ConfigureAwait(true);
            _busy = true;
            await InvokeAsync(StateHasChanged).ConfigureAwait(true);
            (GenerationResult result, IReadOnlyList<PreviewImage> previews) = await Generator.GenerateAsync(json, null, previews: true, model, cancellationToken).ConfigureAwait(true);
            _issues = result.Issues;
            _previews = previews;
            _success = result.Success;
            _message = null;
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (ServiceBusyException ex)
        {
            _message = ex.Message;
        }
        catch (TimeoutException ex)
        {
            _message = ex.Message;
        }

        _busy = false;
        await InvokeAsync(StateHasChanged).ConfigureAwait(true);
    }
}
