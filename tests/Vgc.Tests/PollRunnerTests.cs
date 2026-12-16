using System.Diagnostics;
using Vgc.Cli;
using Vgc.Core;
using Vgc.Providers;
using Xunit;

namespace Vgc.Tests;

[Collection("cli")]
public sealed class PollRunnerTests
{
    private static PollOptions Options(int timeoutSeconds, double intervalSeconds, int pollFailures = 5) => new()
    {
        TimeoutSeconds = timeoutSeconds,
        PollIntervalSeconds = intervalSeconds,
        PollFailures = pollFailures,
        TaskId = "t-1",
        ProviderName = "seedance",
        SuccessStatuses = ["succeeded"],
        FailureStatuses = ["failed", "cancelled", "expired"],
    };

    [Fact]
    public async Task A_slow_query_cannot_exceed_the_timeout()
    {
        var options = Options(timeoutSeconds: 1, intervalSeconds: 0.1);
        var stopwatch = Stopwatch.StartNew();

        var ex = await Assert.ThrowsAsync<VgcException>(() => PollRunner.RunAsync(
            async ct =>
            {
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
                return new PollState { Status = "running" };
            },
            options,
            CancellationToken.None));

        stopwatch.Stop();
        Assert.Equal("Timeout", ex.Code);
        Assert.Equal(ExitCode.Timeout, ex.ExitCode);
        Assert.Equal("t-1", ex.TaskId);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(1.5), $"took {stopwatch.Elapsed}");
    }

    [Fact]
    public async Task A_successful_status_returns_the_state()
    {
        var options = Options(timeoutSeconds: 30, intervalSeconds: 0.05);
        var calls = 0;

        var state = await PollRunner.RunAsync(
            _ =>
            {
                calls++;
                return Task.FromResult(new PollState
                {
                    Status = calls < 3 ? "running" : "succeeded",
                    VideoUrl = "https://example.test/v.mp4",
                });
            },
            options,
            CancellationToken.None);

        Assert.Equal("succeeded", state.Status);
        Assert.Equal("https://example.test/v.mp4", state.VideoUrl);
        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task A_failure_status_throws_task_failed()
    {
        var options = Options(timeoutSeconds: 30, intervalSeconds: 0.05);

        var ex = await Assert.ThrowsAsync<VgcException>(() => PollRunner.RunAsync(
            _ => Task.FromResult(new PollState { Status = "failed", Error = "content rejected" }),
            options,
            CancellationToken.None));

        Assert.Equal("TaskFailed", ex.Code);
        Assert.Equal(ExitCode.TaskFailed, ex.ExitCode);
        Assert.Contains("content rejected", ex.Message);
    }

    [Fact]
    public async Task Consecutive_transient_failures_give_up_after_the_limit()
    {
        var options = Options(timeoutSeconds: 30, intervalSeconds: 0.05, pollFailures: 2);

        var ex = await Assert.ThrowsAsync<VgcException>(() => PollRunner.RunAsync(
            _ => throw VgcException.Network("boom"),
            options,
            CancellationToken.None));

        Assert.Equal("NetworkError", ex.Code);
        Assert.Equal("t-1", ex.TaskId);
    }

    [Fact]
    public async Task Progress_lines_show_elapsed_and_total_seconds()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        Output.Use(stdout, stderr);
        try
        {
            var options = Options(timeoutSeconds: 30, intervalSeconds: 0.01, pollFailures: 2);
            var calls = 0;

            await PollRunner.RunAsync(
                _ =>
                {
                    calls++;
                    if (calls == 1)
                    {
                        throw VgcException.Network("boom");
                    }
                    return Task.FromResult(new PollState
                    {
                        Status = calls < 3 ? "running" : "succeeded",
                    });
                },
                options,
                CancellationToken.None);

            var text = stderr.ToString();
            Assert.Contains("poll failed (1/2), retrying: boom (", text);
            Assert.Contains("status=running (", text);
            Assert.Matches(@"\(\d+s/30s\)", text);
        }
        finally
        {
            Output.Use(Console.Out, Console.Error);
        }
    }

    [Fact]
    public async Task A_successful_poll_resets_the_failure_count()
    {
        var options = Options(timeoutSeconds: 30, intervalSeconds: 0.05, pollFailures: 2);
        var calls = 0;

        var state = await PollRunner.RunAsync(
            _ =>
            {
                calls++;
                if (calls is 1 or 2 or 4)
                {
                    throw VgcException.Network("boom");
                }
                return Task.FromResult(new PollState { Status = "succeeded" });
            },
            options,
            CancellationToken.None);

        Assert.Equal("succeeded", state.Status);
        Assert.Equal(3, calls);
    }
}
