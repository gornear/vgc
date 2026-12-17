namespace Vgc.Core;

/// <summary>
/// The generation modes every provider exposes under a shared verb.
/// </summary>
public enum GenerationMode
{
    /// <summary>Text to video.</summary>
    T2v,

    /// <summary>Image to video: first frame, last frame, or both.</summary>
    I2v,

    /// <summary>Reference to video: images, videos, and audio.</summary>
    R2v,

    /// <summary>Edit a reference video with a text instruction.</summary>
    Edit,

    /// <summary>Extend a reference video with a text instruction.</summary>
    Extend,
}

public static class GenerationModeExtensions
{
    public static string ToCliName(this GenerationMode mode) => mode switch
    {
        GenerationMode.T2v => "t2v",
        GenerationMode.I2v => "i2v",
        GenerationMode.R2v => "r2v",
        GenerationMode.Edit => "edit",
        GenerationMode.Extend => "extend",
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    };
}

/// <summary>
/// One reference asset, in the exact order it appeared on the command line.
///
/// Order is load-bearing: the prompt refers to assets positionally
/// (<c>@image1</c>, <c>@video2</c>, <c>@audio1</c>), and the API carries no
/// numbering of its own. The first image in this list is <c>@image1</c>.
/// </summary>
public sealed class MediaRef
{
    public required MediaKind Kind { get; init; }

    /// <summary>
    /// The raw value the user supplied: a local path, an <c>asset://</c> id, an
    /// <c>oss://</c>/<c>tos://</c> reference, or a public URL.
    /// </summary>
    public required string Value { get; init; }

    /// <summary>
    /// Position within its own kind, 1-based. This is the number the prompt
    /// uses: the first image is 1, the first video is 1, and so on.
    /// </summary>
    public int Index { get; init; }
}

public enum MediaKind
{
    Image,
    Video,
    Audio,
}

/// <summary>
/// A provider-agnostic generation request. Each provider translates this into
/// its own wire format.
/// </summary>
public sealed record GenerateRequest
{
    public required GenerationMode Mode { get; init; }
    public required string Provider { get; init; }

    /// <summary>Task name used for the log file. Never empty.</summary>
    public required string Name { get; init; }

    public string Prompt { get; init; } = "";

    /// <summary>Reference images, in command-line order.</summary>
    public List<MediaRef> Images { get; init; } = [];

    /// <summary>Reference videos, in command-line order.</summary>
    public List<MediaRef> Videos { get; init; } = [];

    /// <summary>Reference audio, in command-line order.</summary>
    public List<MediaRef> Audios { get; init; } = [];

    /// <summary>First frame for i2v, or null.</summary>
    public string? FirstFrame { get; init; }

    /// <summary>Last frame for i2v, or null.</summary>
    public string? LastFrame { get; init; }

    public string? Model { get; init; }
    public string? Resolution { get; init; }
    public string? Ratio { get; init; }
    public int? Duration { get; init; }
    public int? Seed { get; init; }
    public bool? GenerateAudio { get; init; }
    public bool? Watermark { get; init; }
    public string? OutputFormat { get; init; }

    /// <summary>HappyWan dynamic range: sdr or hdr. hdr requires 4K.</summary>
    public string? DynamicRange { get; init; }

    /// <summary>Provider-specific task type: reference, edit, or extend.</summary>
    public string? TaskType { get; init; }

    /// <summary>Seedance draft mode: a cheap 480p preview pass.</summary>
    public bool Draft { get; init; }

    /// <summary>Seedance execution priority, 0-9.</summary>
    public int? Priority { get; init; }

    /// <summary>Seedance task expiry, in seconds.</summary>
    public int? ExpiresAfter { get; init; }

    /// <summary>magi2 prompt enhancement toggle.</summary>
    public bool? EnhancePrompt { get; init; }

    /// <summary>magi2 safety identifier.</summary>
    public string? SafetyIdentifier { get; init; }

    /// <summary>Where to write the downloaded video. Null means the config default.</summary>
    public string? OutputPath { get; init; }

    /// <summary>
    /// Replace an existing output file. False means refuse and report
    /// <c>OutputExists</c>.
    /// </summary>
    public bool Overwrite { get; init; } = true;

    /// <summary>Return the task id immediately instead of waiting.</summary>
    public bool NoWait { get; init; }

    public int TimeoutSeconds { get; init; } = 1800;
    public double PollIntervalSeconds { get; init; } = 10.0;

    /// <summary>
    /// Consecutive failed polls tolerated before the wait gives up. A
    /// successful poll resets the count.
    /// </summary>
    public int PollFailures { get; init; } = 5;
}

/// <summary>
/// The outcome of a generation, whether it finished or is still queued.
/// </summary>
public sealed class GenerateResult
{
    public required string Provider { get; init; }
    public required string Mode { get; init; }
    public required string Name { get; init; }
    public required string TaskId { get; init; }
    public required string Status { get; init; }

    public string? VideoUrl { get; init; }
    public string? SavedTo { get; init; }

    /// <summary>True when the download replaced an existing file.</summary>
    public bool? Overwritten { get; init; }

    /// <summary>The endpoint URL actually called, recorded verbatim in the log.</summary>
    public string? ApiUrl { get; init; }
    public int? Seed { get; init; }
    public int? Duration { get; init; }
    public string? Resolution { get; init; }
    public string? Ratio { get; init; }
    public double? ElapsedSeconds { get; init; }
    public string? LogPath { get; init; }
}
