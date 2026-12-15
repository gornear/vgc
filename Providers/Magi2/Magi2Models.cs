using Vgc.Core;

namespace Vgc.Providers.Magi2;

/// <summary>
/// The magi-2 model capability table, from the Sand AI documentation.
/// </summary>
public static class Magi2Models
{
    public static readonly List<ModelInfo> All =
    [
        new ModelInfo
        {
            Key = "magi-2",
            ModelId = "magi-2",
            Resolutions = ["1080p"],
            DefaultResolution = "1080p",
            Ratios = ["adaptive", "21:9", "16:9", "4:3", "1:1", "3:4", "9:16"],
            DurationMin = 1,
            DurationMax = 30,
            DurationDefault = 5,
            MaxImages = 10,
            MaxVideos = 5,
            MaxAudios = 5,
            SupportsDraft = false,
            SupportsTaskType = false,
            SupportsOutputFormat = false,
        },
    ];

    public static ModelInfo Find(string key)
    {
        var model = All.FirstOrDefault(m =>
            string.Equals(m.Key, key, StringComparison.OrdinalIgnoreCase)
            || string.Equals(m.ModelId, key, StringComparison.OrdinalIgnoreCase));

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
