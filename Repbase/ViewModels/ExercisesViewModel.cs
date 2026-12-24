using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Repbase.Core.Models;
using Repbase.Core.Services;
using Repbase.Helpers;

namespace Repbase.ViewModels;

public enum ExerciseSortMode
{
    ByMuscleGroup = 0,
    Alphabetical = 1
}

public sealed record ExerciseListItem(
    int Id,
    string Name,
    MuscleGroup MuscleGroup,
    string MuscleGroupName,
    string? Notes,
    string? SeedKey,
    Color AccentColor)
{
    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);
    public Brush AccentBrush { get; } = new SolidColorBrush(AccentColor);
}

public sealed record ExerciseFilterChip(
    MuscleGroup? Group,
    string Label,
    int Count,
    Color AccentColor,
    bool IsSelected)
{
    public bool ShowDot => Group.HasValue;
    public string DisplayText => $"{Label} ({Count})";
    public Brush AccentBrush { get; } = new SolidColorBrush(AccentColor);
    public Color BackgroundColor => IsSelected ? Color.FromArgb("#212124") : Color.FromArgb("#171719");
    public Color TextColor => IsSelected ? Color.FromArgb("#F2F2F3") : Color.FromArgb("#9A9AA2");
    public Brush BorderBrush { get; } = new SolidColorBrush(IsSelected ? Color.FromArgb("#F2F2F3") : Color.FromArgb("#2A2A2E"));
}

public sealed record ExerciseGroupSection(
    MuscleGroup Group,
    string Title,
    int Count,
    Color AccentColor,
    IReadOnlyList<ExerciseListItem> Items)
{
    public string CountText => PlanListItem.FormatCount(Count, "ćwiczenie", "ćwiczenia", "ćwiczeń");
    public Brush AccentBrush { get; } = new SolidColorBrush(AccentColor);
}

public partial class ExercisesViewModel : ObservableObject
{
    private static readonly StringComparer PolishComparer =
        StringComparer.Create(CultureInfo.GetCultureInfo("pl-PL"), ignoreCase: true);

    private readonly IDatabaseService _database;
    private List<ExerciseListItem> _allExercises = [];
    private MuscleGroup? _selectedFilterGroup;
    private bool _isBusy;

    public ObservableCollection<ExerciseFilterChip> FilterChips { get; } = [];
    public ObservableCollection<ExerciseGroupSection> GroupedExercises { get; } = [];
    public ObservableCollection<ExerciseListItem> Exercises { get; } = [];

