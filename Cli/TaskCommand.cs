using System.CommandLine;
using Vgc.Config;
using Vgc.Core;
using Vgc.Json;
using Vgc.Providers;
using Vgc.Providers.HappyWan;
using Vgc.Providers.Magi2;
using Vgc.Providers.Seedance;

namespace Vgc.Cli;

/// <summary>
/// The <c>vgc task</c> command tree: one place to query, wait for, or cancel a
/// task regardless of which provider owns it.
///
/// The provider is the first argument, so an agent that stored only a task id
/// can still act on it once it knows the provider.
/// </summary>
public static class TaskCommand
{
    public static Command Build()
    {
        var root = new Command("task", "Query, wait for, or cancel a task on any provider.");

        root.Subcommands.Add(BuildStatus());
        root.Subcommands.Add(BuildWait());
        root.Subcommands.Add(BuildCancel());

        return root;
    }

    private static Command BuildStatus()
    {
        var command = new Command("status", "Query a task's state.");
        var providerArg = ProviderArgument();
        var taskId = new Argument<string>("task-id") { Description = "The task id." };
        var configPath = new Option<string?>("--config") { Description = "Path to config.json." };
        command.Arguments.Add(providerArg);
        command.Arguments.Add(taskId);
        command.Options.Add(configPath);

        command.SetAction(async (parse, ct) =>
        {
            try
            {
                var provider = ResolveProvider(parse.GetValue(providerArg)!);
                var config = LoadConfig(parse.GetValue(configPath));
                var result = await provider.GetTaskAsync(parse.GetValue(taskId)!, config, ct);
                return Output.Success(new OutputEnvelope
                {
                    Ok = true,
                    Provider = result.Provider,
                    Mode = "status",
                    TaskId = result.TaskId,
                    Status = result.Status,
                    VideoUrl = result.VideoUrl,
                    Seed = result.Seed,
                    Duration = result.Duration,
                    Resolution = result.Resolution,
                    Ratio = result.Ratio,
                    Data = Output.Json(result, VgcJsonContext.Default.TaskStatusInfo),
                });
            }
            catch (VgcException ex)
            {
                return Output.Failure(ex);
            }
        });

        return command;
    }

    private static Command BuildWait()
    {
        var command = new Command("wait", "Wait for a task to finish, then download the video.");
        var providerArg = ProviderArgument();
        var taskId = new Argument<string>("task-id") { Description = "The task id." };
        var name = new Option<string?>("--name", "-n") { Description = "Task name for the log file." };
        var output = new Option<string?>("--output", "-o") { Description = "Where to save the video." };
        var timeout = new Option<int?>("--timeout") { Description = "Seconds to wait." };
        var pollInterval = new Option<double?>("--poll-interval") { Description = "Seconds between polls." };
        var configPath = new Option<string?>("--config") { Description = "Path to config.json." };
        var logDir = new Option<string?>("--log-dir") { Description = "Directory for task logs." };

        command.Arguments.Add(providerArg);
        command.Arguments.Add(taskId);
        command.Options.Add(name);
        command.Options.Add(output);
        command.Options.Add(timeout);
        command.Options.Add(pollInterval);
        command.Options.Add(configPath);
        command.Options.Add(logDir);

        command.SetAction(async (parse, ct) =>
        {
            try
            {
                var provider = ResolveProvider(parse.GetValue(providerArg)!);
                var config = LoadConfig(parse.GetValue(configPath));
                var logDirResolved = ConfigLoader.ResolveLogDir(config, parse.GetValue(logDir));

                var id = parse.GetValue(taskId)!;
                var taskName = parse.GetValue(name);
                if (string.IsNullOrWhiteSpace(taskName))
                {
                    taskName = Logging.TaskLogger.DefaultName(provider.Name, "wait");
                }

                var result = await provider.WaitAndDownloadAsync(
                    id,
                    taskName,
                    parse.GetValue(output),
                    parse.GetValue(timeout) ?? config.Runtime.Timeout,
                    parse.GetValue(pollInterval) ?? config.Runtime.PollInterval,
                    config,
                    ct);

                var logPath = Logging.TaskLogger.Append(logDirResolved, taskName, new Logging.TaskLogEntry
                {
                    Timestamp = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:sszzz"),
                    Name = taskName,
                    Provider = provider.Name,
                    Mode = "wait",
                    TaskId = result.TaskId,
                    Status = result.Status,
                    VideoUrl = result.VideoUrl,
                    SavedTo = result.SavedTo,
                    Seed = result.Seed,
                    Resolution = result.Resolution,
                    Duration = result.Duration,
                    ElapsedSeconds = result.ElapsedSeconds,
                });

                return Output.Success(new OutputEnvelope
                {
                    Ok = true,
                    Provider = result.Provider,
                    Mode = "wait",
                    Name = taskName,
                    TaskId = result.TaskId,
                    Status = result.Status,
                    VideoUrl = result.VideoUrl,
                    SavedTo = result.SavedTo,
                    Seed = result.Seed,
                    Resolution = result.Resolution,
                    Duration = result.Duration,
                    ElapsedSeconds = result.ElapsedSeconds,
                    LogPath = logPath,
                });
            }
            catch (VgcException ex)
            {
                return Output.Failure(ex);
            }
        });

        return command;
    }

    private static Command BuildCancel()
    {
        var command = new Command("cancel", "Cancel a queued task.");
        var providerArg = ProviderArgument();
        var taskId = new Argument<string>("task-id") { Description = "The task id." };
        var configPath = new Option<string?>("--config") { Description = "Path to config.json." };
        command.Arguments.Add(providerArg);
        command.Arguments.Add(taskId);
        command.Options.Add(configPath);

        command.SetAction(async (parse, ct) =>
        {
            try
            {
                var provider = ResolveProvider(parse.GetValue(providerArg)!);
                var config = LoadConfig(parse.GetValue(configPath));
                var id = parse.GetValue(taskId)!;

                if (!provider.SupportsCancel)
                {
                    throw VgcException.Usage(
                        $"{provider.Name} has no cancel endpoint.",
                        $"A submitted {provider.Name} task runs to completion. Query it with 'vgc {provider.Name} status {id}'.");
                }

                await provider.CancelTaskAsync(id, config, ct);
                return Output.Success(new OutputEnvelope
                {
                    Ok = true,
                    Provider = provider.Name,
                    Mode = "cancel",
                    TaskId = id,
                    Status = "cancelled",
                });
            }
            catch (VgcException ex)
            {
                return Output.Failure(ex);
            }
        });

        return command;
    }

    private static Argument<string> ProviderArgument()
    {
        return new Argument<string>("provider")
        {
            Description = "The provider: seedance, happywan, or magi2.",
        };
    }

    private static IVideoProvider ResolveProvider(string name)
    {
        return name.ToLowerInvariant() switch
        {
            "seedance" => new SeedanceProvider(),
            "happywan" => new HappyWanProvider(),
            "magi2" => new Magi2Provider(),
            _ => throw VgcException.Usage(
                $"Unknown provider '{name}'.",
                "Available providers: seedance, happywan, magi2."),
        };
    }

    private static VgcConfig LoadConfig(string? path)
    {
        var config = ConfigLoader.Load(path, out _);
        ConfigLoader.ApplyEnvironmentOverrides(config);
        return config;
    }
}
