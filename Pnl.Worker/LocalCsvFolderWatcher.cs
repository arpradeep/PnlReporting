using System.Globalization;
using Pnl.Application;
using Pnl.Domain;

namespace Pnl.Worker;

public sealed class LocalCsvFolderWatcher(IServiceScopeFactory scopes, IConfiguration config, ILogger<LocalCsvFolderWatcher> logger) : BackgroundService
{
    private readonly string folder = config["FeedFiles:Folder"] ?? @"C:\Users\arpra\Downloads\message";
    private readonly string archive = config["FeedFiles:ArchiveFolder"] ?? @"C:\Users\arpra\Downloads\message\processed";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Directory.CreateDirectory(folder);
        Directory.CreateDirectory(archive);
        logger.LogInformation("Watching {Folder} for incoming CSV files; completed files move to {ArchiveFolder}", folder, archive);
        while (!stoppingToken.IsCancellationRequested)
        {
            foreach (var path in Directory.EnumerateFiles(folder, "*.csv", SearchOption.TopDirectoryOnly).OrderBy(File.GetCreationTimeUtc))
            {
                try
                {
                    logger.LogInformation("Processing CSV file {Path}", path);
                    await ProcessFile(path, stoppingToken);
                    var target = Path.Combine(archive, $"{Path.GetFileNameWithoutExtension(path)}-{DateTime.UtcNow:yyyyMMddHHmmssfff}.csv");
                    File.Move(path, target);
                    logger.LogInformation("Finished processing CSV file {Path}; moved to {ArchivePath}", path, target);
                }
                catch (IOException ex) { logger.LogWarning(ex, "CSV file {Path} is not ready or could not be moved; will retry", path); }
                catch (Exception ex) { logger.LogError(ex, "Could not process local CSV {Path}; it will be retried", path); }
            }
            await Task.Delay(TimeSpan.FromSeconds(config.GetValue("FeedFiles:PollSeconds", 5)), stoppingToken);
        }
    }

    private async Task ProcessFile(string path, CancellationToken ct)
    {
        var arrivalUtc = File.GetCreationTimeUtc(path);
        var businessDate = DateOnly.FromDateTime(arrivalUtc);
        var lineNumber = 0;
        var published = 0;
        using var reader = new StreamReader(path);
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (lineNumber == 1 && line.Contains("SourceSystem", StringComparison.OrdinalIgnoreCase)) continue;
            var columns = line.Split(',');
            if (columns.Length < 3 || !int.TryParse(columns[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var account) || !int.TryParse(columns[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var amount))
                throw new InvalidDataException($"Invalid CSV row {lineNumber}. Expected SourceSystem,AccountNumber,PnLAmount[,MessageDateTime].");

            var timestamp = arrivalUtc;
            if (columns.Length > 3 && !string.IsNullOrWhiteSpace(columns[3]) && DateTimeOffset.TryParse(columns[3].Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
                timestamp = parsed.UtcDateTime;
            using var scope = scopes.CreateScope();
            var publisher = scope.ServiceProvider.GetRequiredService<IFeedPublisher>();
            var rowBusinessDate = columns.Length > 3 && DateTimeOffset.TryParse(columns[3].Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dt) ? DateOnly.FromDateTime(dt.UtcDateTime) : businessDate;
            await publisher.PublishAsync(new ExcludedPnl { SourceSystem = columns[0].Trim(), AccountNumber = account, PnlAmount = amount, FeedType = FeedType.File, MessageId = $"folder-{Path.GetFileName(path)}-{lineNumber}", ReceivedDate = timestamp, BusinessDate = rowBusinessDate }, ct);
            published++;
        }
        logger.LogInformation("Published {RowCount} rows from {Path}", published, path);
    }
}
