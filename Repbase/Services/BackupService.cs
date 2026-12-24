using System.Text;
using Repbase.Core.Services;

namespace Repbase.Services;

public sealed class BackupService
{
    private static readonly UTF8Encoding Utf8Bom = new(encoderShouldEmitUTF8Identifier: true);

    private readonly IDatabaseService _database;

    public BackupService(IDatabaseService database)
    {
        _database = database;
    }

    public async Task<string> ExportJsonAsync()
    {
        var envelope = await _database.ExportBackupAsync(
            AppInfo.Current.VersionString,
            DateTimeOffset.UtcNow);

        var json = BackupSerializer.SerializeJson(envelope);
        var fileName = $"repbase-backup-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.json";
        var filePath = Path.Combine(FileSystem.CacheDirectory, fileName);

        await File.WriteAllTextAsync(filePath, json, Encoding.UTF8);
        CleanupStaleCacheFiles();

        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "Eksport kopii zapasowej Repbase (JSON)",
            File = new ShareFile(filePath, "application/json"),
            PresentationSourceBounds = GetPresentationBounds()
        });

        return fileName;
    }

    public async Task<BackupEnvelope?> PickAndParseJsonBackupAsync()
    {
        var fileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
        {
            { DevicePlatform.Android, new[] { "application/json", "*/*" } },
            { DevicePlatform.iOS, new[] { "public.json", "public.plain-text" } },
            { DevicePlatform.MacCatalyst, new[] { "public.json", "public.plain-text" } },
            { DevicePlatform.WinUI, new[] { ".json" } }
        });

        var result = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Wybierz plik kopii Repbase lub SetFlow (.json)",
            FileTypes = fileTypes
        });

        if (result is null)
            return null;

        await using var stream = await result.OpenReadAsync();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var json = await reader.ReadToEndAsync();

        return BackupSerializer.DeserializeAndValidateJson(json);
    }

    public async Task RestoreBackupAsync(BackupEnvelope envelope)
    {
        await _database.ReplaceAllDataAsync(envelope);
    }

    public async Task<string> ExportCsvAsync()
    {
        var envelope = await _database.ExportBackupAsync(
            AppInfo.Current.VersionString,
            DateTimeOffset.UtcNow);

        var csv = CsvExporter.BuildHistoryCsv(envelope.Sessions, envelope.Sets, envelope.Exercises);
        var fileName = $"repbase-historia-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.csv";
        var filePath = Path.Combine(FileSystem.CacheDirectory, fileName);

        await File.WriteAllTextAsync(filePath, csv, Utf8Bom);
        CleanupStaleCacheFiles();

        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "Eksport historii Repbase (CSV)",
            File = new ShareFile(filePath, "text/csv"),
            PresentationSourceBounds = GetPresentationBounds()
        });

        return fileName;
    }

    public async Task<string> ExportMeasurementsCsvAsync()
    {
        var measurements = await _database.GetBodyMeasurementsAsync();
        var csv = CsvExporter.BuildMeasurementsCsv(measurements);
        var fileName = $"repbase-pomiary-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.csv";
        var filePath = Path.Combine(FileSystem.CacheDirectory, fileName);

        await File.WriteAllTextAsync(filePath, csv, Utf8Bom);
        CleanupStaleCacheFiles();

        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "Eksport pomiarów Repbase (CSV)",
            File = new ShareFile(filePath, "text/csv"),
            PresentationSourceBounds = GetPresentationBounds()
        });

        return fileName;
    }

    private static Rect GetPresentationBounds()
    {
        var page = Application.Current?.Windows.FirstOrDefault()?.Page;
        if (page is not null && page.Width > 0 && page.Height > 0)
            return new Rect(page.Width / 2.0, page.Height / 2.0, 1, 1);

        return new Rect(0, 0, 1, 1);
    }

    private static void CleanupStaleCacheFiles()
    {
        try
        {
            var cutoff = DateTime.UtcNow.AddHours(-1);
            foreach (var file in Directory.EnumerateFiles(FileSystem.CacheDirectory, "repbase-*")
                         .Concat(Directory.EnumerateFiles(FileSystem.CacheDirectory, "setflow-*")))
            {
                var info = new FileInfo(file);
                if (info.LastWriteTimeUtc < cutoff)
                    info.Delete();
            }
        }
        catch
        {
            // Ignoruj błędy sprzątania pamięci podręcznej
        }
    }
}
