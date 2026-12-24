using Vgc.Core;
using Vgc.Providers;
using Vgc.Providers.Seedance;
using Xunit;

namespace Vgc.Tests;

/// <summary>
/// The Seedance 2.6 capability table. 2.6 drops the 480p tier, starts at 720p,
/// and does not support draft mode, unlike 2.5.
/// </summary>
public sealed class Seedance26Tests
{
    private static ModelInfo Model26 => SeedanceModels.Find("seedance26");
    private static ModelInfo Model25 => SeedanceModels.Find("seedance25");

    [Fact]
    public void The_model_id_matches_the_ark_documentation()
    {
        Assert.Equal("doubao-seedance-2-6-261215", Model26.ModelId);
    }

    [Fact]
    public void The_model_id_is_also_accepted_as_a_key()
    {
        Assert.Same(Model26, SeedanceModels.Find("doubao-seedance-2-6-261215"));
    }

    [Fact]
    public void It_starts_at_720p_and_has_no_480p_tier()
    {
        Assert.Equal(["720p", "1080p", "4k"], Model26.Resolutions);
        Assert.DoesNotContain("480p", Model26.Resolutions);
        Assert.Equal("720p", Model26.DefaultResolution);
    }

    [Fact]
    public void It_keeps_the_2_5_reference_limits()
    {
        Assert.Equal(30, Model26.MaxImages);
        Assert.Equal(10, Model26.MaxVideos);
        Assert.Equal(10, Model26.MaxAudios);
    }

    [Fact]
    public void It_runs_from_4_to_30_seconds()
    {
        Assert.Equal(4, Model26.DurationMin);
        Assert.Equal(30, Model26.DurationMax);
    }

    [Fact]
    public void It_does_not_support_draft_mode()
    {
        Assert.False(Model26.SupportsDraft);
        Assert.True(Model25.SupportsDraft);
    }

    [Fact]
    public void It_supports_the_omni_reference_task_type_and_output_format()
    {
        Assert.True(Model26.SupportsTaskType);
        Assert.True(Model26.SupportsOutputFormat);
    }

    [Fact]
    public void It_rejects_480p()
    {
        var ex = Assert.Throws<VgcException>(() =>
            ModelValidator.ValidateResolution("480p", Model26));

        Assert.Equal("UsageError", ex.Code);
        Assert.Contains("720p", ex.Message);
    }

    [Fact]
    public void It_accepts_4K_and_keeps_the_api_spelling()
    {
        Assert.Equal("4k", ModelValidator.ValidateResolution("4K", Model26));
    }

    [Fact]
    public void It_rejects_a_duration_beyond_30_seconds()
    {
        var ex = Assert.Throws<VgcException>(() =>
            ModelValidator.ValidateDuration(31, Model26));

        Assert.Equal("UsageError", ex.Code);
        Assert.Contains("30", ex.Message);
    }

    [Fact]
    public void It_is_listed_first_so_the_models_command_leads_with_it()
    {
        Assert.Same(Model26, SeedanceModels.All[0]);
    }

    [Fact]
    public void The_flash_tier_sits_right_after_the_full_2_6_model()
    {
        Assert.Same(SeedanceModels.Find("seedance26-flash"), SeedanceModels.All[1]);
    }
}
