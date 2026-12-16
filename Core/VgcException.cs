namespace Vgc.Core;

/// <summary>
/// A failure that carries a stable machine-readable code, a human message, an
/// optional hint, and the process exit code the CLI should return.
/// </summary>
public sealed class VgcException : Exception
{
    public string Code { get; }
    public string? Hint { get; }
    public int ExitCode { get; }

    /// <summary>
    /// The endpoint URL involved, when the failure came from an API call. The
    /// log records it so a failed run still shows which endpoint was hit.
    /// </summary>
    public string? ApiUrl { get; init; }

    /// <summary>
    /// The HTTP status code, when the failure came from an HTTP response. Kept
    /// separate from <see cref="Code"/> because a provider's own error code
    /// (such as "Internal") hides whether the status was retryable.
    /// </summary>
    public int? HttpStatus { get; init; }

    /// <summary>
    /// The provider task id, when the failure happened after a task was
    /// created. The log records it so an interrupted run stays recoverable.
    /// </summary>
    public string? TaskId { get; init; }

    public VgcException(string code, string message, int exitCode, string? hint = null)
        : base(message)
    {
        Code = code;
        Hint = hint;
        ExitCode = exitCode;
    }

    public static VgcException Usage(string message, string? hint = null) =>
        new("UsageError", message, Core.ExitCode.Usage, hint);

    public static VgcException Config(string message, string? hint = null) =>
        new("ConfigError", message, Core.ExitCode.Config, hint);

    public static VgcException Api(string code, string message, string? hint = null) =>
        new(code, message, Core.ExitCode.Api, hint);

    public static VgcException Network(string message, string? hint = null) =>
        new("NetworkError", message, Core.ExitCode.Network, hint);

    public static VgcException Timeout(string message, string? hint = null) =>
        new("Timeout", message, Core.ExitCode.Timeout, hint);

    public static VgcException TaskFailed(string message, string? hint = null) =>
        new("TaskFailed", message, Core.ExitCode.TaskFailed, hint);
}
