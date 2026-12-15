using System.Text.Json;
using Vgc.Core;
using Vgc.Json;

namespace Vgc.Config;

/// <summary>
/// Loads, merges, and validates the configuration.
///
/// Resolution order for the config file:
/// <list type="number">
///   <item><c>--config &lt;path&gt;</c> on the command line</item>
///   <item><c>VGC_CONFIG</c> environment variable</item>
///   <item><c>~/.config/vgc/config.json</c></item>
/// </list>
///
/// A missing file is not an error: built-in defaults apply, and the CLI only
/// fails when a command actually needs a credential that is absent.
/// </summary>
public static class ConfigLoader
{
    public static string DefaultConfigPath()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(home))
        {
            home = Environment.GetEnvironmentVariable("HOME") ?? ".";
        }
        return Path.Combine(home, ".config", "vgc", "config.json");
    }

    public static string ResolveConfigPath(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            return Path.GetFullPath(explicitPath);
        }
        var env = Environment.GetEnvironmentVariable("VGC_CONFIG");
        if (!string.IsNullOrWhiteSpace(env))
        {
            return Path.GetFullPath(env);
        }
        return DefaultConfigPath();
    }

    /// <summary>
    /// Load the config, or return defaults when the file does not exist.
    /// </summary>
    public static VgcConfig Load(string? explicitPath, out string resolvedPath)
    {
        resolvedPath = ResolveConfigPath(explicitPath);
        if (!File.Exists(resolvedPath))
        {
            return new VgcConfig();
        }

        string text;
        try
        {
            text = File.ReadAllText(resolvedPath);
        }
        catch (Exception ex)
        {
            throw VgcException.Config(
                $"Could not read config file '{resolvedPath}': {ex.Message}",
                "Check the file permissions, or run 'vgc config generate' to create a fresh one.");
        }

        VgcConfig? config;
        try
        {
            config = JsonSerializer.Deserialize(text, VgcJsonContext.Default.VgcConfig);
        }
        catch (JsonException ex)
        {
            throw VgcException.Config(
                $"Config file '{resolvedPath}' is not valid JSON: {ex.Message}",
                "Run 'vgc config validate' to see the problem, or 'vgc config generate' to start over.");
        }

        return config ?? new VgcConfig();
    }

    /// <summary>
    /// Apply environment-variable overrides for credentials. An environment
    /// variable wins over the file, so a CI job can inject a key without
    /// touching the config.
    /// </summary>
    public static void ApplyEnvironmentOverrides(VgcConfig config)
    {
        var seedanceKey = Environment.GetEnvironmentVariable("VGC_SEEDANCE25_API_KEY");
        if (!string.IsNullOrWhiteSpace(seedanceKey))
        {
            config.Providers.Seedance25.ApiKey = seedanceKey;
        }

        var happywanKey = Environment.GetEnvironmentVariable("VGC_HAPPYWAN_API_KEY");
        if (!string.IsNullOrWhiteSpace(happywanKey))
        {
            config.Providers.HappyWan.ApiKey = happywanKey;
        }

        var happywanBaseUrl = Environment.GetEnvironmentVariable("VGC_HAPPYWAN_BASE_URL");
        if (!string.IsNullOrWhiteSpace(happywanBaseUrl))
        {
            config.Providers.HappyWan.BaseUrl = happywanBaseUrl;
        }

        var magi2Key = Environment.GetEnvironmentVariable("VGC_MAGI2_API_KEY");
        if (!string.IsNullOrWhiteSpace(magi2Key))
        {
            config.Providers.Magi2.ApiKey = magi2Key;
        }
    }

    /// <summary>
    /// Resolve the output directory, creating it when needed.
    /// </summary>
    public static string ResolveOutputDir(VgcConfig config, string? overridePath)
    {
        var dir = overridePath
            ?? config.OutputDir
            ?? Path.Combine(AppContext.BaseDirectory, "output");
        dir = Path.GetFullPath(dir);
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>
    /// Resolve the log directory, creating it when needed. Defaults to the
    /// directory the executable lives in, so a portable build keeps its logs
    /// beside itself.
    /// </summary>
    public static string ResolveLogDir(VgcConfig config, string? overridePath)
    {
        var dir = overridePath
            ?? config.LogDir
            ?? Path.Combine(AppContext.BaseDirectory, "logs");
        dir = Path.GetFullPath(dir);
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>
    /// Write the default config to <paramref name="path"/>, refusing to
    /// overwrite unless <paramref name="force"/> is set.
    /// </summary>
    public static void WriteDefault(string path, bool force)
    {
        path = Path.GetFullPath(path);
        if (File.Exists(path) && !force)
        {
            throw VgcException.Config(
                $"Config file already exists: {path}",
                "Pass --force to overwrite it.");
        }

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonSerializer.Serialize(new VgcConfig(), VgcJsonContext.Default.VgcConfig);
        File.WriteAllText(path, json + Environment.NewLine);
    }
}
