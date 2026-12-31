using System.Text.Json.Serialization;

namespace Vgc.Config;

/// <summary>
/// The on-disk configuration. Every provider block is optional; a missing
/// block falls back to built-in defaults, so the file only needs the keys the
/// user actually wants to override.
/// </summary>
public sealed class VgcConfig
{
    [JsonPropertyName("output_dir")]
    public string? OutputDir { get; set; }

    [JsonPropertyName("log_dir")]
    public string? LogDir { get; set; }

    [JsonPropertyName("runtime")]
    public RuntimeConfig Runtime { get; set; } = new();

    [JsonPropertyName("providers")]
    public ProvidersConfig Providers { get; set; } = new();
}

public sealed class RuntimeConfig
{
    /// <summary>
    /// Seconds to wait for a task to finish before giving up. The task may
    /// still be running when this expires; query it later by id.
    /// </summary>
    [JsonPropertyName("timeout")]
    public int Timeout { get; set; } = 1800;

    /// <summary>Seconds between status polls while waiting.</summary>
    [JsonPropertyName("poll_interval")]
    public double PollInterval { get; set; } = 10.0;

    /// <summary>
    /// Retries for one HTTP request before it is treated as failed. The total
    /// attempts for a single request is this value plus one.
    /// </summary>
    [JsonPropertyName("http_retries")]
    public int HttpRetries { get; set; } = 5;

    /// <summary>
    /// Consecutive failed polls tolerated before a wait gives up. A successful
    /// poll resets the count, so an intermittent network keeps the wait alive
    /// until the timeout instead of aborting a task that is still running.
    /// </summary>
    [JsonPropertyName("poll_failures")]
    public int PollFailures { get; set; } = 5;
}

public sealed class ProvidersConfig
{
    [JsonPropertyName("seedance")]
    public SeedanceConfig Seedance { get; set; } = new();

    [JsonPropertyName("happywan")]
    public HappyWanConfig HappyWan { get; set; } = new();

    [JsonPropertyName("magi2")]
    public Magi2Config Magi2 { get; set; } = new();
}

public sealed class SeedanceConfig
{
    [JsonPropertyName("api_key")]
    public string ApiKey { get; set; } = "";

    [JsonPropertyName("base_url")]
    public string BaseUrl { get; set; } = "https://ark.cn-beijing.volces.com/api/v3";

    [JsonPropertyName("defaults")]
    public SeedanceDefaults Defaults { get; set; } = new();
}

public sealed class SeedanceDefaults
{
    [JsonPropertyName("model")]
    public string Model { get; set; } = "seedance25";

    [JsonPropertyName("resolution")]
    public string Resolution { get; set; } = "480p";

    [JsonPropertyName("ratio")]
    public string Ratio { get; set; } = "adaptive";

    [JsonPropertyName("duration")]
    public int Duration { get; set; } = 5;
}

public sealed class HappyWanConfig
{
    [JsonPropertyName("api_key")]
    public string ApiKey { get; set; } = "";

    /// <summary>
    /// The host only, e.g.
    /// <c>https://&lt;workspace&gt;.&lt;region&gt;.maas.aliyuncs.com</c>. The CLI
    /// appends <c>/api/v1/...</c> itself, so do not include a path such as
    /// <c>/compatible-mode/v1</c>.
    /// </summary>
    [JsonPropertyName("base_url")]
    public string BaseUrl { get; set; } = "";

    [JsonPropertyName("defaults")]
    public HappyWanDefaults Defaults { get; set; } = new();
}

public sealed class HappyWanDefaults
{
    [JsonPropertyName("model")]
    public string Model { get; set; } = "happywan";

    [JsonPropertyName("resolution")]
    public string Resolution { get; set; } = "480P";

    [JsonPropertyName("ratio")]
    public string Ratio { get; set; } = "adaptive";

    [JsonPropertyName("duration")]
    public int Duration { get; set; } = 5;

    /// <summary>Dynamic range: sdr (default) or hdr. hdr requires 4K.</summary>
    [JsonPropertyName("dynamic_range")]
    public string DynamicRange { get; set; } = "sdr";
}

public sealed class Magi2Config
{
    [JsonPropertyName("api_key")]
    public string ApiKey { get; set; } = "";

    [JsonPropertyName("base_url")]
    public string BaseUrl { get; set; } = "https://api.sandai.cn";

    [JsonPropertyName("defaults")]
    public Magi2Defaults Defaults { get; set; } = new();
}

public sealed class Magi2Defaults
{
    [JsonPropertyName("model")]
    public string Model { get; set; } = "magi-2-5";

    [JsonPropertyName("resolution")]
    public string Resolution { get; set; } = "1080p";

    [JsonPropertyName("ratio")]
    public string Ratio { get; set; } = "adaptive";

    [JsonPropertyName("duration")]
    public int Duration { get; set; } = 5;
}
