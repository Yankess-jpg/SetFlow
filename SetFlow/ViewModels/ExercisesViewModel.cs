using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SetFlow.Core.Models;
using SetFlow.Core.Services;
using SetFlow.Helpers;

namespace SetFlow.ViewModels;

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
    private int _editingExerciseId;
    private string? _editingSeedKey;
    private bool _isBusy;

    public ObservableCollection<ExerciseFilterChip> FilterChips { get; } = [];
    public ObservableCollection<ExerciseGroupSection> GroupedExercises { get; } = [];
    public ObservableCollection<ExerciseListItem> Exercises { get; } = [];
    public IReadOnlyList<MuscleGroupOption> MuscleGroupOptions => MuscleGroupUiHelper.AllOptions;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGroupedMode))]
    [NotifyPropertyChangedFor(nameof(IsAlphabeticalMode))]
    private ExerciseSortMode _sortMode = ExerciseSortMode.ByMuscleGroup;

    public bool IsGroupedMode => SortMode == ExerciseSortMode.ByMuscleGroup;
    public bool IsAlphabeticalMode => SortMode == ExerciseSortMode.Alphabetical;

    public bool ShowGroupedList => IsGroupedMode && GroupedExercises.Count > 0;
    public bool ShowAlphabeticalList => IsAlphabeticalMode && Exercises.Count > 0;

    [ObservableProperty] private Color _sortByGroupBg = Color.FromArgb("#212124");
    [ObservableProperty] private Color _sortByGroupText = Color.FromArgb("#F2F2F3");
    [ObservableProperty] private Color _sortAlphabeticalBg = Colors.Transparent;
    [ObservableProperty] private Color _sortAlphabeticalText = Color.FromArgb("#9A9AA2");

    [ObservableProperty]
    private bool _isEmpty;

    [ObservableProperty]
    private bool _isFilterEmpty;

    [ObservableProperty]
    private string _emptyFilterMessage = string.Empty;

    [ObservableProperty]
    private bool _isFormVisible;

    [ObservableProperty]
    private string _formTitle = "Nowe ćwiczenie";

    [ObservableProperty]
    private string _nameInput = string.Empty;

    [ObservableProperty]
    private string _notesInput = string.Empty;

    [ObservableProperty]
    private MuscleGroupOption? _selectedMuscleGroup;

    public ExercisesViewModel(IDatabaseService database)
    {
        _database = database;
        _selectedMuscleGroup = MuscleGroupOptions[0];
    }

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
            Group: null,
            Label: "Wszystkie",
            Count: _allExercises.Count,
            AccentColor: Color.FromArgb("#F2F2F3"),
            IsSelected: !_selectedFilterGroup.HasValue));

        foreach (var option in MuscleGroupOptions)
        {
            var count = counts.TryGetValue(option.Value, out var c) ? c : 0;
            FilterChips.Add(new ExerciseFilterChip(
                Group: option.Value,
                Label: option.Label,
                Count: count,
                AccentColor: option.AccentColor,
                IsSelected: _selectedFilterGroup == option.Value));
        }
    }

    private void ApplyFilterAndSort()
    {
        var filtered = (_selectedFilterGroup.HasValue
                ? _allExercises.Where(e => e.MuscleGroup == _selectedFilterGroup.Value)
                : _allExercises)
            .OrderBy(e => e.Name, PolishComparer)
            .ToList();

        Exercises.Clear();
        foreach (var item in filtered)
            Exercises.Add(item);

        GroupedExercises.Clear();
        foreach (var option in MuscleGroupOptions)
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
        EmptyFilterMessage = _selectedFilterGroup.HasValue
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
        RebuildFilterChips();
        ApplyFilterAndSort();
    }

    [RelayCommand]
    private void SelectSortByMuscleGroup() => SortMode = ExerciseSortMode.ByMuscleGroup;

    [RelayCommand]
    private void SelectSortAlphabetical() => SortMode = ExerciseSortMode.Alphabetical;

    [RelayCommand]
    private void StartAdd()
    {
        _editingExerciseId = 0;
        _editingSeedKey = null;
        FormTitle = "Nowe ćwiczenie";
        NameInput = string.Empty;
        NotesInput = string.Empty;
        SelectedMuscleGroup = _selectedFilterGroup.HasValue
            ? MuscleGroupUiHelper.GetOption(_selectedFilterGroup.Value)
            : MuscleGroupOptions[0];
        IsFormVisible = true;
    }

    [RelayCommand]
    private void StartEdit(ExerciseListItem? item)
    {
        if (item is null)
            return;

        _editingExerciseId = item.Id;
        _editingSeedKey = item.SeedKey;
        FormTitle = "Edytuj ćwiczenie";
        NameInput = item.Name;
        NotesInput = item.Notes ?? string.Empty;
        SelectedMuscleGroup = MuscleGroupUiHelper.GetOption(item.MuscleGroup);
        IsFormVisible = true;
    }

    [RelayCommand]
    private void CancelForm()
    {
        IsFormVisible = false;
    }

    [RelayCommand]
    private async Task SaveExerciseAsync()
    {
        if (_isBusy)
            return;

        var trimmedName = NameInput.Trim();
        if (string.IsNullOrEmpty(trimmedName))
        {
            if (Shell.Current is not null)
                await Shell.Current.DisplayAlertAsync("Brak nazwy", "Podaj nazwę ćwiczenia.", "OK");
            return;
        }

        _isBusy = true;
        try
        {
            var entity = new ExerciseEntity
            {
                Id = _editingExerciseId,
                Name = trimmedName,
                MuscleGroup = SelectedMuscleGroup?.Value ?? MuscleGroup.Chest,
                Notes = string.IsNullOrWhiteSpace(NotesInput) ? null : NotesInput.Trim(),
                SeedKey = _editingSeedKey,
                IsArchived = false
            };

            await _database.SaveExerciseAsync(entity);
            IsFormVisible = false;
            await LoadAsync();
        }
        finally
        {
            _isBusy = false;
        }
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
