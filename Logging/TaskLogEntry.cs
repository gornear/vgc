using System.Text.Json.Serialization;

namespace Vgc.Logging;

/// <summary>
/// One task record, appended to the log file named after the task.
///
/// The log exists so a task id is never lost. Seedance draft mode in
/// particular requires the draft task id later, and an agent that forgets it
/// can recover it with <c>vgc log show --name &lt;name&gt;</c>.
/// </summary>
public sealed class TaskLogEntry
{
    [JsonPropertyName("timestamp")]
    public required string Timestamp { get; init; }

    [JsonPropertyName("name")]
    public required string Name { get; init; }

    [JsonPropertyName("provider")]
    public required string Provider { get; init; }

    [JsonPropertyName("mode")]
    public required string Mode { get; init; }

    [JsonPropertyName("task_id")]
    public required string TaskId { get; init; }

    [JsonPropertyName("status")]
    public required string Status { get; init; }

    /// <summary>
    /// <c>submitted</c> when the task id was first persisted, <c>terminal</c>
    /// when the run finished. Absent in logs written before this field existed,
    /// which readers treat as <c>terminal</c>.
    /// </summary>
    [JsonPropertyName("event")]
    public string? Event { get; init; }

    [JsonPropertyName("prompt")]
    public string? Prompt { get; init; }

    [JsonPropertyName("model")]
    public string? Model { get; init; }

    /// <summary>The endpoint URL actually called, recorded verbatim.</summary>
    [JsonPropertyName("api_url")]
    public string? ApiUrl { get; init; }

    [JsonPropertyName("resolution")]
    public string? Resolution { get; init; }

    [JsonPropertyName("ratio")]
    public string? Ratio { get; init; }

    [JsonPropertyName("duration")]
    public int? Duration { get; init; }

    [JsonPropertyName("seed")]
    public int? Seed { get; init; }

    [JsonPropertyName("video_url")]
    public string? VideoUrl { get; init; }

    [JsonPropertyName("saved_to")]
    public string? SavedTo { get; init; }

    /// <summary>Reference assets in submission order, so the prompt's
    /// <c>@image1</c> mapping can be reconstructed later.</summary>
    [JsonPropertyName("images")]
    public List<string>? Images { get; init; }

    [JsonPropertyName("videos")]
    public List<string>? Videos { get; init; }

    [JsonPropertyName("audios")]
    public List<string>? Audios { get; init; }

    [JsonPropertyName("first_frame")]
    public string? FirstFrame { get; init; }

    [JsonPropertyName("last_frame")]
    public string? LastFrame { get; init; }

    [JsonPropertyName("elapsed_sec")]
    public double? ElapsedSeconds { get; init; }

    [JsonPropertyName("error")]
    public string? Error { get; init; }
}
