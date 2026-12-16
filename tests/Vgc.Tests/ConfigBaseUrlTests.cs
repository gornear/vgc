using System.Text.Json;
using Vgc.Cli;
using Vgc.Config;
using Xunit;

namespace Vgc.Tests;

[Collection("cli")]
public sealed class ConfigBaseUrlTests
{
    [Fact]
    public void Known_keys_list_shows_the_happywan_base_url_example()
    {
        var text = string.Join("\n", ConfigAccessor.FormatKnownKeys());

        Assert.Contains("providers.happywan.base_url", text);
        Assert.Contains("https://<workspace>.<region>.maas.aliyuncs.com", text);
        Assert.Contains("https://ark.cn-beijing.volces.com/api/v3", text);
        Assert.Contains("https://api.sandai.cn", text);
    }

    [Theory]
    [InlineData("https://ws-1.cn-beijing.maas.aliyuncs.com")]
    [InlineData("https://ws-1.cn-beijing.maas.aliyuncs.com/")]
    public void A_host_only_happywan_base_url_is_accepted(string url)
    {
        Assert.Null(ConfigAccessor.HappyWanBaseUrlError(url));
    }

    [Theory]
    [InlineData("https://ws-1.cn-beijing.maas.aliyuncs.com/compatible-mode/v1")]
    [InlineData("https://ws-1.cn-beijing.maas.aliyuncs.com/api/v1/services/aigc/video-generation/video-synthesis")]
    [InlineData("not a url")]
    [InlineData("")]
    public void A_bad_happywan_base_url_is_rejected(string url)
    {
        Assert.NotNull(ConfigAccessor.HappyWanBaseUrlError(url));
    }

    [Fact]
    public async Task Config_set_help_shows_base_url_examples()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        Output.Use(stdout, stderr);
        try
        {
            var exit = await AppBuilder.RunAsync(["config", "set", "--help"]);

            Assert.Equal(0, exit);
            Assert.Contains("https://<workspace>.<region>.maas.aliyuncs.com", stdout.ToString());
        }
        finally
        {
            Output.Use(Console.Out, Console.Error);
        }
    }

    [Fact]
    public async Task Config_validate_reports_a_compatible_mode_base_url()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vgc-cfg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "config.json");
        File.WriteAllText(path,
            """
            {
              "providers": {
                "happywan": {
                  "api_key": "k",
                  "base_url": "https://ws-1.cn-beijing.maas.aliyuncs.com/compatible-mode/v1"
                }
              }
            }
            """);
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        Output.Use(stdout, stderr);
        try
        {
            var exit = await AppBuilder.RunAsync(["config", "validate", "--config", path]);

            Assert.Equal(0, exit);
            using var doc = JsonDocument.Parse(stdout.ToString());
            var data = doc.RootElement.GetProperty("data");
            Assert.False(data.GetProperty("valid").GetBoolean());
            var errors = data.GetProperty("errors");
            Assert.Contains(
                errors.EnumerateArray().Select(e => e.GetString() ?? ""),
                e => e.Contains("compatible-mode", StringComparison.Ordinal));
        }
        finally
        {
            Output.Use(Console.Out, Console.Error);
            Directory.Delete(dir, recursive: true);
        }
    }
}
