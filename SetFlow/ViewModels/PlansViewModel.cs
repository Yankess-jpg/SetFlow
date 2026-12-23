using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SetFlow.Core.Services;
using SetFlow.Helpers;

namespace SetFlow.ViewModels;

public sealed record PlanListItem(
    int Id,
    string Name,
    string? Notes,
    int ExerciseCount,
    Color AccentColor)
{
    public string ExerciseCountText => $"{ExerciseCount} ćw.";
    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);
    public Brush AccentBrush { get; } = new SolidColorBrush(AccentColor);
}

public partial class PlansViewModel : ObservableObject
{
    private readonly IDatabaseService _database;

    public ObservableCollection<PlanListItem> Plans { get; } = [];

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isEmpty;

    public PlansViewModel(IDatabaseService database)
    {
        _database = database;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsLoading)
            return;

        IsLoading = true;
        try
        {
            var plans = await _database.GetPlansAsync();
            var exercises = await _database.GetExercisesAsync(includeArchived: true);
            var exerciseMap = exercises.ToDictionary(e => e.Id);

            Plans.Clear();
            foreach (var plan in plans)
            {
                var items = await _database.GetPlanExercisesAsync(plan.Id);
                var accent = Color.FromArgb("#9A9AA2");
                if (items.Count > 0 && exerciseMap.TryGetValue(items[0].ExerciseId, out var firstExercise))
                    accent = MuscleGroupUiHelper.GetAccentColor(firstExercise.MuscleGroup);

                Plans.Add(new PlanListItem(plan.Id, plan.Name, plan.Notes, items.Count, accent));
            }

            IsEmpty = Plans.Count == 0;
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private Task CreatePlanAsync() =>
        Shell.Current is null ? Task.CompletedTask : Shell.Current.GoToAsync("planeditor");

    [RelayCommand]
    private Task EditPlanAsync(PlanListItem? item) =>
        item is null || Shell.Current is null ? Task.CompletedTask : Shell.Current.GoToAsync($"planeditor?planId={item.Id}");

    [RelayCommand]
    private Task OpenExercisesAsync() =>
        Shell.Current is null ? Task.CompletedTask : Shell.Current.GoToAsync("exercises");

    [RelayCommand]
    private async Task DeletePlanAsync(PlanListItem? item)
    {
        if (item is null || Shell.Current is null)
            return;

        var confirmed = await Shell.Current.DisplayAlertAsync(
            "Usuń plan",
            $"Usunąć plan „{item.Name}”? Zapisana historia treningów zostanie zachowana.",
            "Usuń",
            "Anuluj");

        if (!confirmed)
            return;

        await _database.DeletePlanAsync(item.Id);
        await LoadAsync();
    }
}
