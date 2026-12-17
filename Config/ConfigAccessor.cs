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
        "providers.seedance.api_key",
        "providers.seedance.base_url",
        "providers.seedance.defaults.model",
        "providers.seedance.defaults.resolution",
        "providers.seedance.defaults.ratio",
        "providers.seedance.defaults.duration",
        "providers.happywan.api_key",
        "providers.happywan.base_url",
        "providers.happywan.defaults.model",
        "providers.happywan.defaults.resolution",
        "providers.happywan.defaults.ratio",
        "providers.happywan.defaults.duration",
        "providers.happywan.defaults.dynamic_range",
        "providers.magi2.api_key",
        "providers.magi2.base_url",
        "providers.magi2.defaults.model",
        "providers.magi2.defaults.resolution",
        "providers.magi2.defaults.ratio",
        "providers.magi2.defaults.duration",
    ];

    /// <summary>
    /// Per-key hints shown in <c>config get/set --help</c>. Keys without an
    /// entry are listed without a description.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> KeyDescriptions =
        new Dictionary<string, string>
        {
            ["providers.seedance.base_url"] = "e.g. https://ark.cn-beijing.volces.com/api/v3",
            ["providers.happywan.base_url"] = "e.g. https://<workspace>.<region>.maas.aliyuncs.com (host only)",
            ["providers.magi2.base_url"] = "e.g. https://api.sandai.cn",
        };

    /// <summary>Render the known keys as aligned help lines, with descriptions.</summary>
    public static IEnumerable<string> FormatKnownKeys()
    {
        var width = KnownKeys.Max(k => k.Length);
        return KnownKeys.Select(k =>
            KeyDescriptions.TryGetValue(k, out var description)
                ? $"  {k.PadRight(width)}  {description}"
                : $"  {k}");
    }

    /// <summary>
    /// Validate a happywan base_url. The CLI appends <c>/api/v1/...</c> itself,
    /// so the value must be the host only (an optional trailing slash is fine).
    /// Returns an error message, or null when the value is usable.
    /// </summary>
    public static string? HappyWanBaseUrlError(string? baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return "providers.happywan.base_url is empty";
        }

        var trimmed = baseUrl.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return $"providers.happywan.base_url is not a valid http(s) URL: '{baseUrl}'";
        }

        var path = uri.AbsolutePath.TrimEnd('/');
        if (path.Contains("/compatible-mode", StringComparison.OrdinalIgnoreCase))
        {
            return "providers.happywan.base_url must be the host only, e.g. "
                + "https://<workspace>.<region>.maas.aliyuncs.com (do not include /compatible-mode/v1)";
        }
        if (path.Length > 0)
        {
            return "providers.happywan.base_url must be the host only, e.g. "
                + "https://<workspace>.<region>.maas.aliyuncs.com "
                + $"(the CLI appends /api/v1/... itself; remove the path '{uri.AbsolutePath}')";
        }
        return null;
    }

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
            "providers.seedance.api_key" => config.Providers.Seedance.ApiKey,
            "providers.seedance.base_url" => config.Providers.Seedance.BaseUrl,
            "providers.seedance.defaults.model" => config.Providers.Seedance.Defaults.Model,
            "providers.seedance.defaults.resolution" => config.Providers.Seedance.Defaults.Resolution,
            "providers.seedance.defaults.ratio" => config.Providers.Seedance.Defaults.Ratio,
            "providers.seedance.defaults.duration" => config.Providers.Seedance.Defaults.Duration.ToString(),
            "providers.happywan.api_key" => config.Providers.HappyWan.ApiKey,
            "providers.happywan.base_url" => config.Providers.HappyWan.BaseUrl,
            "providers.happywan.defaults.model" => config.Providers.HappyWan.Defaults.Model,
            "providers.happywan.defaults.resolution" => config.Providers.HappyWan.Defaults.Resolution,
            "providers.happywan.defaults.ratio" => config.Providers.HappyWan.Defaults.Ratio,
            "providers.happywan.defaults.duration" => config.Providers.HappyWan.Defaults.Duration.ToString(),
            "providers.happywan.defaults.dynamic_range" => config.Providers.HappyWan.Defaults.DynamicRange,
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
            case "providers.seedance.api_key": config.Providers.Seedance.ApiKey = value; break;
            case "providers.seedance.base_url": config.Providers.Seedance.BaseUrl = value; break;
            case "providers.seedance.defaults.model": config.Providers.Seedance.Defaults.Model = value; break;
            case "providers.seedance.defaults.resolution": config.Providers.Seedance.Defaults.Resolution = value; break;
            case "providers.seedance.defaults.ratio": config.Providers.Seedance.Defaults.Ratio = value; break;
            case "providers.seedance.defaults.duration": config.Providers.Seedance.Defaults.Duration = ParseInt(key, value); break;
            case "providers.happywan.api_key": config.Providers.HappyWan.ApiKey = value; break;
            case "providers.happywan.base_url": config.Providers.HappyWan.BaseUrl = value; break;
            case "providers.happywan.defaults.model": config.Providers.HappyWan.Defaults.Model = value; break;
            case "providers.happywan.defaults.resolution": config.Providers.HappyWan.Defaults.Resolution = value; break;
            case "providers.happywan.defaults.ratio": config.Providers.HappyWan.Defaults.Ratio = value; break;
            case "providers.happywan.defaults.duration": config.Providers.HappyWan.Defaults.Duration = ParseInt(key, value); break;
            case "providers.happywan.defaults.dynamic_range": config.Providers.HappyWan.Defaults.DynamicRange = value; break;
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
