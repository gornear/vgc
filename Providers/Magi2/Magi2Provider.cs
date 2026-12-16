using System.Net.Http.Headers;
using System.Text.Json;
using Vgc.Config;
using Vgc.Core;
using Vgc.Providers;

namespace Vgc.Providers.Magi2;

/// <summary>
/// The Sand AI magi-2 provider.
///
/// magi-2 accepts no inline base64. A local file must be uploaded to the asset
/// store first, which returns a numeric id used as <c>asset://&lt;id&gt;</c>.
/// This CLI uploads on demand and does not keep an asset ledger: the id is
/// used for the current request only, and the caller may pass a public HTTPS
/// URL instead.
///
/// The API distinguishes idempotent from non-idempotent calls: queries and
/// downloads retry, while create and upload never do, because a resend would
/// create a duplicate task or asset.
/// </summary>
public sealed class Magi2Provider : ProviderBase
{
    private const string GenerationsPath = "/v2/generations";
    private const string AssetsPath = "/v1/assets";
    private const string BalancePath = "/v1/balance";

    public override string Name => "magi2";
    public override string Description => "Sand AI magi-2 video generation.";

    public override IReadOnlyList<GenerationMode> SupportedModes =>
    [
        GenerationMode.T2v,
        GenerationMode.R2v,
    ];

    public override IReadOnlyList<ModelInfo> Models => Magi2Models.All;

    // Sand AI exposes no cancel endpoint.
    public override bool SupportsCancel => false;

    public override string BaseUrl(VgcConfig config) => config.Providers.Magi2.BaseUrl.TrimEnd('/');

    protected override IReadOnlyList<string> SuccessStatuses => ["succeeded"];

    protected override IReadOnlyList<string> FailureStatuses => ["failed", "canceled"];


    protected override async Task<Submission> SubmitCoreAsync(
        GenerateRequest request, VgcConfig config, CancellationToken ct)
    {
        var cfg = config.Providers.Magi2;
        var apiKey = RequireApiKey(cfg.ApiKey);
        var model = Magi2Models.Find(request.Model ?? cfg.Defaults.Model);
        var baseUrl = BaseUrl(config);
        using var http = new HttpHelper(config.Runtime.HttpRetries);
        var body = await BuildBodyAsync(request, model, config, http, apiKey, baseUrl, ct);
        var createDoc = await http.SendJsonAsync(
            HttpMethod.Post, baseUrl + GenerationsPath, apiKey, body,
            ProviderJsonContext.Default.Magi2Request, retryable: false, ct, submission: true);
        var taskId = ExtractTaskId(createDoc.RootElement)
            ?? throw VgcException.Api("MissingTaskId", "The create-generation response had no task id.");
        return new Submission
        {
            TaskId = taskId,
            ApiUrl = baseUrl + GenerationsPath,
            Provider = Name,
            Mode = request.Mode.ToCliName(),
            Name = request.Name,
        };
    }

    protected override async Task<PollState> QueryCoreAsync(
        string taskId, VgcConfig config, CancellationToken ct)
    {
        var cfg = config.Providers.Magi2;
        var apiKey = RequireApiKey(cfg.ApiKey);
        using var http = new HttpHelper(config.Runtime.HttpRetries);
        var doc = await http.SendJsonAsync(
            HttpMethod.Get, $"{BaseUrl(config)}{GenerationsPath}/{taskId}", apiKey, retryable: false, ct);
        var root = doc.RootElement;
        return new PollState
        {
            Status = GetString(root, "status") ?? "unknown",
            VideoUrl = ExtractVideoUrl(root),
            Error = ExtractError(root),
            Seed = GetInt(root, "seed"),
            Duration = GetInt(root, "duration"),
            Resolution = GetString(root, "resolution"),
            Ratio = GetString(root, "ratio"),
        };
    }

