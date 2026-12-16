using System.CommandLine;
using Vgc.Config;
using Vgc.Core;
using Vgc.Json;
using Vgc.Logging;
using Vgc.Providers;
using Vgc.Providers.Magi2;

namespace Vgc.Cli;

/// <summary>
/// Registers one provider's command tree: the generation verbs, the task
/// management verbs, and the model table.
/// </summary>
public static class ProviderCommands
{
    public static Command Build(IVideoProvider provider)
    {
        var root = new Command(
            provider.Name,
            provider.Description
            + "\n\n"
            + "Run 'vgc " + provider.Name + " <verb> --help' for one verb's options and examples.\n"
            + "Every verb writes a task log to <log_dir>/<name>.json; always pass --name so the\n"
            + "task id can be recovered with 'vgc log show --name <name>'.");

        var options = GenerateCommand.BuildOptions();

        foreach (var mode in provider.SupportedModes)
        {
            root.Subcommands.Add(BuildGenerateCommand(provider, mode, options));
        }

        // Seedance-only verbs.
        if (provider is Providers.Seedance.SeedanceProvider seedance)
        {
            root.Subcommands.Add(BuildDraftToVideoCommand(seedance, options));
        }

        // magi2-only verbs.
        if (provider is Magi2Provider magi2)
        {
            root.Subcommands.Add(BuildUploadCommand(magi2, options));
            root.Subcommands.Add(BuildBalanceCommand(magi2, options));
        }

        root.Subcommands.Add(BuildStatusCommand(provider, options));
        root.Subcommands.Add(BuildWaitCommand(provider, options));
        if (provider.SupportsCancel)
        {
            root.Subcommands.Add(BuildCancelCommand(provider, options));
        }
        root.Subcommands.Add(BuildModelsCommand(provider));

        return root;
    }

    private static Command BuildGenerateCommand(
        IVideoProvider provider,
        GenerationMode mode,
        GenerateCommand.Options options)
    {
        var command = new Command(mode.ToCliName(), DescribeMode(provider, mode));
        GenerateCommand.AddOptions(command, options, mode, supportsOutputFormat: provider.Name != "magi2");

        // Provider-specific options, added only where they apply.
        var taskType = new Option<string?>("--task-type")
        {
            Description = "Reference task type: reference, edit, or extend. Only for reference generation.",
        };
        var draft = new Option<bool>("--draft")
        {
            Description = "Draft mode: a cheap 480p preview pass. Use 'draft-to-video' to finish it at 1080p.",
        };
        var priority = new Option<int?>("--priority")
        {
            Description = "Execution priority, 0-9. Higher runs sooner.",
        };
        var expiresAfter = new Option<int?>("--expires-after")
        {
            Description = "Task expiry in seconds (3600-259200).",
        };
        var enhancePrompt = new Option<bool>("--enhance-prompt")
        {
            Description = "Let the model enhance the prompt.",
        };
        var safetyId = new Option<string?>("--safety-id")
        {
            Description = "Content-safety identifier, 1-64 printable ASCII characters.",
        };

        if (provider.Name == "seedance")
        {
            // Draft applies to text, frame, and reference generation alike.
            command.Options.Add(draft);
            command.Options.Add(priority);
            command.Options.Add(expiresAfter);

            // The task type only means something when references are present,
            // and edit/extend already imply theirs.
            if (mode is GenerationMode.R2v)
            {
                command.Options.Add(taskType);
            }
        }
        if (provider.Name == "magi2")
        {
            command.Options.Add(enhancePrompt);
            command.Options.Add(safetyId);
        }

        command.SetAction(async (parse, ct) =>
        {
            try
            {
                var request = GenerateCommand.BuildRequest(parse, options, provider.Name, mode);

                if (provider.Name == "seedance")
                {
                    request = request with
                    {
                        // --task-type only exists on r2v; on edit and extend
                        // the verb already set it.
                        TaskType = parse.GetValue(taskType) ?? request.TaskType,
                        Draft = parse.GetValue(draft),
                        Priority = parse.GetValue(priority),
                        ExpiresAfter = parse.GetValue(expiresAfter),
                    };
                }
                if (provider.Name == "magi2")
                {
                    request = request with
                    {
                        EnhancePrompt = parse.GetValue(enhancePrompt) ? true : null,
                        SafetyIdentifier = parse.GetValue(safetyId),
                    };
                }

                return await GenerateCommand.ExecuteAsync(
                    provider,
                    request,
                    parse.GetValue(options.ConfigPath),
                    parse.GetValue(options.LogDir),
                    ct);
            }
            catch (VgcException ex)
            {
                return Output.Failure(ex);
            }
        });

        return command;
    }

