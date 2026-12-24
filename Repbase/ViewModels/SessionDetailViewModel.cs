using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Repbase.Core.Helpers;
using Repbase.Core.Models;
using Repbase.Core.Services;
using Repbase.Helpers;

namespace Repbase.ViewModels;

public sealed record SessionDetailSetRow(
    string BadgeText,
    Color BadgeColor,
    string ValueText,
    bool IsCompleted,
    string EffortBadgeText,
    Color EffortBadgeColor,
    string? Note)
{
    public Color StatusColor => IsCompleted ? Color.FromArgb("#34D399") : Color.FromArgb("#76767F");
    public Brush StatusIconBrush => new SolidColorBrush(StatusColor);
    public string StatusText => IsCompleted ? "Zrobione" : "Nieukończone";
    public bool HasEffort => !string.IsNullOrEmpty(EffortBadgeText);
    public bool HasNote => !string.IsNullOrWhiteSpace(Note);
    public bool IsWarmup => BadgeText == "R";
    public string BadgeSemanticText => IsWarmup ? "Seria rozgrzewkowa" : $"Seria {BadgeText}";
}

public sealed record SessionDetailExerciseGroup(
    string Name,
    string MuscleGroupName,
    Color AccentColor,
    string? Notes,
    IReadOnlyList<SessionDetailSetRow> Sets)
{
    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);
    public Brush AccentBrush { get; } = new SolidColorBrush(AccentColor);
}

public partial class SessionDetailViewModel : ObservableObject, IQueryAttributable
{
    private readonly IDatabaseService _database;
    private readonly ProgressCalculator _calculator;
    private int _sessionId;
    private bool _isBusy;

    [ObservableProperty]
    public partial string Title { get; set; } = "Szczegóły treningu";

    [ObservableProperty]
    public partial string DateText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CompletedSetsText { get; set; } = "0";

    [ObservableProperty]
    public partial string VolumeText { get; set; } = "0 kg";

    [ObservableProperty]
    public partial string? SessionNotes { get; set; }

    public bool HasSessionNotes => !string.IsNullOrWhiteSpace(SessionNotes);

    public ObservableCollection<SessionDetailExerciseGroup> Groups { get; } = [];

    public SessionDetailViewModel(IDatabaseService database, ProgressCalculator calculator)
    {
        _database = database;
        _calculator = calculator;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("sessionId", out var raw) && int.TryParse(raw?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) && id > 0)
            _sessionId = id;
        else
            _sessionId = 0;
    }

    private void ResetState()
    {
        Title = "Szczegóły treningu";
        DateText = string.Empty;
        CompletedSetsText = "0";
        VolumeText = "0 kg";
        SessionNotes = null;
        OnPropertyChanged(nameof(HasSessionNotes));
        Groups.Clear();
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (_sessionId <= 0)
        {
            ResetState();
            return;
        }

        var session = await _database.GetSessionByIdAsync(_sessionId);
        if (session is null)
        {
            ResetState();
            return;
        }

        Title = session.PlanNameSnapshot;
        SessionNotes = session.Notes;
        OnPropertyChanged(nameof(HasSessionNotes));
        DateText = (session.FinishedAtUtc ?? session.StartedAtUtc)
            .ToLocalTime()
            .ToString("dd.MM.yyyy · HH:mm", CultureInfo.InvariantCulture);

        var sets = await _database.GetSessionSetsAsync(_sessionId);
        var exercises = await _database.GetExercisesAsync(includeArchived: true);
        var map = exercises.ToDictionary(e => e.Id);

        CompletedSetsText = sets.Count(s => s.IsCompleted).ToString(CultureInfo.InvariantCulture);
        VolumeText = $"{WeightParser.FormatKg(_calculator.CalculateWorkingVolume(sets))} kg";

        Groups.Clear();
        foreach (var group in sets.GroupBy(s => new { s.ExerciseOrder, s.ExerciseId }).OrderBy(g => g.Key.ExerciseOrder))
        {
            var exName = map.TryGetValue(group.Key.ExerciseId, out var ex) ? ex.Name : "Usunięte ćwiczenie";
            var groupLabel = ex is not null ? MuscleGroupLabels.GetPolishName(ex.MuscleGroup) : "—";
            var accent = ex is not null ? MuscleGroupUiHelper.GetAccentColor(ex.MuscleGroup) : Color.FromArgb("#9A9AA2");

            var rows = new List<SessionDetailSetRow>();
            var workingNum = 1;
            foreach (var set in group.OrderBy(s => s.SetOrder))
            {
                var badge = set.IsWarmup ? "R" : (workingNum++).ToString(CultureInfo.InvariantCulture);
                var badgeColor = set.IsWarmup ? Color.FromArgb("#F59E0B") : Color.FromArgb("#9A9AA2");
                var val = $"{WeightParser.FormatKg(set.WeightKg)} kg × {set.Reps}";
                var effortText = string.Empty;
                if (set.EffortMode.HasValue && set.EffortValue.HasValue)
                {
                    var num = set.EffortValue.Value.ToString("0.#", CultureInfo.GetCultureInfo("pl-PL"));
                    effortText = set.EffortMode.Value switch
                    {
                        EffortMode.Rpe => $"Trudność: {num}",
                        EffortMode.Rir => $"Zapas: {num}",
                        _ => string.Empty
                    };
                }
                var effortColor = set.EffortMode.HasValue && EffortHelper.IsHighIntensity(set.EffortMode.Value, set.EffortValue)
                    ? Color.FromArgb("#F59E0B")
                    : Color.FromArgb("#9A9AA2");
                rows.Add(new SessionDetailSetRow(badge, badgeColor, val, set.IsCompleted, effortText, effortColor, set.Note));
            }

            Groups.Add(new SessionDetailExerciseGroup(exName, groupLabel, accent, ex?.Notes, rows));
        }
    }

    [RelayCommand]
    private async Task DeleteSessionAsync()
    {
        if (_isBusy || _sessionId <= 0 || Shell.Current is null)
            return;

        _isBusy = true;
        try
        {
            var confirmed = await Shell.Current.DisplayAlertAsync(
                "Usuń trening",
                $"Usunąć trening „{Title}” z dnia {DateText}?",
                "Usuń",
                "Anuluj");

            if (!confirmed)
                return;

            await _database.DeleteSessionAsync(_sessionId);
            await Shell.Current.GoToAsync("..");
        }
        finally
        {
            _isBusy = false;
        }
    }
}
