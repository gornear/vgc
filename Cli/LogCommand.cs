using System.CommandLine;
using Vgc.Config;
using Vgc.Core;
using Vgc.Json;
using Vgc.Logging;

namespace Vgc.Cli;

/// <summary>
/// The <c>vgc log</c> command tree: list, show, find.
///
/// The log is how an agent recovers a task id it did not keep, which matters
/// most for Seedance draft mode: finishing a draft requires the draft task id.
/// </summary>
public static class LogCommand
{
    public static Command Build()
    {
        var root = new Command("log", "Query the task logs written by previous runs.");

        root.Subcommands.Add(BuildList());
        root.Subcommands.Add(BuildShow());
        root.Subcommands.Add(BuildFind());

        return root;
    }

    private static Command BuildList()
    {
        var command = new Command("list", "List every task log file, newest first.");
        var logDir = new Option<string?>("--log-dir") { Description = "Directory holding the logs." };
        var configPath = new Option<string?>("--config") { Description = "Path to config.json." };
        command.Options.Add(logDir);
        command.Options.Add(configPath);

        command.SetAction(parse =>
        {
            try
            {
                var config = ConfigLoader.Load(parse.GetValue(configPath), out _);
                var dir = ConfigLoader.ResolveLogDir(config, parse.GetValue(logDir));
                var files = TaskLogger.ListFiles(dir);

                var names = files
                    .Select(f => Path.GetFileNameWithoutExtension(f))
                    .ToList();

                return Output.Success(new OutputEnvelope
                {
                    Ok = true,
                    Mode = "log.list",
                    Data = Output.Json(
                        new LogListResult
                        {
                            LogDir = dir,
                            Count = names.Count,
                            Names = names,
                        },
                        VgcJsonContext.Default.LogListResult),
                });
            }
            catch (VgcException ex)
            {
                return Output.Failure(ex);
            }
        });

        return command;
    }

    private static Command BuildShow()
    {
        var command = new Command("show", "Print every entry of one task's log.");
        var name = new Option<string>("--name", "-n")
        {
            Description = "The task name used when it was submitted.",
            Required = true,
        };
        var logDir = new Option<string?>("--log-dir") { Description = "Directory holding the logs." };
        var configPath = new Option<string?>("--config") { Description = "Path to config.json." };
        command.Options.Add(name);
        command.Options.Add(logDir);
        command.Options.Add(configPath);

        command.SetAction(parse =>
        {
            try
            {
                var config = ConfigLoader.Load(parse.GetValue(configPath), out _);
                var dir = ConfigLoader.ResolveLogDir(config, parse.GetValue(logDir));
                var safe = TaskLogger.SanitizeName(parse.GetValue(name)!);
                var path = Path.Combine(dir, safe + ".json");

                if (!File.Exists(path))
                {
                    throw VgcException.Usage(
                        $"No log found for task '{safe}'.",
                        $"Run 'vgc log list' to see the available names. Looked in {dir}.");
                }

                var entries = TaskLogger.ReadAll(path);
                return Output.Success(new OutputEnvelope
                {
                    Ok = true,
                    Mode = "log.show",
                    Name = safe,
                    Data = Output.Json(TaskJournal.Merge(entries), VgcJsonContext.Default.ListTaskLogEntry),
                });
            }
            catch (VgcException ex)
            {
                return Output.Failure(ex);
            }
        });

        return command;
    }

    private static Command BuildFind()
    {
        var command = new Command("find", "Find log entries whose task id or prompt contains a string.");
        var query = new Argument<string>("query") { Description = "The text to search for." };
        var logDir = new Option<string?>("--log-dir") { Description = "Directory holding the logs." };
        var configPath = new Option<string?>("--config") { Description = "Path to config.json." };
        command.Arguments.Add(query);
        command.Options.Add(logDir);
        command.Options.Add(configPath);

        command.SetAction(parse =>
        {
            try
            {
                var config = ConfigLoader.Load(parse.GetValue(configPath), out _);
                var dir = ConfigLoader.ResolveLogDir(config, parse.GetValue(logDir));
                var needle = parse.GetValue(query)!;

                var matches = new List<TaskLogEntry>();
                foreach (var file in TaskLogger.ListFiles(dir))
                {
                    foreach (var entry in TaskLogger.ReadAll(file))
                    {
                        if (Contains(entry.TaskId, needle)
                            || Contains(entry.Prompt, needle)
                            || Contains(entry.Name, needle))
                        {
                            matches.Add(entry);
                        }
                    }
                }

                return Output.Success(new OutputEnvelope
                {
                    Ok = true,
                    Mode = "log.find",
                    Data = Output.Json(TaskJournal.Merge(matches), VgcJsonContext.Default.ListTaskLogEntry),
                });
            }
            catch (VgcException ex)
            {
                return Output.Failure(ex);
            }
        });

        return command;
    }

    private static bool Contains(string? value, string needle)
    {
        return value is not null
            && value.Contains(needle, StringComparison.OrdinalIgnoreCase);
    }
}
