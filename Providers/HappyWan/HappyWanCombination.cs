using Vgc.Core;

namespace Vgc.Providers.HappyWan;

/// <summary>
/// The cross-parameter rules Bailian enforces for HappyWan.
///
/// Each rule is checked here, before a paid request is sent, because the API
/// answers a bad combination with an opaque error. The rules mirror the
/// Bailian documentation and the comfyui-happywan node's
/// <c>validate_combination</c>.
/// </summary>
public static class HappyWanCombination
{
    /// <summary>
    /// Refuse a model/resolution/ratio/dynamic-range/output-format combination
    /// the API rejects.
    ///
    /// <paramref name="allowFourKRatios"/> is false for image-to-video, which
    /// does not support UHD 4K or DCI 4K.
    /// </summary>
    public static void Validate(
        ModelInfo model,
        string resolution,
        string ratio,
        string dynamicRange,
        string outputFormat,
        bool allowFourKRatios)
    {
        var isFourK = string.Equals(resolution, HappyWanModels.FourK, StringComparison.OrdinalIgnoreCase);
        var isFourKModel = string.Equals(model.ModelId, HappyWanModels.FourKModel, StringComparison.OrdinalIgnoreCase);
        var isFourKRatio = HappyWanModels.FourKRatios.Any(
            r => string.Equals(r, ratio, StringComparison.OrdinalIgnoreCase));
        var isHdr = string.Equals(dynamicRange, "hdr", StringComparison.OrdinalIgnoreCase);

        if (isFourK && !isFourKModel)
        {
            throw VgcException.Usage(
                $"Resolution 4K is only supported by {HappyWanModels.FourKModel}, not {model.ModelId}.",
                $"Pick {HappyWanModels.FourKModel} or a lower resolution.");
        }

        if (isHdr && !isFourK)
        {
            throw VgcException.Usage(
                $"Dynamic range hdr is only supported at resolution 4K, not {resolution}.",
                "Set resolution to 4K or dynamic range to sdr.");
        }

        if (isFourKRatio && !isFourK)
        {
            throw VgcException.Usage(
                $"Ratio {ratio} is only supported at resolution 4K, not {resolution}.",
                "Set resolution to 4K or pick another ratio.");
        }

        if (isFourKRatio && !allowFourKRatios)
        {
            throw VgcException.Usage(
                $"Image-to-video does not support the {ratio} 4K ratio.",
                "Use a 4K ratio such as 16:9, or a lower resolution.");
        }

        if (isFourK && string.Equals(outputFormat, "mov", StringComparison.OrdinalIgnoreCase))
        {
            throw VgcException.Usage(
                "Output format mov is not supported at resolution 4K.",
                "Use mp4 or a lower resolution.");
        }
    }
}
