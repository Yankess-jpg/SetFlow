using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Repbase.Core.Helpers;
using Repbase.Core.Services;
using Repbase.Helpers;

namespace Repbase.ViewModels;

public sealed record SessionHistoryItem(
    int Id,
    string Title,
    string DateText,
    string SummaryText,
    Color AccentColor)
{
    public Brush AccentBrush { get; } = new SolidColorBrush(AccentColor);
}

public partial class WorkoutHistoryViewModel : ObservableObject
{
    private readonly IDatabaseService _database;
    private readonly ProgressCalculator _calculator;
    private bool _isLoading;
    private bool _isBusy;

    public ObservableCollection<SessionHistoryItem> CompletedSessions { get; } = [];

    [ObservableProperty] public partial bool HasNoSessions { get; set; } = true;

    public WorkoutHistoryViewModel(IDatabaseService database, ProgressCalculator calculator)
    {
        _database = database;
        _calculator = calculator;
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
            var exerciseMap = exercises.ToDictionary(e => e.Id);
            var sessions = await _database.GetCompletedSessionsAsync();
            var allSets = await _database.GetSetsForSessionsAsync(sessions.Select(s => s.Id).ToList());
            var setsBySession = allSets
                .GroupBy(s => s.SessionId)
                .ToDictionary(g => g.Key, g => g.ToList());

            CompletedSessions.Clear();
            foreach (var session in sessions)
            {
                var sets = setsBySession.TryGetValue(session.Id, out var sessionSets) ? sessionSets : [];
                var completedSets = sets.Count(s => s.IsCompleted);
                var volume = _calculator.CalculateWorkingVolume(sets);

                var accent = Color.FromArgb("#9A9AA2");
                var firstSet = sets.OrderBy(s => s.ExerciseOrder).FirstOrDefault();
                if (firstSet is not null && exerciseMap.TryGetValue(firstSet.ExerciseId, out var ex))
                    accent = MuscleGroupUiHelper.GetAccentColor(ex.MuscleGroup);

                var localDate = (session.FinishedAtUtc ?? session.StartedAtUtc).ToLocalTime();
                var durationPart = string.Empty;
                if (session.FinishedAtUtc.HasValue && session.FinishedAtUtc.Value > session.StartedAtUtc)
                {
                    var minutes = Math.Max(1, (int)Math.Round((session.FinishedAtUtc.Value - session.StartedAtUtc).TotalMinutes));
                    durationPart = $"{minutes} min · ";
                }

                CompletedSessions.Add(new SessionHistoryItem(
                    session.Id,
                    session.PlanNameSnapshot,
                    localDate.ToString("dd.MM.yyyy · HH:mm", CultureInfo.InvariantCulture),
                    $"{durationPart}{PlanListItem.FormatCount(completedSets, "seria", "serie", "serii")} · {WeightParser.FormatKg(volume)} kg",
                    accent));
            }

            HasNoSessions = CompletedSessions.Count == 0;
        }
        finally
        {
            _isLoading = false;
        }
    }

    [RelayCommand]
    private Task GoToWorkoutAsync() =>
        Shell.Current is null ? Task.CompletedTask : Shell.Current.GoToAsync("//workout");

    [RelayCommand]
    private Task OpenSessionDetailAsync(SessionHistoryItem? item) =>
        item is null || Shell.Current is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync($"sessiondetail?sessionId={item.Id}");

    [RelayCommand]
    private async Task DeleteSessionAsync(SessionHistoryItem? item)
    {
        if (_isBusy || item is null || Shell.Current is null)
            return;

        _isBusy = true;
        try
        {
            var confirmed = await Shell.Current.DisplayAlertAsync(
                "Usuń trening",
                $"Usunąć trening „{item.Title}” z dnia {item.DateText}?",
                "Usuń",
                "Anuluj");

            if (!confirmed)
                return;

            await _database.DeleteSessionAsync(item.Id);
            await LoadAsync();
        }
        finally
        {
            _isBusy = false;
        }
    }
}
