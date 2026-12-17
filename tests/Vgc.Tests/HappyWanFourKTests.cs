using Vgc.Core;
using Vgc.Providers;
using Vgc.Providers.HappyWan;
using Xunit;

namespace Vgc.Tests;

/// <summary>
/// The 4K, HDR, and UHD/DCI rules that only happywan-prime supports.
/// </summary>
public sealed class HappyWanFourKTests
{
    private static ModelInfo Prime => HappyWanModels.Find("happywan-prime");
    private static ModelInfo Standard => HappyWanModels.Find("happywan");

    [Fact]
    public void Only_prime_lists_4K_and_the_4K_ratios()
    {
        Assert.Contains("4K", Prime.Resolutions);
        Assert.Contains("UHD", Prime.Ratios);
        Assert.Contains("DCI", Prime.Ratios);

        Assert.DoesNotContain("4K", Standard.Resolutions);
        Assert.DoesNotContain("UHD", Standard.Ratios);
        Assert.DoesNotContain("DCI", Standard.Ratios);
    }

    [Fact]
    public void Both_models_report_the_dynamic_range_table()
    {
        Assert.True(Prime.SupportsDynamicRange);
        Assert.True(Standard.SupportsDynamicRange);
        Assert.Equal(["sdr", "hdr"], Prime.DynamicRanges);
    }

    [Fact]
    public void The_standard_model_rejects_4K()
    {
        var ex = Assert.Throws<VgcException>(() =>
            ModelValidator.ValidateResolution("4K", Standard));

        Assert.Equal("UsageError", ex.Code);
        Assert.Contains("4K", ex.Message);
    }

    [Fact]
    public void Prime_accepts_4K_and_keeps_the_api_spelling()
    {
        Assert.Equal("4K", ModelValidator.ValidateResolution("4k", Prime));
    }

    [Fact]
    public void Dynamic_range_is_case_insensitive_but_sent_lowercase()
    {
        Assert.Equal("hdr", ModelValidator.ValidateDynamicRange("HDR", Prime));
        Assert.Equal("sdr", ModelValidator.ValidateDynamicRange("SDR", Prime));
    }

    [Fact]
    public void An_unknown_dynamic_range_is_rejected()
    {
        var ex = Assert.Throws<VgcException>(() =>
            ModelValidator.ValidateDynamicRange("hlg", Prime));

        Assert.Equal("UsageError", ex.Code);
        Assert.Contains("sdr", ex.Message);
    }

    [Fact]
    public void Hdr_requires_4K()
    {
        var ex = Assert.Throws<VgcException>(() =>
            HappyWanCombination.Validate(
                Prime, "1080P", "16:9", "hdr", "mp4", allowFourKRatios: true));

        Assert.Equal("UsageError", ex.Code);
        Assert.Contains("4K", ex.Message);
    }

    [Fact]
    public void Uhd_and_dci_require_4K()
    {
        var ex = Assert.Throws<VgcException>(() =>
            HappyWanCombination.Validate(
                Prime, "1080P", "UHD", "sdr", "mp4", allowFourKRatios: true));

        Assert.Equal("UsageError", ex.Code);
        Assert.Contains("4K", ex.Message);
    }

    [Fact]
    public void Image_to_video_refuses_the_4K_ratios()
    {
        var ex = Assert.Throws<VgcException>(() =>
            HappyWanCombination.Validate(
                Prime, "4K", "DCI", "sdr", "mp4", allowFourKRatios: false));

        Assert.Equal("UsageError", ex.Code);
        Assert.Contains("Image-to-video", ex.Message);
    }

    [Fact]
    public void Mov_is_refused_at_4K()
    {
        var ex = Assert.Throws<VgcException>(() =>
            HappyWanCombination.Validate(
                Prime, "4K", "16:9", "sdr", "mov", allowFourKRatios: true));

        Assert.Equal("UsageError", ex.Code);
        Assert.Contains("mov", ex.Message);
    }

    [Fact]
    public void A_valid_4K_hdr_combination_passes()
    {
        HappyWanCombination.Validate(
            Prime, "4K", "UHD", "hdr", "mp4", allowFourKRatios: true);
    }
}
