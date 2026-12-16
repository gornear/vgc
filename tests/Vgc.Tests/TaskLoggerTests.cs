using Vgc.Logging;
using Xunit;

namespace Vgc.Tests;

public sealed class TaskLoggerTests
{
    private static TaskLogEntry Entry(string name, string taskId) => new()
    {
        Timestamp = "2026-12-16T10:00:00+08:00",
        Name = name,
        Provider = "seedance",
        Mode = "t2v",
        TaskId = taskId,
        Status = "submitted",
        Event = "submitted",
    };

    [Fact]
    public void Concurrent_appends_keep_every_entry()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vgc-log-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            Parallel.For(0, 100, i => TaskLogger.Append(dir, "scene01", Entry("scene01", $"t-{i}")));

            var path = Path.Combine(dir, "scene01.json");
            var entries = TaskLogger.ReadAll(path);

            Assert.Equal(100, entries.Count);
            Assert.Equal(100, entries.Select(e => e.TaskId).Distinct().Count());
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void A_corrupt_log_is_quarantined_instead_of_being_discarded()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vgc-log-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "scene01.json");
            File.WriteAllText(path, "{ this is not json");

            TaskLogger.Append(dir, "scene01", Entry("scene01", "t-1"));

            var quarantined = Directory.GetFiles(dir, "scene01.corrupt-*.json");
            Assert.Single(quarantined);
            Assert.Contains("not json", File.ReadAllText(quarantined[0]));
            Assert.Single(TaskLogger.ReadAll(path));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Chinese_prompt_is_written_as_utf8_not_unicode_escapes()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vgc-log-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var entry = new TaskLogEntry
            {
                Timestamp = "2026-12-16T10:00:00+08:00",
                Name = "scene01",
                Provider = "happywan",
                Mode = "r2v",
                TaskId = "t-1",
                Status = "submitted",
                Prompt = "主体：中文提示词",
            };

            TaskLogger.Append(dir, "scene01", entry);

            var path = Path.Combine(dir, "scene01.json");
            var text = File.ReadAllText(path);
            Assert.Contains("主体：中文提示词", text);
            Assert.DoesNotContain("\\u4E2D", text);
            Assert.Single(TaskLogger.ReadAll(path));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void No_temp_or_lock_files_are_left_behind()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vgc-log-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            TaskLogger.Append(dir, "scene01", Entry("scene01", "t-1"));

            Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
            Assert.Empty(Directory.GetFiles(dir, "*.lock"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
