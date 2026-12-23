using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SetFlow.Core.Models;
using SetFlow.Core.Services;
using SetFlow.Helpers;

namespace SetFlow.ViewModels;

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

public partial class ExercisesViewModel : ObservableObject
{
    private readonly IDatabaseService _database;
    private int _editingExerciseId;
    private string? _editingSeedKey;
    private bool _isBusy;

    public ObservableCollection<ExerciseListItem> Exercises { get; } = [];
    public IReadOnlyList<MuscleGroupOption> MuscleGroupOptions => MuscleGroupUiHelper.AllOptions;

    [ObservableProperty]
    private bool _isEmpty;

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

    [RelayCommand]
    public async Task LoadAsync()
    {
        var items = await _database.GetExercisesAsync(includeArchived: false);
        Exercises.Clear();

        foreach (var ex in items)
        {
            Exercises.Add(new ExerciseListItem(
                ex.Id,
                ex.Name,
                ex.MuscleGroup,
                MuscleGroupLabels.GetPolishName(ex.MuscleGroup),
                ex.Notes,
                ex.SeedKey,
                MuscleGroupUiHelper.GetAccentColor(ex.MuscleGroup)));
        }

        IsEmpty = Exercises.Count == 0;
    }

    [RelayCommand]
    private void StartAdd()
    {
        _editingExerciseId = 0;
        _editingSeedKey = null;
        FormTitle = "Nowe ćwiczenie";
        NameInput = string.Empty;
        NotesInput = string.Empty;
        SelectedMuscleGroup = MuscleGroupOptions[0];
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
