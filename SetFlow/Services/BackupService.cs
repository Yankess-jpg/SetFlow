using System.Text;
using SetFlow.Core.Services;

namespace SetFlow.Services;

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
        var fileName = $"setflow-backup-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.json";
        var filePath = Path.Combine(FileSystem.CacheDirectory, fileName);

        await File.WriteAllTextAsync(filePath, json, Encoding.UTF8);

        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "Eksport kopii zapasowej SetFlow (JSON)",
            File = new ShareFile(filePath, "application/json")
        });

        return fileName;
    }

    public async Task<BackupEnvelope?> PickAndParseJsonBackupAsync()
    {
        var fileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
        {
            { DevicePlatform.Android, new[] { "application/json", "*/*" } },
            { DevicePlatform.iOS, new[] { "public.json", "public.plain-text" } },
            { DevicePlatform.MacCatalyst, new[] { "public.json" } },
            { DevicePlatform.WinUI, new[] { ".json" } }
        });

        var result = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Wybierz plik kopii SetFlow (.json)",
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
        var fileName = $"setflow-historia-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.csv";
        var filePath = Path.Combine(FileSystem.CacheDirectory, fileName);

        await File.WriteAllTextAsync(filePath, csv, Utf8Bom);

        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "Eksport historii SetFlow (CSV)",
            File = new ShareFile(filePath, "text/csv")
        });

        return fileName;
    }
}
