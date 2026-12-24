using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Repbase.Core.Models;
using Repbase.Core.Services;
using Repbase.Helpers;

namespace Repbase.ViewModels;

public sealed record PlanListItem(
    int Id,
    string Name,
    string? Notes,
    int ExerciseCount,
    int TotalSets,
    string? LastPerformedText,
    Color AccentColor)
{
    public string SummaryText => $"{FormatCount(ExerciseCount, "ćwiczenie", "ćwiczenia", "ćwiczeń")} · {FormatCount(TotalSets, "seria", "serie", "serii")}";
    public bool HasLastPerformed => !string.IsNullOrEmpty(LastPerformedText);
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
    private readonly IRestTimerService _restTimer;
    private bool _isBusy;

    public ObservableCollection<PlanListItem> Plans { get; } = [];

    [ObservableProperty] public partial bool IsLoading { get; set; }
    [ObservableProperty] public partial bool IsEmpty { get; set; }
    [ObservableProperty] public partial string ExercisesCountText { get; set; } = "Brak zapisanych ćwiczeń";
    [ObservableProperty] public partial string ExercisesBreakdownText { get; set; } = "Ćwiczenia dodawane w planach zapisują się tutaj automatycznie.";

    public PlansViewModel(IDatabaseService database, IRestTimerService restTimer)
    {
        _database = database;
        _restTimer = restTimer;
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
            var completedSessions = await _database.GetCompletedSessionsAsync();

            var lastByPlan = completedSessions
                .Where(s => s.PlanId.HasValue)
                .GroupBy(s => s.PlanId!.Value)
                .ToDictionary(
                    g => g.Key,
                    g => g.Max(s => s.FinishedAtUtc ?? s.StartedAtUtc));

            var activeExercises = exercises.Where(e => !e.IsArchived).ToList();
            ExercisesCountText = activeExercises.Count == 0
                ? "Brak zapisanych ćwiczeń"
                : PlanListItem.FormatCount(activeExercises.Count, "zapisane ćwiczenie", "zapisane ćwiczenia", "zapisanych ćwiczeń");

            if (activeExercises.Count == 0)
            {
                ExercisesBreakdownText = "Ćwiczenia dodawane w planach zapisują się tutaj automatycznie.";
            }
            else
            {
                var breakdown = activeExercises
                    .GroupBy(e => e.MuscleGroup)
                    .OrderByDescending(g => g.Count())
                    .Take(4)
                    .Select(g => $"{MuscleGroupLabels.GetPolishName(g.Key)}: {g.Count()}");
                ExercisesBreakdownText = string.Join(" · ", breakdown);
            }

            Plans.Clear();
            foreach (var plan in plans)
            {
                var items = await _database.GetPlanExercisesAsync(plan.Id);
                var totalSets = items.Sum(i => Math.Max(1, i.DefaultSets));
                var accent = Color.FromArgb("#9A9AA2");
                if (items.Count > 0 && exerciseMap.TryGetValue(items[0].ExerciseId, out var firstExercise))
                    accent = MuscleGroupUiHelper.GetAccentColor(firstExercise.MuscleGroup);

                string? lastText = null;
                if (lastByPlan.TryGetValue(plan.Id, out var lastUtc))
                    lastText = FormatLastPerformed(lastUtc);

                Plans.Add(new PlanListItem(plan.Id, plan.Name, plan.Notes, items.Count, totalSets, lastText, accent));
            }

            IsEmpty = Plans.Count == 0;
        }
        finally
        {
            IsLoading = false;
        }
    }

    private static string FormatLastPerformed(DateTimeOffset lastUtc)
    {
        var localDate = DateOnly.FromDateTime(lastUtc.ToLocalTime().DateTime);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var daysAgo = today.DayNumber - localDate.DayNumber;

        return daysAgo switch
        {
            <= 0 => "Ostatnio: dzisiaj",
            1 => "Ostatnio: wczoraj",
            <= 13 => $"Ostatnio: {daysAgo} dni temu",
            _ => $"Ostatnio: {localDate.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}"
        };
    }

    [RelayCommand]
    private Task CreatePlanAsync() =>
        Shell.Current is null ? Task.CompletedTask : Shell.Current.GoToAsync("planeditor");

    [RelayCommand]
    private Task EditPlanAsync(PlanListItem? item) =>
        item is null || Shell.Current is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync($"planeditor?planId={item.Id}");

    [RelayCommand]
    private Task OpenExercisesAsync() =>
        Shell.Current is null ? Task.CompletedTask : Shell.Current.GoToAsync("exercises");

    [RelayCommand]
    private async Task StartPlanAsync(PlanListItem? item)
    {
        if (_isBusy || item is null || Shell.Current is null)
            return;

        _isBusy = true;
        try
        {
            var plan = await _database.GetPlanByIdAsync(item.Id);
            if (plan is null)
                return;

            var existing = await _database.GetActiveSessionAsync();
            var abandonExisting = false;

            if (existing is not null)
            {
                var choice = await Shell.Current.DisplayActionSheetAsync(
                    $"Masz aktywny trening: {existing.PlanNameSnapshot}",
                    "Anuluj",
                    null,
                    "Wznów aktywny",
                    "Porzuć i zacznij nowy");

                if (choice == "Wznów aktywny")
                {
                    await Shell.Current.GoToAsync("//workout");
                    return;
                }

                if (choice != "Porzuć i zacznij nowy")
                    return;

                abandonExisting = true;
                _restTimer.Skip();
            }

            await _database.StartSessionAsync(plan, DateTimeOffset.UtcNow, abandonExisting);
            await Shell.Current.GoToAsync("//workout");
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task DeletePlanAsync(PlanListItem? item)
    {
        if (_isBusy || item is null || Shell.Current is null)
            return;

        _isBusy = true;
        try
        {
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
        finally
        {
            _isBusy = false;
        }
    }
}
