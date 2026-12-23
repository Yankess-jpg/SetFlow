using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SetFlow.Core.Helpers;
using SetFlow.Core.Models;
using SetFlow.Core.Services;
using SetFlow.Helpers;

namespace SetFlow.ViewModels;

public sealed record SessionDetailSetRow(
    string BadgeText,
    Color BadgeColor,
    string ValueText,
    bool IsCompleted)
{
    public Color StatusColor => IsCompleted ? Color.FromArgb("#34D399") : Color.FromArgb("#76767F");
    public string StatusText => IsCompleted ? "OK" : "—";
}

public sealed record SessionDetailExerciseGroup(
    string Name,
    string MuscleGroupName,
    Color AccentColor,
    IReadOnlyList<SessionDetailSetRow> Sets);

public partial class SessionDetailViewModel : ObservableObject, IQueryAttributable
{
    private readonly IDatabaseService _database;
    private readonly ProgressCalculator _calculator;
    private int _sessionId;

    [ObservableProperty]
    private string _title = "Szczegóły sesji";

    [ObservableProperty]
    private string _dateText = string.Empty;

    [ObservableProperty]
    private string _completedSetsText = "0";

    [ObservableProperty]
    private string _volumeText = "0 kg";

    public ObservableCollection<SessionDetailExerciseGroup> Groups { get; } = [];

    public SessionDetailViewModel(IDatabaseService database, ProgressCalculator calculator)
    {
        _database = database;
        _calculator = calculator;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("sessionId", out var raw) && int.TryParse(raw?.ToString(), out var id))
            _sessionId = id;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (_sessionId <= 0)
            return;

        var session = await _database.GetSessionByIdAsync(_sessionId);
        if (session is null)
            return;

        Title = session.PlanNameSnapshot;
        DateText = (session.FinishedAtUtc ?? session.StartedAtUtc)
            .ToLocalTime()
            .ToString("dd.MM.yyyy · HH:mm");

        var sets = await _database.GetSessionSetsAsync(_sessionId);
        var exercises = await _database.GetExercisesAsync(includeArchived: true);
        var map = exercises.ToDictionary(e => e.Id);

        CompletedSetsText = sets.Count(s => s.IsCompleted).ToString();
        VolumeText = $"{WeightParser.FormatKg(_calculator.CalculateWorkingVolume(sets))} kg";

        Groups.Clear();
        foreach (var group in sets.GroupBy(s => new { s.ExerciseOrder, s.ExerciseId }).OrderBy(g => g.Key.ExerciseOrder))
        {
            var exName = map.TryGetValue(group.Key.ExerciseId, out var ex) ? ex.Name : "Usunięte ćwiczenie";
            var groupLabel = ex is not null ? MuscleGroupLabels.GetPolishName(ex.MuscleGroup) : "—";
            var accent = ex is not null ? MuscleGroupUiHelper.GetAccentColor(ex.MuscleGroup) : Color.FromArgb("#9A9AA2");

            var rows = new List<SessionDetailSetRow>();
            var setNum = 1;
            foreach (var set in group.OrderBy(s => s.SetOrder))
            {
                var badge = set.IsWarmup ? "R" : setNum.ToString();
                var badgeColor = set.IsWarmup ? Color.FromArgb("#F59E0B") : Color.FromArgb("#9A9AA2");
                var val = $"{WeightParser.FormatKg(set.WeightKg)} kg x {set.Reps}";
                rows.Add(new SessionDetailSetRow(badge, badgeColor, val, set.IsCompleted));
                setNum++;
            }

            Groups.Add(new SessionDetailExerciseGroup(exName, groupLabel, accent, rows));
        }
    }

    [RelayCommand]
    private async Task DeleteSessionAsync()
    {
        if (_sessionId <= 0 || Shell.Current is null)
            return;

        var confirmed = await Shell.Current.DisplayAlertAsync(
            "Usuń sesję",
            $"Usunąć trening „{Title}” z dnia {DateText}?",
            "Usuń",
            "Anuluj");

        if (!confirmed)
            return;

        await _database.DeleteSessionAsync(_sessionId);
        await Shell.Current.GoToAsync("..");
    }
}
