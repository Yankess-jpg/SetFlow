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
    int TotalSets,
    Color AccentColor)
{
    public string SummaryText => $"{FormatCount(ExerciseCount, "ćwiczenie", "ćwiczenia", "ćwiczeń")} · {FormatCount(TotalSets, "seria", "serie", "serii")}";
    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);
    public Brush AccentBrush { get; } = new SolidColorBrush(AccentColor);

    internal static string FormatCount(int count, string singular, string pluralFew, string pluralMany)
    {
        if (count == 1)
            return $"1 {singular}";
        var mod10 = count % 10;
        var mod100 = count % 100;
        if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14))
            return $"{count} {pluralFew}";
        return $"{count} {pluralMany}";
    }
}

public partial class PlansViewModel : ObservableObject
{
    private readonly IDatabaseService _database;

    public ObservableCollection<PlanListItem> Plans { get; } = [];

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isEmpty;

    [ObservableProperty]
    private string _exercisesCountText = "0 zapisanych ćwiczeń";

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

            var activeCount = exercises.Count(e => !e.IsArchived);
            ExercisesCountText = activeCount == 0
                ? "Brak zapisanych ćwiczeń"
                : PlanListItem.FormatCount(activeCount, "zapisane ćwiczenie", "zapisane ćwiczenia", "zapisanych ćwiczeń");

            Plans.Clear();
            foreach (var plan in plans)
            {
                var items = await _database.GetPlanExercisesAsync(plan.Id);
                var totalSets = items.Sum(i => Math.Max(1, i.DefaultSets));
                var accent = Color.FromArgb("#9A9AA2");
                if (items.Count > 0 && exerciseMap.TryGetValue(items[0].ExerciseId, out var firstExercise))
                    accent = MuscleGroupUiHelper.GetAccentColor(firstExercise.MuscleGroup);

                Plans.Add(new PlanListItem(plan.Id, plan.Name, plan.Notes, items.Count, totalSets, accent));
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
