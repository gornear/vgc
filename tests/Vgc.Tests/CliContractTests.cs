using System.Text.Json;
using Vgc.Cli;
using Xunit;

namespace Vgc.Tests;

[Collection("cli")]
public sealed class CliContractTests
{
    [Fact]
    public async Task Unknown_option_reports_json_on_stderr_with_exit_code_2()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        Output.Use(stdout, stderr);

        var exit = await AppBuilder.RunAsync(["seedance", "t2v", "--unknown", "1"]);

        Assert.Equal(2, exit);
        Assert.Equal("", stdout.ToString().Trim());
        using var doc = JsonDocument.Parse(stderr.ToString());
        Assert.False(doc.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal("UsageError", doc.RootElement.GetProperty("error").GetProperty("code").GetString());
        Assert.Equal(2, doc.RootElement.GetProperty("error").GetProperty("exit_code").GetInt32());
    }

    [Fact]
    public async Task Help_still_prints_text_and_exits_zero()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        Output.Use(stdout, stderr);

        var exit = await AppBuilder.RunAsync(["seedance", "t2v", "--help"]);

        Assert.Equal(0, exit);
        Assert.Contains("--prompt", stdout.ToString());
    }

    [Fact]
    public async Task Version_prints_json_and_exits_zero()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        Output.Use(stdout, stderr);

        var exit = await AppBuilder.RunAsync(["--version"]);

        Assert.Equal(0, exit);
        Assert.Equal("", stderr.ToString().Trim());
        using var doc = JsonDocument.Parse(stdout.ToString());
        Assert.True(doc.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal(
            AppBuilder.Version,
            doc.RootElement.GetProperty("data").GetProperty("version").GetString());
    }
}
