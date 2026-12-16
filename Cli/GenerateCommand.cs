using System.CommandLine;
using Vgc.Config;
using Vgc.Core;
using Vgc.Logging;
using Vgc.Providers;

namespace Vgc.Cli;

/// <summary>
/// Builds the shared option set and the shared execution path for every
/// generation subcommand.
///
/// All three providers expose the same verbs with the same option names, so an
/// agent learns the interface once. Provider-specific options are added by the
/// caller on top of this set.
/// </summary>
public static class GenerateCommand
{
    /// <summary>
    /// The options every generation subcommand shares. Returned as a bundle so
    /// the caller can read values back after parsing.
    /// </summary>
    public sealed class Options
    {
        public required Option<string> Prompt { get; init; }
        public required Option<string?> PromptFile { get; init; }
        public required Option<string[]> Image { get; init; }
        public required Option<string[]> Video { get; init; }
        public required Option<string[]> Audio { get; init; }
        public required Option<string?> FirstFrame { get; init; }
        public required Option<string?> LastFrame { get; init; }
        public required Option<string?> Name { get; init; }
        public required Option<string?> Model { get; init; }
        public required Option<string?> Resolution { get; init; }
        public required Option<string?> Ratio { get; init; }
        public required Option<int?> Duration { get; init; }
        public required Option<int?> Seed { get; init; }
        public required Option<bool> NoAudio { get; init; }
        public required Option<bool> Watermark { get; init; }
        public required Option<string?> OutputFormat { get; init; }
        public required Option<string?> Output { get; init; }
        public required Option<bool> NoOverwrite { get; init; }
        public required Option<bool> NoWait { get; init; }
        public required Option<int?> Timeout { get; init; }
        public required Option<double?> PollInterval { get; init; }
        public required Option<string?> ConfigPath { get; init; }
        public required Option<string?> LogDir { get; init; }
    }

    public static Options BuildOptions()
    {
        return new Options
        {
            Prompt = new Option<string>("--prompt", "-p")
            {
                Description = "The text prompt. Reference assets positionally: @image1, @video1, @audio1.",
            },
            PromptFile = new Option<string?>("--prompt-file")
            {
                Description = "Read the prompt from a UTF-8 file instead of --prompt. Mutually exclusive with --prompt. "
                    + "Use this for long prompts or prompts with many quotes, to avoid shell escaping and the OS "
                    + "command-line length limit (about 32K characters on Windows).",
            },
            Image = new Option<string[]>("--image", "-i")
            {
                Description = "A reference image: a local path, asset://<id>, or a public URL. Repeatable; order matters.",
                AllowMultipleArgumentsPerToken = false,
            },
            Video = new Option<string[]>("--video")
            {
                Description = "A reference video: asset://<id>, oss://, tos://, or a public URL. Repeatable; order matters.",
                AllowMultipleArgumentsPerToken = false,
            },
            Audio = new Option<string[]>("--audio")
            {
                Description = "A reference audio: a local path, asset://<id>, or a public URL. Repeatable; order matters.",
                AllowMultipleArgumentsPerToken = false,
            },
            FirstFrame = new Option<string?>("--first-frame")
            {
                Description = "The first frame for i2v: a local path, asset://<id>, or a public URL.",
            },
            LastFrame = new Option<string?>("--last-frame")
            {
                Description = "The last frame for i2v: a local path, asset://<id>, or a public URL.",
            },
            Name = new Option<string?>("--name", "-n")
            {
                Description = "Task name, used for the log file. STRONGLY RECOMMENDED: name it after the shot or scene "
                    + "so the task id can be recovered later. Defaults to <provider>_<mode>_<timestamp>.",
            },
            Model = new Option<string?>("--model", "-m")
            {
                Description = "The model key. Run 'models' for the table. Defaults to the config value.",
            },
            Resolution = new Option<string?>("--resolution", "-r")
            {
                Description = "Output resolution. Defaults to the config value.",
            },
            Ratio = new Option<string?>("--ratio")
            {
                Description = "Aspect ratio. Defaults to the config value.",
            },
            Duration = new Option<int?>("--duration", "-d")
            {
                Description = "Duration in seconds, or -1 to let the model decide. Defaults to the config value.",
            },
            Seed = new Option<int?>("--seed")
            {
                Description = "Random seed, or -1 for a random one. Defaults to -1.",
            },
            NoAudio = new Option<bool>("--no-audio")
            {
                Description = "Disable audio generation. Audio is on by default.",
            },
            Watermark = new Option<bool>("--watermark")
            {
                Description = "Add a watermark. Off by default.",
            },
            OutputFormat = new Option<string?>("--output-format")
            {
                Description = "Container format: mp4 or mov. Defaults to mp4.",
            },
            Output = new Option<string?>("--output", "-o")
            {
                Description = "Where to save the video. Defaults to <output_dir>/<name>.mp4.",
            },
            NoOverwrite = new Option<bool>("--no-overwrite")
            {
                Description = "Refuse to replace an existing output file instead of overwriting it.",
            },
            NoWait = new Option<bool>("--no-wait")
            {
                Description = "Return the task id immediately instead of waiting for the video.",
            },
            Timeout = new Option<int?>("--timeout")
            {
                Description = "Seconds to wait for the task. Defaults to the config value (1800).",
            },
            PollInterval = new Option<double?>("--poll-interval")
            {
                Description = "Seconds between status polls. Defaults to the config value (10).",
            },
            ConfigPath = new Option<string?>("--config")
            {
                Description = "Path to config.json. Defaults to $VGC_CONFIG or ~/.config/vgc/config.json.",
            },
            LogDir = new Option<string?>("--log-dir")
            {
                Description = "Directory for task logs. Defaults to the config value or <exe_dir>/logs.",
            },
        };
    }

