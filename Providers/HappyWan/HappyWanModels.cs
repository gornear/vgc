using Vgc.Core;

namespace Vgc.Providers.HappyWan;

/// <summary>
/// The HappyWan model capability table, from the Bailian documentation.
///
/// 4K, the UHD/DCI ratios, and HDR are exclusive to happywan-prime. The
/// standard happywan rejects 4K, so the two tables differ on purpose.
/// </summary>
public static class HappyWanModels
{
    /// <summary>The only model that accepts resolution 4K.</summary>
    public const string FourKModel = "happywan-prime";

    /// <summary>Resolution tier that unlocks HDR and the UHD/DCI ratios.</summary>
    public const string FourK = "4K";

    /// <summary>Ratios that are only valid at 4K.</summary>
    public static readonly List<string> FourKRatios = ["UHD", "DCI"];

    /// <summary>Dynamic-range values, in the API's own spelling.</summary>
    public static readonly List<string> DynamicRanges = ["sdr", "hdr"];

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
            SupportsDynamicRange = true,
            DynamicRanges = DynamicRanges,
        },
        new ModelInfo
        {
            Key = "happywan-prime",
            ModelId = "happywan-prime",
            Resolutions = ["480P", "720P", "1080P", "4K"],
            DefaultResolution = "480P",
            Ratios = ["adaptive", "21:9", "16:9", "4:3", "1:1", "3:4", "9:16", "UHD", "DCI"],
            DurationMin = 2,
            DurationMax = 45,
            DurationDefault = 5,
            MaxImages = 50,
            MaxVideos = 10,
            MaxAudios = 10,
            SupportsDraft = false,
            SupportsTaskType = true,
            SupportsOutputFormat = true,
            SupportsDynamicRange = true,
            DynamicRanges = DynamicRanges,
            ExclusiveResolutions = [FourK],
            ExclusiveRatios = FourKRatios,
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
