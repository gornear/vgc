using Vgc.Core;

namespace Vgc.Providers.Magi2;

/// <summary>
/// The MAGI-2.5 model capability table, from the Sand AI documentation.
///
/// MAGI-2.5 replaced magi-2 at the same price, so the older model is no longer
/// listed. It raises the reference limits to 50 images / 10 videos / 10 audios
/// and starts at 4 seconds instead of 1.
/// </summary>
public static class Magi2Models
{
    public static readonly List<ModelInfo> All =
    [
        new ModelInfo
        {
            Key = "magi-2-5",
            ModelId = "magi-2-5",
            Resolutions = ["1080p"],
            DefaultResolution = "1080p",
            Ratios = ["adaptive", "21:9", "16:9", "4:3", "1:1", "3:4", "9:16"],
            DurationMin = 4,
            DurationMax = 30,
            DurationDefault = 5,
            MaxImages = 50,
            MaxVideos = 10,
            MaxAudios = 10,
            SupportsDraft = false,
            SupportsTaskType = false,
            SupportsOutputFormat = false,
        },
    ];

    /// <summary>
    /// Model names that used to be valid and now resolve to their replacement.
    /// A config written before the 2.5 upgrade still says <c>magi-2</c>, and
    /// failing on it would break every existing setup for no reason: the two
    /// models cost the same and 2.5 is a superset.
    /// </summary>
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["magi-2"] = "magi-2-5",
        ["magi2"] = "magi-2-5",
    };

    public static ModelInfo Find(string key)
    {
        var model = All.FirstOrDefault(m =>
            string.Equals(m.Key, key, StringComparison.OrdinalIgnoreCase)
            || string.Equals(m.ModelId, key, StringComparison.OrdinalIgnoreCase));

        if (model is null && Aliases.TryGetValue(key, out var replacement))
        {
            model = All.First(m =>
                string.Equals(m.Key, replacement, StringComparison.OrdinalIgnoreCase));
        }

        if (model is null)
        {
            var keys = string.Join(", ", All.Select(m => m.Key));
            throw VgcException.Usage(
                $"Unknown magi2 model '{key}'.",
                $"Available models: {keys}. Run 'vgc magi2 models' for the full table.");
        }
        return model;
    }
}