    /// <summary>
    /// Add the options a given mode actually uses.
    ///
    /// Options are trimmed per mode so an agent reading <c>--help</c> sees only
    /// what applies. A frame option on <c>r2v</c>, or a reference option on
    /// <c>i2v</c>, would invite a request the API rejects.
    /// </summary>
    public static void AddOptions(Command command, Options options, GenerationMode mode, bool supportsOutputFormat = true)
    {
        // Always present.
        command.Options.Add(options.Prompt);
        command.Options.Add(options.PromptFile);
        command.Options.Add(options.Name);
        command.Options.Add(options.Model);
        command.Options.Add(options.Resolution);
        command.Options.Add(options.Ratio);
        command.Options.Add(options.Duration);
        command.Options.Add(options.Seed);
        command.Options.Add(options.NoAudio);
        command.Options.Add(options.Watermark);
        command.Options.Add(options.Output);
        command.Options.Add(options.NoOverwrite);
        command.Options.Add(options.NoWait);
        command.Options.Add(options.Timeout);
        command.Options.Add(options.PollInterval);
        command.Options.Add(options.ConfigPath);
        command.Options.Add(options.LogDir);

        // Reference media: r2v, edit, and extend take references. i2v takes
        // frames instead, and t2v takes neither.
        if (mode is GenerationMode.R2v or GenerationMode.Edit or GenerationMode.Extend)
        {
            command.Options.Add(options.Image);
            command.Options.Add(options.Video);
            command.Options.Add(options.Audio);
        }

        // Frames: i2v only.
        if (mode is GenerationMode.I2v)
        {
            command.Options.Add(options.FirstFrame);
            command.Options.Add(options.LastFrame);
        }

        // Container format: only providers that accept it.
        if (supportsOutputFormat)
        {
            command.Options.Add(options.OutputFormat);
        }
    }

