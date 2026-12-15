using Vgc.Core;

namespace Vgc.Providers.HappyWan;

/// <summary>
/// The HappyWan model capability table, from the Bailian documentation.
/// </summary>
public static class HappyWanModels
{
    public static readonly List<ModelInfo> All =
    [
        new ModelInfo
        {
            Key = "happywan",
            ModelId = "happywan",
            Resolutions = ["480P", "720P", "1080P"],
            DefaultResolution = "480P",
            Ratios = ["adaptive", "21:9", "16:9", "4:3", "1:1", "3:4", "9:16"],
            DurationMin = 2,
            DurationMax = 45,
            DurationDefault = 5,
            MaxImages = 50,
            MaxVideos = 10,
            MaxAudios = 10,
            SupportsDraft = false,
            SupportsTaskType = true,
            SupportsOutputFormat = true,
        },
        new ModelInfo
        {
            Key = "happywan-prime",
            ModelId = "happywan-prime",
            Resolutions = ["480P", "720P", "1080P"],
            DefaultResolution = "480P",
            Ratios = ["adaptive", "21:9", "16:9", "4:3", "1:1", "3:4", "9:16"],
            DurationMin = 2,
            DurationMax = 45,
            DurationDefault = 5,
            MaxImages = 50,
            MaxVideos = 10,
            MaxAudios = 10,
            SupportsDraft = false,
            SupportsTaskType = true,
            SupportsOutputFormat = true,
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
                $"Unknown HappyWan model '{key}'.",
                $"Available models: {keys}. Run 'vgc happywan models' for the full table.");
        }
        return model;
    }
}
