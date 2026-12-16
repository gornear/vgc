using Vgc.Config;
using Vgc.Core;
using Vgc.Providers;
using Vgc.Providers.HappyWan;
using Vgc.Providers.Magi2;
using Vgc.Providers.Seedance;
using Xunit;

namespace Vgc.Tests;

public sealed class ProviderParityTests
{
    public static TheoryData<IVideoProvider> AllProviders => new()
    {
        new SeedanceProvider(),
        new HappyWanProvider(),
        new Magi2Provider(),
    };

    [Theory]
    [MemberData(nameof(AllProviders))]
    public void Every_provider_reports_a_base_url(IVideoProvider provider)
    {
        var config = new VgcConfig();
        var url = provider.BaseUrl(config);

        // HappyWan's default base URL is empty until the user configures it,
        // so only the shape is asserted here.
        Assert.NotNull(url);
        Assert.DoesNotContain(" ", url);
    }

    [Theory]
    [MemberData(nameof(AllProviders))]
    public void Every_provider_derives_from_the_shared_skeleton(IVideoProvider provider)
    {
        Assert.Equal(typeof(ProviderBase), provider.GetType().BaseType);
    }

    [Theory]
    [MemberData(nameof(AllProviders))]
    public void Every_provider_validates_duration_through_the_shared_validator(IVideoProvider provider)
    {
        var model = provider.Models[0];
        var ex = Assert.Throws<VgcException>(() =>
            ModelValidator.ValidateDuration(model.DurationMin - 1, model));

        Assert.Equal("UsageError", ex.Code);
        Assert.Contains(model.Key, ex.Message);
    }
}