    /// <summary>
    /// Read the parsed values into a <see cref="GenerateRequest"/>, assigning
    /// per-kind indices in command-line order.
    /// </summary>
    public static GenerateRequest BuildRequest(
        System.CommandLine.ParseResult parse,
        Options options,
        string provider,
        GenerationMode mode)
    {
        var name = parse.GetValue(options.Name);
        if (string.IsNullOrWhiteSpace(name))
        {
            name = TaskLogger.DefaultName(provider, mode.ToCliName());
        }

        var images = ToMedia(parse.GetValue(options.Image), MediaKind.Image);
        var videos = ToMedia(parse.GetValue(options.Video), MediaKind.Video);
        var audios = ToMedia(parse.GetValue(options.Audio), MediaKind.Audio);

        return new GenerateRequest
        {
            Provider = provider,
            Mode = mode,
            Name = name,
            Prompt = ResolvePrompt(parse, options),
            Images = images,
            Videos = videos,
            Audios = audios,
            FirstFrame = parse.GetValue(options.FirstFrame),
            LastFrame = parse.GetValue(options.LastFrame),
            Model = parse.GetValue(options.Model),
            Resolution = parse.GetValue(options.Resolution),
            Ratio = parse.GetValue(options.Ratio),
            // The edit and extend verbs imply their task type, so the caller
            // never has to repeat it. r2v leaves it null and lets --task-type
            // or the provider default decide.
            TaskType = mode switch
            {
                GenerationMode.Edit => "edit",
                GenerationMode.Extend => "extend",
                _ => null,
            },
            Duration = parse.GetValue(options.Duration),
            Seed = parse.GetValue(options.Seed),
            GenerateAudio = parse.GetValue(options.NoAudio) ? false : null,
            Watermark = parse.GetValue(options.Watermark) ? true : null,
            OutputFormat = parse.GetValue(options.OutputFormat),
            OutputPath = parse.GetValue(options.Output),
            Overwrite = !parse.GetValue(options.NoOverwrite),
            NoWait = parse.GetValue(options.NoWait),
            TimeoutSeconds = parse.GetValue(options.Timeout) ?? 1800,
            PollIntervalSeconds = parse.GetValue(options.PollInterval) ?? 10.0,
        };
    }

    /// <summary>
    /// Resolve the prompt from <c>--prompt</c> or <c>--prompt-file</c>.
    ///
    /// The two are mutually exclusive: passing both is a usage error rather
    /// than a silent precedence rule, so an agent cannot accidentally send the
    /// wrong text.
    /// </summary>
    private static string ResolvePrompt(System.CommandLine.ParseResult parse, Options options)
    {
        var inline = parse.GetValue(options.Prompt);
        var file = parse.GetValue(options.PromptFile);

        var hasInline = !string.IsNullOrEmpty(inline);
        var hasFile = !string.IsNullOrWhiteSpace(file);

        if (hasInline && hasFile)
        {
            throw VgcException.Usage(
                "--prompt and --prompt-file cannot be used together.",
                "Pass exactly one of them.");
        }

        if (!hasFile)
        {
            return inline ?? "";
        }

        var full = Path.GetFullPath(file!);
        if (!File.Exists(full))
        {
            throw VgcException.Usage(
                $"Prompt file not found: {full}",
                "Pass an existing UTF-8 text file.");
        }

        try
        {
            return File.ReadAllText(full);
        }
        catch (Exception ex)
        {
            throw VgcException.Usage($"Could not read prompt file '{full}': {ex.Message}");
        }
    }