    private static Command BuildDraftToVideoCommand(
        Providers.Seedance.SeedanceProvider provider,
        GenerateCommand.Options options)
    {
        var command = new Command(
            "draft-to-video",
            "Turn a draft task into a 1080p final video. Requires the draft task id.");

        var taskId = new Option<string>("--task-id")
        {
            Description = "The draft task id returned by a previous '--draft' run.",
            Required = true,
        };
        var name = new Option<string?>("--name", "-n")
        {
            Description = "Task name for the log file. STRONGLY RECOMMENDED.",
        };
        var output = new Option<string?>("--output", "-o")
        {
            Description = "Where to save the video.",
        };
        var noWait = new Option<bool>("--no-wait")
        {
            Description = "Return the task id immediately.",
        };
        var timeout = new Option<int?>("--timeout")
        {
            Description = "Seconds to wait. Defaults to the config value.",
        };
        var pollInterval = new Option<double?>("--poll-interval")
        {
            Description = "Seconds between polls. Defaults to the config value.",
        };
        var configPath = new Option<string?>("--config")
        {
            Description = "Path to config.json.",
        };
        var logDir = new Option<string?>("--log-dir")
        {
            Description = "Directory for task logs.",
        };

        command.Options.Add(taskId);
        command.Options.Add(name);
        command.Options.Add(output);
        command.Options.Add(noWait);
        command.Options.Add(timeout);
        command.Options.Add(pollInterval);
        command.Options.Add(configPath);
        command.Options.Add(logDir);

        command.SetAction(async (parse, ct) =>
        {
            var config = ConfigLoader.Load(parse.GetValue(configPath), out _);
            ConfigLoader.ApplyEnvironmentOverrides(config);
            var logDirResolved = ConfigLoader.ResolveLogDir(config, parse.GetValue(logDir));

            var draftId = parse.GetValue(taskId)!;
            var taskName = parse.GetValue(name);
            if (string.IsNullOrWhiteSpace(taskName))
            {
                taskName = TaskLogger.DefaultName("seedance", "draft-to-video");
            }

            try
            {
                var result = await provider.DraftToVideoAsync(
                    draftId,
                    taskName,
                    parse.GetValue(output),
                    parse.GetValue(noWait),
                    parse.GetValue(timeout) ?? config.Runtime.Timeout,
                    parse.GetValue(pollInterval) ?? config.Runtime.PollInterval,
                    config,
                    ct);

                var logPath = TaskLogger.Append(logDirResolved, taskName, new TaskLogEntry
                {
                    Timestamp = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:sszzz"),
                    Name = taskName,
                    Provider = "seedance",
                    Mode = "draft-to-video",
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
                    Provider = "seedance",
                    Mode = "draft-to-video",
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

    private static Command BuildUploadCommand(Magi2Provider provider, GenerateCommand.Options options)
    {
        var command = new Command(
            "upload",
            "Upload a local file to the magi2 asset store and print its asset:// reference.");

        var file = new Option<string>("--file", "-f")
        {
            Description = "The local file to upload.",
            Required = true,
        };
        var configPath = new Option<string?>("--config")
        {
            Description = "Path to config.json.",
        };

        command.Options.Add(file);
        command.Options.Add(configPath);

        command.SetAction(async (parse, ct) =>
        {
            var config = ConfigLoader.Load(parse.GetValue(configPath), out _);
            ConfigLoader.ApplyEnvironmentOverrides(config);
            try
            {
                var result = await provider.UploadFileAsync(parse.GetValue(file)!, config, ct);
                return Output.Success(new OutputEnvelope
                {
                    Ok = true,
                    Provider = "magi2",
                    Mode = "upload",
                    Data = Output.Json(result, VgcJsonContext.Default.AssetUploadResult),
                });
            }
            catch (VgcException ex)
            {
                return Output.Failure(ex);
            }
        });

        return command;
    }

    private static Command BuildBalanceCommand(Magi2Provider provider, GenerateCommand.Options options)
    {
        var command = new Command("balance", "Show the magi2 organization balance.");
        var configPath = new Option<string?>("--config")
        {
            Description = "Path to config.json.",
        };
        command.Options.Add(configPath);

        command.SetAction(async (parse, ct) =>
        {
            var config = ConfigLoader.Load(parse.GetValue(configPath), out _);
            ConfigLoader.ApplyEnvironmentOverrides(config);
            try
            {
                var result = await provider.GetBalanceAsync(config, ct);
                return Output.Success(new OutputEnvelope
                {
                    Ok = true,
                    Provider = "magi2",
                    Mode = "balance",
                    Data = Output.Json(result, VgcJsonContext.Default.BalanceInfo),
                });
            }
            catch (VgcException ex)
            {
                return Output.Failure(ex);
            }
        });

        return command;
    }

    private static Command BuildStatusCommand(IVideoProvider provider, GenerateCommand.Options options)
    {
        var command = new Command("status", "Query one task's current state.");
        var taskId = new Argument<string>("task-id") { Description = "The task id." };
        var configPath = new Option<string?>("--config") { Description = "Path to config.json." };

        command.Arguments.Add(taskId);
        command.Options.Add(configPath);

        command.SetAction(async (parse, ct) =>
        {
            var config = ConfigLoader.Load(parse.GetValue(configPath), out _);
            ConfigLoader.ApplyEnvironmentOverrides(config);
            try
            {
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

    private static Command BuildWaitCommand(IVideoProvider provider, GenerateCommand.Options options)
    {
        var command = new Command("wait", "Wait for a task to finish, then download the video.");
        var taskId = new Argument<string>("task-id") { Description = "The task id." };
        var name = new Option<string?>("--name", "-n") { Description = "Task name for the log file." };
        var output = new Option<string?>("--output", "-o") { Description = "Where to save the video." };
        var timeout = new Option<int?>("--timeout") { Description = "Seconds to wait." };
        var pollInterval = new Option<double?>("--poll-interval") { Description = "Seconds between polls." };
        var configPath = new Option<string?>("--config") { Description = "Path to config.json." };
        var logDir = new Option<string?>("--log-dir") { Description = "Directory for task logs." };

        command.Arguments.Add(taskId);
        command.Options.Add(name);
        command.Options.Add(output);
        command.Options.Add(timeout);
        command.Options.Add(pollInterval);
        command.Options.Add(configPath);
        command.Options.Add(logDir);

        command.SetAction(async (parse, ct) =>
        {
            var config = ConfigLoader.Load(parse.GetValue(configPath), out _);
            ConfigLoader.ApplyEnvironmentOverrides(config);
            var logDirResolved = ConfigLoader.ResolveLogDir(config, parse.GetValue(logDir));

            var id = parse.GetValue(taskId)!;
            var taskName = parse.GetValue(name);
            if (string.IsNullOrWhiteSpace(taskName))
            {
                taskName = TaskLogger.DefaultName(provider.Name, "wait");
            }

            try
            {
                var result = await provider.WaitAndDownloadAsync(
                    id,
                    taskName,
                    parse.GetValue(output),
                    parse.GetValue(timeout) ?? config.Runtime.Timeout,
                    parse.GetValue(pollInterval) ?? config.Runtime.PollInterval,
                    config,
                    ct);

                var logPath = TaskLogger.Append(logDirResolved, taskName, new TaskLogEntry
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

    private static Command BuildCancelCommand(IVideoProvider provider, GenerateCommand.Options options)
    {
        var command = new Command("cancel", "Cancel a queued task.");
        var taskId = new Argument<string>("task-id") { Description = "The task id." };
        var configPath = new Option<string?>("--config") { Description = "Path to config.json." };

        command.Arguments.Add(taskId);
        command.Options.Add(configPath);

        command.SetAction(async (parse, ct) =>
        {
            var config = ConfigLoader.Load(parse.GetValue(configPath), out _);
            ConfigLoader.ApplyEnvironmentOverrides(config);
            try
            {
                var id = parse.GetValue(taskId)!;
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

    private static Command BuildModelsCommand(IVideoProvider provider)
    {
        var command = new Command("models", "List the model capability table as JSON.");
        command.SetAction(_ =>
        {
            return Output.Success(new OutputEnvelope
            {
                Ok = true,
                Provider = provider.Name,
                Mode = "models",
                Data = Output.Json(provider.Models.ToList(), VgcJsonContext.Default.ListModelInfo),
            });
        });
        return command;
    }

    private static string DescribeMode(IVideoProvider provider, GenerationMode mode) => mode switch
    {
        GenerationMode.T2v => "Text to video." + Examples(provider, mode),
        GenerationMode.I2v => "Image to video: pass --first-frame, --last-frame, or both." + Examples(provider, mode),
        GenerationMode.R2v => "Reference to video: pass --image, --video, and --audio in prompt order." + Examples(provider, mode),
        GenerationMode.Edit => "Edit a reference video with a text instruction." + Examples(provider, mode),
        GenerationMode.Extend => "Extend a reference video with a text instruction." + Examples(provider, mode),
        _ => "",
    };

    /// <summary>
    /// Worked examples appended to a mode's description. An agent learns the
    /// interface from <c>--help</c>, so each verb shows a runnable command.
    /// </summary>
    private static string Examples(IVideoProvider provider, GenerationMode mode)
    {
        var p = provider.Name;
        return mode switch
        {
            GenerationMode.T2v =>
                $"\n\nExamples:\n"
                + $"  vgc {p} t2v -p \"a cat surfing a wave at sunset\" --name scene01_wide\n"
                + $"  vgc {p} t2v --prompt-file prompt.txt --name scene02 --duration 10\n"
                + $"  vgc {p} t2v -p \"...\" --name scene03 --no-wait   # return the task id at once",
            GenerationMode.I2v =>
                $"\n\nExamples:\n"
                + $"  vgc {p} i2v -p \"slow push in\" --first-frame start.png --name shot01\n"
                + $"  vgc {p} i2v -p \"morph\" --first-frame a.png --last-frame b.png --name shot02\n"
                + $"  vgc {p} i2v -p \"...\" --last-frame end.png --name shot03   # last frame only",
            GenerationMode.R2v =>
                $"\n\nExamples:\n"
                + $"  vgc {p} r2v -p \"@image1 is the hero, @image2 is the villain\" \\\n"
                + $"      -i hero.png -i villain.png --name scene01_duel\n"
                + $"  vgc {p} r2v -p \"@image1 speaks with @audio1's voice\" \\\n"
                + $"      -i hero.png --audio voice.wav --name scene02\n"
                + $"  vgc {p} r2v -p \"...\" --video asset://123 -i ref.png --name scene03",
            GenerationMode.Edit =>
                $"\n\nExamples:\n"
                + $"  vgc {p} edit -p \"change the sky to night\" --video asset://123 --name edit01\n"
                + $"  vgc {p} edit -p \"add rain\" --video https://example.com/clip.mp4 --name edit02",
            GenerationMode.Extend =>
                $"\n\nExamples:\n"
                + $"  vgc {p} extend -p \"the camera keeps moving forward\" --video asset://123 --name ext01\n"
                + $"  vgc {p} extend -p \"continue the scene\" --video https://example.com/clip.mp4 --name ext02",
            _ => "",
        };
    }
}
