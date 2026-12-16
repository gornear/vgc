using System.CommandLine;
using System.Text.Json;
using Vgc.Config;
using Vgc.Core;
using Vgc.Json;

namespace Vgc.Cli;

/// <summary>The payload of <c>vgc config show</c>.</summary>
public sealed class ConfigShowResult
{
    [System.Text.Json.Serialization.JsonPropertyName("path")]
    public required string Path { get; init; }

    [System.Text.Json.Serialization.JsonPropertyName("config")]
    public required VgcConfig Config { get; init; }
}

/// <summary>
/// The <c>vgc config</c> command tree: generate, show, get, set, path, validate.
/// </summary>
public static class ConfigCommand
{
    public static Command Build()
    {
        var root = new Command("config", "Read and write the vgc configuration.");

        root.Subcommands.Add(BuildGenerate());
        root.Subcommands.Add(BuildShow());
        root.Subcommands.Add(BuildGet());
        root.Subcommands.Add(BuildSet());
        root.Subcommands.Add(BuildPath());
        root.Subcommands.Add(BuildValidate());

        return root;
    }

    private static Command BuildGenerate()
    {
        var command = new Command("generate", "Write a default config.json.");
        var path = new Option<string?>("--path")
        {
            Description = "Where to write the file. Defaults to ~/.config/vgc/config.json.",
        };
        var force = new Option<bool>("--force")
        {
            Description = "Overwrite an existing file.",
        };
        command.Options.Add(path);
        command.Options.Add(force);

        command.SetAction(parse =>
        {
            try
            {
                var target = parse.GetValue(path) ?? ConfigLoader.ResolveConfigPath(null);
                ConfigLoader.WriteDefault(target, parse.GetValue(force));
                return Output.Success(new OutputEnvelope
                {
                    Ok = true,
                    Mode = "config.generate",
                    Data = Output.Json(
                        new ConfigPathResult { Path = Path.GetFullPath(target), Exists = File.Exists(target) },
                        VgcJsonContext.Default.ConfigPathResult),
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
        var command = new Command("show", "Print the effective configuration, with secrets masked.");
        var configPath = new Option<string?>("--config") { Description = "Path to config.json." };
        command.Options.Add(configPath);

        command.SetAction(parse =>
        {
            try
            {
                var config = ConfigLoader.Load(parse.GetValue(configPath), out var resolved);
                ConfigLoader.ApplyEnvironmentOverrides(config);

                var masked = Mask(config);

                return Output.Success(new OutputEnvelope
                {
                    Ok = true,
                    Mode = "config.show",
                    Data = Output.Json(new ConfigShowResult { Path = resolved, Config = masked }, VgcJsonContext.Default.ConfigShowResult),
                });
            }
            catch (VgcException ex)
            {
                return Output.Failure(ex);
            }
        });

        return command;
    }

    private static Command BuildGet()
    {
        var command = new Command(
            "get",
            "Read one configuration value by dotted key.\n"
            + "\n"
            + "Available keys:\n"
            + string.Join("\n", ConfigAccessor.FormatKnownKeys()));
        var key = new Argument<string>("key")
        {
            Description = "A dotted key from the list above.",
        };
        var configPath = new Option<string?>("--config") { Description = "Path to config.json." };
        command.Arguments.Add(key);
        command.Options.Add(configPath);

        command.SetAction(parse =>
        {
            try
            {
                var config = ConfigLoader.Load(parse.GetValue(configPath), out _);
                ConfigLoader.ApplyEnvironmentOverrides(config);
                var value = ConfigAccessor.Get(config, parse.GetValue(key)!);
                return Output.Success(new OutputEnvelope
                {
                    Ok = true,
                    Mode = "config.get",
                    Data = Output.Json(
                        new ConfigGetResult { Key = parse.GetValue(key)!, Value = value },
                        VgcJsonContext.Default.ConfigGetResult),
                });
            }
            catch (VgcException ex)
            {
                return Output.Failure(ex);
            }
        });

        return command;
    }

    private static Command BuildSet()
    {
        var command = new Command(
            "set",
            "Write one configuration value by dotted key.\n"
            + "\n"
            + "Available keys:\n"
            + string.Join("\n", ConfigAccessor.FormatKnownKeys()));
        var key = new Argument<string>("key") { Description = "A dotted key from the list above." };
        var value = new Argument<string>("value") { Description = "The new value." };
        var configPath = new Option<string?>("--config") { Description = "Path to config.json." };
        command.Arguments.Add(key);
        command.Arguments.Add(value);
        command.Options.Add(configPath);

        command.SetAction(parse =>
        {
            try
            {
                var path = ConfigLoader.ResolveConfigPath(parse.GetValue(configPath));
                var config = ConfigLoader.Load(parse.GetValue(configPath), out _);
                var keyValue = parse.GetValue(key)!;
                var newValue = parse.GetValue(value)!;
                ConfigAccessor.Set(config, keyValue, newValue);

                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                var json = JsonSerializer.Serialize(config, VgcJsonContext.Default.VgcConfig);
                File.WriteAllText(path, json + Environment.NewLine);

                return Output.Success(new OutputEnvelope
                {
                    Ok = true,
                    Mode = "config.set",
                    Data = Output.Json(
                        new ConfigSetResult { Path = path, Key = keyValue, Value = newValue },
                        VgcJsonContext.Default.ConfigSetResult),
                });
            }
            catch (VgcException ex)
            {
                return Output.Failure(ex);
            }
        });

        return command;
    }

    private static Command BuildPath()
    {
        var command = new Command("path", "Print the config file path in use.");
        var configPath = new Option<string?>("--config") { Description = "Path to config.json." };
        command.Options.Add(configPath);

        command.SetAction(parse =>
        {
            var resolved = ConfigLoader.ResolveConfigPath(parse.GetValue(configPath));
            return Output.Success(new OutputEnvelope
            {
                Ok = true,
                Mode = "config.path",
                Data = Output.Json(
                    new ConfigPathResult { Path = Path.GetFullPath(resolved), Exists = File.Exists(resolved) },
                    VgcJsonContext.Default.ConfigPathResult),
            });
        });

        return command;
    }

    private static Command BuildValidate()
    {
        var command = new Command(
            "validate",
            "Check that the config parses and that every provider is usable.\n"
            + "\n"
            + "valid is false when a provider is missing a key it needs, so a caller can\n"
            + "branch on it instead of reading the errors list. A provider that is not\n"
            + "configured is reported but does not make the whole config invalid.");
        var configPath = new Option<string?>("--config") { Description = "Path to config.json." };
        command.Options.Add(configPath);

        command.SetAction(parse =>
        {
            try
            {
                var config = ConfigLoader.Load(parse.GetValue(configPath), out var resolved);
                ConfigLoader.ApplyEnvironmentOverrides(config);

                var errors = new List<string>();
                var ready = new List<string>();

                if (string.IsNullOrWhiteSpace(config.Providers.Seedance.ApiKey))
                {
                    errors.Add("providers.seedance.api_key is empty");
                }
                else
                {
                    ready.Add("seedance");
                }

                if (string.IsNullOrWhiteSpace(config.Providers.HappyWan.ApiKey))
                {
                    errors.Add("providers.happywan.api_key is empty");
                }
                else
                {
                    var baseUrlError = ConfigAccessor.HappyWanBaseUrlError(config.Providers.HappyWan.BaseUrl);
                    if (baseUrlError is not null)
                    {
                        errors.Add(baseUrlError);
                    }
                    else
                    {
                        ready.Add("happywan");
                    }
                }

                if (string.IsNullOrWhiteSpace(config.Providers.Magi2.ApiKey))
                {
                    errors.Add("providers.magi2.api_key is empty");
                }
                else
                {
                    ready.Add("magi2");
                }

                return Output.Success(new OutputEnvelope
                {
                    Ok = true,
                    Mode = "config.validate",
                    Data = Output.Json(
                        new ConfigValidateResult
                        {
                            Path = resolved,
                            Exists = File.Exists(resolved),
                            // valid means at least one provider can be called, not
                            // merely that the file parses.
                            Valid = ready.Count > 0,
                            Ready = ready,
                            Errors = errors,
                        },
                        VgcJsonContext.Default.ConfigValidateResult),
                });
            }
            catch (VgcException ex)
            {
                return Output.Failure(ex);
            }
        });

        return command;
    }

    /// <summary>Replace every secret with a masked placeholder.</summary>
    private static VgcConfig Mask(VgcConfig config)
    {
        return new VgcConfig
        {
            OutputDir = config.OutputDir,
            LogDir = config.LogDir,
            Runtime = config.Runtime,
            Providers = new ProvidersConfig
            {
                Seedance = new SeedanceConfig
                {
                    ApiKey = MaskSecret(config.Providers.Seedance.ApiKey),
                    BaseUrl = config.Providers.Seedance.BaseUrl,
                    Defaults = config.Providers.Seedance.Defaults,
                },
                HappyWan = new HappyWanConfig
                {
                    ApiKey = MaskSecret(config.Providers.HappyWan.ApiKey),
                    BaseUrl = config.Providers.HappyWan.BaseUrl,
                    Defaults = config.Providers.HappyWan.Defaults,
                },
                Magi2 = new Magi2Config
                {
                    ApiKey = MaskSecret(config.Providers.Magi2.ApiKey),
                    BaseUrl = config.Providers.Magi2.BaseUrl,
                    Defaults = config.Providers.Magi2.Defaults,
                },
            },
        };
    }

    private static string MaskSecret(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "";
        }
        return value.Length <= 8 ? "****" : value[..4] + "****" + value[^4..];
    }
}
