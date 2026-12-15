using System.Text.Json;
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
    public static int Failure(VgcException ex)
    {
        var envelope = new OutputEnvelope
        {
            Ok = false,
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

    private static void Write(OutputEnvelope envelope)
    {
        var json = JsonSerializer.Serialize(envelope, VgcJsonContext.Default.OutputEnvelope);
        Console.Out.WriteLine(json);
    }

    private static void WriteError(OutputEnvelope envelope)
    {
        var json = JsonSerializer.Serialize(envelope, VgcJsonContext.Default.OutputEnvelope);
        Console.Error.WriteLine(json);
    }

    /// <summary>Write a progress line to stderr, never stdout.</summary>
    public static void Progress(string message)
    {
        Console.Error.WriteLine(message);
    }
}
