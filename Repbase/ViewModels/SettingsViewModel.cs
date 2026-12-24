using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Repbase.Core.Models;
using Repbase.Core.Services;
using Repbase.Services;

namespace Repbase.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly IDatabaseService _database;
    private readonly BackupService _backupService;
    private readonly IRestTimerService _restTimer;
    private readonly ILocalNotificationService _notifications;
    private bool _isLoading;
    private bool _isBusy;
    private bool _isCheckingPermission;

    [ObservableProperty]
    public partial int DefaultRestSeconds { get; set; }

    [ObservableProperty]
    public partial bool VibrationEnabled { get; set; }

    [ObservableProperty]
    public partial bool SoundEnabled { get; set; }

    [ObservableProperty]
    public partial bool BackgroundNotificationEnabled { get; set; }

    [ObservableProperty]
    public partial bool KeepScreenOnEnabled { get; set; }

    [ObservableProperty]
    public partial EffortMode EffortMode { get; set; }

    [ObservableProperty]
    public partial int WeeklyWorkoutGoal { get; set; } = 3;

    [ObservableProperty]
    public partial Color EffortOffBg { get; set; } = Color.FromArgb("#212124");

    [ObservableProperty]
    public partial Color EffortOffText { get; set; } = Color.FromArgb("#F2F2F3");

    [ObservableProperty]
    public partial Color EffortRpeBg { get; set; } = Colors.Transparent;

    [ObservableProperty]
    public partial Color EffortRpeText { get; set; } = Color.FromArgb("#9A9AA2");

    [ObservableProperty]
    public partial Color EffortRirBg { get; set; } = Colors.Transparent;

    [ObservableProperty]
    public partial Color EffortRirText { get; set; } = Color.FromArgb("#9A9AA2");

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasStatusMessage { get; set; }

    public string DefaultRestText => $"{DefaultRestSeconds} sek.";
    public string WeeklyGoalText => $"{WeeklyWorkoutGoal} na tydzień";

    public SettingsViewModel(
        ISettingsService settings,
        IDatabaseService database,
        BackupService backupService,
        IRestTimerService restTimer,
        ILocalNotificationService notifications)
    {
        _settings = settings;
        _database = database;
        _backupService = backupService;
        _restTimer = restTimer;
        _notifications = notifications;

        Load();
    }

    public void Load()
    {
        _isLoading = true;
        DefaultRestSeconds = _settings.DefaultRestSeconds;
        VibrationEnabled = _settings.VibrationEnabled;
        SoundEnabled = _settings.SoundEnabled;
        BackgroundNotificationEnabled = _settings.BackgroundNotificationEnabled;
        KeepScreenOnEnabled = _settings.KeepScreenOnEnabled;
        EffortMode = _settings.EffortMode;
        WeeklyWorkoutGoal = _settings.WeeklyWorkoutGoal;
        UpdateEffortTabStyles();
        _isLoading = false;
    }

    partial void OnEffortModeChanged(EffortMode value)
    {
        UpdateEffortTabStyles();
        if (!_isLoading)
            _settings.EffortMode = value;
    }

    partial void OnWeeklyWorkoutGoalChanged(int value)
    {
        OnPropertyChanged(nameof(WeeklyGoalText));
        if (!_isLoading)
            _settings.WeeklyWorkoutGoal = value;
    }

    private void UpdateEffortTabStyles()
    {
        var activeBg = Color.FromArgb("#212124");
        var activeText = Color.FromArgb("#F2F2F3");
        var inactiveBg = Colors.Transparent;
        var inactiveText = Color.FromArgb("#9A9AA2");

        EffortOffBg = EffortMode == EffortMode.Off ? activeBg : inactiveBg;
        EffortOffText = EffortMode == EffortMode.Off ? activeText : inactiveText;
        EffortRpeBg = EffortMode == EffortMode.Rpe ? activeBg : inactiveBg;
        EffortRpeText = EffortMode == EffortMode.Rpe ? activeText : inactiveText;
        EffortRirBg = EffortMode == EffortMode.Rir ? activeBg : inactiveBg;
        EffortRirText = EffortMode == EffortMode.Rir ? activeText : inactiveText;
    }

    [RelayCommand]
    private void SelectEffortOff() => EffortMode = EffortMode.Off;

    [RelayCommand]
    private void SelectEffortRpe() => EffortMode = EffortMode.Rpe;

    [RelayCommand]
    private void SelectEffortRir() => EffortMode = EffortMode.Rir;

    [RelayCommand]
    private void DecreaseWeeklyGoal() => WeeklyWorkoutGoal = Math.Max(1, WeeklyWorkoutGoal - 1);

    [RelayCommand]
    private void IncreaseWeeklyGoal() => WeeklyWorkoutGoal = Math.Min(14, WeeklyWorkoutGoal + 1);

    partial void OnDefaultRestSecondsChanged(int value)
    {
        OnPropertyChanged(nameof(DefaultRestText));
        if (!_isLoading)
            _settings.DefaultRestSeconds = value;
    }

    partial void OnVibrationEnabledChanged(bool value)
    {
        if (_isLoading)
            return;

        _settings.VibrationEnabled = value;
        _restTimer.RescheduleNotification();
    }

    partial void OnSoundEnabledChanged(bool value)
    {
        if (_isLoading)
            return;

        _settings.SoundEnabled = value;
        _restTimer.RescheduleNotification();
    }

    partial void OnBackgroundNotificationEnabledChanged(bool value)
    {
        if (_isLoading)
            return;

        _settings.BackgroundNotificationEnabled = value;
        if (value)
        {
            _ = EnsureNotificationPermissionAsync();
            return;
        }

        _restTimer.RescheduleNotification();
    }

    private async Task EnsureNotificationPermissionAsync()
    {
        if (_isCheckingPermission)
            return;

        _isCheckingPermission = true;
        try
        {
            var granted = await _notifications.RequestPermissionAsync();
            if (!BackgroundNotificationEnabled)
                return;

            if (!granted)
            {
                _isLoading = true;
                try
                {
                    BackgroundNotificationEnabled = false;
                    _settings.BackgroundNotificationEnabled = false;
                }
                finally
                {
                    _isLoading = false;
                }

                if (Shell.Current is not null)
                {
                    await Shell.Current.DisplayAlertAsync(
                        "Brak zgody na powiadomienia",
                        "Powiadomienia w tle wymagają zgody systemu. Możesz ją włączyć w ustawieniach urządzenia.",
                        "OK");
                }
            }

            _restTimer.RescheduleNotification();
        }
        catch
        {
            // Ignoruj błąd dialogu uprawnień na platformach bez wsparcia
        }
        finally
        {
            _isCheckingPermission = false;
        }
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
    private async Task DeleteUnusedExercisesAsync()
    {
        if (_isBusy || Shell.Current is null)
            return;

        _isBusy = true;
        try
        {
            var confirmed = await Shell.Current.DisplayAlertAsync(
                "Usuń nieużywane ćwiczenia",
                "Usunąć z bazy wszystkie ćwiczenia, które nie są używane w żadnym planie ani treningu?",
                "Usuń nieużywane",
                "Anuluj");

            if (!confirmed)
                return;

            var deleted = await _database.DeleteUnusedExercisesAsync();
            StatusMessage = deleted == 0
                ? "Nie było nieużywanych ćwiczeń do usunięcia."
                : $"Usunięto nieużywane ćwiczenia: {deleted}.";
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task ExportJsonAsync()
    {
        if (_isBusy)
            return;

        _isBusy = true;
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
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task ImportJsonAsync()
    {
        if (_isBusy || Shell.Current is null)
            return;

        _isBusy = true;
        try
        {
            var activeSession = await _database.GetActiveSessionAsync();
            if (activeSession is not null)
            {
                await Shell.Current.DisplayAlertAsync(
                    "Aktywny trening",
                    "Zakończ lub porzuć bieżący trening przed importem kopii zapasowej.",
                    "OK");
                return;
            }

            var envelope = await _backupService.PickAndParseJsonBackupAsync();
            if (envelope is null)
                return;

            var confirmed = await Shell.Current.DisplayAlertAsync(
                "Odtworzyć kopię zapasową?",
                $"Import nadpisze całą lokalną bazę danymi z pliku:\n• ćwiczenia: {envelope.Exercises.Count}\n• plany: {envelope.Plans.Count}\n• sesje: {envelope.Sessions.Count}\n• serie: {envelope.Sets.Count}\n• pomiary: {envelope.BodyMeasurements.Count}",
                "Nadpisz bazę",
                "Anuluj");

            if (!confirmed)
                return;

            await _backupService.RestoreBackupAsync(envelope);
            StatusMessage = $"Odtworzono kopię ({PlanListItem.FormatCount(envelope.Sessions.Count, "trening", "treningi", "treningów")}, {PlanListItem.FormatCount(envelope.Exercises.Count, "ćwiczenie", "ćwiczenia", "ćwiczeń")}).";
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
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task ExportCsvAsync()
    {
        if (_isBusy)
            return;

        _isBusy = true;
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
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task ExportMeasurementsCsvAsync()
    {
        if (_isBusy)
            return;

        _isBusy = true;
        try
        {
            var fileName = await _backupService.ExportMeasurementsCsvAsync();
            StatusMessage = $"Przygotowano plik pomiarów CSV: {fileName}";
        }
        catch (Exception ex)
        {
            if (Shell.Current is not null)
                await Shell.Current.DisplayAlertAsync("Błąd eksportu pomiarów", ex.Message, "OK");
        }
        finally
        {
            _isBusy = false;
        }
    }
}
