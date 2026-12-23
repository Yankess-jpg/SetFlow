using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SetFlow.Controls;
using SetFlow.Core.Helpers;
using SetFlow.Core.Models;
using SetFlow.Core.Services;
using SetFlow.Helpers;

namespace SetFlow.ViewModels;

public sealed record SessionHistoryItem(
    int Id,
    string Title,
    string DateText,
    string SummaryText,
    Color AccentColor);

public partial class ProgressViewModel : ObservableObject
{
    private readonly IDatabaseService _database;
    private readonly ProgressCalculator _calculator;

    private List<WorkoutSessionEntity> _completedSessions = [];
    private Dictionary<int, ExerciseEntity> _exerciseMap = [];

    public LineChartDrawable ChartDrawable { get; } = new();
    public event EventHandler? ChartUpdated;

    public ObservableCollection<ExerciseEntity> Exercises { get; } = [];
    public ObservableCollection<SessionHistoryItem> CompletedSessions { get; } = [];

    [ObservableProperty]
    private ExerciseEntity? _selectedExercise;

    [ObservableProperty]
    private ProgressMetric _selectedMetric = ProgressMetric.EstimatedOneRepMax;

    [ObservableProperty]
    private string _metricLabel = "Epley 1RM";

    [ObservableProperty]
    private Color _metricAccentColor = Color.FromArgb("#34D399");

    [ObservableProperty]
    private bool _hasRecords;

    [ObservableProperty]
    private string _prMaxWeightText = "— kg";

    [ObservableProperty]
    private string _prMaxWeightSubText = "brak serii";

    [ObservableProperty]
    private string _prOneRmText = "— kg";

    [ObservableProperty]
    private string _prVolumeText = "— kg";

    [ObservableProperty]
    private string _chartHintText = "Wybierz ćwiczenie, aby zobaczyć trend.";

    [ObservableProperty]
    private bool _showChartHint = true;

    [ObservableProperty]
    private bool _hasNoSessions = true;

    [ObservableProperty]
    private Color _maxWeightTabBg = Color.FromArgb("#171719");

    [ObservableProperty]
    private Color _maxWeightTabText = Color.FromArgb("#9A9AA2");

    [ObservableProperty]
    private Color _oneRmTabBg = Color.FromArgb("#212124");

    [ObservableProperty]
    private Color _oneRmTabText = Color.FromArgb("#F2F2F3");

    [ObservableProperty]
    private Color _volumeTabBg = Color.FromArgb("#171719");

    [ObservableProperty]
    private Color _volumeTabText = Color.FromArgb("#9A9AA2");

    public ProgressViewModel(IDatabaseService database, ProgressCalculator calculator)
    {
        _database = database;
        _calculator = calculator;
    }

    partial void OnSelectedExerciseChanged(ExerciseEntity? value)
    {
        _ = RefreshChartAndRecordsAsync();
    }

    partial void OnSelectedMetricChanged(ProgressMetric value)
    {
        UpdateMetricTabStyles();
        _ = RefreshChartAndRecordsAsync();
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        var previousExerciseId = SelectedExercise?.Id;

        var allExercises = await _database.GetExercisesAsync(includeArchived: true);
        _exerciseMap = allExercises.ToDictionary(e => e.Id);

        Exercises.Clear();
        foreach (var ex in allExercises.Where(e => !e.IsArchived))
            Exercises.Add(ex);

        _completedSessions = await _database.GetCompletedSessionsAsync();

        var setsBySession = (await _database.GetSetsForSessionsAsync(_completedSessions.Select(s => s.Id).ToList()))
            .GroupBy(s => s.SessionId)
            .ToDictionary(g => g.Key, g => g.ToList());

        CompletedSessions.Clear();
        foreach (var session in _completedSessions)
        {
            var sets = setsBySession.TryGetValue(session.Id, out var sessionSets) ? sessionSets : [];
            var completedSets = sets.Count(s => s.IsCompleted);
            var volume = _calculator.CalculateWorkingVolume(sets);

            var accent = Color.FromArgb("#9A9AA2");
            var firstSet = sets.OrderBy(s => s.ExerciseOrder).FirstOrDefault();
            if (firstSet is not null && _exerciseMap.TryGetValue(firstSet.ExerciseId, out var ex))
                accent = MuscleGroupUiHelper.GetAccentColor(ex.MuscleGroup);

            var localDate = (session.FinishedAtUtc ?? session.StartedAtUtc).ToLocalTime();
            CompletedSessions.Add(new SessionHistoryItem(
                session.Id,
                session.PlanNameSnapshot,
                localDate.ToString("dd.MM.yyyy · HH:mm"),
                $"{completedSets} s. · {WeightParser.FormatKg(volume)} kg",
                accent));
        }

        HasNoSessions = CompletedSessions.Count == 0;

        if (previousExerciseId.HasValue)
            SelectedExercise = Exercises.FirstOrDefault(e => e.Id == previousExerciseId.Value) ?? Exercises.FirstOrDefault();
        else if (SelectedExercise is null && Exercises.Count > 0)
            SelectedExercise = Exercises[0];
        else
            await RefreshChartAndRecordsAsync();
    }

