using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SetFlow.Core.Models;
using SetFlow.Core.Services;
using SetFlow.Helpers;
using SetFlow.Services;

namespace SetFlow.ViewModels;

public partial class PlanExerciseRowViewModel : ObservableObject
{
    public int ExerciseId { get; }
    public string Name { get; }
    public string MuscleGroupName { get; }
    public Color AccentColor { get; }
    public Brush AccentBrush { get; }

    [ObservableProperty]
    private int _defaultSets;

    [ObservableProperty]
    private int _restSeconds;

    [ObservableProperty]
    private bool _canMoveUp;

    [ObservableProperty]
    private bool _canMoveDown;

    public string SetsText => $"{DefaultSets}";
    public string RestText => $"{RestSeconds} sek.";

    public PlanExerciseRowViewModel(
        int exerciseId,
        string name,
        MuscleGroup muscleGroup,
        int defaultSets,
        int restSeconds)
    {
        ExerciseId = exerciseId;
        Name = name;
        MuscleGroupName = MuscleGroupLabels.GetPolishName(muscleGroup);
        AccentColor = MuscleGroupUiHelper.GetAccentColor(muscleGroup);
        AccentBrush = new SolidColorBrush(AccentColor);
        _defaultSets = Math.Max(1, defaultSets);
        _restSeconds = Math.Max(0, restSeconds);
    }

    partial void OnDefaultSetsChanged(int value) => OnPropertyChanged(nameof(SetsText));
    partial void OnRestSecondsChanged(int value) => OnPropertyChanged(nameof(RestText));
}

public partial class PlanEditorViewModel : ObservableObject, IQueryAttributable
{
    private readonly IDatabaseService _database;
    private readonly ISettingsService _settings;

    private int _planId;
    private DateTimeOffset _createdAtUtc;
    private bool _loaded;
    private bool _isBusy;

    [ObservableProperty]
    private string _pageTitle = "Nowy plan";

    [ObservableProperty]
    private string _planName = string.Empty;

    [ObservableProperty]
    private string _planNotes = string.Empty;

    [ObservableProperty]
    private string _exerciseNameInput = string.Empty;

    [ObservableProperty]
    private MuscleGroupOption? _selectedNewExerciseMuscleGroup;

    [ObservableProperty]
    private bool _hasExerciseSuggestions;

    [ObservableProperty]
    private bool _hasNoSelectedExercises = true;

    private List<ExerciseEntity> _allActiveExercises = [];
    public ObservableCollection<ExerciseEntity> ExerciseSuggestions { get; } = [];
    public IReadOnlyList<MuscleGroupOption> MuscleGroupOptions => MuscleGroupUiHelper.AllOptions;
    public ObservableCollection<PlanExerciseRowViewModel> SelectedExercises { get; } = [];

    public PlanEditorViewModel(IDatabaseService database, ISettingsService settings)
    {
        _database = database;
        _settings = settings;
        _selectedNewExerciseMuscleGroup = MuscleGroupOptions[0];
    }

    partial void OnExerciseNameInputChanged(string value) => RefreshExerciseSuggestions();

    private void RefreshExerciseSuggestions()
    {
        ExerciseSuggestions.Clear();
        var query = ExerciseNameInput.Trim();

        IEnumerable<ExerciseEntity> matches = string.IsNullOrEmpty(query)
            ? _allActiveExercises
            : _allActiveExercises.Where(e => e.Name.Contains(query, StringComparison.OrdinalIgnoreCase));

        foreach (var ex in matches.Take(6))
            ExerciseSuggestions.Add(ex);

        HasExerciseSuggestions = ExerciseSuggestions.Count > 0;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("planId", out var raw) && int.TryParse(raw?.ToString(), out var id) && id > 0)
        {
            _planId = id;
            PageTitle = "Edytuj plan";
        }
        else
        {
            _planId = 0;
            PageTitle = "Nowy plan";
        }

        _loaded = false;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        _allActiveExercises = await _database.GetExercisesAsync(includeArchived: false);
        RefreshExerciseSuggestions();

        if (_loaded)
            return;

        SelectedExercises.Clear();

        if (_planId > 0)
        {
            var plan = await _database.GetPlanByIdAsync(_planId);
            if (plan is not null)
            {
                PlanName = plan.Name;
                PlanNotes = plan.Notes ?? string.Empty;
                _createdAtUtc = plan.CreatedAtUtc;

                var allExercises = await _database.GetExercisesAsync(includeArchived: true);
                var map = allExercises.ToDictionary(e => e.Id);
                var items = await _database.GetPlanExercisesAsync(_planId);

                foreach (var item in items)
                {
                    if (!map.TryGetValue(item.ExerciseId, out var ex))
                        continue;

                    SelectedExercises.Add(new PlanExerciseRowViewModel(
                        ex.Id,
                        ex.Name,
                        ex.MuscleGroup,
                        item.DefaultSets,
                        item.RestSeconds));
                }
            }
        }

