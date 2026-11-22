using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Hosting;
using PharmaCore.Api.Common.Logging;
using PharmaCore.Api.Common.Pagination;
using Microsoft.Extensions.FileProviders;

namespace PharmaCore.UnitTests;

public sealed class DailyFileLogReaderTests
{
    [Fact]
    public async Task Reader_filters_paginates_and_keeps_summary_for_the_selected_day()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"pharmacore-log-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var file = Path.Combine(directory, "pharmacore-2026-11-22.jsonl");
            await File.WriteAllLinesAsync(file, [
                JsonSerializer.Serialize(new { timestampUtc = "2026-11-22T10:00:00Z", level = "Error", category = "Database", eventId = 1, message = "فشل الاتصال", properties = new { Path = "/health" } }),
                JsonSerializer.Serialize(new { timestampUtc = "2026-11-22T10:01:00Z", level = "Information", category = "Request", eventId = 2, message = "تم الطلب", properties = new { Path = "/api/platform/status" } })
            ]);

            var reader = new DailyFileLogReader(
                Options.Create(new LoggingFileOptions { Directory = directory, TimeZoneId = "UTC" }),
                new TestHostEnvironment { ContentRootPath = directory });

            var result = await reader.QueryAsync(new DateOnly(2026, 11, 22), "Error", "health", new PageRequest(1, 25));

            Assert.Single(result.Page.Items);
            Assert.Equal("فشل الاتصال", result.Page.Items[0].Message);
            Assert.Equal(2, result.Summary.Total);
            Assert.Equal(1, result.Summary.Error);
            Assert.Equal(1, result.Summary.Information);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Reader_can_read_the_current_file_while_the_logger_keeps_it_open_for_append()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"pharmacore-log-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var file = Path.Combine(directory, "pharmacore-2026-11-22.jsonl");
            await File.WriteAllTextAsync(file, JsonSerializer.Serialize(new
            {
                timestampUtc = "2026-11-22T10:00:00Z",
                level = "Information",
                category = "Request",
                eventId = 1001,
                message = "تم الطلب",
                properties = new { Path = "/health" }
            }) + Environment.NewLine);

            await using var stream = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            await using var writer = new StreamWriter(stream);
            await writer.FlushAsync();

            var reader = new DailyFileLogReader(
                Options.Create(new LoggingFileOptions { Directory = directory, TimeZoneId = "UTC" }),
                new TestHostEnvironment { ContentRootPath = directory });

            var result = await reader.QueryAsync(new DateOnly(2026, 11, 22), null, null, new PageRequest(1, 25));
            var days = await reader.GetDaysAsync();

            Assert.Single(result.Page.Items);
            Assert.Single(days);
            Assert.Equal(1, days[0].EntryCount);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "PharmaCore.UnitTests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