    private async Task<Magi2Request> BuildBodyAsync(
        GenerateRequest request,
        ModelInfo model,
        VgcConfig config,
        HttpHelper http,
        string apiKey,
        string baseUrl,
        CancellationToken ct)
    {
        var parts = new List<Magi2Part>
        {
            new() { Type = "text", Text = request.Prompt },
        };

        foreach (var image in request.Images)
        {
            var reference = await ResolveToReferenceAsync(image, http, apiKey, baseUrl, ct);
            parts.Add(new Magi2Part { Type = "reference_image", Image = reference });
        }
        foreach (var video in request.Videos)
        {
            var reference = await ResolveToReferenceAsync(video, http, apiKey, baseUrl, ct);
            parts.Add(new Magi2Part { Type = "reference_video", Video = reference });
        }
        foreach (var audio in request.Audios)
        {
            var reference = await ResolveToReferenceAsync(audio, http, apiKey, baseUrl, ct);
            parts.Add(new Magi2Part { Type = "reference_audio", Audio = reference });
        }

        var duration = request.Duration ?? config.Providers.Magi2.Defaults.Duration;
        var resolution = request.Resolution ?? config.Providers.Magi2.Defaults.Resolution;
        var ratio = request.Ratio ?? config.Providers.Magi2.Defaults.Ratio;

        ModelValidator.ValidateDuration(duration, model);
        resolution = ModelValidator.ValidateResolution(resolution, model);
        ratio = ModelValidator.ValidateRatio(ratio, model);

        var body = new Magi2Request
        {
            Model = model.ModelId,
            Parts = parts,
            Duration = duration,
            AspectRatio = ratio,
            Resolution = resolution,
            GenerateAudio = request.GenerateAudio ?? true,
            Watermark = request.Watermark ?? false,
        };

        if (request.Seed is >= 0)
        {
            body.Seed = request.Seed;
        }
        if (request.EnhancePrompt is not null)
        {
            body.EnhancePrompt = request.EnhancePrompt;
        }
        if (!string.IsNullOrWhiteSpace(request.SafetyIdentifier))
        {
            body.SafetyIdentifier = request.SafetyIdentifier.Trim();
        }

        return body;
    }

    /// <summary>
    /// Resolve a reference into a magi2 asset object.
    ///
    /// A reference string passes through: <c>asset://&lt;id&gt;</c> becomes
    /// <c>{"assetId": "&lt;id&gt;"}</c>, anything else becomes <c>{"url": ...}</c>.
    /// A local file is uploaded now and used as an asset id.
    /// </summary>
    private async Task<Magi2Reference> ResolveToReferenceAsync(
        MediaRef media,
        HttpHelper http,
        string apiKey,
        string baseUrl,
        CancellationToken ct)
    {
        if (media.Value.StartsWith("asset://", StringComparison.OrdinalIgnoreCase))
        {
            return new Magi2Reference { AssetId = media.Value["asset://".Length..] };
        }
        if (MediaResolver.IsReference(media.Value))
        {
            return new Magi2Reference { Url = media.Value.Trim() };
        }

        var data = MediaResolver.ReadLocalFile(media.Value, media.Kind);
        var mime = MediaResolver.GuessMime(media.Value, media.Kind);
        var fileName = Path.GetFileName(media.Value);
        var assetId = await UploadAsync(http, baseUrl, apiKey, fileName, data, mime, ct);
        return new Magi2Reference { AssetId = assetId };
    }

