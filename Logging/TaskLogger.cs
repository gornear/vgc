using System.Collections.Concurrent;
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
    private static readonly ConcurrentDictionary<string, object> PathLocks = new();

    /// <summary>
    /// Append one entry to the log for <paramref name="name"/> and return the
    /// file path.
    ///
    /// The write is serialized in-process by a per-path lock and across
    /// processes by an exclusive lock on a sibling <c>.lock</c> file, then
    /// committed with an atomic replace, so a crash cannot leave a half-written
    /// log and two writers cannot lose each other's entries.
    /// </summary>
    public static string Append(string logDir, string name, TaskLogEntry entry)
    {
        Directory.CreateDirectory(logDir);
        var safe = SanitizeName(name);
        var path = Path.Combine(logDir, safe + ".json");
        var gate = PathLocks.GetOrAdd(path, _ => new object());

        lock (gate)
        {
            using var fileLock = AcquireFileLock(path);
            var entries = ReadAll(path);
            entries.Add(entry);
            WriteAtomically(path, entries);
        }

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
            // A corrupt log must not block a new run, and it must not be
            // silently destroyed either: keep it for diagnosis and start fresh.
            Quarantine(path);
            return [];
        }
    }

    private static FileStream AcquireFileLock(string path)
    {
        var lockPath = path + ".lock";
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (true)
        {
            try
            {
                return new FileStream(
                    lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None,
                    bufferSize: 1, FileOptions.DeleteOnClose);
            }
            catch (IOException) when (DateTime.UtcNow < deadline)
            {
                Thread.Sleep(50);
            }
            catch (IOException)
            {
                throw new VgcException(
                    "LogLocked",
                    $"Could not lock the log file '{path}' within 5 seconds.",
                    Core.ExitCode.General,
                    "Another vgc process is writing the same task name. Use a different --name, or retry.");
            }
        }
    }

    private static void WriteAtomically(string path, List<TaskLogEntry> entries)
    {
        var json = JsonSerializer.Serialize(entries, VgcJsonContext.Default.ListTaskLogEntry);
        var temp = path + ".tmp";
        try
        {
            File.WriteAllText(temp, json + Environment.NewLine);
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    private static void Quarantine(string path)
    {
        try
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var target = Path.Combine(
                Path.GetDirectoryName(path)!,
                $"{Path.GetFileNameWithoutExtension(path)}.corrupt-{stamp}.json");
            File.Move(path, target, overwrite: true);
        }
        catch (IOException)
        {
            // If the file cannot be moved, leave it; the next write replaces it.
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