    [RelayCommand]
    private void SelectMaxWeight() => SelectedMetric = ProgressMetric.MaxWeight;

    [RelayCommand]
    private void SelectOneRm() => SelectedMetric = ProgressMetric.EstimatedOneRepMax;

    [RelayCommand]
    private void SelectVolume() => SelectedMetric = ProgressMetric.WorkingVolume;

    [RelayCommand]
    private Task OpenSessionDetailAsync(SessionHistoryItem? item) =>
        item is null ? Task.CompletedTask : Shell.Current.GoToAsync($"sessiondetail?sessionId={item.Id}");

    [RelayCommand]
    private async Task DeleteSessionAsync(SessionHistoryItem? item)
    {
        if (item is null || Shell.Current is null)
            return;

        var confirmed = await Shell.Current.DisplayAlertAsync(
            "Usuń sesję",
            $"Usunąć trening „{item.Title}” z dnia {item.DateText}?",
            "Usuń",
            "Anuluj");

        if (!confirmed)
            return;

        await _database.DeleteSessionAsync(item.Id);
        await LoadAsync();
    }

    private async Task RefreshChartAndRecordsAsync()
    {
        if (SelectedExercise is null)
        {
            HasRecords = false;
            PrMaxWeightText = "— kg";
            PrMaxWeightSubText = "brak ćwiczenia";
            PrOneRmText = "— kg";
            PrVolumeText = "— kg";
            ChartDrawable.Points = [];
            ChartHintText = "Wybierz ćwiczenie, aby zobaczyć trend.";
            ShowChartHint = true;
            ChartUpdated?.Invoke(this, EventArgs.Empty);
            return;
        }

        var sets = await _database.GetCompletedSetsForExerciseAsync(SelectedExercise.Id);
        var pr = _calculator.CalculatePersonalRecords(_completedSessions, sets);

        if (pr is null)
        {
            HasRecords = false;
            PrMaxWeightText = "— kg";
            PrMaxWeightSubText = "brak ukończonych serii";
            PrOneRmText = "— kg";
            PrVolumeText = "— kg";
        }
        else
        {
            HasRecords = true;
            PrMaxWeightText = $"{WeightParser.FormatKg(pr.MaxWeightKg)} kg";
            PrMaxWeightSubText = $"{pr.BestRepsAtMaxWeight} powt.";
            PrOneRmText = $"{WeightParser.FormatKg(pr.BestEstimatedOneRepMaxKg)} kg";
            PrVolumeText = $"{WeightParser.FormatKg(pr.BestSessionVolumeKg)} kg";
        }

        var points = _calculator.BuildProgressSeries(_completedSessions, sets, SelectedMetric);
        ChartDrawable.Points = points;
        ChartDrawable.LineColor = MetricAccentColor;
        ChartDrawable.UnitSuffix = "kg";

        if (points.Count == 0)
        {
            ChartHintText = "Brak ukończonych serii roboczych dla tego ćwiczenia.";
            ShowChartHint = true;
        }
        else if (points.Count == 1)
        {
            ChartHintText = "Zapisz jeszcze 1 sesję, aby zobaczyć linię trendu.";
            ShowChartHint = true;
        }
        else
        {
            ChartHintText = string.Empty;
            ShowChartHint = false;
        }

        ChartUpdated?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateMetricTabStyles()
    {
        var activeBg = Color.FromArgb("#212124");
        var activeText = Color.FromArgb("#F2F2F3");
        var inactiveBg = Color.FromArgb("#171719");
        var inactiveText = Color.FromArgb("#9A9AA2");

        MaxWeightTabBg = SelectedMetric == ProgressMetric.MaxWeight ? activeBg : inactiveBg;
        MaxWeightTabText = SelectedMetric == ProgressMetric.MaxWeight ? activeText : inactiveText;

        OneRmTabBg = SelectedMetric == ProgressMetric.EstimatedOneRepMax ? activeBg : inactiveBg;
        OneRmTabText = SelectedMetric == ProgressMetric.EstimatedOneRepMax ? activeText : inactiveText;

        VolumeTabBg = SelectedMetric == ProgressMetric.WorkingVolume ? activeBg : inactiveBg;
        VolumeTabText = SelectedMetric == ProgressMetric.WorkingVolume ? activeText : inactiveText;

        (MetricLabel, MetricAccentColor) = SelectedMetric switch
        {
            ProgressMetric.MaxWeight => ("Max ciężar", Color.FromArgb("#F59E0B")),
            ProgressMetric.WorkingVolume => ("Objętość", Color.FromArgb("#60A5FA")),
            _ => ("Epley 1RM", Color.FromArgb("#34D399"))
        };
    }
}
