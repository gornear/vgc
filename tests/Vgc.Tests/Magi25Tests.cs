using Vgc.Config;
using Vgc.Core;
using Vgc.Providers;
using Vgc.Providers.Magi2;
using Xunit;

namespace Vgc.Tests;

/// <summary>
/// The MAGI-2.5 capability table. 2.5 replaced magi-2 at the same price, so the
/// older model is gone: the reference limits rise to 50/10/10 and the duration
/// floor moves from 1 to 4 seconds.
/// </summary>
public sealed class Magi25Tests
{
    private static ModelInfo Model => Magi2Models.Find("magi-2-5");

    [Fact]
    public void The_model_id_matches_the_sand_ai_documentation()
    {
        Assert.Equal("magi-2-5", Model.ModelId);
    }

    [Fact]
    public void The_model_id_is_also_accepted_as_a_key()
    {
        Assert.Same(Model, Magi2Models.Find("magi-2-5"));
    }

    [Fact]
    public void The_retired_magi_2_model_is_no_longer_listed()
    {
        Assert.Single(Magi2Models.All);
        Assert.DoesNotContain(Magi2Models.All, m => m.Key == "magi-2");
    }

    [Fact]
    public void A_config_still_naming_magi_2_resolves_to_the_new_model()
    {
        // An existing config.json says "magi-2"; the upgrade must not break it.
        Assert.Same(Model, Magi2Models.Find("magi-2"));
        Assert.Same(Model, Magi2Models.Find("magi2"));
    }

    [Fact]
    public void An_unknown_model_name_is_still_rejected()
    {
        var ex = Assert.Throws<VgcException>(() => Magi2Models.Find("magi-3"));

        Assert.Equal("UsageError", ex.Code);
        Assert.Contains("magi-2-5", ex.Hint);
    }

    [Fact]
    public void It_keeps_the_1080p_tier_and_the_ratio_table()
    {
        Assert.Equal(["1080p"], Model.Resolutions);
        Assert.Equal("1080p", Model.DefaultResolution);
        Assert.Equal(
            ["adaptive", "21:9", "16:9", "4:3", "1:1", "3:4", "9:16"],
            Model.Ratios);
    }

    [Fact]
    public void It_runs_from_4_to_30_seconds()
    {
        Assert.Equal(4, Model.DurationMin);
        Assert.Equal(30, Model.DurationMax);
        Assert.Equal(5, Model.DurationDefault);
    }

    [Fact]
    public void It_raises_the_reference_limits_to_50_10_10()
    {
        Assert.Equal(50, Model.MaxImages);
        Assert.Equal(10, Model.MaxVideos);
        Assert.Equal(10, Model.MaxAudios);
    }

    [Fact]
    public void It_rejects_a_duration_below_4_seconds()
    {
        var ex = Assert.Throws<VgcException>(() =>
            ModelValidator.ValidateDuration(1, Model));

        Assert.Equal("UsageError", ex.Code);
        Assert.Contains("4-30", ex.Message);
    }

    [Fact]
    public void It_rejects_a_duration_beyond_30_seconds()
    {
        var ex = Assert.Throws<VgcException>(() =>
            ModelValidator.ValidateDuration(31, Model));

        Assert.Equal("UsageError", ex.Code);
        Assert.Contains("30", ex.Message);
    }

    [Fact]
    public void It_still_accepts_minus_one_to_let_the_model_decide()
    {
        ModelValidator.ValidateDuration(-1, Model);
    }

    [Fact]
    public void The_config_default_points_at_the_new_model()
    {
        Assert.Equal("magi-2-5", new Magi2Defaults().Model);
    }
}
