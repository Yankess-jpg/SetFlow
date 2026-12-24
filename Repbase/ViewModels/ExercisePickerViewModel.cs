using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Repbase.Core.Models;
using Repbase.Core.Services;
using Repbase.Helpers;

namespace Repbase.ViewModels;

public sealed record SelectableMuscleChip(
    MuscleGroup Group,
    string Label,
    Color AccentColor,
    bool IsSelected)
{
    public Brush AccentBrush { get; } = new SolidColorBrush(AccentColor);
    public Color BackgroundColor => IsSelected ? Color.FromArgb("#212124") : Color.FromArgb("#171719");
    public Color TextColor => IsSelected ? Color.FromArgb("#F2F2F3") : Color.FromArgb("#9A9AA2");
    public Brush BorderBrush { get; } = new SolidColorBrush(IsSelected ? AccentColor : Color.FromArgb("#2A2A2E"));
}

public sealed record ExercisePickerRow(
    ExerciseEntity Entity,
    string Name,
    string MuscleGroupName,
    Color AccentColor)
{
    public Brush AccentBrush { get; } = new SolidColorBrush(AccentColor);
}

public partial class ExercisePickerViewModel : ObservableObject
{
    private static readonly StringComparer PolishComparer =
        StringComparer.Create(CultureInfo.GetCultureInfo("pl-PL"), ignoreCase: true);

    private readonly IDatabaseService _database;
    private List<ExerciseEntity> _allExercises = [];
    private MuscleGroup? _selectedFilterGroup;
    private MuscleGroup _newExerciseGroup = MuscleGroup.Chest;
    private TaskCompletionSource<ExerciseEntity?>? _tcs;
    private bool _isBusy;

    public ObservableCollection<ExerciseFilterChip> FilterChips { get; } = [];
    public ObservableCollection<ExercisePickerRow> FilteredExercises { get; } = [];
    public ObservableCollection<SelectableMuscleChip> NewExerciseMuscleChips { get; } = [];

    [ObservableProperty] public partial string SearchQuery { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsCustomFormOpen { get; set; }
    [ObservableProperty] public partial string CustomNameInput { get; set; } = string.Empty;
    [ObservableProperty] public partial string CustomValidationError { get; set; } = string.Empty;
    [ObservableProperty] public partial bool HasCustomValidationError { get; set; }
    [ObservableProperty] public partial bool ShowQuickCreateCard { get; set; }
    [ObservableProperty] public partial string CreateCardTitle { get; set; } = string.Empty;
    [ObservableProperty] public partial bool ShowCreateFooterButton { get; set; } = true;
    [ObservableProperty] public partial bool HasNoResults { get; set; }

    public ExercisePickerViewModel(IDatabaseService database)
    {
        _database = database;
        RebuildNewExerciseChips();
    }

    public void AttachCompletionSource(TaskCompletionSource<ExerciseEntity?> tcs) => _tcs = tcs;

    public void CompleteCancelled() => _tcs?.TrySetResult(null);

    partial void OnSearchQueryChanged(string value)
    {
        if (IsCustomFormOpen && !string.IsNullOrEmpty(value))
            CustomNameInput = value;
        ApplyFilter();
    }

    partial void OnCustomNameInputChanged(string value)
    {
        if (HasCustomValidationError && !string.IsNullOrWhiteSpace(value))
        {
            CustomValidationError = string.Empty;
            HasCustomValidationError = false;
        }
    }

    public async Task LoadAsync()
    {
        _allExercises = await _database.GetExercisesAsync(includeArchived: false);
        RebuildFilterChips();
        ApplyFilter();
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

    private void RebuildNewExerciseChips()
    {
        NewExerciseMuscleChips.Clear();
        foreach (var option in MuscleGroupUiHelper.AllOptions)
        {
            NewExerciseMuscleChips.Add(new SelectableMuscleChip(
                option.Value,
                option.Label,
                option.AccentColor,
                _newExerciseGroup == option.Value));
        }
    }

    private void ApplyFilter()
    {
        var query = SearchQuery.Trim();
        var filtered = _allExercises
            .Where(e => !_selectedFilterGroup.HasValue || e.MuscleGroup == _selectedFilterGroup.Value)
            .Where(e => string.IsNullOrEmpty(query) || e.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => e.Name, PolishComparer)
            .ToList();

        FilteredExercises.Clear();
        foreach (var ex in filtered)
        {
            FilteredExercises.Add(new ExercisePickerRow(
                ex,
                ex.Name,
                MuscleGroupLabels.GetPolishName(ex.MuscleGroup),
                MuscleGroupUiHelper.GetAccentColor(ex.MuscleGroup)));
        }

        var hasExactMatch = !string.IsNullOrEmpty(query) &&
                            _allExercises.Any(e => string.Equals(e.Name.Trim(), query, StringComparison.OrdinalIgnoreCase));

        ShowQuickCreateCard = !IsCustomFormOpen && !string.IsNullOrEmpty(query) && !hasExactMatch;
        CreateCardTitle = ShowQuickCreateCard ? $"+ Dodaj nowe ćwiczenie: „{query}”" : string.Empty;
        HasNoResults = !IsCustomFormOpen && FilteredExercises.Count == 0 && !ShowQuickCreateCard;
        ShowCreateFooterButton = !IsCustomFormOpen && !ShowQuickCreateCard && !HasNoResults;
    }

    [RelayCommand]
    private void SelectFilterChip(ExerciseFilterChip? chip)
    {
        if (chip is null)
            return;

        _selectedFilterGroup = chip.Group;
        if (chip.Group.HasValue)
        {
            _newExerciseGroup = chip.Group.Value;
            RebuildNewExerciseChips();
        }

        RebuildFilterChips();
        ApplyFilter();
    }

    [RelayCommand]
    private void SelectNewMuscleGroup(SelectableMuscleChip? chip)
    {
        if (chip is null)
            return;

        _newExerciseGroup = chip.Group;
        RebuildNewExerciseChips();
    }

    [RelayCommand]
    private void OpenCustomForm()
    {
        CustomNameInput = SearchQuery.Trim();
        CustomValidationError = string.Empty;
        HasCustomValidationError = false;
        IsCustomFormOpen = true;
        ApplyFilter();
    }

    [RelayCommand]
    private void CloseCustomForm()
    {
        IsCustomFormOpen = false;
        CustomValidationError = string.Empty;
        HasCustomValidationError = false;
        ApplyFilter();
    }

    [RelayCommand]
    private void PickExisting(ExercisePickerRow? row)
    {
        if (row is null)
            return;

        _tcs?.TrySetResult(row.Entity);
    }

    [RelayCommand]
    private Task CreateFromSearchAsync() => SaveAndPickAsync(SearchQuery);

    [RelayCommand]
    private Task CreateFromCustomFormAsync() => SaveAndPickAsync(CustomNameInput);

    private async Task SaveAndPickAsync(string rawName)
    {
        if (_isBusy)
            return;

        var name = rawName.Trim();
        if (string.IsNullOrEmpty(name))
        {
            CustomValidationError = "Wpisz nazwę ćwiczenia.";
            HasCustomValidationError = true;
            return;
        }

        _isBusy = true;
        try
        {
            var created = await _database.GetOrCreateExerciseAsync(name, _newExerciseGroup);
            _tcs?.TrySetResult(created);
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private void Cancel() => _tcs?.TrySetResult(null);
}
