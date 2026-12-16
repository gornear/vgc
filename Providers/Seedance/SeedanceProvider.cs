using System.Text.Json;
using Vgc.Config;
using Vgc.Core;
using Vgc.Providers;

namespace Vgc.Providers.Seedance;

/// <summary>
/// The Volcengine Ark Seedance provider.
///
/// Ark uses an asynchronous task API: a create call returns a task id, and the
/// caller polls <c>GET /contents/generations/tasks/{id}</c> until the task
/// reaches a terminal state.
///
/// Reference media is ordered exactly as it appeared on the command line,
/// grouped image, then video, then audio. The prompt refers to them
/// positionally (<c>@image1</c>, <c>@video1</c>, <c>@audio1</c>), and Ark
/// carries no numbering of its own, so array position is the only mapping.
/// </summary>
public sealed class SeedanceProvider : IVideoProvider
{
    private const string TasksPath = "/contents/generations/tasks";

    public string Name => "seedance";
    public string Description => "Volcengine Ark Seedance 2.5 / 2.0 video generation.";

    public IReadOnlyList<GenerationMode> SupportedModes =>
    [
        GenerationMode.T2v,
        GenerationMode.I2v,
        GenerationMode.R2v,
        GenerationMode.Edit,
        GenerationMode.Extend,
    ];

    public IReadOnlyList<ModelInfo> Models => SeedanceModels.All;

    public bool SupportsCancel => true;

    public async Task<GenerateResult> GenerateAsync(
        GenerateRequest request,
        VgcConfig config,
        CancellationToken ct)
    {
        var cfg = config.Providers.Seedance;
        var apiKey = RequireApiKey(cfg.ApiKey);
        var model = SeedanceModels.Find(request.Model ?? cfg.Defaults.Model);

        var body = await BuildBodyAsync(request, model, config, ct);
        var baseUrl = cfg.BaseUrl.TrimEnd('/');

        using var http = new HttpHelper(config.Runtime.HttpRetries);
        var started = DateTime.UtcNow;

        var createDoc = await http.SendJsonAsync(
            HttpMethod.Post, baseUrl + TasksPath, apiKey, body,
            ProviderJsonContext.Default.SeedanceRequest, retryable: false, ct);

        var taskId = GetString(createDoc.RootElement, "id")
            ?? throw VgcException.Api("MissingTaskId", "The create-task response had no id.");

        if (request.NoWait)
        {
            return new GenerateResult
            {
                Provider = Name,
                Mode = request.Mode.ToCliName(),
                Name = request.Name,
                TaskId = taskId,
                Status = "queued",
                ApiUrl = baseUrl + TasksPath,
                Resolution = body.Resolution,
                Ratio = body.Ratio,
                Duration = body.Duration,
            };
        }

        var task = await PollAsync(http, baseUrl, apiKey, taskId, request, ct);
        var elapsed = (DateTime.UtcNow - started).TotalSeconds;

        var videoUrl = ExtractVideoUrl(task);
        var seed = GetInt(task, "seed");
        var savedTo = videoUrl is null
            ? null
            : await DownloadAsync(http, videoUrl, request, config, ct);
        var overwritten = savedTo is not null && request.Overwrite;

        return new GenerateResult
        {
            Provider = Name,
            Mode = request.Mode.ToCliName(),
            Name = request.Name,
            TaskId = taskId,
            Status = GetString(task, "status") ?? "succeeded",
            VideoUrl = videoUrl,
            SavedTo = savedTo,
            Overwritten = overwritten,
            ApiUrl = baseUrl + TasksPath,
            Seed = seed,
            Duration = body.Duration,
            Resolution = body.Resolution,
            Ratio = body.Ratio,
            ElapsedSeconds = elapsed,
        };
    }

