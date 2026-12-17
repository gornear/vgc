using System.Text.Json.Serialization;

namespace Vgc.Providers;

/// <summary>
/// Request-body types for every provider, registered for source generation.
///
/// AOT builds cannot serialize by reflection, so each request shape is a
/// concrete type here rather than an anonymous object or a dictionary.
/// </summary>
[JsonSourceGenerationOptions(
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    PropertyNamingPolicy = JsonKnownNamingPolicy.Unspecified)]
// Seedance 2.5 (Ark)
[JsonSerializable(typeof(SeedanceRequest))]
[JsonSerializable(typeof(SeedanceDraftRequest))]
[JsonSerializable(typeof(SeedanceContent))]
[JsonSerializable(typeof(SeedanceImageUrl))]
[JsonSerializable(typeof(SeedanceVideoUrl))]
[JsonSerializable(typeof(SeedanceAudioUrl))]
// HappyWan (Bailian)
[JsonSerializable(typeof(HappyWanRequest))]
[JsonSerializable(typeof(HappyWanInput))]
[JsonSerializable(typeof(HappyWanParameters))]
[JsonSerializable(typeof(HappyWanMedia))]
// magi2 (Sand AI)
[JsonSerializable(typeof(Magi2Request))]
[JsonSerializable(typeof(Magi2Part))]
[JsonSerializable(typeof(Magi2Reference))]
public partial class ProviderJsonContext : JsonSerializerContext
{
}

// ---------------------------------------------------------------------------
// Seedance 2.5 (Volcengine Ark)
// ---------------------------------------------------------------------------

public sealed class SeedanceRequest
{
    [JsonPropertyName("model")]
    public required string Model { get; set; }

    [JsonPropertyName("content")]
    public required List<SeedanceContent> Content { get; set; }

    [JsonPropertyName("resolution")]
    public string? Resolution { get; set; }

    [JsonPropertyName("ratio")]
    public string? Ratio { get; set; }

    [JsonPropertyName("duration")]
    public int? Duration { get; set; }

    [JsonPropertyName("seed")]
    public int? Seed { get; set; }

    [JsonPropertyName("watermark")]
    public bool? Watermark { get; set; }

    [JsonPropertyName("generate_audio")]
    public bool? GenerateAudio { get; set; }

    [JsonPropertyName("return_last_frame")]
    public bool? ReturnLastFrame { get; set; }

    [JsonPropertyName("output_format")]
    public string? OutputFormat { get; set; }

    [JsonPropertyName("omni_reference_task_type")]
    public string? OmniReferenceTaskType { get; set; }

    [JsonPropertyName("priority")]
    public int? Priority { get; set; }

    [JsonPropertyName("execution_expires_after")]
    public int? ExecutionExpiresAfter { get; set; }

    [JsonPropertyName("draft")]
    public bool? Draft { get; set; }
}

public sealed class SeedanceDraftRequest
{
    [JsonPropertyName("draft_task_id")]
    public required string DraftTaskId { get; set; }
}

public sealed class SeedanceContent
{
    [JsonPropertyName("type")]
    public required string Type { get; set; }

    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("image_url")]
    public SeedanceImageUrl? ImageUrl { get; set; }

    [JsonPropertyName("video_url")]
    public SeedanceVideoUrl? VideoUrl { get; set; }

    [JsonPropertyName("audio_url")]
    public SeedanceAudioUrl? AudioUrl { get; set; }

    [JsonPropertyName("role")]
    public string? Role { get; set; }
}

public sealed class SeedanceImageUrl
{
    [JsonPropertyName("url")]
    public required string Url { get; set; }
}

public sealed class SeedanceVideoUrl
{
    [JsonPropertyName("url")]
    public required string Url { get; set; }
}

public sealed class SeedanceAudioUrl
{
    [JsonPropertyName("url")]
    public required string Url { get; set; }
}

// ---------------------------------------------------------------------------
// HappyWan (Alibaba Cloud Bailian)
// ---------------------------------------------------------------------------

public sealed class HappyWanRequest
{
    [JsonPropertyName("model")]
    public required string Model { get; set; }

    [JsonPropertyName("input")]
    public required HappyWanInput Input { get; set; }

    [JsonPropertyName("parameters")]
    public required HappyWanParameters Parameters { get; set; }
}

public sealed class HappyWanInput
{
    [JsonPropertyName("prompt")]
    public required string Prompt { get; set; }

    [JsonPropertyName("media")]
    public List<HappyWanMedia>? Media { get; set; }
}

public sealed class HappyWanParameters
{
    [JsonPropertyName("reference_task_type")]
    public string? ReferenceTaskType { get; set; }

    [JsonPropertyName("resolution")]
    public string? Resolution { get; set; }

    [JsonPropertyName("ratio")]
    public string? Ratio { get; set; }

    [JsonPropertyName("duration")]
    public int? Duration { get; set; }

    [JsonPropertyName("audio")]
    public bool? Audio { get; set; }

    [JsonPropertyName("return_last_frame")]
    public bool? ReturnLastFrame { get; set; }

    [JsonPropertyName("output_format")]
    public string? OutputFormat { get; set; }

    [JsonPropertyName("dynamic_range")]
    public string? DynamicRange { get; set; }

    [JsonPropertyName("watermark")]
    public bool? Watermark { get; set; }
}

public sealed class HappyWanMedia
{
    [JsonPropertyName("type")]
    public required string Type { get; set; }

    [JsonPropertyName("url")]
    public required string Url { get; set; }
}

// ---------------------------------------------------------------------------
// magi2 (Sand AI)
// ---------------------------------------------------------------------------

public sealed class Magi2Request
{
    [JsonPropertyName("model")]
    public required string Model { get; set; }

    [JsonPropertyName("parts")]
    public required List<Magi2Part> Parts { get; set; }

    [JsonPropertyName("duration")]
    public int? Duration { get; set; }

    [JsonPropertyName("aspectRatio")]
    public string? AspectRatio { get; set; }

    [JsonPropertyName("resolution")]
    public string? Resolution { get; set; }

    [JsonPropertyName("generateAudio")]
    public bool? GenerateAudio { get; set; }

    [JsonPropertyName("watermark")]
    public bool? Watermark { get; set; }

    [JsonPropertyName("seed")]
    public int? Seed { get; set; }

    [JsonPropertyName("enhancePrompt")]
    public bool? EnhancePrompt { get; set; }

    [JsonPropertyName("safetyIdentifier")]
    public string? SafetyIdentifier { get; set; }
}

public sealed class Magi2Part
{
    [JsonPropertyName("type")]
    public required string Type { get; set; }

    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("image")]
    public Magi2Reference? Image { get; set; }

    [JsonPropertyName("video")]
    public Magi2Reference? Video { get; set; }

    [JsonPropertyName("audio")]
    public Magi2Reference? Audio { get; set; }
}

public sealed class Magi2Reference
{
    [JsonPropertyName("assetId")]
    public string? AssetId { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }
}
