using System.Text.Json.Serialization;

namespace Vgc.Core;

/// <summary>The payload of <c>vgc log list</c>.</summary>
public sealed class LogListResult
{
    [JsonPropertyName("log_dir")]
    public required string LogDir { get; init; }

    [JsonPropertyName("count")]
    public required int Count { get; init; }

    [JsonPropertyName("names")]
    public required List<string> Names { get; init; }
}

/// <summary>The payload of <c>vgc config get</c>.</summary>
public sealed class ConfigGetResult
{
    [JsonPropertyName("key")]
    public required string Key { get; init; }

    [JsonPropertyName("value")]
    public required string Value { get; init; }
}

/// <summary>The payload of <c>vgc config set</c>.</summary>
public sealed class ConfigSetResult
{
    [JsonPropertyName("path")]
    public required string Path { get; init; }

    [JsonPropertyName("key")]
    public required string Key { get; init; }

    [JsonPropertyName("value")]
    public required string Value { get; init; }
}

/// <summary>The payload of <c>vgc config validate</c>.</summary>
public sealed class ConfigValidateResult
{
    [JsonPropertyName("path")]
    public required string Path { get; init; }

    [JsonPropertyName("exists")]
    public required bool Exists { get; init; }

    [JsonPropertyName("valid")]
    public required bool Valid { get; init; }

    [JsonPropertyName("ready")]
    public required List<string> Ready { get; init; }

    [JsonPropertyName("errors")]
    public required List<string> Errors { get; init; }
}

/// <summary>The payload of <c>vgc config path</c>.</summary>
public sealed class ConfigPathResult
{
    [JsonPropertyName("path")]
    public required string Path { get; init; }

    [JsonPropertyName("exists")]
    public required bool Exists { get; init; }
}

/// <summary>The payload of <c>vgc --version</c>.</summary>
public sealed class VersionResult
{
    [JsonPropertyName("version")]
    public required string Version { get; init; }
}