        UpdateOrderFlags();
        _loaded = true;
    }

    [RelayCommand]
    private void SelectExerciseSuggestion(ExerciseEntity? exercise)
    {
        if (exercise is null)
            return;

        ExerciseNameInput = exercise.Name;
        SelectedNewExerciseMuscleGroup = MuscleGroupUiHelper.GetOption(exercise.MuscleGroup);
    }

    [RelayCommand]
    private async Task AddExerciseAsync()
    {
        if (_isBusy)
            return;

        var trimmedName = ExerciseNameInput.Trim();
        if (string.IsNullOrEmpty(trimmedName))
        {
            if (Shell.Current is not null)
                await Shell.Current.DisplayAlertAsync("Brak nazwy", "Wpisz nazwę ćwiczenia lub wybierz podpowiedź.", "OK");
            return;
        }

        _isBusy = true;
        try
        {
            var group = SelectedNewExerciseMuscleGroup?.Value ?? MuscleGroup.Chest;
            var exercise = await _database.GetOrCreateExerciseAsync(trimmedName, group);

            if (_allActiveExercises.All(e => e.Id != exercise.Id))
            {
                _allActiveExercises.Add(exercise);
                _allActiveExercises = _allActiveExercises.OrderBy(e => e.Name).ToList();
            }

            if (SelectedExercises.Any(x => x.ExerciseId == exercise.Id))
            {
                if (Shell.Current is not null)
                    await Shell.Current.DisplayAlertAsync("Ćwiczenie w planie", "To ćwiczenie jest już na liście.", "OK");
                return;
            }

            SelectedExercises.Add(new PlanExerciseRowViewModel(
                exercise.Id,
                exercise.Name,
                exercise.MuscleGroup,
                defaultSets: 3,
                restSeconds: _settings.DefaultRestSeconds));

            ExerciseNameInput = string.Empty;
            RefreshExerciseSuggestions();
            UpdateOrderFlags();
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private void RemoveExercise(PlanExerciseRowViewModel? row)
    {
        if (row is null)
            return;

        SelectedExercises.Remove(row);
        UpdateOrderFlags();
    }

    [RelayCommand]
    private void MoveUp(PlanExerciseRowViewModel? row)
    {
        if (row is null)
            return;

        var index = SelectedExercises.IndexOf(row);
        if (index <= 0)
            return;

        SelectedExercises.Move(index, index - 1);
        UpdateOrderFlags();
    }

    [RelayCommand]
    private void MoveDown(PlanExerciseRowViewModel? row)
    {
        if (row is null)
            return;

        var index = SelectedExercises.IndexOf(row);
        if (index < 0 || index >= SelectedExercises.Count - 1)
            return;

        SelectedExercises.Move(index, index + 1);
        UpdateOrderFlags();
    }

    [RelayCommand]
    private void IncrementSets(PlanExerciseRowViewModel? row)
    {
        if (row is not null && row.DefaultSets < 20)
            row.DefaultSets++;
    }

    [RelayCommand]
    private void DecrementSets(PlanExerciseRowViewModel? row)
    {
        if (row is not null && row.DefaultSets > 1)
            row.DefaultSets--;
    }

    [RelayCommand]
    private void IncreaseRest(PlanExerciseRowViewModel? row)
    {
        if (row is not null && row.RestSeconds < 600)
            row.RestSeconds += 15;
    }

    [RelayCommand]
    private void DecreaseRest(PlanExerciseRowViewModel? row)
    {
        if (row is not null)
            row.RestSeconds = Math.Max(0, row.RestSeconds - 15);
    }

    [RelayCommand]
    private Task OpenExercisesAsync() =>
        Shell.Current is null ? Task.CompletedTask : Shell.Current.GoToAsync("exercises");

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (_isBusy)
            return;

        var trimmedName = PlanName.Trim();
        if (string.IsNullOrEmpty(trimmedName))
        {
            if (Shell.Current is not null)
                await Shell.Current.DisplayAlertAsync("Brak nazwy", "Podaj nazwę planu treningowego.", "OK");
            return;
        }

        _isBusy = true;
        try
        {
            var plan = new WorkoutPlanEntity
            {
                Id = _planId,
                Name = trimmedName,
                Notes = string.IsNullOrWhiteSpace(PlanNotes) ? null : PlanNotes.Trim(),
                CreatedAtUtc = _createdAtUtc == default ? DateTimeOffset.UtcNow : _createdAtUtc
            };

            var items = SelectedExercises
                .Select((row, index) => new PlanExerciseEntity
                {
                    ExerciseId = row.ExerciseId,
                    SortOrder = index,
                    DefaultSets = Math.Max(1, row.DefaultSets),
                    RestSeconds = Math.Max(0, row.RestSeconds)
                })
                .ToList();

            await _database.SavePlanAsync(plan, items);

            if (Shell.Current is not null)
                await Shell.Current.GoToAsync("..");
        }
        finally
        {
            _isBusy = false;
        }
    }

    private void UpdateOrderFlags()
    {
        for (var i = 0; i < SelectedExercises.Count; i++)
        {
            SelectedExercises[i].CanMoveUp = i > 0;
            SelectedExercises[i].CanMoveDown = i < SelectedExercises.Count - 1;
        }

        HasNoSelectedExercises = SelectedExercises.Count == 0;
    }
}