    /// <summary>
    /// Build the Ark request body. Parameters a model does not support are
    /// dropped rather than sent, because Ark validates strictly and rejects
    /// unknown or inapplicable fields.
    /// </summary>
    private async Task<SeedanceRequest> BuildBodyAsync(
        GenerateRequest request,
        ModelInfo model,
        VgcConfig config,
        CancellationToken ct)
    {
        var content = new List<SeedanceContent>();

        if (!string.IsNullOrWhiteSpace(request.Prompt))
        {
            content.Add(new SeedanceContent { Type = "text", Text = request.Prompt });
        }

        if (request.Mode == GenerationMode.I2v)
        {
            // First/last-frame generation is mutually exclusive with reference
            // generation on Ark, so this branch never adds reference content.
            await AddFrameAsync(content, "first_frame", request.FirstFrame, config, ct);
            await AddFrameAsync(content, "last_frame", request.LastFrame, config, ct);
        }
        else
        {
            foreach (var image in request.Images)
            {
                var url = await ResolveMediaAsync(image, config, ct);
                content.Add(new SeedanceContent
                {
                    Type = "image_url",
                    ImageUrl = new SeedanceImageUrl { Url = url },
                    Role = "reference_image",
                });
            }
            foreach (var video in request.Videos)
            {
                var url = await ResolveMediaAsync(video, config, ct);
                content.Add(new SeedanceContent
                {
                    Type = "video_url",
                    VideoUrl = new SeedanceVideoUrl { Url = url },
                    Role = "reference_video",
                });
            }
            foreach (var audio in request.Audios)
            {
                var url = await ResolveMediaAsync(audio, config, ct);
                content.Add(new SeedanceContent
                {
                    Type = "audio_url",
                    AudioUrl = new SeedanceAudioUrl { Url = url },
                    Role = "reference_audio",
                });
            }
        }

        var duration = request.Duration ?? config.Providers.Seedance.Defaults.Duration;
        var resolution = request.Resolution ?? config.Providers.Seedance.Defaults.Resolution;
        var ratio = request.Ratio ?? config.Providers.Seedance.Defaults.Ratio;

        ValidateDuration(duration, model);
        resolution = ValidateResolution(resolution, model);
        ratio = ValidateRatio(ratio, model);

        var body = new SeedanceRequest
        {
            Model = model.ModelId,
            Content = content,
            Resolution = resolution,
            Ratio = request.Mode == GenerationMode.I2v ? "adaptive" : ratio,
            Duration = duration,
            Seed = request.Seed ?? -1,
            Watermark = request.Watermark ?? false,
            GenerateAudio = request.GenerateAudio ?? true,
        };

        if (model.SupportsOutputFormat && !string.IsNullOrWhiteSpace(request.OutputFormat))
        {
            body.OutputFormat = request.OutputFormat;
        }

        // omni_reference_task_type only exists for omni-reference generation,
        // so it is sent only when a reference is actually present.
        var hasReference = content.Any(c => c.Type != "text");
        if (model.SupportsTaskType && hasReference && request.TaskType is "reference" or "edit" or "extend")
        {
            body.OmniReferenceTaskType = request.TaskType;
        }

        if (request.Priority is not null)
        {
            body.Priority = request.Priority;
        }
        if (request.ExpiresAfter is not null)
        {
            body.ExecutionExpiresAfter = request.ExpiresAfter;
        }

        if (model.SupportsDraft && request.Draft)
        {
            // Ark rejects any other resolution while draft mode is on.
            body.Draft = true;
            body.Resolution = "480p";
        }

        return body;
    }

