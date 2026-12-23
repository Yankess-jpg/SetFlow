using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SetFlow.Controls;
using SetFlow.Core.Helpers;
using SetFlow.Core.Models;
using SetFlow.Core.Services;

namespace SetFlow.ViewModels;

public partial class ExerciseProgressViewModel : ObservableObject
{
    private readonly IDatabaseService _database;
    private readonly ProgressCalculator _calculator;

    private List<WorkoutSessionEntity> _completedSessions = [];
    private int _chartRequestVersion;
    private bool _isLoading;
    private bool _suppressExerciseChange;

    public LineChartDrawable ChartDrawable { get; } = new();
    public event EventHandler? ChartUpdated;

    public ObservableCollection<ExerciseEntity> Exercises { get; } = [];

    [ObservableProperty] private ExerciseEntity? _selectedExercise;
    [ObservableProperty] private ProgressMetric _selectedMetric = ProgressMetric.EstimatedOneRepMax;
    [ObservableProperty] private string _metricLabel = "Maks na 1 powtórzenie";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MetricAccentBrush))]
    private Color _metricAccentColor = Color.FromArgb("#34D399");
    public Brush MetricAccentBrush => new SolidColorBrush(MetricAccentColor);

    [ObservableProperty] private bool _hasExercises;
    [ObservableProperty] private bool _hasNoExercises = true;
    [ObservableProperty] private string _prMaxWeightText = "— kg";
    [ObservableProperty] private string _prMaxWeightSubText = "brak serii";
    [ObservableProperty] private string _prOneRmText = "— kg";
    [ObservableProperty] private string _prVolumeText = "— kg";
    [ObservableProperty] private string _chartHintText = "Nie masz jeszcze ćwiczeń.";
    [ObservableProperty] private bool _showChartHint = true;

    [ObservableProperty] private Color _maxWeightTabBg = Colors.Transparent;
    [ObservableProperty] private Color _maxWeightTabText = Color.FromArgb("#9A9AA2");
    [ObservableProperty] private Color _oneRmTabBg = Color.FromArgb("#212124");
    [ObservableProperty] private Color _oneRmTabText = Color.FromArgb("#F2F2F3");
    [ObservableProperty] private Color _volumeTabBg = Colors.Transparent;
    [ObservableProperty] private Color _volumeTabText = Color.FromArgb("#9A9AA2");

    public ExerciseProgressViewModel(IDatabaseService database, ProgressCalculator calculator)
    {
        _database = database;
        _calculator = calculator;
    }

    partial void OnSelectedExerciseChanged(ExerciseEntity? value)
    {
        if (!_suppressExerciseChange)
            _ = RefreshChartAndRecordsAsync();
    }

    partial void OnSelectedMetricChanged(ProgressMetric value)
    {
        UpdateMetricTabStyles();
        _ = RefreshChartAndRecordsAsync();
    }

    [RelayCommand] private void SelectMaxWeight() => SelectedMetric = ProgressMetric.MaxWeight;
    [RelayCommand] private void SelectOneRm() => SelectedMetric = ProgressMetric.EstimatedOneRepMax;
    [RelayCommand] private void SelectVolume() => SelectedMetric = ProgressMetric.WorkingVolume;

    [RelayCommand]
    private Task GoToPlansAsync() =>
        Shell.Current is null ? Task.CompletedTask : Shell.Current.GoToAsync("//plans");

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (_isLoading)
            return;

        _isLoading = true;
        try
        {
            var previousId = SelectedExercise?.Id;
            var allExercises = await _database.GetExercisesAsync(includeArchived: true);
            _completedSessions = await _database.GetCompletedSessionsAsync();
            var sets = await _database.GetSetsForSessionsAsync(_completedSessions.Select(s => s.Id).ToList());

            var idsWithHistory = sets
                .Where(s => s.IsCompleted)
                .Select(s => s.ExerciseId)
                .ToHashSet();

            var visible = allExercises
                .Where(e => !e.IsArchived || idsWithHistory.Contains(e.Id))
                .OrderBy(e => e.Name)
                .ToList();

            var existingIds = Exercises.Select(e => e.Id).ToList();
            var nextIds = visible.Select(e => e.Id).ToList();

            _suppressExerciseChange = true;
            try
            {
                if (!existingIds.SequenceEqual(nextIds))
                {
                    Exercises.Clear();
                    foreach (var ex in visible)
                        Exercises.Add(ex);
                }

                HasExercises = Exercises.Count > 0;
                HasNoExercises = !HasExercises;

                if (previousId.HasValue)
                    SelectedExercise = Exercises.FirstOrDefault(e => e.Id == previousId.Value) ?? Exercises.FirstOrDefault();
                else if (SelectedExercise is null && Exercises.Count > 0)
                    SelectedExercise = Exercises[0];
            }
            finally
            {
                _suppressExerciseChange = false;
            }

            await RefreshChartAndRecordsAsync();
        }
        finally
        {
            _isLoading = false;
        }
    }

    private async Task RefreshChartAndRecordsAsync()
    {
        var version = Interlocked.Increment(ref _chartRequestVersion);

        if (SelectedExercise is null)
        {
            PrMaxWeightText = "— kg";
            PrMaxWeightSubText = Exercises.Count == 0 ? "brak ćwiczeń" : "brak wybranego ćwiczenia";
            PrOneRmText = "— kg";
            PrVolumeText = "— kg";
            ChartDrawable.Points = [];
            ChartHintText = Exercises.Count == 0
                ? "Nie masz jeszcze ćwiczeń. Dodaj je w zakładce Plany albo w trakcie treningu."
                : "Wybierz ćwiczenie powyżej, aby zobaczyć wykres zmian.";
            ShowChartHint = true;
            ChartUpdated?.Invoke(this, EventArgs.Empty);
            return;
        }

        List<WorkoutSetEntity> sets;
        try
        {
            sets = await _database.GetCompletedSetsForExerciseAsync(SelectedExercise.Id);
        }
        catch
        {
            return;
        }

        if (version != Volatile.Read(ref _chartRequestVersion))
            return;

        var pr = _calculator.CalculatePersonalRecords(_completedSessions, sets);
        if (pr is null)
        {
            PrMaxWeightText = "— kg";
            PrMaxWeightSubText = "brak ukończonych serii";
            PrOneRmText = "— kg";
            PrVolumeText = "— kg";
        }
        else
        {
            PrMaxWeightText = $"{WeightParser.FormatKg(pr.MaxWeightKg)} kg";
            PrMaxWeightSubText = PlanListItem.FormatCount(pr.BestRepsAtMaxWeight, "powtórzenie", "powtórzenia", "powtórzeń");
            PrOneRmText = $"{WeightParser.FormatKg(pr.BestEstimatedOneRepMaxKg)} kg";
            PrVolumeText = $"{WeightParser.FormatKg(pr.BestSessionVolumeKg)} kg";
        }

        var points = _calculator.BuildProgressSeries(_completedSessions, sets, SelectedMetric);
        ChartDrawable.Points = points;
        ChartDrawable.LineColor = MetricAccentColor;
        ChartDrawable.UnitSuffix = "kg";
        ChartDrawable.DateFormat = "dd.MM";

        if (points.Count == 0)
        {
            ChartHintText = "Brak ukończonych serii roboczych dla tego ćwiczenia.";
            ShowChartHint = true;
        }
        else if (points.Count == 1)
        {
            ChartHintText = "Zapisz jeszcze 1 trening, aby zobaczyć linię trendu.";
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
        var inactiveBg = Colors.Transparent;
        var inactiveText = Color.FromArgb("#9A9AA2");

        MaxWeightTabBg = SelectedMetric == ProgressMetric.MaxWeight ? activeBg : inactiveBg;
        MaxWeightTabText = SelectedMetric == ProgressMetric.MaxWeight ? activeText : inactiveText;
        OneRmTabBg = SelectedMetric == ProgressMetric.EstimatedOneRepMax ? activeBg : inactiveBg;
        OneRmTabText = SelectedMetric == ProgressMetric.EstimatedOneRepMax ? activeText : inactiveText;
        VolumeTabBg = SelectedMetric == ProgressMetric.WorkingVolume ? activeBg : inactiveBg;
        VolumeTabText = SelectedMetric == ProgressMetric.WorkingVolume ? activeText : inactiveText;

        (MetricLabel, MetricAccentColor) = SelectedMetric switch
        {
            ProgressMetric.MaxWeight => ("Największy ciężar", Color.FromArgb("#F59E0B")),
            ProgressMetric.WorkingVolume => ("Łączny ciężar", Color.FromArgb("#60A5FA")),
            _ => ("Maks na 1 powtórzenie", Color.FromArgb("#34D399"))
        };
    }
}
