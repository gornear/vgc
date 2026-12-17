using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Vgc.Config;
using Vgc.Core;
using Vgc.Logging;

namespace Vgc.Json;

/// <summary>
/// The single source-generated JSON context. AOT builds cannot use reflection
/// based serialization, so every type that crosses the JSON boundary must be
/// registered here.
/// </summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(VgcConfig))]
[JsonSerializable(typeof(Vgc.Cli.ConfigShowResult))]
[JsonSerializable(typeof(OutputEnvelope))]
[JsonSerializable(typeof(ErrorPayload))]
[JsonSerializable(typeof(TaskLogEntry))]
[JsonSerializable(typeof(List<TaskLogEntry>))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(List<ModelInfo>))]
[JsonSerializable(typeof(ModelInfo))]
[JsonSerializable(typeof(AssetUploadResult))]
[JsonSerializable(typeof(TaskStatusInfo))]
[JsonSerializable(typeof(List<TaskStatusInfo>))]
[JsonSerializable(typeof(LogListResult))]
[JsonSerializable(typeof(ConfigGetResult))]
[JsonSerializable(typeof(ConfigSetResult))]
[JsonSerializable(typeof(ConfigValidateResult))]
[JsonSerializable(typeof(ConfigPathResult))]
[JsonSerializable(typeof(VersionResult))]
public partial class VgcJsonContext : JsonSerializerContext
{
    /// <summary>
    /// Same registrations as <see cref="Default"/>, but writes non-ASCII text
    /// literally as UTF-8 instead of escaping every Chinese character to
    /// <c>\uXXXX</c>. Used for on-disk task logs so they stay readable.
    /// </summary>
    public static readonly VgcJsonContext Literal = new(new JsonSerializerOptions
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });
}
