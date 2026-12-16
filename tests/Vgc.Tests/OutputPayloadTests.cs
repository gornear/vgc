using System.Text.Json;
using Vgc.Cli;
using Vgc.Core;
using Vgc.Json;
using Xunit;

namespace Vgc.Tests;

public sealed class OutputPayloadTests
{
    [Fact]
    public void Json_keeps_numbers_and_booleans_as_native_types()
    {
        var payload = new LogListResult
        {
            LogDir = "/tmp/logs",
            Count = 3,
            Names = ["a", "b", "c"],
        };

        var element = Output.Json(payload, VgcJsonContext.Default.LogListResult);

        Assert.Equal(JsonValueKind.Number, element.GetProperty("count").ValueKind);
        Assert.Equal(3, element.GetProperty("count").GetInt32());
        Assert.Equal(JsonValueKind.Array, element.GetProperty("names").ValueKind);
        Assert.Equal(3, element.GetProperty("names").GetArrayLength());
    }

    [Fact]
    public void Json_keeps_booleans_as_booleans()
    {
        var payload = new ConfigValidateResult
        {
            Path = "/tmp/config.json",
            Exists = true,
            Valid = false,
            Ready = ["seedance"],
            Errors = [],
        };

        var element = Output.Json(payload, VgcJsonContext.Default.ConfigValidateResult);

        Assert.Equal(JsonValueKind.True, element.GetProperty("exists").ValueKind);
        Assert.Equal(JsonValueKind.False, element.GetProperty("valid").ValueKind);
        Assert.Equal(JsonValueKind.Array, element.GetProperty("ready").ValueKind);
    }

    [Fact]
    public void Error_output_keeps_chinese_and_symbols_literal()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        Output.Use(stdout, stderr);
        try
        {
            var exit = Output.Failure(VgcException.Usage(
                "中文提示：请检查 'vgc <command> --help'",
                "Run 'vgc <command> --help'"));

            Assert.Equal(2, exit);
            var text = stderr.ToString();
            Assert.Contains("中文提示", text);
            Assert.Contains("'vgc <command> --help'", text);
            Assert.DoesNotContain("\\u", text);
        }
        finally
        {
            Output.Use(Console.Out, Console.Error);
        }
    }
}
