using System.Text.Json.Serialization;

namespace Vgc.Core;

/// <summary>
/// A model's capabilities, as reported by <c>vgc &lt;provider&gt; models</c>.
/// Agents read this to validate parameters before submitting.
/// </summary>
public sealed class ModelInfo
{
    [JsonPropertyName("key")]
    public required string Key { get; init; }

    [JsonPropertyName("model_id")]
    public required string ModelId { get; init; }

    [JsonPropertyName("resolutions")]
    public required List<string> Resolutions { get; init; }

    [JsonPropertyName("default_resolution")]
    public required string DefaultResolution { get; init; }

    [JsonPropertyName("ratios")]
    public required List<string> Ratios { get; init; }

    /// <summary>
    /// Dynamic-range values the model accepts, e.g. <c>sdr</c> and <c>hdr</c>.
    /// Empty when the model has no such parameter.
    /// </summary>
    [JsonPropertyName("dynamic_ranges")]
    public List<string> DynamicRanges { get; init; } = [];

    /// <summary>
    /// Resolutions that are only valid on this model, e.g. <c>4K</c> on
    /// happywan-prime. Reported so an agent can tell a model-specific tier
    /// from a shared one.
    /// </summary>
    [JsonPropertyName("exclusive_resolutions")]
    public List<string> ExclusiveResolutions { get; init; } = [];

    /// <summary>
    /// Ratios that are only valid at the model's exclusive resolution, e.g.
    /// <c>UHD</c> and <c>DCI</c> at 4K.
    /// </summary>
    [JsonPropertyName("exclusive_ratios")]
    public List<string> ExclusiveRatios { get; init; } = [];

    [JsonPropertyName("duration_min")]
    public required int DurationMin { get; init; }

    [JsonPropertyName("duration_max")]
    public required int DurationMax { get; init; }

    [JsonPropertyName("duration_default")]
    public required int DurationDefault { get; init; }

    [JsonPropertyName("max_images")]
    public required int MaxImages { get; init; }

    [JsonPropertyName("max_videos")]
    public required int MaxVideos { get; init; }

    [JsonPropertyName("max_audios")]
    public required int MaxAudios { get; init; }

    [JsonPropertyName("supports_draft")]
    public bool SupportsDraft { get; init; }

    [JsonPropertyName("supports_task_type")]
    public bool SupportsTaskType { get; init; }

    [JsonPropertyName("supports_output_format")]
    public bool SupportsOutputFormat { get; init; }

    [JsonPropertyName("supports_dynamic_range")]
    public bool SupportsDynamicRange { get; init; }
}

/// <summary>The result of uploading one local file to a provider's asset store.</summary>
public sealed class AssetUploadResult
{
    [JsonPropertyName("asset_id")]
    public required string AssetId { get; init; }

    [JsonPropertyName("reference")]
    public required string Reference { get; init; }

    [JsonPropertyName("filename")]
    public required string Filename { get; init; }

    [JsonPropertyName("bytes")]
    public required long Bytes { get; init; }
}

/// <summary>A task's current state, normalized across providers.</summary>
public sealed class TaskStatusInfo
{
    [JsonPropertyName("provider")]
    public required string Provider { get; init; }

    [JsonPropertyName("task_id")]
    public required string TaskId { get; init; }

    [JsonPropertyName("status")]
    public required string Status { get; init; }

    [JsonPropertyName("video_url")]
    public string? VideoUrl { get; init; }

    [JsonPropertyName("seed")]
    public int? Seed { get; init; }

    [JsonPropertyName("duration")]
    public int? Duration { get; init; }

    [JsonPropertyName("resolution")]
    public string? Resolution { get; init; }

    [JsonPropertyName("ratio")]
    public string? Ratio { get; init; }

    [JsonPropertyName("error")]
    public string? Error { get; init; }
}
