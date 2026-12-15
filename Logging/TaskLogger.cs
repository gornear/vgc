using System.Text.Json;
using Vgc.Core;
using Vgc.Json;

namespace Vgc.Logging;

/// <summary>
/// Appends task records to a per-task log file.
///
/// The file is named after the task, so <c>--name scene01_wide</c> writes
/// <c>logs/scene01_wide.json</c>. A name that is reused appends another entry,
/// which keeps a retry or a draft-to-video follow-up in one place.
/// </summary>
public static class TaskLogger
{
    /// <summary>
    /// Append one entry to the log for <paramref name="name"/> and return the
    /// file path.
    /// </summary>
    public static string Append(string logDir, string name, TaskLogEntry entry)
    {
        Directory.CreateDirectory(logDir);
        var safe = SanitizeName(name);
        var path = Path.Combine(logDir, safe + ".json");

        var entries = ReadAll(path);
        entries.Add(entry);

        var json = JsonSerializer.Serialize(entries, VgcJsonContext.Default.ListTaskLogEntry);
        File.WriteAllText(path, json + Environment.NewLine);
        return path;
    }

    /// <summary>Read every entry from one task's log file.</summary>
    public static List<TaskLogEntry> ReadAll(string path)
    {
        if (!File.Exists(path))
        {
            return [];
        }
        try
        {
            var text = File.ReadAllText(path);
            return JsonSerializer.Deserialize(text, VgcJsonContext.Default.ListTaskLogEntry) ?? [];
        }
        catch (JsonException)
        {
            // A corrupt log must not block a new run; start a fresh list.
            return [];
        }
    }

    /// <summary>List every log file in a directory, newest first.</summary>
    public static List<string> ListFiles(string logDir)
    {
        if (!Directory.Exists(logDir))
        {
            return [];
        }
        return [.. Directory.GetFiles(logDir, "*.json")
            .OrderByDescending(File.GetLastWriteTimeUtc)];
    }

    /// <summary>
    /// Strip characters that are illegal in a filename, so an agent-supplied
    /// name cannot escape the log directory or break the write.
    /// </summary>
    public static string SanitizeName(string name)
    {
        var trimmed = (name ?? "").Trim();
        if (trimmed.Length == 0)
        {
            return "unnamed";
        }

        var invalid = Path.GetInvalidFileNameChars();
        var chars = trimmed.Select(c => invalid.Contains(c) || c == '/' || c == '\\' ? '_' : c).ToArray();
        var result = new string(chars).Trim('.', ' ');

        if (result.Length == 0)
        {
            return "unnamed";
        }
        return result.Length > 120 ? result[..120] : result;
    }

    /// <summary>Build a default task name from the current time.</summary>
    public static string DefaultName(string provider, string mode)
    {
        return $"{provider}_{mode}_{DateTime.Now:yyyyMMdd_HHmmss}";
    }
}