    /// <summary>
    /// Upload one file and return its asset id. Never retried: a resend would
    /// create a duplicate asset.
    /// </summary>
    public async Task<string> UploadAsync(
        HttpHelper http,
        string baseUrl,
        string apiKey,
        string fileName,
        byte[] data,
        string mime,
        CancellationToken ct)
    {
        using var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(data);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(mime);
        content.Add(fileContent, "file", fileName);

        using var request = new HttpRequestMessage(HttpMethod.Post, baseUrl + AssetsPath)
        {
            Content = content,
        };
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {apiKey}");

        HttpResponseMessage response;
        try
        {
            response = await http.SendRawAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw VgcException.Network($"Uploading '{fileName}' failed: {ex.Message}");
        }

        using (response)
        {
            var text = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                throw VgcException.Api(
                    $"HTTP{(int)response.StatusCode}",
                    $"Uploading '{fileName}' failed: {text}");
            }
            using var doc = JsonDocument.Parse(text);
            var id = doc.RootElement.TryGetProperty("id", out var idElement)
                ? idElement.ToString()
                : null;
            if (string.IsNullOrEmpty(id))
            {
                throw VgcException.Api("MissingAssetId", $"The upload response had no id: {text}");
            }
            return id;
        }
    }

    /// <summary>
    /// Resolve a reference into the form magi2 accepts. A reference string
    /// passes through; a local file is uploaded and returned as
    /// <c>asset://&lt;id&gt;</c>.
    /// </summary>
    public override async Task<string> ResolveMediaAsync(MediaRef media, VgcConfig config, CancellationToken ct)
    {
        if (MediaResolver.IsReference(media.Value))
        {
            return media.Value.Trim();
        }

        var cfg = config.Providers.Magi2;
        var apiKey = RequireApiKey(cfg.ApiKey);
        var baseUrl = cfg.BaseUrl.TrimEnd('/');

        var data = MediaResolver.ReadLocalFile(media.Value, media.Kind);
        var mime = MediaResolver.GuessMime(media.Value, media.Kind);
        var fileName = Path.GetFileName(media.Value);

        using var http = new HttpHelper(config.Runtime.HttpRetries);
        var assetId = await UploadAsync(http, baseUrl, apiKey, fileName, data, mime, ct);
        return $"asset://{assetId}";
    }

    /// <summary>Upload a local file and return its asset reference.</summary>
    public async Task<AssetUploadResult> UploadFileAsync(
        string path,
        VgcConfig config,
        CancellationToken ct)
    {
        var cfg = config.Providers.Magi2;
        var apiKey = RequireApiKey(cfg.ApiKey);
        var baseUrl = cfg.BaseUrl.TrimEnd('/');

        var full = Path.GetFullPath(path);
        if (!File.Exists(full))
        {
            throw VgcException.Usage($"File not found: {full}");
        }

        var data = await File.ReadAllBytesAsync(full, ct);
        var mime = MediaResolver.GuessMime(full, MediaKind.Image);
        var fileName = Path.GetFileName(full);

        using var http = new HttpHelper(config.Runtime.HttpRetries);
        var assetId = await UploadAsync(http, baseUrl, apiKey, fileName, data, mime, ct);

        return new AssetUploadResult
        {
            AssetId = assetId,
            Reference = $"asset://{assetId}",
            Filename = fileName,
            Bytes = data.Length,
        };
    }

    public async Task<BalanceInfo> GetBalanceAsync(VgcConfig config, CancellationToken ct)
    {
        var cfg = config.Providers.Magi2;
        var apiKey = RequireApiKey(cfg.ApiKey);
        var baseUrl = cfg.BaseUrl.TrimEnd('/');

        using var http = new HttpHelper(config.Runtime.HttpRetries);
        var doc = await http.SendJsonAsync(
            HttpMethod.Get, baseUrl + BalancePath, apiKey, retryable: true, ct);

        var root = doc.RootElement;
        var balance = root.TryGetProperty("balance", out var b) ? b.ToString() : "unknown";
        return new BalanceInfo
        {
            Balance = balance,
            Currency = GetString(root, "currency"),
        };
    }

    public override async Task<TaskStatusInfo> GetTaskAsync(string taskId, VgcConfig config, CancellationToken ct)
    {
        var cfg = config.Providers.Magi2;
        var apiKey = RequireApiKey(cfg.ApiKey);
        var baseUrl = cfg.BaseUrl.TrimEnd('/');

        using var http = new HttpHelper(config.Runtime.HttpRetries);
        var doc = await http.SendJsonAsync(
            HttpMethod.Get, $"{baseUrl}{GenerationsPath}/{taskId}", apiKey, retryable: true, ct);

        var root = doc.RootElement;
        var output = root.TryGetProperty("output", out var o) ? o : root;
        return new TaskStatusInfo
        {
            Provider = Name,
            TaskId = taskId,
            Status = GetString(root, "status") ?? "unknown",
            VideoUrl = GetString(output, "videoUrl"),
            Seed = GetInt(output, "seed"),
            Duration = GetInt(output, "duration"),
            Resolution = GetString(output, "resolution"),
            Ratio = GetString(output, "aspectRatio"),
            Error = ExtractError(root),
        };
    }

    public override Task CancelTaskAsync(string taskId, VgcConfig config, CancellationToken ct)
    {
        // Never reached: SupportsCancel is false, so the verb is not registered
        // and the task command rejects the call before it gets here.
        throw VgcException.Usage(
            "magi2 has no cancel endpoint.",
            "A submitted magi2 task runs to completion. Query it with 'vgc magi2 status <id>'.");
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
        return GetString(root, "taskId") ?? GetString(root, "id");
    }

    private static string? ExtractVideoUrl(JsonElement root)
    {
        var output = root.TryGetProperty("output", out var o) ? o : root;
        return GetString(output, "videoUrl") ?? GetString(output, "video_url");
    }

    protected override string? ExtractError(JsonElement root)
    {
        if (root.TryGetProperty("error", out var error))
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
                "No magi2 API key is configured.",
                "Set it with 'vgc config set providers.magi2.api_key <key>', "
                + "or export VGC_MAGI2_API_KEY.");
        }
        return apiKey;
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
