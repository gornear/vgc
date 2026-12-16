using Vgc.Core;
using Vgc.Logging;
using Vgc.Providers;
using Xunit;

namespace Vgc.Tests;

public sealed class TaskJournalTests
{
    private static GenerateRequest Request(string name) => new()
    {
        Mode = GenerationMode.T2v,
        Provider = "seedance",
        Name = name,
        Prompt = "a cat surfing",
    };

    [Fact]
    public void A_submitted_record_survives_without_a_terminal_record()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vgc-journal-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var submission = new Submission
            {
                TaskId = "t-42",
                ApiUrl = "https://example.test/tasks",
                Provider = "seedance",
                Mode = "t2v",
                Name = "scene01",
            };

            TaskJournal.RecordSubmitted(dir, submission, Request("scene01"));

            var entries = TaskLogger.ReadAll(Path.Combine(dir, "scene01.json"));
            Assert.Single(entries);
            Assert.Equal("t-42", entries[0].TaskId);
            Assert.Equal("submitted", entries[0].Event);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Merge_collapses_a_submitted_and_terminal_pair_into_one_entry()
    {
        var submitted = new TaskLogEntry
        {
            Timestamp = "2026-12-16T10:00:00+08:00", Name = "scene01", Provider = "seedance",
            Mode = "t2v", TaskId = "t-42", Status = "submitted", Event = "submitted",
        };
        var terminal = new TaskLogEntry
        {
            Timestamp = "2026-12-16T10:05:00+08:00", Name = "scene01", Provider = "seedance",
            Mode = "t2v", TaskId = "t-42", Status = "succeeded", Event = "terminal",
            VideoUrl = "https://example.test/v.mp4",
        };

        var merged = TaskJournal.Merge([submitted, terminal]);

        Assert.Single(merged);
        Assert.Equal("succeeded", merged[0].Status);
        Assert.Equal("https://example.test/v.mp4", merged[0].VideoUrl);
    }

    [Fact]
    public void Merge_keeps_legacy_entries_without_an_event_field()
    {
        var legacy = new TaskLogEntry
        {
            Timestamp = "2026-12-16T10:00:00+08:00", Name = "scene01", Provider = "seedance",
            Mode = "t2v", TaskId = "t-1", Status = "succeeded",
        };

        var merged = TaskJournal.Merge([legacy]);

        Assert.Single(merged);
        Assert.Equal("succeeded", merged[0].Status);
    }
}
