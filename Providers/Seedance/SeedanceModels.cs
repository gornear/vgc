using Vgc.Core;

namespace Vgc.Providers.Seedance;

/// <summary>
/// The Seedance model capability table, taken from the Ark documentation.
///
/// Ark exposes no endpoint that reports which models an account has opened, so
/// this table drives validation and the <c>models</c> command.
/// </summary>
public static class SeedanceModels
{
    public static readonly List<ModelInfo> All =
    [
        new ModelInfo
        {
            Key = "seedance26",
            ModelId = "doubao-seedance-2-6-261215",
            // 2.6 drops the 480p tier: it starts at 720p and adds 4K.
            Resolutions = ["720p", "1080p", "4k"],
            DefaultResolution = "720p",
            Ratios = ["adaptive", "16:9", "4:3", "1:1", "3:4", "9:16", "21:9"],
            DurationMin = 4,
            DurationMax = 30,
            DurationDefault = 5,
            MaxImages = 30,
            MaxVideos = 10,
            MaxAudios = 10,
            // Draft mode is a 2.5-only feature; 2.6 does not support it yet.
            SupportsDraft = false,
            SupportsTaskType = true,
            SupportsOutputFormat = true,
        },
        new ModelInfo
        {
            Key = "seedance26-flash",
            ModelId = "doubao-seedance-2-6-flash-261215",
            // The flash tier trades 4K for a lower price: it keeps 480p and
            // stops at 1080p, and cuts the reference limits of 2.6.
            Resolutions = ["480p", "720p", "1080p"],
            DefaultResolution = "480p",
            Ratios = ["adaptive", "16:9", "4:3", "1:1", "3:4", "9:16", "21:9"],
            DurationMin = 4,
            DurationMax = 30,
            DurationDefault = 5,
            MaxImages = 10,
            MaxVideos = 5,
            MaxAudios = 5,
            // Draft mode is a 2.5-only feature; 2.6 does not support it yet.
            SupportsDraft = false,
            SupportsTaskType = true,
            SupportsOutputFormat = true,
        },
        new ModelInfo
        {
            Key = "seedance25",
            ModelId = "doubao-seedance-2-5-260628",
            Resolutions = ["480p", "720p", "1080p", "4k"],
            DefaultResolution = "480p",
            Ratios = ["adaptive", "16:9", "4:3", "1:1", "3:4", "9:16", "21:9"],
            DurationMin = 4,
            DurationMax = 30,
            DurationDefault = 5,
            MaxImages = 30,
            MaxVideos = 10,
            MaxAudios = 10,
            SupportsDraft = true,
            SupportsTaskType = true,
            SupportsOutputFormat = true,
        },
        new ModelInfo
        {
            Key = "seedance25-flash",
            ModelId = "doubao-seedance-2-5-flash-261115",
            Resolutions = ["480p", "720p"],
            DefaultResolution = "480p",
            Ratios = ["adaptive", "16:9", "4:3", "1:1", "3:4", "9:16", "21:9"],
            DurationMin = 4,
            DurationMax = 30,
            DurationDefault = 5,
            MaxImages = 10,
            MaxVideos = 5,
            MaxAudios = 5,
            SupportsDraft = false,
            SupportsTaskType = false,
            SupportsOutputFormat = true,
        },
        new ModelInfo
        {
            Key = "seedance20",
            ModelId = "doubao-seedance-2-0-260128",
            Resolutions = ["480p", "720p", "1080p", "4k"],
            DefaultResolution = "480p",
            Ratios = ["adaptive", "16:9", "4:3", "1:1", "3:4", "9:16", "21:9"],
            DurationMin = 4,
            DurationMax = 15,
            DurationDefault = 5,
            MaxImages = 9,
            MaxVideos = 3,
            MaxAudios = 3,
            SupportsDraft = false,
            SupportsTaskType = false,
            SupportsOutputFormat = false,
        },
        new ModelInfo
        {
            Key = "seedance20-fast",
            ModelId = "doubao-seedance-2-0-fast-260128",
            Resolutions = ["480p", "720p"],
            DefaultResolution = "480p",
            Ratios = ["adaptive", "16:9", "4:3", "1:1", "3:4", "9:16", "21:9"],
            DurationMin = 4,
            DurationMax = 15,
            DurationDefault = 5,
            MaxImages = 9,
            MaxVideos = 3,
            MaxAudios = 3,
            SupportsDraft = false,
            SupportsTaskType = false,
            SupportsOutputFormat = false,
        },
        new ModelInfo
        {
            Key = "seedance20-mini",
            ModelId = "doubao-seedance-2-0-mini-260615",
            Resolutions = ["480p", "720p"],
            DefaultResolution = "480p",
            Ratios = ["adaptive", "16:9", "4:3", "1:1", "3:4", "9:16", "21:9"],
            DurationMin = 4,
            DurationMax = 15,
            DurationDefault = 5,
            MaxImages = 9,
            MaxVideos = 3,
            MaxAudios = 3,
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
                $"Unknown Seedance model '{key}'.",
                $"Available models: {keys}. Run 'vgc seedance models' for the full table.");
        }
        return model;
    }
}