    [ObservableProperty] public partial string SearchQuery { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGroupedMode))]
    [NotifyPropertyChangedFor(nameof(IsAlphabeticalMode))]
    public partial ExerciseSortMode SortMode { get; set; } = ExerciseSortMode.ByMuscleGroup;

    public bool IsGroupedMode => SortMode == ExerciseSortMode.ByMuscleGroup;
    public bool IsAlphabeticalMode => SortMode == ExerciseSortMode.Alphabetical;

    public bool ShowGroupedList => IsGroupedMode && GroupedExercises.Count > 0;
    public bool ShowAlphabeticalList => IsAlphabeticalMode && Exercises.Count > 0;

    [ObservableProperty] public partial Color SortByGroupBg { get; set; } = Color.FromArgb("#212124");
    [ObservableProperty] public partial Color SortByGroupText { get; set; } = Color.FromArgb("#F2F2F3");
    [ObservableProperty] public partial Color SortAlphabeticalBg { get; set; } = Colors.Transparent;
    [ObservableProperty] public partial Color SortAlphabeticalText { get; set; } = Color.FromArgb("#9A9AA2");

    [ObservableProperty] public partial bool IsEmpty { get; set; }
    [ObservableProperty] public partial bool IsFilterEmpty { get; set; }
    [ObservableProperty] public partial string EmptyFilterMessage { get; set; } = string.Empty;

    public ExercisesViewModel(IDatabaseService database)
    {
        _database = database;
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilterAndSort();

    partial void OnSortModeChanged(ExerciseSortMode value)
    {
        var activeBg = Color.FromArgb("#212124");
        var activeText = Color.FromArgb("#F2F2F3");
        var inactiveBg = Colors.Transparent;
        var inactiveText = Color.FromArgb("#9A9AA2");

        SortByGroupBg = value == ExerciseSortMode.ByMuscleGroup ? activeBg : inactiveBg;
        SortByGroupText = value == ExerciseSortMode.ByMuscleGroup ? activeText : inactiveText;
        SortAlphabeticalBg = value == ExerciseSortMode.Alphabetical ? activeBg : inactiveBg;
        SortAlphabeticalText = value == ExerciseSortMode.Alphabetical ? activeText : inactiveText;

        ApplyFilterAndSort();
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        var items = await _database.GetExercisesAsync(includeArchived: false);
        _allExercises = items
            .Select(ex => new ExerciseListItem(
                ex.Id,
                ex.Name,
                ex.MuscleGroup,
                MuscleGroupLabels.GetPolishName(ex.MuscleGroup),
                ex.Notes,
                ex.SeedKey,
                MuscleGroupUiHelper.GetAccentColor(ex.MuscleGroup)))
            .ToList();

        RebuildFilterChips();
        ApplyFilterAndSort();
    }

    private void RebuildFilterChips()
    {
        var counts = _allExercises
            .GroupBy(e => e.MuscleGroup)
            .ToDictionary(g => g.Key, g => g.Count());

        FilterChips.Clear();
        FilterChips.Add(new ExerciseFilterChip(
            null,
            "Wszystkie",
            _allExercises.Count,
            Color.FromArgb("#F2F2F3"),
            !_selectedFilterGroup.HasValue));

        foreach (var option in MuscleGroupUiHelper.AllOptions)
        {
            var count = counts.TryGetValue(option.Value, out var c) ? c : 0;
            FilterChips.Add(new ExerciseFilterChip(
                option.Value,
                option.Label,
                count,
                option.AccentColor,
                _selectedFilterGroup == option.Value));
        }
    }

    private void ApplyFilterAndSort()
    {
        var query = SearchQuery.Trim();
        var filtered = _allExercises
            .Where(e => !_selectedFilterGroup.HasValue || e.MuscleGroup == _selectedFilterGroup.Value)
            .Where(e => string.IsNullOrEmpty(query)
                        || e.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                        || (e.Notes?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false))
            .OrderBy(e => e.Name, PolishComparer)
            .ToList();

        Exercises.Clear();
        foreach (var item in filtered)
            Exercises.Add(item);

        GroupedExercises.Clear();
        foreach (var option in MuscleGroupUiHelper.AllOptions)
        {
            var groupItems = filtered.Where(e => e.MuscleGroup == option.Value).ToList();
            if (groupItems.Count == 0)
                continue;

            GroupedExercises.Add(new ExerciseGroupSection(
                option.Value,
                option.Label,
                groupItems.Count,
                option.AccentColor,
                groupItems));
        }

        IsEmpty = _allExercises.Count == 0;
        IsFilterEmpty = !IsEmpty && filtered.Count == 0;
        EmptyFilterMessage = !string.IsNullOrEmpty(query)
            ? $"Nie znaleziono ćwiczeń dla „{query}”."
            : _selectedFilterGroup.HasValue
                ? $"Brak ćwiczeń w kategorii „{MuscleGroupLabels.GetPolishName(_selectedFilterGroup.Value)}”."
                : string.Empty;

        OnPropertyChanged(nameof(ShowGroupedList));
        OnPropertyChanged(nameof(ShowAlphabeticalList));
    }

    [RelayCommand]
    private void SelectFilterChip(ExerciseFilterChip? chip)
    {
        if (chip is null)
            return;

        _selectedFilterGroup = chip.Group;
        RebuildFilterChips();
        ApplyFilterAndSort();
    }

    [RelayCommand]
    private void ShowAllCategories()
    {
        _selectedFilterGroup = null;
        SearchQuery = string.Empty;
        RebuildFilterChips();
        ApplyFilterAndSort();
    }

    [RelayCommand]
    private void SelectSortByMuscleGroup() => SortMode = ExerciseSortMode.ByMuscleGroup;

    [RelayCommand]
    private void SelectSortAlphabetical() => SortMode = ExerciseSortMode.Alphabetical;

    [RelayCommand]
    private Task StartAddAsync()
    {
        if (Shell.Current is null)
            return Task.CompletedTask;

        var route = _selectedFilterGroup.HasValue
            ? $"exerciseeditor?muscleGroup={(int)_selectedFilterGroup.Value}"
            : "exerciseeditor";

        return Shell.Current.GoToAsync(route);
    }

    [RelayCommand]
    private Task StartEditAsync(ExerciseListItem? item) =>
        item is null || Shell.Current is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync($"exerciseeditor?exerciseId={item.Id}");

    [RelayCommand]
    private async Task ShowNoteAsync(ExerciseListItem? item)
    {
        if (item is null || !item.HasNotes || Shell.Current is null)
            return;

        await Shell.Current.DisplayAlertAsync($"Notatka · {item.Name}", item.Notes!, "Zamknij");
    }

    [RelayCommand]
    private async Task DeleteExerciseAsync(ExerciseListItem? item)
    {
        if (_isBusy || item is null || Shell.Current is null)
            return;

        _isBusy = true;
        try
        {
            var confirmed = await Shell.Current.DisplayAlertAsync(
                "Usuń ćwiczenie",
                $"Usunąć „{item.Name}”? Jeśli jest używane w planach lub historii, zostanie tylko zarchiwizowane.",
                "Usuń",
                "Anuluj");

            if (!confirmed)
                return;

            var archived = await _database.DeleteExerciseAsync(item.Id);
            await LoadAsync();

            if (archived)
            {
                await Shell.Current.DisplayAlertAsync(
                    "Zarchiwizowano",
                    "Ćwiczenie jest używane w planie lub historii, więc zostało ukryte zamiast usunięte.",
                    "OK");
            }
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task DeleteUnusedExercisesAsync()
    {
        if (_isBusy || Shell.Current is null)
            return;

        _isBusy = true;
        try
        {
            var confirmed = await Shell.Current.DisplayAlertAsync(
                "Usuń nieużywane ćwiczenia",
                "Usunąć wszystkie ćwiczenia, które nie występują w żadnym planie ani treningu?",
                "Usuń nieużywane",
                "Anuluj");

            if (!confirmed)
                return;

            var deleted = await _database.DeleteUnusedExercisesAsync();
            await LoadAsync();

            var message = deleted == 0
                ? "Nie było nieużywanych ćwiczeń do usunięcia."
                : $"Usunięto nieużywane ćwiczenia: {deleted}.";

            await Shell.Current.DisplayAlertAsync("Gotowe", message, "OK");
        }
        finally
        {
            _isBusy = false;
        }
    }
}
