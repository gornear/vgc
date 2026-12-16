using Vgc.Config;
using Vgc.Core;

namespace Vgc.Providers;

/// <summary>
/// Shared polling limits.
/// </summary>
public static class Polling
{
    /// <summary>
    /// True when a failed poll is worth retrying rather than fatal.
    ///
    /// A network error, a timeout, or a server-side 5xx all mean the task's
    /// state is unknown, not that the task failed. A 4xx means the request
    /// itself was wrong, so retrying it would only repeat the same mistake.
    /// </summary>
    public static bool IsTransientFailure(VgcException ex)
    {
        if (ex.ExitCode is ExitCode.Network or ExitCode.Timeout)
        {
            return true;
        }
        // A 5xx or 429 means the task's state is unknown, not that it failed.
        // A 4xx means the request itself was wrong, so retrying repeats it.
        return ex.HttpStatus is 408 or 429 or 500 or 502 or 503 or 504;
    }
}

/// <summary>
/// The contract every video provider implements. The CLI layer only ever
/// talks to this interface, so adding a model (seedance 2.6, 3.0) means
/// adding one implementation and one command registration.
/// </summary>
public interface IVideoProvider
{
    /// <summary>The command name, e.g. <c>seedance</c>.</summary>
    string Name { get; }

    /// <summary>One-line description shown in help.</summary>
    string Description { get; }

    /// <summary>The generation modes this provider supports.</summary>
    IReadOnlyList<GenerationMode> SupportedModes { get; }

    /// <summary>The model capability table, for <c>models</c> and validation.</summary>
    IReadOnlyList<ModelInfo> Models { get; }

    /// <summary>The configured endpoint for this provider, without a trailing slash.</summary>
    string BaseUrl(VgcConfig config);

    /// <summary>
    /// Whether the provider has a cancel endpoint. When false, the
    /// <c>cancel</c> verb is not registered, so an agent reading
    /// <c>--help</c> never sees a command that cannot work.
    /// </summary>
    bool SupportsCancel { get; }

    /// <summary>
    /// Submit a generation and return as soon as the task id is known.
    /// </summary>
    Task<Submission> SubmitAsync(GenerateRequest request, VgcConfig config, CancellationToken ct);

    /// <summary>
    /// Poll a submitted task to completion and download its video. When
    /// <see cref="GenerateRequest.NoWait"/> is set, return immediately.
    /// </summary>
    Task<GenerateResult> CompleteAsync(
        Submission submission, GenerateRequest request, VgcConfig config, CancellationToken ct);

    /// <summary>Query one task's current state.</summary>
    Task<TaskStatusInfo> GetTaskAsync(string taskId, VgcConfig config, CancellationToken ct);

    /// <summary>Cancel a queued task.</summary>
    Task CancelTaskAsync(string taskId, VgcConfig config, CancellationToken ct);

    /// <summary>
    /// Wait for an existing task to finish and download its video. Used by the
    /// <c>wait</c> verb, which resumes a task submitted earlier.
    /// </summary>
    Task<GenerateResult> WaitAndDownloadAsync(
        string taskId,
        string name,
        string? outputPath,
        int timeoutSeconds,
        double pollIntervalSeconds,
        VgcConfig config,
        CancellationToken ct);

    /// <summary>
    /// Resolve a local file into the reference form this provider accepts.
    /// Returns the value to place in the request body.
    /// </summary>
    Task<string> ResolveMediaAsync(MediaRef media, VgcConfig config, CancellationToken ct);
}
