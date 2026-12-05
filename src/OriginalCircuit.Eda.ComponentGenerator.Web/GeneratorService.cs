using Microsoft.Extensions.Options;
using OriginalCircuit.Eda.ComponentGenerator.Preview;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Web;

/// <summary>
/// The generator as both hosts in this app (REST and MCP) call it: one shared generator, each
/// call bounded by the configured timeout and concurrency.
/// </summary>
public sealed class GeneratorService : IDisposable
{
    private readonly ComponentGenerator _generator = new();
    private readonly WebLimits _limits;
    private readonly SemaphoreSlim _slots;
    private int _waiting;

    /// <summary>Creates the service.</summary>
    public GeneratorService(IOptions<WebLimits> limits)
    {
        ArgumentNullException.ThrowIfNull(limits);
        _limits = limits.Value;
        _slots = new SemaphoreSlim(Math.Max(1, _limits.MaxConcurrentGenerations));
    }

    /// <summary>The limits in force.</summary>
    public WebLimits Limits => _limits;

    /// <summary>
    /// Checks a definition as generation does (every error generation would report, including
    /// pins the classifier cannot place), without returning the files.
    /// </summary>
    public async Task<IReadOnlyList<Issue>> ValidateAsync(string json, byte[]? footprintLibrary, CancellationToken cancellationToken)
    {
        IReadOnlyList<Issue> issues = _generator.Validate(json);
        if (issues.Any(i => i.Severity == IssueSeverity.Error))
        {
            return issues;
        }

        (GenerationResult result, _) = await GenerateAsync(json, footprintLibrary, previews: false, model: false, cancellationToken).ConfigureAwait(false);
        return result.Issues;
    }

    /// <summary>Generates a definition's outputs, optionally drawing previews.</summary>
    /// <exception cref="ServiceBusyException">Too many requests are already waiting.</exception>
    /// <exception cref="TimeoutException">The generation took longer than the limit.</exception>
    public async Task<(GenerationResult Result, IReadOnlyList<PreviewImage> Previews)> GenerateAsync(
        string json, byte[]? footprintLibrary, bool previews, bool model, CancellationToken cancellationToken)
    {
        if (Interlocked.Increment(ref _waiting) > _limits.GenerationQueueLimit + _limits.MaxConcurrentGenerations)
        {
            Interlocked.Decrement(ref _waiting);
            throw new ServiceBusyException();
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(_limits.GenerationTimeout);
            await _slots.WaitAsync(timeout.Token).ConfigureAwait(false);
            try
            {
                // The work is CPU-bound: run it off the request thread so the timeout can fire.
                Task<(GenerationResult, IReadOnlyList<PreviewImage>)> work = Task.Run(
                    async () =>
                    {
                        var inputs = footprintLibrary is null ? null : new GenerationInputs { FootprintLibrary = footprintLibrary };
                        GenerationResult result = await _generator.GenerateAsync(json, inputs, timeout.Token).ConfigureAwait(false);
                        IReadOnlyList<PreviewImage> images = previews && result.Success
                            ? await PreviewRenderer.RenderAsync(result.Files, new PreviewOptions { Model = model }, timeout.Token).ConfigureAwait(false)
                            : [];
                        return (result, images);
                    },
                    timeout.Token);
                return await work.WaitAsync(timeout.Token).ConfigureAwait(false);
            }
            finally
            {
                _slots.Release();
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Generation took longer than {_limits.GenerationTimeout.TotalSeconds:0} s.");
        }
        finally
        {
            Interlocked.Decrement(ref _waiting);
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _slots.Dispose();
}

/// <summary>Too many generation requests are waiting; the caller should retry later.</summary>
public sealed class ServiceBusyException : Exception
{
    /// <summary>Creates the exception.</summary>
    public ServiceBusyException()
        : base("The service is busy; retry shortly.")
    {
    }

    /// <summary>Creates the exception with a message.</summary>
    public ServiceBusyException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and cause.</summary>
    public ServiceBusyException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
