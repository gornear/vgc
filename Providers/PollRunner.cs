using System.Diagnostics;
using Vgc.Core;

namespace Vgc.Providers;

/// <summary>One poll's normalized result.</summary>
public sealed class PollState
{
    public required string Status { get; init; }
    public string? VideoUrl { get; init; }
    public string? Error { get; init; }
    public int? Seed { get; init; }
    public int? Duration { get; init; }
    public string? Resolution { get; init; }
    public string? Ratio { get; init; }
}

/// <summary>The limits and status vocabulary for one wait.</summary>
public sealed class PollOptions
{
    public required int TimeoutSeconds { get; init; }
    public required double PollIntervalSeconds { get; init; }
    public required int PollFailures { get; init; }
    public required string TaskId { get; init; }
    public required string ProviderName { get; init; }
    public required IReadOnlyList<string> SuccessStatuses { get; init; }
    public required IReadOnlyList<string> FailureStatuses { get; init; }
}

/// <summary>
/// Polls a task until it reaches a terminal state, within a hard deadline.
///
/// The deadline is enforced by cancelling the in-flight request, not by
/// checking the clock after it returns, so a slow or hanging endpoint cannot
/// push the total wait past the requested timeout.
/// </summary>
public static class PollRunner
{
    public static async Task<PollState> RunAsync(
        Func<CancellationToken, Task<PollState>> query,
        PollOptions options,
        CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        var budget = TimeSpan.FromSeconds(options.TimeoutSeconds);
        var interval = TimeSpan.FromSeconds(options.PollIntervalSeconds);
        var consecutiveFailures = 0;
        string? lastStatus = null;

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            var remaining = budget - stopwatch.Elapsed;
            if (remaining <= TimeSpan.Zero)
            {
                throw Timeout(options, lastStatus);
            }

            PollState state;
            try
            {
                using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                attemptCts.CancelAfter(remaining);
                state = await query(attemptCts.Token);
                consecutiveFailures = 0;
            }
            catch (VgcException ex) when (Polling.IsTransientFailure(ex))
            {
                consecutiveFailures++;
                if (consecutiveFailures > options.PollFailures)
                {
                    throw new VgcException(
                        "NetworkError",
                        $"Task {options.TaskId} could not be polled after {consecutiveFailures} consecutive failures: {ex.Message}",
                        ExitCode.Network,
                        $"The task may still be running. Query it later with 'vgc {options.ProviderName} status {options.TaskId}'.")
                    {
                        TaskId = options.TaskId,
                    };
                }
                if (stopwatch.Elapsed >= budget)
                {
                    throw Timeout(options, lastStatus);
                }
                Cli.Output.Progress(
                    $"[{options.ProviderName}] poll failed ({consecutiveFailures}/{options.PollFailures}), retrying: {ex.Message} "
                    + FormatProgress(stopwatch.Elapsed, options.TimeoutSeconds));
                await DelayAsync(interval, budget - stopwatch.Elapsed, ct);
                continue;
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // The per-attempt deadline fired.
                throw Timeout(options, lastStatus);
            }

            lastStatus = state.Status;

            if (options.SuccessStatuses.Contains(state.Status))
            {
                return state;
            }
            if (options.FailureStatuses.Contains(state.Status))
            {
                throw new VgcException(
                    "TaskFailed",
                    $"Task {options.TaskId} ended with status '{state.Status}': {state.Error ?? "no detail"}",
                    ExitCode.TaskFailed)
                {
                    TaskId = options.TaskId,
                };
            }

            if (stopwatch.Elapsed >= budget)
            {
                throw Timeout(options, lastStatus);
            }

            Cli.Output.Progress(
                $"[{options.ProviderName}] task {options.TaskId} status={state.Status} "
                + FormatProgress(stopwatch.Elapsed, options.TimeoutSeconds));
            await DelayAsync(interval, budget - stopwatch.Elapsed, ct);
        }
    }

    /// <summary>
    /// Format the elapsed/total wait suffix shown on every progress line, e.g.
    /// <c>(120s/1800s)</c>. Elapsed is real wall-clock time since polling
    /// began, not poll count times interval, so it matches the deadline the
    /// runner actually enforces.
    /// </summary>
    private static string FormatProgress(TimeSpan elapsed, int timeoutSeconds)
        => $"({(int)elapsed.TotalSeconds}s/{timeoutSeconds}s)";

    private static async Task DelayAsync(TimeSpan interval, TimeSpan remaining, CancellationToken ct)
    {
        var delay = interval < remaining ? interval : remaining;
        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, ct);
        }
    }

    private static VgcException Timeout(PollOptions options, string? lastStatus) =>
        new VgcException(
            "Timeout",
            $"Task {options.TaskId} did not finish within {options.TimeoutSeconds}s (last status: {lastStatus ?? "unknown"}).",
            ExitCode.Timeout,
            $"The task may still be running. Query it later with 'vgc {options.ProviderName} status {options.TaskId}'.")
        {
            TaskId = options.TaskId,
        };
}
