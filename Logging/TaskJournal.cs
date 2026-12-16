using Vgc.Core;
using Vgc.Providers;

namespace Vgc.Logging;

/// <summary>
/// Records a task's life in two steps: the moment the task id is known, and
/// the moment the run ends.
///
/// The first record is what makes an interrupted run recoverable. Without it,
/// a process killed while waiting leaves no trace of the task it paid for.
/// </summary>
public static class TaskJournal
{
    public static string RecordSubmitted(string logDir, Submission submission, GenerateRequest request)
    {
        var entry = new TaskLogEntry
        {
            Timestamp = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:sszzz"),
            Name = request.Name,
            Provider = submission.Provider,
            Mode = submission.Mode,
            TaskId = submission.TaskId,
            Status = "submitted",
            Event = "submitted",
            Prompt = request.Prompt,
            Model = request.Model,
            ApiUrl = submission.ApiUrl,
            Resolution = request.Resolution,
            Ratio = request.Ratio,
            Duration = request.Duration,
            Seed = request.Seed,
            Images = request.Images.Count > 0 ? request.Images.Select(m => m.Value).ToList() : null,
            Videos = request.Videos.Count > 0 ? request.Videos.Select(m => m.Value).ToList() : null,
            Audios = request.Audios.Count > 0 ? request.Audios.Select(m => m.Value).ToList() : null,
            FirstFrame = request.FirstFrame,
            LastFrame = request.LastFrame,
        };

        return TaskLogger.Append(logDir, request.Name, entry);
    }

    public static string RecordTerminal(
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
            Event = "terminal",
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

    /// <summary>
    /// Collapse a task's records to one entry per task id, keeping the last
    /// record for each. Entries written before the <c>event</c> field existed
    /// are treated as terminal and pass through unchanged.
    /// </summary>
    public static List<TaskLogEntry> Merge(IEnumerable<TaskLogEntry> entries)
    {
        var byTask = new Dictionary<string, TaskLogEntry>();
        var order = new List<string>();
        foreach (var entry in entries)
        {
            var key = string.IsNullOrEmpty(entry.TaskId) ? $"{entry.Name}#{order.Count}" : entry.TaskId;
            if (!byTask.ContainsKey(key))
            {
                order.Add(key);
            }
            byTask[key] = entry;
        }
        return order.Select(k => byTask[k]).ToList();
    }
}
