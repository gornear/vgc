using Vgc.Core;
using Vgc.Providers;
using Vgc.Providers.Seedance;
using Xunit;

namespace Vgc.Tests;

/// <summary>
/// The Seedance 2.6 Flash capability table. Flash keeps the 2.6 duration and
/// task-type support but trades 4K for a lower price: it starts at 480p, stops
/// at 1080p, and halves the reference limits of the full 2.6 model.
/// </summary>
public sealed class Seedance26FlashTests
{
    private static ModelInfo Flash => SeedanceModels.Find("seedance26-flash");
    private static ModelInfo Model26 => SeedanceModels.Find("seedance26");

    [Fact]
    public void The_model_id_matches_the_ark_documentation()
    {
        Assert.Equal("doubao-seedance-2-6-flash-261215", Flash.ModelId);
    }

    [Fact]
    public void The_model_id_is_also_accepted_as_a_key()
    {
        Assert.Same(Flash, SeedanceModels.Find("doubao-seedance-2-6-flash-261215"));
    }

    [Fact]
    public void It_starts_at_480p_and_has_no_4k_tier()
    {
        Assert.Equal(["480p", "720p", "1080p"], Flash.Resolutions);
        Assert.DoesNotContain("4k", Flash.Resolutions);
        Assert.Equal("480p", Flash.DefaultResolution);
    }

    [Fact]
    public void It_cuts_the_2_6_reference_limits()
    {
        Assert.Equal(10, Flash.MaxImages);
        Assert.Equal(5, Flash.MaxVideos);
        Assert.Equal(5, Flash.MaxAudios);
        Assert.Equal(Model26.MaxVideos / 2, Flash.MaxVideos);
        Assert.Equal(Model26.MaxAudios / 2, Flash.MaxAudios);
    }

    [Fact]
    public void It_keeps_the_2_6_duration_range()
    {
        Assert.Equal(4, Flash.DurationMin);
        Assert.Equal(30, Flash.DurationMax);
        Assert.Equal(5, Flash.DurationDefault);
    }

    [Fact]
    public void It_does_not_support_draft_mode()
    {
        Assert.False(Flash.SupportsDraft);
    }

    [Fact]
    public void It_supports_the_omni_reference_task_type_and_output_format()
    {
        Assert.True(Flash.SupportsTaskType);
        Assert.True(Flash.SupportsOutputFormat);
    }

    [Fact]
    public void It_rejects_4K()
    {
        var ex = Assert.Throws<VgcException>(() =>
            ModelValidator.ValidateResolution("4k", Flash));

        Assert.Equal("UsageError", ex.Code);
        Assert.Contains("1080p", ex.Message);
    }

    [Fact]
    public void It_accepts_480p_and_keeps_the_api_spelling()
    {
        Assert.Equal("480p", ModelValidator.ValidateResolution("480P", Flash));
    }

    [Fact]
    public void It_rejects_a_duration_beyond_30_seconds()
    {
        var ex = Assert.Throws<VgcException>(() =>
            ModelValidator.ValidateDuration(31, Flash));

        Assert.Equal("UsageError", ex.Code);
        Assert.Contains("30", ex.Message);
    }
}
