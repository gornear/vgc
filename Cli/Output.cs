using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Vgc.Core;
using Vgc.Json;

namespace Vgc.Cli;

/// <summary>
/// Writes command results to stdout as JSON and errors to stderr as JSON.
///
/// stdout carries only the result envelope, so an agent can pipe it straight
/// into a JSON parser. Progress and diagnostics go to stderr.
/// </summary>
public static class Output
{
    /// <summary>Print a success envelope and return the exit code.</summary>
    public static int Success(OutputEnvelope envelope)
    {
        Write(envelope);
        return ExitCode.Success;
    }

    /// <summary>Print a failure envelope to stderr and return its exit code.</summary>
    public static int Failure(
        VgcException ex,
        string? taskId = null,
        string? logPath = null,
        string? logError = null)
    {
        var envelope = new OutputEnvelope
        {
            Ok = false,
            TaskId = taskId ?? ex.TaskId,
            LogPath = logPath,
            LogError = logError,
            Error = new ErrorPayload
            {
                Code = ex.Code,
                Message = ex.Message,
                Hint = ex.Hint,
                ExitCode = ex.ExitCode,
            },
        };
        WriteError(envelope);
        return ex.ExitCode;
    }

    /// <summary>Print an unexpected failure as a generic error.</summary>
    public static int Unexpected(Exception ex)
    {
        var envelope = new OutputEnvelope
        {
            Ok = false,
            Error = new ErrorPayload
            {
                Code = "InternalError",
                Message = ex.Message,
                Hint = "This is a bug in vgc. Re-run with the same arguments to confirm, then report it.",
                ExitCode = ExitCode.General,
            },
        };
        WriteError(envelope);
        return ExitCode.General;
    }

    private static TextWriter _out = Console.Out;
    private static TextWriter _err = Console.Error;

    /// <summary>
    /// Redirect the output writers. Used by tests; production keeps the
    /// console streams.
    /// </summary>
    public static void Use(TextWriter outWriter, TextWriter errWriter)
    {
        _out = outWriter;
        _err = errWriter;
    }

    /// <summary>The current stdout writer, for System.CommandLine's own output.</summary>
    public static TextWriter OutWriter => _out;

    /// <summary>The current stderr writer, for System.CommandLine's own output.</summary>
    public static TextWriter ErrWriter => _err;

    private static void Write(OutputEnvelope envelope)
    {
        var json = JsonSerializer.Serialize(envelope, VgcJsonContext.Default.OutputEnvelope);
        _out.WriteLine(json);
    }

    private static void WriteError(OutputEnvelope envelope)
    {
        var json = JsonSerializer.Serialize(envelope, VgcJsonContext.Default.OutputEnvelope);
        _err.WriteLine(json);
    }

    /// <summary>
    /// Serialize a payload to a <see cref="JsonElement"/> through a
    /// source-generated type info, so the AOT build never needs a runtime type
    /// lookup and the JSON keeps native number and boolean types.
    /// </summary>
    public static JsonElement Json<T>(T value, JsonTypeInfo<T> typeInfo) =>
        JsonSerializer.SerializeToElement(value, typeInfo);

    /// <summary>Write a progress line to stderr, never stdout.</summary>
    public static void Progress(string message)
    {
        _err.WriteLine(message);
    }
}
