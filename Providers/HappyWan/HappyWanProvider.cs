using System.Text.Json;
using Vgc.Config;
using Vgc.Core;
using Vgc.Providers;

namespace Vgc.Providers.HappyWan;

/// <summary>
/// The Alibaba Cloud Bailian HappyWan provider.
///
/// Bailian uses an asynchronous task API. The endpoint URL is supplied whole
/// in the config; the CLI never builds it from parts. The create call returns
/// a task id under <c>output.task_id</c>.
///
/// Reference media is ordered first_frame, last_frame, then images, videos,
/// audio, each group preserving command-line order.
/// </summary>
public sealed class HappyWanProvider : IVideoProvider
{
    private const string CreatePath = "/api/v1/services/aigc/video-generation/video-synthesis";
    private const string TasksPath = "/api/v1/tasks";

    public string Name => "happywan";
    public string Description => "Alibaba Cloud Bailian HappyWan video generation.";

    public IReadOnlyList<GenerationMode> SupportedModes =>
    [
        GenerationMode.T2v,
        GenerationMode.I2v,
        GenerationMode.R2v,
        GenerationMode.Edit,
        GenerationMode.Extend,
    ];

    public IReadOnlyList<ModelInfo> Models => HappyWanModels.All;

    public bool SupportsCancel => true;

