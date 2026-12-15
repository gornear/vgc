using Vgc.Core;

namespace Vgc.Providers;

/// <summary>
/// Shared helpers for turning a command-line media value into the reference
/// form a provider accepts.
///
/// A value is either a local path or a reference string. Reference strings are
/// passed through untouched: <c>asset://&lt;id&gt;</c>, <c>oss://</c>,
/// <c>tos://</c>, and <c>https://</c> all mean "already hosted, do not touch".
/// </summary>
public static class MediaResolver
{
    /// <summary>True when the value is a reference string rather than a local path.</summary>
    public static bool IsReference(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }
        var v = value.Trim();
        return v.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("asset://", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("oss://", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("tos://", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("data:", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>True when the value looks like a local file path.</summary>
    public static bool IsLocalPath(string value)
    {
        return !IsReference(value);
    }

    /// <summary>
    /// Read a local file, failing with a clear message when it is missing.
    /// </summary>
    public static byte[] ReadLocalFile(string path, MediaKind kind)
    {
        var full = Path.GetFullPath(path);
        if (!File.Exists(full))
        {
            throw VgcException.Usage(
                $"Local {KindName(kind)} file not found: {full}",
                "Pass an existing path, or a reference string such as asset://<id> or https://...");
        }
        try
        {
            return File.ReadAllBytes(full);
        }
        catch (Exception ex)
        {
            throw VgcException.Usage(
                $"Could not read local {KindName(kind)} file '{full}': {ex.Message}");
        }
    }

    /// <summary>Encode bytes as a data URL with the given MIME type.</summary>
    public static string ToDataUrl(byte[] data, string mime)
    {
        return $"data:{mime};base64,{Convert.ToBase64String(data)}";
    }

    /// <summary>Guess a MIME type from a file extension.</summary>
    public static string GuessMime(string path, MediaKind kind)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".bmp" => "image/bmp",
            ".gif" => "image/gif",
            ".tif" or ".tiff" => "image/tiff",
            ".heic" => "image/heic",
            ".heif" => "image/heif",
            ".mp4" => "video/mp4",
            ".mov" => "video/quicktime",
            ".wav" => "audio/wav",
            ".mp3" => "audio/mpeg",
            ".m4a" => "audio/mp4",
            ".flac" => "audio/flac",
            ".ogg" => "audio/ogg",
            _ => kind switch
            {
                MediaKind.Image => "image/jpeg",
                MediaKind.Video => "video/mp4",
                MediaKind.Audio => "audio/wav",
                _ => "application/octet-stream",
            },
        };
    }

    public static string KindName(MediaKind kind) => kind switch
    {
        MediaKind.Image => "image",
        MediaKind.Video => "video",
        MediaKind.Audio => "audio",
        _ => "media",
    };

    /// <summary>
    /// Assign 1-based indices within each kind, preserving command-line order.
    /// The index is what the prompt's <c>@image1</c> refers to.
    /// </summary>
    public static void AssignIndices(IEnumerable<MediaRef> media)
    {
        // MediaRef.Index is init-only, so indices are assigned at construction
        // time by the command layer. This method exists as the single place
        // that documents the rule.
    }
}