    /// <summary>
    /// Assign 1-based indices within each kind, preserving command-line order.
    /// The index is the number the prompt uses: the first image is @image1.
    /// </summary>
    private static List<MediaRef> ToMedia(string[]? values, MediaKind kind)
    {
        var result = new List<MediaRef>();
        if (values is null)
        {
            return result;
        }
        var index = 1;
        foreach (var value in values)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }
            result.Add(new MediaRef { Kind = kind, Value = value, Index = index });
            index++;
        }
        return result;
    }

    /// <summary>
    /// Run a generation, write the log entry, and print the result envelope.
    /// </summary>
    public static async Task<int> ExecuteAsync(
        IVideoProvider provider,
        GenerateRequest request,
        string? configPath,
        string? logDirOverride,
        CancellationToken ct)
    {
        var config = ConfigLoader.Load(configPath, out _);
        ConfigLoader.ApplyEnvironmentOverrides(config);

        // Fall back to the runtime defaults when the flags are absent.
        request = request with
        {
            TimeoutSeconds = request.TimeoutSeconds > 0 ? request.TimeoutSeconds : config.Runtime.Timeout,
            PollIntervalSeconds = request.PollIntervalSeconds > 0 ? request.PollIntervalSeconds : config.Runtime.PollInterval,
            PollFailures = config.Runtime.PollFailures,
        };

        var logDir = ConfigLoader.ResolveLogDir(config, logDirOverride);

        try
        {
            var result = await provider.GenerateAsync(request, config, ct);
            string? logPath = null;
            string? logError = null;
            try
            {
                logPath = WriteLog(logDir, request, result, null);
            }
            catch (Exception ex)
            {
                // The video exists; only the record is missing. Report it
                // instead of failing a run that already succeeded.
                logError = ex.Message;
            }

            return Output.Success(new OutputEnvelope
            {
                Ok = true,
                Provider = result.Provider,
                Mode = result.Mode,
                Name = result.Name,
                TaskId = result.TaskId,
                Status = result.Status,
                VideoUrl = result.VideoUrl,
                SavedTo = result.SavedTo,
                Overwritten = result.Overwritten,
                Seed = result.Seed,
                Duration = result.Duration,
                Resolution = result.Resolution,
                Ratio = result.Ratio,
                ElapsedSeconds = result.ElapsedSeconds,
                LogPath = logPath,
                LogError = logError,
            });
        }
        catch (VgcException ex)
        {
            // A failed run is still worth a log entry: the task id may exist
            // even when the wait timed out, and the agent needs it.
            WriteLog(logDir, request, null, ex.Message, ex.ApiUrl ?? ProviderBaseUrl(config, request.Provider));
            return Output.Failure(ex);
        }
    }

    /// <summary>
    /// The configured endpoint for a provider, used to record which URL a
    /// failed run targeted.
    /// </summary>
    private static string? ProviderBaseUrl(VgcConfig config, string provider) => provider switch
    {
        "seedance" => config.Providers.Seedance.BaseUrl,
        "happywan" => config.Providers.HappyWan.BaseUrl,
        "magi2" => config.Providers.Magi2.BaseUrl,
        _ => null,
    };

    private static string WriteLog(
        string logDir,
        GenerateRequest request,
        GenerateResult? result,
        string? error,
        string? apiUrl = null)
    {
        var entry = new TaskLogEntry
        {
            Timestamp = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:sszzz"),
            Name = request.Name,
            Provider = request.Provider,
            Mode = request.Mode.ToCliName(),
            TaskId = result?.TaskId ?? "",
            Status = result?.Status ?? "failed",
            Prompt = request.Prompt,
            Model = request.Model,
            ApiUrl = result?.ApiUrl ?? apiUrl,
            Resolution = result?.Resolution ?? request.Resolution,
            Ratio = result?.Ratio ?? request.Ratio,
            Duration = result?.Duration ?? request.Duration,
            Seed = result?.Seed ?? request.Seed,
            VideoUrl = result?.VideoUrl,
            SavedTo = result?.SavedTo,
            Images = request.Images.Count > 0 ? request.Images.Select(m => m.Value).ToList() : null,
            Videos = request.Videos.Count > 0 ? request.Videos.Select(m => m.Value).ToList() : null,
            Audios = request.Audios.Count > 0 ? request.Audios.Select(m => m.Value).ToList() : null,
            FirstFrame = request.FirstFrame,
            LastFrame = request.LastFrame,
            ElapsedSeconds = result?.ElapsedSeconds,
            Error = error,
        };

        return TaskLogger.Append(logDir, request.Name, entry);
    }
}
