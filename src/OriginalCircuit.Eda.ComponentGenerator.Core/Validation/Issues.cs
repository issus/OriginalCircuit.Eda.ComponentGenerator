using System.Text.Json.Serialization;

namespace OriginalCircuit.Eda.ComponentGenerator.Validation;

/// <summary>How serious an issue is.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<IssueSeverity>))]
public enum IssueSeverity
{
    /// <summary>Information: an assumption or a default that was applied.</summary>
    [JsonStringEnumMemberName("info")]
    Info,

    /// <summary>A warning: the output was generated, but should be reviewed.</summary>
    [JsonStringEnumMemberName("warning")]
    Warning,

    /// <summary>An error: the requested output cannot be generated.</summary>
    [JsonStringEnumMemberName("error")]
    Error,
}

/// <summary>A problem with, or a note about, a definition.</summary>
/// <param name="Severity">How serious it is.</param>
/// <param name="Path">The JSON path it concerns ("package.dims.E1", "pins[3].role"), or "" for the whole definition.</param>
/// <param name="Message">What is wrong and, where possible, how to fix it.</param>
public sealed record Issue(IssueSeverity Severity, string Path, string Message)
{
    /// <inheritdoc/>
    public override string ToString() =>
        $"{Severity.ToString().ToLowerInvariant()}: {(Path.Length == 0 ? "" : Path + ": ")}{Message}";
}

/// <summary>Collects issues as a definition is checked and generated.</summary>
public sealed class IssueList
{
    private readonly List<Issue> _issues = [];

    /// <summary>Every issue, in the order found.</summary>
    public IReadOnlyList<Issue> All => _issues;

    /// <summary>Whether any error was recorded.</summary>
    public bool HasErrors => _issues.Any(i => i.Severity == IssueSeverity.Error);

    /// <summary>Records an error.</summary>
    public void Error(string path, string message) => _issues.Add(new Issue(IssueSeverity.Error, path, message));

    /// <summary>Records a warning.</summary>
    public void Warning(string path, string message) => _issues.Add(new Issue(IssueSeverity.Warning, path, message));

    /// <summary>Records information.</summary>
    public void Info(string path, string message) => _issues.Add(new Issue(IssueSeverity.Info, path, message));

    /// <summary>Records an issue.</summary>
    public void Add(Issue issue) => _issues.Add(issue);

    /// <summary>Records several issues.</summary>
    public void AddRange(IEnumerable<Issue> issues) => _issues.AddRange(issues);
}
