using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SetFlow.Core.Services;
using SetFlow.Services;

namespace SetFlow.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly IDatabaseService _database;
    private readonly BackupService _backupService;
    private bool _isLoading;

    [ObservableProperty]
    private int _defaultRestSeconds;

    [ObservableProperty]
    private bool _vibrationEnabled;

    [ObservableProperty]
    private bool _keepScreenOnEnabled;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private bool _hasStatusMessage;

    public string DefaultRestText => $"{DefaultRestSeconds} s";

    public SettingsViewModel(
        ISettingsService settings,
        IDatabaseService database,
        BackupService backupService)
    {
        _settings = settings;
        _database = database;
        _backupService = backupService;

        Load();
    }

    public void Load()
    {
        _isLoading = true;
        DefaultRestSeconds = _settings.DefaultRestSeconds;
        VibrationEnabled = _settings.VibrationEnabled;
        KeepScreenOnEnabled = _settings.KeepScreenOnEnabled;
        _isLoading = false;
    }

    partial void OnDefaultRestSecondsChanged(int value)
    {
        OnPropertyChanged(nameof(DefaultRestText));
        if (!_isLoading)
            _settings.DefaultRestSeconds = value;
    }

    partial void OnVibrationEnabledChanged(bool value)
    {
        if (!_isLoading)
            _settings.VibrationEnabled = value;
    }

    partial void OnKeepScreenOnEnabledChanged(bool value)
    {
        if (_isLoading)
            return;

        _settings.KeepScreenOnEnabled = value;
        if (!value)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    DeviceDisplay.Current.KeepScreenOn = false;
                }
                catch
                {
                    // Ignoruj na platformach bez wsparcia
                }
            });
        }
    }

    partial void OnStatusMessageChanged(string value)
    {
        HasStatusMessage = !string.IsNullOrWhiteSpace(value);
    }

    [RelayCommand]
    private void DecreaseRest() =>
        DefaultRestSeconds = Math.Max(0, DefaultRestSeconds - 15);

    [RelayCommand]
    private void IncreaseRest() =>
        DefaultRestSeconds = Math.Min(600, DefaultRestSeconds + 15);

    [RelayCommand]
    private async Task ExportJsonAsync()
    {
        try
        {
            var fileName = await _backupService.ExportJsonAsync();
            StatusMessage = $"Przygotowano kopię: {fileName}";
        }
        catch (Exception ex)
        {
            if (Shell.Current is not null)
                await Shell.Current.DisplayAlertAsync("Błąd eksportu", ex.Message, "OK");
        }
    }

    [RelayCommand]
    private async Task ImportJsonAsync()
    {
        if (Shell.Current is null)
            return;

        var activeSession = await _database.GetActiveSessionAsync();
        if (activeSession is not null)
        {
            await Shell.Current.DisplayAlertAsync(
                "Aktywny trening",
                "Zakończ lub porzuć bieżący trening przed importem kopii zapasowej.",
                "OK");
            return;
        }

        try
        {
            var envelope = await _backupService.PickAndParseJsonBackupAsync();
            if (envelope is null)
                return;

            var confirmed = await Shell.Current.DisplayAlertAsync(
                "Odtworzyć kopię zapasową?",
                $"Import nadpisze całą lokalną bazę danymi z pliku:\n• ćwiczenia: {envelope.Exercises.Count}\n• plany: {envelope.Plans.Count}\n• sesje: {envelope.Sessions.Count}\n• serie: {envelope.Sets.Count}",
                "Nadpisz bazę",
                "Anuluj");

            if (!confirmed)
                return;

            await _backupService.RestoreBackupAsync(envelope);
            StatusMessage = $"Odtworzono kopię ({envelope.Sessions.Count} sesji, {envelope.Exercises.Count} ćw.).";
            await Shell.Current.DisplayAlertAsync("Gotowe", "Kopia zapasowa została odtworzona.", "OK");
        }
        catch (InvalidDataException ex)
        {
            await Shell.Current.DisplayAlertAsync("Nieprawidłowy plik kopii", ex.Message, "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Błąd importu", ex.Message, "OK");
        }
    }

    [RelayCommand]
    private async Task ExportCsvAsync()
    {
        try
        {
            var fileName = await _backupService.ExportCsvAsync();
            StatusMessage = $"Przygotowano plik CSV: {fileName}";
        }
        catch (Exception ex)
        {
            if (Shell.Current is not null)
                await Shell.Current.DisplayAlertAsync("Błąd eksportu CSV", ex.Message, "OK");
        }
    }
}
