using System.Text.Json;
using Vgc.Config;
using Vgc.Core;
using Vgc.Providers;

namespace Vgc.Providers.HappyWan;

/// <summary>
/// The Alibaba Cloud Bailian HappyWan provider.
///
/// Bailian uses an asynchronous task API. The config supplies only the host
/// (e.g. <c>https://&lt;workspace&gt;.&lt;region&gt;.maas.aliyuncs.com</c>); the
/// CLI appends <c>/api/v1/...</c> itself. The create call returns a task id
/// under <c>output.task_id</c>.
///
/// Reference media is ordered first_frame, last_frame, then images, videos,
/// audio, each group preserving command-line order.
/// </summary>
public sealed class HappyWanProvider : ProviderBase
{
    private const string CreatePath = "/api/v1/services/aigc/video-generation/video-synthesis";
    private const string TasksPath = "/api/v1/tasks";

    public override string Name => "happywan";
    public override string Description => "Alibaba Cloud Bailian HappyWan video generation.";

    public override IReadOnlyList<GenerationMode> SupportedModes =>
    [
        GenerationMode.T2v,
        GenerationMode.I2v,
        GenerationMode.R2v,
        GenerationMode.Edit,
        GenerationMode.Extend,
    ];

    public override IReadOnlyList<ModelInfo> Models => HappyWanModels.All;

    public override bool SupportsCancel => true;

    public override string BaseUrl(VgcConfig config) => config.Providers.HappyWan.BaseUrl.TrimEnd('/');

    protected override IReadOnlyList<string> SuccessStatuses => ["SUCCEEDED"];

    protected override IReadOnlyList<string> FailureStatuses => ["FAILED", "CANCELED", "UNKNOWN"];


    protected override async Task<Submission> SubmitCoreAsync(
        GenerateRequest request, VgcConfig config, CancellationToken ct)
    {
        var cfg = config.Providers.HappyWan;
        var apiKey = RequireApiKey(cfg.ApiKey);
        var model = HappyWanModels.Find(request.Model ?? cfg.Defaults.Model);
        var body = await BuildBodyAsync(request, model, config, ct);
        var baseUrl = BaseUrl(config);
        using var http = new HttpHelper(config.Runtime.HttpRetries);
        var asyncHeader = new Dictionary<string, string> { ["X-DashScope-Async"] = "enable" };
        var createDoc = await http.SendJsonAsync(
            HttpMethod.Post, baseUrl + CreatePath, apiKey, body,
            ProviderJsonContext.Default.HappyWanRequest, retryable: false, ct, asyncHeader, submission: true);
        var taskId = ExtractTaskId(createDoc.RootElement)
            ?? throw VgcException.Api("MissingTaskId", "The create-task response had no task_id.");
        return new Submission
        {
            TaskId = taskId,
            ApiUrl = baseUrl + CreatePath,
            Provider = Name,
            Mode = request.Mode.ToCliName(),
            Name = request.Name,
        };
    }

    protected override async Task<PollState> QueryCoreAsync(
        string taskId, VgcConfig config, CancellationToken ct)
    {
        var cfg = config.Providers.HappyWan;
        var apiKey = RequireApiKey(cfg.ApiKey);
        using var http = new HttpHelper(config.Runtime.HttpRetries);
        var doc = await http.SendJsonAsync(
            HttpMethod.Get, $"{BaseUrl(config)}{TasksPath}/{taskId}", apiKey, retryable: false, ct);
        var output = doc.RootElement.TryGetProperty("output", out var o) ? o : doc.RootElement;
        return new PollState
        {
            Status = GetString(output, "task_status") ?? "unknown",
            VideoUrl = ExtractVideoUrl(output),
            Error = ExtractError(output),
            Seed = GetInt(output, "seed"),
            Duration = GetInt(output, "duration"),
            Resolution = GetString(output, "resolution"),
            Ratio = GetString(output, "ratio"),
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
        var dynamicRange = request.DynamicRange ?? config.Providers.HappyWan.Defaults.DynamicRange;
        var outputFormat = request.OutputFormat ?? "mp4";

        ModelValidator.ValidateDuration(duration, model);
        resolution = ModelValidator.ValidateResolution(resolution, model);
        ratio = ModelValidator.ValidateRatio(ratio, model);
        dynamicRange = ModelValidator.ValidateDynamicRange(dynamicRange, model);

        // Cross-parameter rules the API rejects with an opaque error. The
        // image-to-video mode cannot use the UHD/DCI 4K ratios.
        HappyWanCombination.Validate(
            model, resolution, ratio, dynamicRange, outputFormat,
            allowFourKRatios: request.Mode != GenerationMode.I2v);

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
            OutputFormat = outputFormat,
            DynamicRange = dynamicRange,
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
    public override Task<string> ResolveMediaAsync(MediaRef media, VgcConfig config, CancellationToken ct)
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

    public override async Task<TaskStatusInfo> GetTaskAsync(string taskId, VgcConfig config, CancellationToken ct)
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

    public override async Task CancelTaskAsync(string taskId, VgcConfig config, CancellationToken ct)
    {
        var cfg = config.Providers.HappyWan;
        var apiKey = RequireApiKey(cfg.ApiKey);
        var baseUrl = RequireBaseUrl(cfg.BaseUrl);

        using var http = new HttpHelper(config.Runtime.HttpRetries);
        await http.SendJsonAsync(
            HttpMethod.Post, $"{baseUrl}{TasksPath}/{taskId}/cancel", apiKey, retryable: false, ct);
    }


    /// <summary>
    /// Poll a task until it reaches a terminal state.
    ///
    /// A single poll does not retry internally: the loop itself is the retry
    /// mechanism, so a failure waits one poll interval and tries again. That
    /// keeps the total time to give up at roughly poll_failures times the
    /// interval, instead of multiplying it by the per-request retry budget.
    /// </summary>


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

    protected override string? ExtractError(JsonElement task)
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
                + "or export VGC_HAPPYWAN_BASE_URL. Use the host only, "
                + "e.g. https://<workspace>.<region>.maas.aliyuncs.com");
        }
        var error = Vgc.Config.ConfigAccessor.HappyWanBaseUrlError(baseUrl);
        if (error is not null)
        {
            throw VgcException.Config(
                error,
                "Use the host only: https://<workspace>.<region>.maas.aliyuncs.com "
                + "(the CLI appends /api/v1/... itself; do not include /compatible-mode/v1).");
        }
        return baseUrl.Trim().TrimEnd('/');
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
