using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Repbase.Core.Models;
using Repbase.Core.Services;
using Repbase.Helpers;

namespace Repbase.ViewModels;

public partial class ExerciseEditorViewModel : ObservableObject, IQueryAttributable
{
    private readonly IDatabaseService _database;
    private int _exerciseId;
    private string? _seedKey;
    private MuscleGroup _selectedGroup = MuscleGroup.Chest;
    private bool _loaded;
    private bool _isBusy;

    public ObservableCollection<SelectableMuscleChip> MuscleChips { get; } = [];

    [ObservableProperty] public partial string PageTitle { get; set; } = "Nowe ćwiczenie";
    [ObservableProperty] public partial string NameInput { get; set; } = string.Empty;
    [ObservableProperty] public partial string NotesInput { get; set; } = string.Empty;

    public ExerciseEditorViewModel(IDatabaseService database)
    {
        _database = database;
        RebuildMuscleChips();
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("exerciseId", out var rawId) &&
            int.TryParse(rawId?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) &&
            id > 0)
        {
            _exerciseId = id;
            PageTitle = "Edytuj ćwiczenie";
        }
        else
        {
            _exerciseId = 0;
            _seedKey = null;
            PageTitle = "Nowe ćwiczenie";
            NameInput = string.Empty;
            NotesInput = string.Empty;

            if (query.TryGetValue("muscleGroup", out var rawGroup) &&
                int.TryParse(rawGroup?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var gVal) &&
                Enum.IsDefined(typeof(MuscleGroup), gVal))
            {
                _selectedGroup = (MuscleGroup)gVal;
            }
            else
            {
                _selectedGroup = MuscleGroup.Chest;
            }

            RebuildMuscleChips();
        }

        _loaded = false;
    }

    public async Task LoadAsync()
    {
        if (_loaded)
            return;

        if (_exerciseId > 0)
        {
            var entity = await _database.GetExerciseByIdAsync(_exerciseId);
            if (entity is not null)
            {
                NameInput = entity.Name;
                NotesInput = entity.Notes ?? string.Empty;
                _seedKey = entity.SeedKey;
                _selectedGroup = entity.MuscleGroup;
                RebuildMuscleChips();
            }
        }

        _loaded = true;
    }

    private void RebuildMuscleChips()
    {
        MuscleChips.Clear();
        foreach (var option in MuscleGroupUiHelper.AllOptions)
        {
            MuscleChips.Add(new SelectableMuscleChip(
                option.Value,
                option.Label,
                option.AccentColor,
                _selectedGroup == option.Value));
        }
    }

    [RelayCommand]
    private void SelectMuscleChip(SelectableMuscleChip? chip)
    {
        if (chip is null)
            return;

        _selectedGroup = chip.Group;
        RebuildMuscleChips();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (_isBusy || Shell.Current is null)
            return;

        var trimmedName = NameInput.Trim();
        if (string.IsNullOrEmpty(trimmedName))
        {
            await Shell.Current.DisplayAlertAsync("Brak nazwy", "Podaj nazwę ćwiczenia.", "OK");
            return;
        }

        _isBusy = true;
        try
        {
            var entity = new ExerciseEntity
            {
                Id = _exerciseId,
                Name = trimmedName,
                MuscleGroup = _selectedGroup,
                Notes = string.IsNullOrWhiteSpace(NotesInput) ? null : NotesInput.Trim(),
                SeedKey = _seedKey,
                IsArchived = false
            };

            await _database.SaveExerciseAsync(entity);
            await Shell.Current.GoToAsync("..");
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private Task CancelAsync() =>
        Shell.Current is null ? Task.CompletedTask : Shell.Current.GoToAsync("..");
}
