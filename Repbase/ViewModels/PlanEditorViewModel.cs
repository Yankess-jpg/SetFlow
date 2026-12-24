using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Repbase.Core.Models;
using Repbase.Core.Services;
using Repbase.Helpers;
using Repbase.Services;

namespace Repbase.ViewModels;

public partial class PlanExerciseRowViewModel : ObservableObject
{
    public int ExerciseId { get; }
    public string Name { get; }
    public string MuscleGroupName { get; }
    public Color AccentColor { get; }
    public Brush AccentBrush { get; }

    [ObservableProperty] public partial int DefaultSets { get; set; }
    [ObservableProperty] public partial int RestSeconds { get; set; }
    [ObservableProperty] public partial bool CanMoveUp { get; set; }
    [ObservableProperty] public partial bool CanMoveDown { get; set; }

    public string SetsText => $"{DefaultSets}";
    public string RestText => $"{RestSeconds} sek.";

    public Color Rest60Bg => RestSeconds == 60 ? Color.FromArgb("#212124") : Color.FromArgb("#171719");
    public Brush Rest60Border => new SolidColorBrush(RestSeconds == 60 ? Color.FromArgb("#F2F2F3") : Color.FromArgb("#2A2A2E"));
    public Color Rest90Bg => RestSeconds == 90 ? Color.FromArgb("#212124") : Color.FromArgb("#171719");
    public Brush Rest90Border => new SolidColorBrush(RestSeconds == 90 ? Color.FromArgb("#F2F2F3") : Color.FromArgb("#2A2A2E"));
    public Color Rest120Bg => RestSeconds == 120 ? Color.FromArgb("#212124") : Color.FromArgb("#171719");
    public Brush Rest120Border => new SolidColorBrush(RestSeconds == 120 ? Color.FromArgb("#F2F2F3") : Color.FromArgb("#2A2A2E"));
    public Color Rest180Bg => RestSeconds == 180 ? Color.FromArgb("#212124") : Color.FromArgb("#171719");
    public Brush Rest180Border => new SolidColorBrush(RestSeconds == 180 ? Color.FromArgb("#F2F2F3") : Color.FromArgb("#2A2A2E"));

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
        DefaultSets = Math.Max(1, defaultSets);
        RestSeconds = Math.Max(0, restSeconds);
    }

    partial void OnDefaultSetsChanged(int value) => OnPropertyChanged(nameof(SetsText));

    partial void OnRestSecondsChanged(int value)
    {
        OnPropertyChanged(nameof(RestText));
        OnPropertyChanged(nameof(Rest60Bg));
        OnPropertyChanged(nameof(Rest60Border));
        OnPropertyChanged(nameof(Rest90Bg));
        OnPropertyChanged(nameof(Rest90Border));
        OnPropertyChanged(nameof(Rest120Bg));
        OnPropertyChanged(nameof(Rest120Border));
        OnPropertyChanged(nameof(Rest180Bg));
        OnPropertyChanged(nameof(Rest180Border));
    }
}

public partial class PlanEditorViewModel : ObservableObject, IQueryAttributable
{
    private readonly IDatabaseService _database;
    private readonly ISettingsService _settings;
    private readonly ExercisePickerService _picker;

    private int _planId;
    private DateTimeOffset _createdAtUtc;
    private bool _loaded;
    private bool _isBusy;

    [ObservableProperty] public partial string PageTitle { get; set; } = "Nowy plan";
    [ObservableProperty] public partial string PlanName { get; set; } = string.Empty;
    [ObservableProperty] public partial string PlanNotes { get; set; } = string.Empty;
    [ObservableProperty] public partial bool HasNoSelectedExercises { get; set; } = true;

    public ObservableCollection<PlanExerciseRowViewModel> SelectedExercises { get; } = [];

    public PlanEditorViewModel(
        IDatabaseService database,
        ISettingsService settings,
        ExercisePickerService picker)
    {
        _database = database;
        _settings = settings;
        _picker = picker;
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
    private async Task OpenExercisePickerAsync()
    {
        if (_isBusy)
            return;

        _isBusy = true;
        try
        {
            var exercise = await _picker.PickAsync();
            if (exercise is null)
                return;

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
