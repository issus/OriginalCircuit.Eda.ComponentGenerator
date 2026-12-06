namespace OriginalCircuit.Eda.ComponentGenerator.Web;

/// <summary>
/// Limits on what one request may cost: the service takes untrusted input, so every request is
/// bounded in size, time and concurrency. Bound from the "Limits" configuration section.
/// </summary>
public sealed class WebLimits
{
    /// <summary>The largest definition accepted, in bytes.</summary>
    public int MaxDefinitionBytes { get; set; } = 1024 * 1024;

    /// <summary>The largest uploaded footprint library (PcbLib) accepted, in bytes.</summary>
    public int MaxFootprintLibraryBytes { get; set; } = 16 * 1024 * 1024;

    /// <summary>The largest uploaded 3D body model (STEP) accepted, in bytes.</summary>
    public int MaxBodyModelBytes { get; set; } = 16 * 1024 * 1024;

    /// <summary>The largest pin file accepted for import, with its companion files, in bytes.</summary>
    public int MaxImportBytes { get; set; } = 32 * 1024 * 1024;

    /// <summary>How long one generation may run before it is cancelled.</summary>
    public TimeSpan GenerationTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>How many generations may run at once (default: the processor count).</summary>
    public int MaxConcurrentGenerations { get; set; } = Environment.ProcessorCount;

    /// <summary>How many generation requests may wait for a slot before further ones are refused (429).</summary>
    public int GenerationQueueLimit { get; set; } = 32;
}
