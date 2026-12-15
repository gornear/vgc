using Vgc.Core;

namespace Vgc.Config;

/// <summary>
/// Reads and writes configuration values by dotted key, so an agent can set a
/// single field without rewriting the whole file.
/// </summary>
public static class ConfigAccessor
{
    /// <summary>The keys an agent may read or write, with their types.</summary>
    public static readonly string[] KnownKeys =
    [
        "output_dir",
        "log_dir",
        "runtime.timeout",
        "runtime.poll_interval",
        "runtime.http_retries",
        "runtime.poll_failures",
        "providers.seedance25.api_key",
        "providers.seedance25.base_url",
        "providers.seedance25.defaults.model",
        "providers.seedance25.defaults.resolution",
        "providers.seedance25.defaults.ratio",
        "providers.seedance25.defaults.duration",
        "providers.happywan.api_key",
        "providers.happywan.base_url",
        "providers.happywan.defaults.model",
        "providers.happywan.defaults.resolution",
        "providers.happywan.defaults.ratio",
        "providers.happywan.defaults.duration",
        "providers.magi2.api_key",
        "providers.magi2.base_url",
        "providers.magi2.defaults.model",
        "providers.magi2.defaults.resolution",
        "providers.magi2.defaults.ratio",
        "providers.magi2.defaults.duration",
    ];

    public static string Get(VgcConfig config, string key)
    {
        return key switch
        {
            "output_dir" => config.OutputDir ?? "",
            "log_dir" => config.LogDir ?? "",
            "runtime.timeout" => config.Runtime.Timeout.ToString(),
            "runtime.poll_interval" => config.Runtime.PollInterval.ToString(),
            "runtime.http_retries" => config.Runtime.HttpRetries.ToString(),
            "runtime.poll_failures" => config.Runtime.PollFailures.ToString(),
            "providers.seedance25.api_key" => config.Providers.Seedance25.ApiKey,
            "providers.seedance25.base_url" => config.Providers.Seedance25.BaseUrl,
            "providers.seedance25.defaults.model" => config.Providers.Seedance25.Defaults.Model,
            "providers.seedance25.defaults.resolution" => config.Providers.Seedance25.Defaults.Resolution,
            "providers.seedance25.defaults.ratio" => config.Providers.Seedance25.Defaults.Ratio,
            "providers.seedance25.defaults.duration" => config.Providers.Seedance25.Defaults.Duration.ToString(),
            "providers.happywan.api_key" => config.Providers.HappyWan.ApiKey,
            "providers.happywan.base_url" => config.Providers.HappyWan.BaseUrl,
            "providers.happywan.defaults.model" => config.Providers.HappyWan.Defaults.Model,
            "providers.happywan.defaults.resolution" => config.Providers.HappyWan.Defaults.Resolution,
            "providers.happywan.defaults.ratio" => config.Providers.HappyWan.Defaults.Ratio,
            "providers.happywan.defaults.duration" => config.Providers.HappyWan.Defaults.Duration.ToString(),
            "providers.magi2.api_key" => config.Providers.Magi2.ApiKey,
            "providers.magi2.base_url" => config.Providers.Magi2.BaseUrl,
            "providers.magi2.defaults.model" => config.Providers.Magi2.Defaults.Model,
            "providers.magi2.defaults.resolution" => config.Providers.Magi2.Defaults.Resolution,
            "providers.magi2.defaults.ratio" => config.Providers.Magi2.Defaults.Ratio,
            "providers.magi2.defaults.duration" => config.Providers.Magi2.Defaults.Duration.ToString(),
            _ => throw UnknownKey(key),
        };
    }

    public static void Set(VgcConfig config, string key, string value)
    {
        switch (key)
        {
            case "output_dir": config.OutputDir = value; break;
            case "log_dir": config.LogDir = value; break;
            case "runtime.timeout": config.Runtime.Timeout = ParseInt(key, value); break;
            case "runtime.poll_interval": config.Runtime.PollInterval = ParseDouble(key, value); break;
            case "runtime.http_retries": config.Runtime.HttpRetries = ParseInt(key, value); break;
            case "runtime.poll_failures": config.Runtime.PollFailures = ParseInt(key, value); break;
            case "providers.seedance25.api_key": config.Providers.Seedance25.ApiKey = value; break;
            case "providers.seedance25.base_url": config.Providers.Seedance25.BaseUrl = value; break;
            case "providers.seedance25.defaults.model": config.Providers.Seedance25.Defaults.Model = value; break;
            case "providers.seedance25.defaults.resolution": config.Providers.Seedance25.Defaults.Resolution = value; break;
            case "providers.seedance25.defaults.ratio": config.Providers.Seedance25.Defaults.Ratio = value; break;
            case "providers.seedance25.defaults.duration": config.Providers.Seedance25.Defaults.Duration = ParseInt(key, value); break;
            case "providers.happywan.api_key": config.Providers.HappyWan.ApiKey = value; break;
            case "providers.happywan.base_url": config.Providers.HappyWan.BaseUrl = value; break;
            case "providers.happywan.defaults.model": config.Providers.HappyWan.Defaults.Model = value; break;
            case "providers.happywan.defaults.resolution": config.Providers.HappyWan.Defaults.Resolution = value; break;
            case "providers.happywan.defaults.ratio": config.Providers.HappyWan.Defaults.Ratio = value; break;
            case "providers.happywan.defaults.duration": config.Providers.HappyWan.Defaults.Duration = ParseInt(key, value); break;
            case "providers.magi2.api_key": config.Providers.Magi2.ApiKey = value; break;
            case "providers.magi2.base_url": config.Providers.Magi2.BaseUrl = value; break;
            case "providers.magi2.defaults.model": config.Providers.Magi2.Defaults.Model = value; break;
            case "providers.magi2.defaults.resolution": config.Providers.Magi2.Defaults.Resolution = value; break;
            case "providers.magi2.defaults.ratio": config.Providers.Magi2.Defaults.Ratio = value; break;
            case "providers.magi2.defaults.duration": config.Providers.Magi2.Defaults.Duration = ParseInt(key, value); break;
            default: throw UnknownKey(key);
        }
    }

    private static VgcException UnknownKey(string key)
    {
        return VgcException.Usage(
            $"Unknown config key '{key}'.",
            $"Known keys: {string.Join(", ", KnownKeys)}");
    }

    private static int ParseInt(string key, string value)
    {
        if (!int.TryParse(value, out var result))
        {
            throw VgcException.Usage($"Config key '{key}' expects an integer, got '{value}'.");
        }
        return result;
    }

    private static double ParseDouble(string key, string value)
    {
        if (!double.TryParse(value, out var result))
        {
            throw VgcException.Usage($"Config key '{key}' expects a number, got '{value}'.");
        }
        return result;
    }
}
