using System.Net;
using Vgc.Core;
using Vgc.Providers;
using Xunit;

namespace Vgc.Tests;

public sealed class DownloadTests
{
    [Fact]
    public async Task A_truncated_body_leaves_no_file_and_no_temp_file()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vgc-dl-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var dest = Path.Combine(dir, "out.mp4");
        try
        {
            var handler = new FakeHttpHandler(_ => throw new HttpRequestException("connection reset"));

            using var http = new HttpHelper(handler, maxRetries: 0);

            await Assert.ThrowsAsync<VgcException>(() =>
                http.DownloadToFileAsync("https://example.test/v.mp4", dest, overwrite: true, CancellationToken.None));

            Assert.False(File.Exists(dest));
            Assert.Empty(Directory.GetFiles(dir, "*.part"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task No_overwrite_refuses_an_existing_file()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vgc-dl-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var dest = Path.Combine(dir, "out.mp4");
        File.WriteAllText(dest, "original");
        try
        {
            var handler = FakeHttpHandler.RespondSequence(
                FakeHttpHandler.Json(HttpStatusCode.OK, "new"));

            using var http = new HttpHelper(handler, maxRetries: 0);

            var ex = await Assert.ThrowsAsync<VgcException>(() =>
                http.DownloadToFileAsync("https://example.test/v.mp4", dest, overwrite: false, CancellationToken.None));

            Assert.Equal("OutputExists", ex.Code);
            Assert.Equal(ExitCode.Api, ex.ExitCode);
            Assert.Equal("original", File.ReadAllText(dest));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task A_successful_download_replaces_the_file_and_reports_it()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vgc-dl-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var dest = Path.Combine(dir, "out.mp4");
        File.WriteAllText(dest, "original");
        try
        {
            var handler = FakeHttpHandler.RespondSequence(
                FakeHttpHandler.Json(HttpStatusCode.OK, "new"));

            using var http = new HttpHelper(handler, maxRetries: 0);

            var overwritten = await http.DownloadToFileAsync(
                "https://example.test/v.mp4", dest, overwrite: true, CancellationToken.None);

            Assert.True(overwritten);
            Assert.Equal("new", File.ReadAllText(dest));
            Assert.Empty(Directory.GetFiles(dir, "*.part"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