    public async Task<GenerateResult> GenerateAsync(
        GenerateRequest request,
        VgcConfig config,
        CancellationToken ct)
    {
        var cfg = config.Providers.HappyWan;
        var apiKey = RequireApiKey(cfg.ApiKey);
        var model = HappyWanModels.Find(request.Model ?? cfg.Defaults.Model);
        var baseUrl = RequireBaseUrl(cfg.BaseUrl);

        var body = await BuildBodyAsync(request, model, config, ct);

        using var http = new HttpHelper(config.Runtime.HttpRetries);
        var started = DateTime.UtcNow;

        // Bailian needs X-DashScope-Async: enable on the create call, otherwise
        // it answers synchronously, which video generation does not support.
        var asyncHeader = new Dictionary<string, string> { ["X-DashScope-Async"] = "enable" };
        var createDoc = await http.SendJsonAsync(
            HttpMethod.Post, baseUrl + CreatePath, apiKey, body,
            ProviderJsonContext.Default.HappyWanRequest, retryable: false, ct, asyncHeader);

        var taskId = ExtractTaskId(createDoc.RootElement)
            ?? throw VgcException.Api("MissingTaskId", "The create-task response had no task_id.");

        if (request.NoWait)
        {
            return new GenerateResult
            {
                Provider = Name,
                Mode = request.Mode.ToCliName(),
                Name = request.Name,
                TaskId = taskId,
                Status = "PENDING",
                ApiUrl = baseUrl + CreatePath,
                Resolution = body.Parameters.Resolution,
                Ratio = body.Parameters.Ratio,
                Duration = body.Parameters.Duration,
            };
        }

        var task = await PollAsync(http, baseUrl, apiKey, taskId, request, ct);
        var elapsed = (DateTime.UtcNow - started).TotalSeconds;

        var videoUrl = ExtractVideoUrl(task);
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
            Status = GetString(task, "task_status") ?? "SUCCEEDED",
            VideoUrl = videoUrl,
            SavedTo = savedTo,
            Overwritten = overwritten,
            ApiUrl = baseUrl + CreatePath,
            Seed = GetInt(task, "seed"),
            Duration = body.Parameters.Duration,
            Resolution = body.Parameters.Resolution,
            Ratio = body.Parameters.Ratio,
            ElapsedSeconds = elapsed,
        };
    }

    private async Task<HappyWanRequest> BuildBodyAsync(
        GenerateRequest request,
        ModelInfo model,
        VgcConfig config,
        CancellationToken ct)
    {
        var media = new List<HappyWanMedia>();

        if (request.Mode == GenerationMode.I2v)
        {
            await AddFrameAsync(media, "first_frame", request.FirstFrame, config, ct);
            await AddFrameAsync(media, "last_frame", request.LastFrame, config, ct);
        }

        foreach (var image in request.Images)
        {
            var url = await ResolveMediaAsync(image, config, ct);
            media.Add(new HappyWanMedia { Type = "reference_image", Url = url });
        }
        foreach (var video in request.Videos)
        {
            var url = await ResolveMediaAsync(video, config, ct);
            media.Add(new HappyWanMedia { Type = "reference_video", Url = url });
        }
        foreach (var audio in request.Audios)
        {
            var url = await ResolveMediaAsync(audio, config, ct);
            media.Add(new HappyWanMedia { Type = "reference_audio", Url = url });
        }

        var duration = request.Duration ?? config.Providers.HappyWan.Defaults.Duration;
        var resolution = request.Resolution ?? config.Providers.HappyWan.Defaults.Resolution;
        var ratio = request.Ratio ?? config.Providers.HappyWan.Defaults.Ratio;

        ValidateDuration(duration, model);
        resolution = ValidateResolution(resolution, model);
        ratio = ValidateRatio(ratio, model);

        var taskType = request.Mode switch
        {
            GenerationMode.R2v => "reference",
            GenerationMode.Edit => "edit",
            GenerationMode.Extend => "extend",
            _ => "auto",
        };

        var parameters = new HappyWanParameters
        {
            ReferenceTaskType = taskType,
            Resolution = resolution,
            Ratio = ratio,
            Duration = duration,
            Audio = request.GenerateAudio ?? true,
            ReturnLastFrame = false,
            OutputFormat = request.OutputFormat ?? "mp4",
            Watermark = request.Watermark ?? false,
        };

        return new HappyWanRequest
        {
            Model = model.ModelId,
            Input = new HappyWanInput
            {
                Prompt = request.Prompt,
                Media = media.Count > 0 ? media : null,
            },
            Parameters = parameters,
        };
    }

    private async Task AddFrameAsync(
        List<HappyWanMedia> media,
        string type,
        string? value,
        VgcConfig config,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }
        var url = await ResolveMediaAsync(
            new MediaRef { Kind = MediaKind.Image, Value = value, Index = 1 }, config, ct);
        media.Add(new HappyWanMedia { Type = type, Url = url });
    }

    /// <summary>
    /// Resolve a reference into the form Bailian accepts.
    ///
    /// Images and audio may be inlined as base64 data URLs. Video may not:
    /// Bailian accepts only a public URL or an <c>oss://</c> reference.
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
                $"HappyWan does not accept an inlined video, so the local file '{media.Value}' cannot be used.",
                "Host the clip at a public URL and pass that, or upload it to OSS and pass an 'oss://' reference. "
                + "Images and audio may be local files.");
        }

        var data = MediaResolver.ReadLocalFile(media.Value, media.Kind);
        var mime = MediaResolver.GuessMime(media.Value, media.Kind);
        return Task.FromResult(MediaResolver.ToDataUrl(data, mime));
    }

    public async Task<TaskStatusInfo> GetTaskAsync(string taskId, VgcConfig config, CancellationToken ct)
    {
        var cfg = config.Providers.HappyWan;
        var apiKey = RequireApiKey(cfg.ApiKey);
        var baseUrl = RequireBaseUrl(cfg.BaseUrl);

        using var http = new HttpHelper(config.Runtime.HttpRetries);
        var doc = await http.SendJsonAsync(
            HttpMethod.Get, $"{baseUrl}{TasksPath}/{taskId}", apiKey, retryable: true, ct);

        var output = doc.RootElement.TryGetProperty("output", out var o) ? o : doc.RootElement;
        return new TaskStatusInfo
        {
            Provider = Name,
            TaskId = taskId,
            Status = GetString(output, "task_status") ?? "unknown",
            VideoUrl = ExtractVideoUrl(output),
            Seed = GetInt(output, "seed"),
            Duration = GetInt(output, "duration"),
            Resolution = GetString(output, "resolution"),
            Ratio = GetString(output, "ratio"),
            Error = ExtractError(output),
        };
    }

    public async Task CancelTaskAsync(string taskId, VgcConfig config, CancellationToken ct)
    {
        var cfg = config.Providers.HappyWan;
        var apiKey = RequireApiKey(cfg.ApiKey);
        var baseUrl = RequireBaseUrl(cfg.BaseUrl);

        using var http = new HttpHelper(config.Runtime.HttpRetries);
        await http.SendJsonAsync(
            HttpMethod.Post, $"{baseUrl}{TasksPath}/{taskId}/cancel", apiKey, retryable: false, ct);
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
        var cfg = config.Providers.HappyWan;
        var apiKey = RequireApiKey(cfg.ApiKey);
        var baseUrl = RequireBaseUrl(cfg.BaseUrl);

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
            Status = GetString(task, "task_status") ?? "SUCCEEDED",
            VideoUrl = videoUrl,
            SavedTo = savedTo,
            Overwritten = overwritten,
            ApiUrl = baseUrl + CreatePath,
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

            JsonElement output;
            try
            {
                var doc = await http.SendJsonAsync(
                    HttpMethod.Get, $"{baseUrl}{TasksPath}/{taskId}", apiKey, retryable: false, ct);
                output = doc.RootElement.TryGetProperty("output", out var o)
                    ? o.Clone()
                    : doc.RootElement.Clone();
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
                        $"The task may still be running. Query it later with 'vgc happywan status {taskId}'.");
                }
                if (DateTime.UtcNow >= deadline)
                {
                    throw VgcException.Timeout(
                        $"Task {taskId} did not finish within {request.TimeoutSeconds}s (last status: {lastStatus ?? "unknown"}).",
                        $"The task may still be running. Query it later with 'vgc happywan status {taskId}'.");
                }
                Cli.Output.Progress(
                    $"[happywan] poll failed ({consecutiveFailures}/{request.PollFailures}), retrying: {ex.Message}");
                await Task.Delay(interval, ct);
                continue;
            }

            var status = GetString(output, "task_status") ?? "unknown";
            lastStatus = status;

            switch (status.ToUpperInvariant())
            {
                case "SUCCEEDED":
                    return output;
                case "FAILED":
                case "CANCELED":
                case "UNKNOWN":
                    throw VgcException.TaskFailed(
                        $"Task {taskId} ended with status '{status}': {ExtractError(output) ?? "no detail"}");
            }

            if (DateTime.UtcNow >= deadline)
            {
                throw VgcException.Timeout(
                    $"Task {taskId} did not finish within {request.TimeoutSeconds}s (last status: {status}).",
                    $"The task may still be running. Query it later with 'vgc happywan status {taskId}'.");
            }

            Cli.Output.Progress($"[happywan] task {taskId} status={status}");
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

    private static string? ExtractTaskId(JsonElement root)
    {
        if (root.TryGetProperty("output", out var output)
            && output.ValueKind == JsonValueKind.Object)
        {
            return GetString(output, "task_id");
        }
        return GetString(root, "task_id");
    }

    private static string? ExtractVideoUrl(JsonElement task)
    {
        return GetString(task, "video_url");
    }

    private static string? ExtractError(JsonElement task)
    {
        var code = GetString(task, "code");
        var message = GetString(task, "message");
        var joined = string.Join(": ", new[] { code, message }.Where(s => !string.IsNullOrEmpty(s)));
        return joined.Length > 0 ? joined : null;
    }

    private static string RequireApiKey(string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw VgcException.Config(
                "No HappyWan API key is configured.",
                "Set it with 'vgc config set providers.happywan.api_key <key>', "
                + "or export VGC_HAPPYWAN_API_KEY.");
        }
        return apiKey;
    }

    private static string RequireBaseUrl(string baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw VgcException.Config(
                "No HappyWan endpoint URL is configured.",
                "Set it with 'vgc config set providers.happywan.base_url <url>', "
                + "or export VGC_HAPPYWAN_BASE_URL. Use the full endpoint, "
                + "e.g. https://ws-xxxx.cn-beijing.maas.aliyuncs.com");
        }
        return baseUrl.TrimEnd('/');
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
    /// value sent to the API is always the model's own spelling: Bailian wants
    /// uppercase and the others want lowercase, and sending the wrong one is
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
