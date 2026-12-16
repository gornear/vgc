using System.Text.Json;
using Vgc.Config;
using Vgc.Core;

namespace Vgc.Providers;

/// <summary>
/// The submit/complete skeleton every provider shares.
///
/// A provider only describes its own wire format: how to build a create
/// request, how to read a status response, and which statuses are terminal.
/// Polling, downloading, and error mapping live here, so the three providers
/// cannot drift apart.
/// </summary>
public abstract class ProviderBase : IVideoProvider
{
    public abstract string Name { get; }
    public abstract string Description { get; }
    public abstract IReadOnlyList<GenerationMode> SupportedModes { get; }
    public abstract IReadOnlyList<ModelInfo> Models { get; }
    public abstract bool SupportsCancel { get; }
    public abstract string BaseUrl(VgcConfig config);

    /// <summary>Statuses that mean the task finished successfully.</summary>
    protected abstract IReadOnlyList<string> SuccessStatuses { get; }

    /// <summary>Statuses that mean the task will never produce a video.</summary>
    protected abstract IReadOnlyList<string> FailureStatuses { get; }

    /// <summary>Build the create request and return the new task id.</summary>
    protected abstract Task<Submission> SubmitCoreAsync(
        GenerateRequest request, VgcConfig config, CancellationToken ct);

    /// <summary>Read one status response into a normalized state.</summary>
    protected abstract Task<PollState> QueryCoreAsync(
        string taskId, VgcConfig config, CancellationToken ct);

    /// <summary>Pull the provider's error detail out of a status response.</summary>
    protected abstract string? ExtractError(JsonElement root);

    public abstract Task<string> ResolveMediaAsync(MediaRef media, VgcConfig config, CancellationToken ct);
    public abstract Task<TaskStatusInfo> GetTaskAsync(string taskId, VgcConfig config, CancellationToken ct);
    public abstract Task CancelTaskAsync(string taskId, VgcConfig config, CancellationToken ct);

    /// <summary>Submit a task and return as soon as the task id is known.</summary>
    public async Task<Submission> SubmitAsync(
        GenerateRequest request, VgcConfig config, CancellationToken ct)
    {
        var submission = await SubmitCoreAsync(request, config, ct);
        if (string.IsNullOrWhiteSpace(submission.TaskId))
        {
            throw VgcException.Api("MissingTaskId", "The create-task response had no task id.");
        }
        return submission;
    }

    /// <summary>Poll a submitted task to completion and download its video.</summary>
    public async Task<GenerateResult> CompleteAsync(
        Submission submission, GenerateRequest request, VgcConfig config, CancellationToken ct)
    {
        var started = DateTime.UtcNow;
        if (request.NoWait)
        {
            return BuildResult(submission, request, "queued", null, null, null, null, started);
        }

        using var http = new HttpHelper(config.Runtime.HttpRetries);
        var state = await PollRunner.RunAsync(
            token => QueryCoreAsync(submission.TaskId, config, token),
            new PollOptions
            {
                TimeoutSeconds = request.TimeoutSeconds,
                PollIntervalSeconds = request.PollIntervalSeconds,
                PollFailures = request.PollFailures,
                TaskId = submission.TaskId,
                ProviderName = Name,
                SuccessStatuses = SuccessStatuses,
                FailureStatuses = FailureStatuses,
            },
            ct);

        var savedTo = state.VideoUrl is null
            ? null
            : await DownloadAsync(http, state.VideoUrl, request, config, ct);

        return BuildResult(submission, request, state.Status, state.VideoUrl, savedTo, state.Seed, state, started);
    }

    public async Task<GenerateResult> WaitAndDownloadAsync(
        string taskId,
        string name,
        string? outputPath,
        int timeoutSeconds,
        double pollIntervalSeconds,
        VgcConfig config,
        CancellationToken ct)
    {
        var request = new GenerateRequest
        {
            Mode = SupportedModes[0],
            Provider = Name,
            Name = name,
            OutputPath = outputPath,
            TimeoutSeconds = timeoutSeconds,
            PollIntervalSeconds = pollIntervalSeconds,
            PollFailures = config.Runtime.PollFailures,
        };
        var submission = new Submission
        {
            TaskId = taskId,
            ApiUrl = BaseUrl(config),
            Provider = Name,
            Mode = request.Mode.ToCliName(),
            Name = name,
        };
        return await CompleteAsync(submission, request, config, ct);
    }

    private async Task<string?> DownloadAsync(
        HttpHelper http, string videoUrl, GenerateRequest request, VgcConfig config, CancellationToken ct)
    {
        var dir = ConfigLoader.ResolveOutputDir(config, null);
        var fileName = request.OutputPath is not null
            ? Path.GetFileName(request.OutputPath)
            : $"{Logging.TaskLogger.SanitizeName(request.Name)}.mp4";
        var path = request.OutputPath is not null
            ? Path.GetFullPath(request.OutputPath)
            : Path.Combine(dir, fileName);

        await http.DownloadToFileAsync(videoUrl, path, request.Overwrite, ct);
        return path;
    }

    private GenerateResult BuildResult(
        Submission submission,
        GenerateRequest request,
        string status,
        string? videoUrl,
        string? savedTo,
        int? seed,
        PollState? state,
        DateTime started) => new()
    {
        Provider = Name,
        Mode = request.Mode.ToCliName(),
        Name = request.Name,
        TaskId = submission.TaskId,
        Status = status,
        VideoUrl = videoUrl,
        SavedTo = savedTo,
        ApiUrl = submission.ApiUrl,
        Seed = seed,
        Duration = state?.Duration ?? request.Duration,
        Resolution = state?.Resolution ?? request.Resolution,
        Ratio = state?.Ratio ?? request.Ratio,
        Overwritten = savedTo is not null && request.Overwrite,
        ElapsedSeconds = (DateTime.UtcNow - started).TotalSeconds,
    };
}

/// <summary>A created task, before it has been waited on.</summary>
public sealed class Submission
{
    public required string TaskId { get; init; }
    public required string ApiUrl { get; init; }
    public required string Provider { get; init; }
    public required string Mode { get; init; }
    public required string Name { get; init; }
}
