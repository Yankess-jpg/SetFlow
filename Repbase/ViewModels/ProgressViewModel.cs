using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Repbase.Core.Helpers;
using Repbase.Core.Models;
using Repbase.Core.Services;
using Repbase.Services;
using System.Globalization;

namespace Repbase.ViewModels;

public partial class ProgressViewModel : ObservableObject
{
    private readonly IDatabaseService _database;
    private readonly BodyMetricsCalculator _bodyCalculator;
    private readonly ActivityCalendarCalculator _activityCalculator;
    private readonly ISettingsService _settings;
    private bool _isLoading;

    [ObservableProperty] public partial string StrengthSummary { get; set; } = "Ładowanie…";
    [ObservableProperty] public partial string BodyMetricsSummary { get; set; } = "Ładowanie…";
    [ObservableProperty] public partial string ActivitySummary { get; set; } = "Ładowanie…";
    [ObservableProperty] public partial string HistorySummary { get; set; } = "Ładowanie…";

    public ProgressViewModel(
        IDatabaseService database,
        BodyMetricsCalculator bodyCalculator,
        ActivityCalendarCalculator activityCalculator,
        ISettingsService settings)
    {
        _database = database;
        _bodyCalculator = bodyCalculator;
        _activityCalculator = activityCalculator;
        _settings = settings;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (_isLoading)
            return;

        _isLoading = true;
        try
        {
            var exercises = await _database.GetExercisesAsync(includeArchived: true);
            var sessions = await _database.GetCompletedSessionsAsync();
            var sets = await _database.GetSetsForSessionsAsync(sessions.Select(s => s.Id).ToList());
            var measurements = await _database.GetBodyMeasurementsAsync();

            var trackedIds = sets.Where(s => s.IsCompleted && !s.IsWarmup).Select(s => s.ExerciseId).ToHashSet();
            var activeExerciseCount = exercises.Count(e => !e.IsArchived);
            StrengthSummary = trackedIds.Count > 0
                ? $"{PlanListItem.FormatCount(trackedIds.Count, "ćwiczenie", "ćwiczenia", "ćwiczeń")} z wynikami"
                : activeExerciseCount > 0
                    ? $"{PlanListItem.FormatCount(activeExerciseCount, "zapisane ćwiczenie", "zapisane ćwiczenia", "zapisanych ćwiczeń")} · brak wyników"
                    : "Brak zapisanych ćwiczeń";

            var weightStats = _bodyCalculator.CalculateStats(measurements, BodyMetricType.WeightKg, DateRangeFilter.All);
            if (weightStats.LatestValue.HasValue)
            {
                var valueText = $"Waga: {WeightParser.FormatKg(weightStats.LatestValue.Value)} kg";
                if (weightStats.DeltaFromPrevious.HasValue && Math.Abs(weightStats.DeltaFromPrevious.Value) >= 0.001)
                {
                    var d = weightStats.DeltaFromPrevious.Value;
                    var deltaWord = d > 0 ? "więcej" : "mniej";
                    BodyMetricsSummary = $"{valueText} · {WeightParser.FormatKg(Math.Abs(d))} kg {deltaWord} niż ostatnio";
                }
                else
                {
                    BodyMetricsSummary = valueText;
                }
            }
            else if (measurements.Count > 0)
            {
                BodyMetricsSummary = PlanListItem.FormatCount(measurements.Count, "zapisany pomiar", "zapisane pomiary", "zapisanych pomiarów");
            }
            else
            {
                BodyMetricsSummary = "Brak pomiarów";
            }

            var activity = _activityCalculator.Calculate(
                sessions,
                sets,
                _settings.WeeklyWorkoutGoal,
                DateTimeOffset.UtcNow,
                TimeZoneInfo.Local);

            ActivitySummary = activity.WorkoutsThisMonth == 0 && activity.CurrentDayStreak == 0
                ? "Brak treningów w tym miesiącu"
                : $"{PlanListItem.FormatCount(activity.WorkoutsThisMonth, "trening", "treningi", "treningów")} w miesiącu · {PlanListItem.FormatCount(activity.CurrentDayStreak, "dzień", "dni", "dni")} z rzędu";

            if (sessions.Count > 0)
            {
                var latestDate = (sessions[0].FinishedAtUtc ?? sessions[0].StartedAtUtc)
                    .ToLocalTime()
                    .ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
                HistorySummary = $"{PlanListItem.FormatCount(sessions.Count, "trening", "treningi", "treningów")} · ostatni {latestDate}";
            }
            else
            {
                HistorySummary = "Brak ukończonych treningów";
            }
        }
        finally
        {
            _isLoading = false;
        }
    }

    [RelayCommand]
    private Task OpenExerciseProgressAsync() =>
        Shell.Current is null ? Task.CompletedTask : Shell.Current.GoToAsync("exerciseprogress");

    [RelayCommand]
    private Task OpenBodyMetricsAsync() =>
        Shell.Current is null ? Task.CompletedTask : Shell.Current.GoToAsync("bodymetrics");

    [RelayCommand]
    private Task OpenActivityCalendarAsync() =>
        Shell.Current is null ? Task.CompletedTask : Shell.Current.GoToAsync("activitycalendar");

    [RelayCommand]
    private Task OpenWorkoutHistoryAsync() =>
        Shell.Current is null ? Task.CompletedTask : Shell.Current.GoToAsync("workouthistory");
}
