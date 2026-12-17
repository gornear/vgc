using System.CommandLine;
using System.Reflection;
using Vgc.Core;
using Vgc.Json;
using Vgc.Providers.HappyWan;
using Vgc.Providers.Magi2;
using Vgc.Providers.Seedance;

namespace Vgc.Cli;

/// <summary>
/// Builds the command tree and runs it. Kept separate from <c>Program</c> so
/// tests can invoke the CLI in-process.
/// </summary>
public static class AppBuilder
{
    /// <summary>
    /// The product version, taken from the <c>&lt;Version&gt;</c> property in
    /// vgc.csproj. The informational version carries a <c>+git-sha</c> suffix
    /// that is stripped here so the CLI reports the plain semantic version.
    /// </summary>
    public static string Version
    {
        get
        {
            var informational = typeof(AppBuilder).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion;
            if (string.IsNullOrEmpty(informational))
            {
                return "unknown";
            }
            var plus = informational.IndexOf('+');
            return plus >= 0 ? informational[..plus] : informational;
        }
    }

    public static RootCommand BuildRootCommand()
    {
        var root = new RootCommand(
            $"vgc {Version} - a command-line video generator for agents.\n"
            + "\n"
            + "Built with C# on .NET 11, published as a Native AOT single binary.\n"
            + "\n"
            + "Providers: seedance (Volcengine Ark), happywan (Alibaba Bailian), magi2 (Sand AI).\n"
            + "Every provider exposes the same verbs: t2v, i2v, r2v, edit, extend, status, wait, cancel, models.\n"
            + "\n"
            + "LEARN THE TOOL: every command and subcommand accepts --help, and each one documents its\n"
            + "own options with examples. Start here, then drill down:\n"
            + "  vgc --help                     this overview\n"
            + "  vgc --version                  the version as JSON\n"
            + "  vgc <provider> --help          the verbs one provider supports\n"
            + "  vgc <provider> <verb> --help   options and examples for one verb\n"
            + "  vgc <provider> models          the model capability table as JSON\n"
            + "  vgc config --help              how to set keys, endpoints, and defaults\n"
            + "  vgc log --help                 how to recover a task id from a past run\n"
            + "\n"
            + "Output is JSON on stdout; errors are JSON on stderr. Exit codes:\n"
            + "  0 success, 1 general, 2 usage, 3 config, 4 api, 5 timeout, 6 task failed, 7 network.\n"
            + "\n"
            + "Reference assets are positional: the first --image is @image1 in the prompt, the second is @image2,\n"
            + "and the same holds for --video and --audio. Always pass --name so the task id can be recovered later.");

        // RootCommand ships a default --version option that prints the
        // assembly version as plain text, which breaks the JSON-on-stdout
        // contract. Drop it so our own --version below handles the flag.
        var defaultVersion = root.Options.OfType<VersionOption>().FirstOrDefault();
        if (defaultVersion is not null)
        {
            root.Options.Remove(defaultVersion);
        }

        var versionOption = new Option<bool>("--version")
        {
            Description = "Print the vgc version as JSON and exit.",
        };
        root.Options.Add(versionOption);

        root.SetAction(parse =>
        {
            if (parse.GetValue(versionOption))
            {
                return Output.Success(new OutputEnvelope
                {
                    Ok = true,
                    Data = Output.Json(
                        new VersionResult { Version = Version },
                        VgcJsonContext.Default.VersionResult),
                });
            }

            // No subcommand and no --version: keep the usage error the parser
            // used to produce, so `vgc` alone still exits 2 with JSON on stderr.
            return Output.Failure(VgcException.Usage(
                "Required command was not provided.",
                "Run 'vgc <command> --help' for the options this command accepts."));
        });

        root.Subcommands.Add(ConfigCommand.Build());
        root.Subcommands.Add(LogCommand.Build());
        root.Subcommands.Add(TaskCommand.Build());
        root.Subcommands.Add(ProviderCommands.Build(new SeedanceProvider()));
        root.Subcommands.Add(ProviderCommands.Build(new HappyWanProvider()));
        root.Subcommands.Add(ProviderCommands.Build(new Magi2Provider()));

        return root;
    }

    /// <summary>
    /// Parse first, then invoke. A parse failure is reported as a JSON usage
    /// error on stderr with exit code 2, instead of System.CommandLine's
    /// default text on stdout with exit code 1.
    /// </summary>
    public static async Task<int> RunAsync(string[] args)
    {
        var root = BuildRootCommand();

        // System.CommandLine treats a leading '@' as a response-file reference
        // by default. Prompts use '@image1' to reference assets positionally,
        // so response-file expansion is disabled.
        var configuration = new CommandLineConfiguration(root)
        {
            ResponseFileTokenReplacer = null,
            Output = Output.OutWriter,
            Error = Output.ErrWriter,
        };

        var parse = configuration.Parse(args);
        if (parse.Errors.Count > 0)
        {
            var message = string.Join("; ", parse.Errors.Select(e => e.Message));
            return Output.Failure(VgcException.Usage(
                message,
                "Run 'vgc <command> --help' for the options this command accepts."));
        }

        try
        {
            return await parse.InvokeAsync(CancellationToken.None);
        }
        catch (VgcException ex)
        {
            return Output.Failure(ex);
        }
        catch (OperationCanceledException)
        {
            return Output.Failure(new VgcException("Cancelled", "The operation was cancelled.", ExitCode.General));
        }
        catch (Exception ex)
        {
            return Output.Unexpected(ex);
        }
    }
}