    private async Task AddFrameAsync(
        List<SeedanceContent> content,
        string role,
        string? value,
        VgcConfig config,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }
        var kind = MediaKind.Image;
        var url = await ResolveMediaAsync(
            new MediaRef { Kind = kind, Value = value, Index = 1 }, config, ct);
        content.Add(new SeedanceContent
        {
            Type = "image_url",
            ImageUrl = new SeedanceImageUrl { Url = url },
            Role = role,
        });
    }

    /// <summary>
    /// Resolve a reference into the form Ark accepts.
    ///
    /// Images and audio may be inlined as base64 data URLs. Video may not:
    /// Ark accepts only a public URL or an <c>asset://</c> id, so a local video
    /// is refused with both ways forward.
    /// </summary>
    public Task<string> ResolveMediaAsync(MediaRef media, VgcConfig config, CancellationToken ct)
    {
        if (MediaResolver.IsReference(media.Value))
        {
            return Task.FromResult(media.Value.Trim());
        }

        if (media.Kind == MediaKind.Video)
        {
            throw VgcException.Usage(
                $"Seedance does not accept an inlined video, so the local file '{media.Value}' cannot be used.",
                "Upload the clip to Ark's asset library and pass 'asset://<id>', or host it at a public URL and pass that. "
                + "Images and audio may be local files.");
        }

        var data = MediaResolver.ReadLocalFile(media.Value, media.Kind);
        var mime = MediaResolver.GuessMime(media.Value, media.Kind);
        return Task.FromResult(MediaResolver.ToDataUrl(data, mime));
    }

    public async Task<TaskStatusInfo> GetTaskAsync(string taskId, VgcConfig config, CancellationToken ct)
    {
        var cfg = config.Providers.Seedance;
        var apiKey = RequireApiKey(cfg.ApiKey);
        var baseUrl = cfg.BaseUrl.TrimEnd('/');

        using var http = new HttpHelper(config.Runtime.HttpRetries);
        var doc = await http.SendJsonAsync(
            HttpMethod.Get, $"{baseUrl}{TasksPath}/{taskId}", apiKey, retryable: true, ct);

        var root = doc.RootElement;
        return new TaskStatusInfo
        {
            Provider = Name,
            TaskId = taskId,
            Status = GetString(root, "status") ?? "unknown",
            VideoUrl = ExtractVideoUrl(root),
            Seed = GetInt(root, "seed"),
            Duration = GetInt(root, "duration"),
            Resolution = GetString(root, "resolution"),
            Ratio = GetString(root, "ratio"),
            Error = ExtractError(root),
        };
    }

    public async Task CancelTaskAsync(string taskId, VgcConfig config, CancellationToken ct)
    {
        var cfg = config.Providers.Seedance;
        var apiKey = RequireApiKey(cfg.ApiKey);
        var baseUrl = cfg.BaseUrl.TrimEnd('/');

        using var http = new HttpHelper(config.Runtime.HttpRetries);
        await http.SendJsonAsync(
            HttpMethod.Delete, $"{baseUrl}{TasksPath}/{taskId}", apiKey, retryable: false, ct);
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
        var cfg = config.Providers.Seedance;
        var apiKey = RequireApiKey(cfg.ApiKey);
        var baseUrl = cfg.BaseUrl.TrimEnd('/');

        using var http = new HttpHelper(config.Runtime.HttpRetries);
        var started = DateTime.UtcNow;

        var request = new GenerateRequest
        {
            Provider = Name,
            Mode = GenerationMode.T2v,
            Name = name,
            TimeoutSeconds = timeoutSeconds,
            PollIntervalSeconds = pollIntervalSeconds,
            PollFailures = config.Runtime.PollFailures,
        };

        var task = await PollAsync(http, baseUrl, apiKey, taskId, request, ct);
        var elapsed = (DateTime.UtcNow - started).TotalSeconds;
        var videoUrl = ExtractVideoUrl(task);
        var savedTo = videoUrl is null
            ? null
            : await DownloadAsync(http, videoUrl, request with { OutputPath = outputPath }, config, ct);
        var overwritten = savedTo is not null && request.Overwrite;

        return new GenerateResult
        {
            Provider = Name,
            Mode = "wait",
            Name = name,
            TaskId = taskId,
            Status = GetString(task, "status") ?? "succeeded",
            VideoUrl = videoUrl,
            SavedTo = savedTo,
            Overwritten = overwritten,
            Seed = GetInt(task, "seed"),
            Duration = GetInt(task, "duration"),
            Resolution = GetString(task, "resolution"),
            Ratio = GetString(task, "ratio"),
            ElapsedSeconds = elapsed,
        };
    }

    /// <summary>
    /// Turn a draft task into a 1080p final video.
    ///
    /// Ark exposes this as a separate endpoint that takes the draft task id.
    /// The draft id is the reason the log exists: an agent that lost it can
    /// recover it with <c>vgc log show --name &lt;name&gt;</c>.
    /// </summary>
    public async Task<GenerateResult> DraftToVideoAsync(
        string draftTaskId,
        string name,
        string? outputPath,
        bool noWait,
        int timeoutSeconds,
        double pollIntervalSeconds,
        VgcConfig config,
        CancellationToken ct)
    {
        var cfg = config.Providers.Seedance;
        var apiKey = RequireApiKey(cfg.ApiKey);
        var baseUrl = cfg.BaseUrl.TrimEnd('/');

        using var http = new HttpHelper(config.Runtime.HttpRetries);
        var started = DateTime.UtcNow;

        var body = new SeedanceDraftRequest { DraftTaskId = draftTaskId };
        var createDoc = await http.SendJsonAsync(
            HttpMethod.Post, $"{baseUrl}{TasksPath}/draft", apiKey, body,
            ProviderJsonContext.Default.SeedanceDraftRequest, retryable: false, ct);

        var taskId = GetString(createDoc.RootElement, "id")
            ?? throw VgcException.Api("MissingTaskId", "The draft-to-video response had no id.");

        if (noWait)
        {
            return new GenerateResult
            {
                Provider = Name,
                Mode = "draft-to-video",
                Name = name,
                TaskId = taskId,
                Status = "queued",
            };
        }

        var request = new GenerateRequest
        {
            Provider = Name,
            Mode = GenerationMode.T2v,
            Name = name,
            TimeoutSeconds = timeoutSeconds,
            PollIntervalSeconds = pollIntervalSeconds,
            PollFailures = config.Runtime.PollFailures,
        };

        var task = await PollAsync(http, baseUrl, apiKey, taskId, request, ct);
        var elapsed = (DateTime.UtcNow - started).TotalSeconds;
        var videoUrl = ExtractVideoUrl(task);
        var savedTo = videoUrl is null
            ? null
            : await DownloadAsync(http, videoUrl, request with { OutputPath = outputPath }, config, ct);
        var overwritten = savedTo is not null && request.Overwrite;

        return new GenerateResult
        {
            Provider = Name,
            Mode = "draft-to-video",
            Name = name,
            TaskId = taskId,
            Status = GetString(task, "status") ?? "succeeded",
            VideoUrl = videoUrl,
            SavedTo = savedTo,
            Overwritten = overwritten,
            Seed = GetInt(task, "seed"),
            Duration = GetInt(task, "duration"),
            Resolution = GetString(task, "resolution"),
            Ratio = GetString(task, "ratio"),
            ElapsedSeconds = elapsed,
        };
    }

    /// <summary>
    /// Poll a task until it reaches a terminal state.
    ///
    /// A single poll does not retry internally: the loop itself is the retry
    /// mechanism, so a failure waits one poll interval and tries again. That
    /// keeps the total time to give up at roughly poll_failures times the
    /// interval, instead of multiplying it by the per-request retry budget.
    /// </summary>
    private async Task<JsonElement> PollAsync(
        HttpHelper http,
        string baseUrl,
        string apiKey,
        string taskId,
        GenerateRequest request,
        CancellationToken ct)
    {
        var deadline = DateTime.UtcNow.AddSeconds(request.TimeoutSeconds);
        var interval = TimeSpan.FromSeconds(request.PollIntervalSeconds);
        var consecutiveFailures = 0;
        string? lastStatus = null;

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            JsonElement root;
            try
            {
                var doc = await http.SendJsonAsync(
                    HttpMethod.Get, $"{baseUrl}{TasksPath}/{taskId}", apiKey, retryable: false, ct);
                root = doc.RootElement.Clone();
                consecutiveFailures = 0;
            }
            catch (VgcException ex) when (Polling.IsTransientFailure(ex))
            {
                // A poll that fails must not kill a task that is still
                // generating. Keep polling until the deadline, but give up
                // after a run of failures so a dead endpoint does not spin.
                consecutiveFailures++;
                if (consecutiveFailures > request.PollFailures)
                {
                    throw VgcException.Network(
                        $"Task {taskId} could not be polled after {consecutiveFailures} consecutive failures: {ex.Message}",
                        $"The task may still be running. Query it later with 'vgc seedance status {taskId}'.");
                }
                if (DateTime.UtcNow >= deadline)
                {
                    throw VgcException.Timeout(
                        $"Task {taskId} did not finish within {request.TimeoutSeconds}s (last status: {lastStatus ?? "unknown"}).",
                        $"The task may still be running. Query it later with 'vgc seedance status {taskId}'.");
                }
                Cli.Output.Progress(
                    $"[seedance] poll failed ({consecutiveFailures}/{request.PollFailures}), retrying: {ex.Message}");
                await Task.Delay(interval, ct);
                continue;
            }

            var status = GetString(root, "status") ?? "unknown";
            lastStatus = status;

            switch (status)
            {
                case "succeeded":
                    return root;
                case "failed":
                case "cancelled":
                case "expired":
                    throw VgcException.TaskFailed(
                        $"Task {taskId} ended with status '{status}': {ExtractError(root) ?? "no detail"}");
            }

            if (DateTime.UtcNow >= deadline)
            {
                throw VgcException.Timeout(
                    $"Task {taskId} did not finish within {request.TimeoutSeconds}s (last status: {status}).",
                    $"The task may still be running. Query it later with 'vgc seedance status {taskId}'.");
            }

            Cli.Output.Progress($"[seedance] task {taskId} status={status}");
            await Task.Delay(interval, ct);
        }
    }

    private static async Task<string?> DownloadAsync(
        HttpHelper http,
        string videoUrl,
        GenerateRequest request,
        VgcConfig config,
        CancellationToken ct)
    {
        var dir = ConfigLoader.ResolveOutputDir(config, null);
        var fileName = request.OutputPath is not null
            ? Path.GetFileName(request.OutputPath)
            : $"{Logging.TaskLogger.SanitizeName(request.Name)}.mp4";
        var path = request.OutputPath is not null
            ? Path.GetFullPath(request.OutputPath)
            : Path.Combine(dir, fileName);

        var parent = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        await http.DownloadToFileAsync(videoUrl, path, request.Overwrite, ct);
        return path;
    }

    private static string? ExtractVideoUrl(JsonElement task)
    {
        if (task.TryGetProperty("content", out var content)
            && content.ValueKind == JsonValueKind.Object
            && content.TryGetProperty("video_url", out var videoUrl)
            && videoUrl.ValueKind == JsonValueKind.String)
        {
            return videoUrl.GetString();
        }
        return null;
    }

    private static string? ExtractError(JsonElement task)
    {
        if (task.TryGetProperty("error", out var error))
        {
            if (error.ValueKind == JsonValueKind.String)
            {
                return error.GetString();
            }
            if (error.ValueKind == JsonValueKind.Object)
            {
                var code = GetString(error, "code");
                var message = GetString(error, "message");
                return string.Join(": ", new[] { code, message }.Where(s => !string.IsNullOrEmpty(s)));
            }
        }
        return null;
    }

    private static string RequireApiKey(string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw VgcException.Config(
                "No Seedance API key is configured.",
                "Set it with 'vgc config set providers.seedance.api_key <key>', "
                + "or export VGC_SEEDANCE_API_KEY. Get a key at https://ark.volcengine.com/region:cn-beijing/apikey");
        }
        return apiKey;
    }

    private static void ValidateDuration(int duration, ModelInfo model)
    {
        if (duration == -1)
        {
            return;
        }
        if (duration < model.DurationMin || duration > model.DurationMax)
        {
            throw VgcException.Usage(
                $"Duration {duration}s is out of range for {model.Key} "
                + $"({model.DurationMin}-{model.DurationMax}s, or -1 to let the model decide).");
        }
    }

    /// <summary>
    /// Return the model's canonical spelling of a resolution, or throw when the
    /// model does not support it.
    ///
    /// The comparison ignores case so a caller may write 480P or 480p, but the
    /// value sent to the API is always the model's own spelling: Ark wants
    /// lowercase and Bailian wants uppercase, and sending the wrong one is
    /// rejected.
    /// </summary>
    private static string ValidateResolution(string resolution, ModelInfo model)
    {
        var canonical = model.Resolutions.FirstOrDefault(
            r => string.Equals(r, resolution, StringComparison.OrdinalIgnoreCase));
        if (canonical is null)
        {
            throw VgcException.Usage(
                $"Resolution '{resolution}' is not supported by {model.Key}. "
                + $"Available: {string.Join(", ", model.Resolutions)}.");
        }
        return canonical;
    }

    private static string ValidateRatio(string ratio, ModelInfo model)
    {
        var canonical = model.Ratios.FirstOrDefault(
            r => string.Equals(r, ratio, StringComparison.OrdinalIgnoreCase));
        if (canonical is null)
        {
            throw VgcException.Usage(
                $"Ratio '{ratio}' is not supported by {model.Key}. "
                + $"Available: {string.Join(", ", model.Ratios)}.");
        }
        return canonical;
    }

    private static string? GetString(JsonElement element, string name)
    {
        if (element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString();
        }
        return null;
    }

    private static int? GetInt(JsonElement element, string name)
    {
        if (element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out var result))
        {
            return result;
        }
        return null;
    }
}
