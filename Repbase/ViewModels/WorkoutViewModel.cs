using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Repbase.Core.Helpers;
using Repbase.Core.Models;
using Repbase.Core.Services;
using Repbase.Helpers;
using Repbase.Services;

namespace Repbase.ViewModels;

public sealed record StartPlanOption(
    int Id,
    string Name,
    int ExerciseCount,
    int TotalSets,
    Color AccentColor)
{
    public string SummaryText =>
        $"{PlanListItem.FormatCount(ExerciseCount, "ćwiczenie", "ćwiczenia", "ćwiczeń")} · {PlanListItem.FormatCount(TotalSets, "seria", "serie", "serii")}";

    public Brush AccentBrush { get; } = new SolidColorBrush(AccentColor);
}

public sealed record EffortChipOption(
    double Value,
    string Label,
    string Description)
{
    public string FullLabel => string.IsNullOrEmpty(Description) ? Label : $"{Label} — {Description}";
}

public sealed partial class SelectableEffortChip : ObservableObject
{
    public EffortChipOption Option { get; }
    public string Label => Option.Label;
    public double Value => Option.Value;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BackgroundBrush))]
    [NotifyPropertyChangedFor(nameof(BorderBrush))]
    [NotifyPropertyChangedFor(nameof(TextColor))]
    public partial bool IsSelected { get; set; }

    public Brush BackgroundBrush => IsSelected
        ? new SolidColorBrush(Color.FromArgb("#F2F2F3"))
        : new SolidColorBrush(Color.FromArgb("#212124"));

    public Brush BorderBrush => IsSelected
        ? new SolidColorBrush(Color.FromArgb("#F2F2F3"))
        : new SolidColorBrush(Color.FromArgb("#2A2A2E"));

    public Color TextColor => IsSelected
        ? Color.FromArgb("#0F0F10")
        : Color.FromArgb("#F2F2F3");

    public SelectableEffortChip(EffortChipOption option, bool isSelected)
    {
        Option = option;
        IsSelected = isSelected;
    }
}

public partial class WorkoutSetRowViewModel : ObservableObject
{
    private readonly Func<WorkoutSetRowViewModel, Task> _onSave;
    private readonly Action<WorkoutSetRowViewModel> _onCompleted;
    private readonly Action _onSummaryChanged;
    private bool _suppressCallbacks;

    public WorkoutSetEntity Entity { get; }
    public WorkoutExerciseGroupViewModel Parent { get; }
    public string PreviousHint { get; }
    public EffortMode EffectiveEffortMode => EffortMode ?? _activeEffortMode;
    public bool ShowEffortPicker => EffectiveEffortMode != Core.Models.EffortMode.Off;
    public string EffortSectionTitle => EffectiveEffortMode == Core.Models.EffortMode.Rpe
        ? "Trudność serii (skala 6–10)"
        : "Zapas powtórzeń";
    public string EffortSectionHint => EffectiveEffortMode == Core.Models.EffortMode.Rpe
        ? "10 oznacza, że nie zrobisz już kolejnego powtórzenia."
        : "Ile powtórzeń dałbyś jeszcze radę zrobić.";

    public ObservableCollection<SelectableEffortChip> EffortChips { get; } = [];

    [ObservableProperty]
    public partial int SetNumber { get; set; }

    [ObservableProperty]
    public partial string WeightInput { get; set; }

    [ObservableProperty]
    public partial string RepsInput { get; set; }

    [ObservableProperty]
    public partial bool IsWarmup { get; set; }

    [ObservableProperty]
    public partial bool IsCompleted { get; set; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [ObservableProperty]
    public partial double? EffortValue { get; set; }

    [ObservableProperty]
    public partial EffortMode? EffortMode { get; set; }

    [ObservableProperty]
    public partial string? Note { get; set; }

    private readonly EffortMode _activeEffortMode;

    public bool ShowEffortBadge => EffortValue.HasValue && EffectiveEffortMode != Core.Models.EffortMode.Off;

    public string EffortBadgeText
    {
        get
        {
            if (!ShowEffortBadge)
                return string.Empty;

            var num = EffortValue!.Value.ToString("0.#", CultureInfo.GetCultureInfo("pl-PL"));
            return EffectiveEffortMode switch
            {
                Core.Models.EffortMode.Rpe => $"Trudność: {num}",
                Core.Models.EffortMode.Rir => $"Zapas: {num}",
                _ => string.Empty
            };
        }
    }

    public string SelectedEffortDescription
    {
        get
        {
            if (!ShowEffortBadge)
                return "Nie wybrano (opcjonalnie)";

            return WorkoutViewModel.FormatEffortOption(EffectiveEffortMode, EffortValue!.Value);
        }
    }

    public Color EffortBadgeTextColor => !EffortValue.HasValue
        ? Color.FromArgb("#76767F")
        : EffortHelper.IsHighIntensity(EffectiveEffortMode, EffortValue)
            ? Color.FromArgb("#F59E0B")
            : Color.FromArgb("#9A9AA2");

    public bool HasNote => !string.IsNullOrWhiteSpace(Note);
    public bool HasSubRowBadges => IsWarmup || ShowEffortBadge || HasNote;
    public string NotePreview => HasNote ? Note!.Trim() : string.Empty;

    public string SetBadgeText => IsWarmup ? "R" : SetNumber.ToString(CultureInfo.InvariantCulture);
    public string SetBadgeSemanticText => IsWarmup
        ? "Seria rozgrzewkowa"
        : $"Seria {SetNumber}";

    public Color SetBadgeTextColor => IsWarmup
        ? Color.FromArgb("#F59E0B")
        : Color.FromArgb("#F2F2F3");

    public string WarmupToggleText => IsWarmup ? "Rozgrzewka: włączona" : "Oznacz jako rozgrzewkę";
    public Brush WarmupToggleBackgroundBrush => IsWarmup
        ? new SolidColorBrush(Color.FromArgb("#2E2412"))
        : new SolidColorBrush(Color.FromArgb("#212124"));
    public Brush WarmupToggleBorderBrush => IsWarmup
        ? new SolidColorBrush(Color.FromArgb("#F59E0B"))
        : new SolidColorBrush(Color.FromArgb("#2A2A2E"));
    public Color WarmupToggleTextColor => IsWarmup
        ? Color.FromArgb("#F59E0B")
        : Color.FromArgb("#F2F2F3");

    public Brush RowBackgroundBrush => IsCompleted
        ? new SolidColorBrush(Color.FromArgb("#14241E"))
        : new SolidColorBrush(Colors.Transparent);

    public Brush RowBorderBrush => IsCompleted
        ? new SolidColorBrush(Color.FromArgb("#235D47"))
        : new SolidColorBrush(Colors.Transparent);

    public Brush CompletionBackgroundBrush => IsCompleted
        ? new SolidColorBrush(Color.FromArgb("#34D399"))
        : new SolidColorBrush(Color.FromArgb("#212124"));

    public Brush CompletionBorderBrush => IsCompleted
        ? new SolidColorBrush(Color.FromArgb("#34D399"))
        : new SolidColorBrush(Color.FromArgb("#2A2A2E"));

    public Brush CompletionIconBrush => IsCompleted
        ? new SolidColorBrush(Color.FromArgb("#0F0F10"))
        : new SolidColorBrush(Color.FromArgb("#9A9AA2"));

    public string CompletionSemanticText => IsCompleted
        ? "Cofnij oznaczenie serii jako zrobionej"
        : "Oznacz serię jako zrobioną";

    public string ExpandButtonText => IsExpanded ? "Ukryj szczegóły" : "Szczegóły";

    public WorkoutSetRowViewModel(
        WorkoutSetEntity entity,
        WorkoutExerciseGroupViewModel parent,
        int setNumber,
        string previousHint,
        EffortMode activeEffortMode,
        Func<WorkoutSetRowViewModel, Task> onSave,
        Action<WorkoutSetRowViewModel> onCompleted,
        Action onSummaryChanged)
    {
        Entity = entity;
        Parent = parent;
        PreviousHint = previousHint;
        _activeEffortMode = activeEffortMode;
        _onSave = onSave;
        _onCompleted = onCompleted;
        _onSummaryChanged = onSummaryChanged;

        _suppressCallbacks = true;
        SetNumber = setNumber;
        WeightInput = entity.WeightKg > 0 ? WeightParser.FormatKg(entity.WeightKg) : string.Empty;
        RepsInput = entity.Reps > 0 ? entity.Reps.ToString(CultureInfo.InvariantCulture) : string.Empty;
        IsWarmup = entity.IsWarmup;
        IsCompleted = entity.IsCompleted;
        EffortValue = entity.EffortValue;
        EffortMode = entity.EffortMode;
        Note = entity.Note;
        _suppressCallbacks = false;

        RebuildEffortChips();
    }

    private void RebuildEffortChips()
    {
        EffortChips.Clear();
        var mode = EffectiveEffortMode;
        if (mode == Core.Models.EffortMode.Off)
            return;

        foreach (var value in EffortHelper.GetOptions(mode))
        {
            var label = value.ToString("0.#", CultureInfo.GetCultureInfo("pl-PL"));
            var desc = WorkoutViewModel.GetEffortShortDescription(mode, value);
            var isSelected = EffortValue.HasValue && Math.Abs(EffortValue.Value - value) < 0.01;
            EffortChips.Add(new SelectableEffortChip(new EffortChipOption(value, label, desc), isSelected));
        }
    }

    private void SyncEffortChipsSelection()
    {
        foreach (var chip in EffortChips)
            chip.IsSelected = EffortValue.HasValue && Math.Abs(EffortValue.Value - chip.Value) < 0.01;
    }

    public void SelectEffort(double value)
    {
        if (EffortValue.HasValue && Math.Abs(EffortValue.Value - value) < 0.01)
        {
            EffortMode = null;
            EffortValue = null;
        }
        else
        {
            EffortMode = EffectiveEffortMode;
            EffortValue = value;
        }
    }

    partial void OnIsExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(ExpandButtonText));
    }

    partial void OnEffortValueChanged(double? value)
    {
        Entity.EffortValue = value;
        SyncEffortChipsSelection();
        OnPropertyChanged(nameof(ShowEffortBadge));
        OnPropertyChanged(nameof(HasSubRowBadges));
        OnPropertyChanged(nameof(EffortBadgeText));
        OnPropertyChanged(nameof(EffortBadgeTextColor));
        OnPropertyChanged(nameof(SelectedEffortDescription));
        if (!_suppressCallbacks)
            _ = _onSave(this);
    }

    partial void OnEffortModeChanged(EffortMode? value)
    {
        Entity.EffortMode = value;
        OnPropertyChanged(nameof(EffectiveEffortMode));
        OnPropertyChanged(nameof(ShowEffortPicker));
        OnPropertyChanged(nameof(EffortSectionTitle));
        OnPropertyChanged(nameof(EffortSectionHint));
        OnPropertyChanged(nameof(ShowEffortBadge));
        OnPropertyChanged(nameof(EffortBadgeText));
        OnPropertyChanged(nameof(EffortBadgeTextColor));
        OnPropertyChanged(nameof(SelectedEffortDescription));
        RebuildEffortChips();
    }

    partial void OnNoteChanged(string? value)
    {
        Entity.Note = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        OnPropertyChanged(nameof(HasNote));
        OnPropertyChanged(nameof(HasSubRowBadges));
        OnPropertyChanged(nameof(NotePreview));
        if (!_suppressCallbacks)
            _ = _onSave(this);
    }

    partial void OnSetNumberChanged(int value)
    {
        OnPropertyChanged(nameof(SetBadgeText));
        OnPropertyChanged(nameof(SetBadgeSemanticText));
    }

    partial void OnWeightInputChanged(string value)
    {
        if (_suppressCallbacks)
            return;

        if (string.IsNullOrWhiteSpace(value))
        {
            Entity.WeightKg = 0;
            _onSummaryChanged();
            _ = _onSave(this);
            return;
        }

        // Nie nadpisuj w trakcie wpisywania niepełnej wartości np. "80,"
        if (value.EndsWith(',') || value.EndsWith('.'))
            return;

        if (!WeightParser.TryParseKg(value, out var kg))
            return;

        Entity.WeightKg = kg;
        _onSummaryChanged();
        _ = _onSave(this);
    }

    partial void OnRepsInputChanged(string value)
    {
        if (_suppressCallbacks)
            return;

        if (string.IsNullOrWhiteSpace(value))
        {
            Entity.Reps = 0;
            _onSummaryChanged();
            _ = _onSave(this);
            return;
        }

        if (!int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var reps) || reps < 0)
            return;

        Entity.Reps = reps;
        _onSummaryChanged();
        _ = _onSave(this);
    }

    public void CommitPendingInputs()
    {
        if (_suppressCallbacks)
            return;

        var changed = false;

        if (!string.IsNullOrWhiteSpace(WeightInput))
        {
            var trimmed = WeightInput.Trim().TrimEnd(',', '.');
            if (WeightParser.TryParseKg(trimmed, out var kg))
            {
                if (Math.Abs(Entity.WeightKg - kg) > 0.0001)
                {
                    Entity.WeightKg = kg;
                    changed = true;
                }

                var formatted = kg > 0 ? WeightParser.FormatKg(kg) : string.Empty;
                if (WeightInput != formatted)
                {
                    _suppressCallbacks = true;
                    WeightInput = formatted;
                    _suppressCallbacks = false;
                }
            }
            else
            {
                _suppressCallbacks = true;
                WeightInput = Entity.WeightKg > 0 ? WeightParser.FormatKg(Entity.WeightKg) : string.Empty;
                _suppressCallbacks = false;
            }
        }

        if (!string.IsNullOrWhiteSpace(RepsInput))
        {
            if (int.TryParse(RepsInput.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var reps) && reps >= 0)
            {
                if (Entity.Reps != reps)
                {
                    Entity.Reps = reps;
                    changed = true;
                }
            }
            else
            {
                _suppressCallbacks = true;
                RepsInput = Entity.Reps > 0 ? Entity.Reps.ToString(CultureInfo.InvariantCulture) : string.Empty;
                _suppressCallbacks = false;
            }
        }

        if (changed)
        {
            _onSummaryChanged();
            _ = _onSave(this);
        }
    }

    partial void OnIsWarmupChanged(bool value)
    {
        Entity.IsWarmup = value;
        OnPropertyChanged(nameof(SetBadgeText));
        OnPropertyChanged(nameof(SetBadgeSemanticText));
        OnPropertyChanged(nameof(SetBadgeTextColor));
        OnPropertyChanged(nameof(HasSubRowBadges));
        OnPropertyChanged(nameof(WarmupToggleText));
        OnPropertyChanged(nameof(WarmupToggleBackgroundBrush));
        OnPropertyChanged(nameof(WarmupToggleBorderBrush));
        OnPropertyChanged(nameof(WarmupToggleTextColor));
        _onSummaryChanged();

        if (!_suppressCallbacks)
            _ = _onSave(this);
    }

    partial void OnIsCompletedChanged(bool value)
    {
        Entity.IsCompleted = value;
        OnPropertyChanged(nameof(RowBackgroundBrush));
        OnPropertyChanged(nameof(RowBorderBrush));
        OnPropertyChanged(nameof(CompletionBackgroundBrush));
        OnPropertyChanged(nameof(CompletionBorderBrush));
        OnPropertyChanged(nameof(CompletionIconBrush));
        OnPropertyChanged(nameof(CompletionSemanticText));
        _onSummaryChanged();

        if (_suppressCallbacks)
            return;

        _ = _onSave(this);
        if (value)
            _onCompleted(this);
    }

    public void ToggleWarmup()
    {
        IsWarmup = !IsWarmup;
        Parent.RenumberSets();
    }

    public void ToggleCompleted()
    {
        CommitPendingInputs();
        IsCompleted = !IsCompleted;
    }

    public void ToggleExpanded() => IsExpanded = !IsExpanded;
}

public sealed partial class WorkoutExerciseGroupViewModel : ObservableObject
{
    public int ExerciseId { get; }
    public int ExerciseOrder { get; set; }
    public string Name { get; }
    public string MuscleGroupName { get; }
    public Color AccentColor { get; }
    public Brush AccentBrush { get; }
    public int RestSeconds { get; }
    public string LastHintText { get; }
    public bool HasLastHint { get; }
    public ObservableCollection<WorkoutSetRowViewModel> Sets { get; } = [];

    [ObservableProperty]
    public partial string? ExerciseNotes { get; set; }

    [ObservableProperty]
    public partial bool CanMoveUp { get; set; }

    [ObservableProperty]
    public partial bool CanMoveDown { get; set; }

    public bool HasExerciseNotes => !string.IsNullOrWhiteSpace(ExerciseNotes);
    public Brush ExerciseNoteIconBrush => HasExerciseNotes
        ? new SolidColorBrush(Color.FromArgb("#F2F2F3"))
        : new SolidColorBrush(Color.FromArgb("#76767F"));
    public string ExerciseNoteSemanticText => HasExerciseNotes
        ? "Edytuj notatkę techniczną ćwiczenia"
        : "Dodaj notatkę techniczną ćwiczenia";

    public WorkoutExerciseGroupViewModel(
        int exerciseId,
        int exerciseOrder,
        string name,
        MuscleGroup muscleGroup,
        int restSeconds,
        string lastHintText,
        bool hasLastHint,
        string? exerciseNotes = null)
    {
        ExerciseId = exerciseId;
        ExerciseOrder = exerciseOrder;
        Name = name;
        MuscleGroupName = MuscleGroupLabels.GetPolishName(muscleGroup);
        AccentColor = MuscleGroupUiHelper.GetAccentColor(muscleGroup);
        AccentBrush = new SolidColorBrush(AccentColor);
        RestSeconds = restSeconds;
        LastHintText = lastHintText;
        HasLastHint = hasLastHint;
        ExerciseNotes = exerciseNotes;
    }

    partial void OnExerciseNotesChanged(string? value)
    {
        OnPropertyChanged(nameof(HasExerciseNotes));
        OnPropertyChanged(nameof(ExerciseNoteIconBrush));
        OnPropertyChanged(nameof(ExerciseNoteSemanticText));
    }

    public void RenumberSets()
    {
        var workingNumber = 1;
        for (var i = 0; i < Sets.Count; i++)
        {
            Sets[i].Entity.SetOrder = i;
            Sets[i].SetNumber = Sets[i].IsWarmup ? 0 : workingNumber++;
        }
    }
}

public partial class WorkoutViewModel : ObservableObject
{
    private readonly IDatabaseService _database;
    private readonly ProgressCalculator _calculator;
    private readonly IRestTimerService _restTimer;
    private readonly ISettingsService _settings;
    private readonly ILocalNotificationService _notifications;
    private readonly ExercisePickerService _exercisePicker;
    private readonly SemaphoreSlim _saveQueueLock = new(1, 1);

    private WorkoutSessionEntity? _activeSession;
    private WorkoutSessionEntity? _pendingResumeSession;
    private WorkoutExerciseGroupViewModel? _noteEditingGroup;
    private List<WorkoutSessionEntity> _completedSessions = [];
    private Dictionary<int, ExerciseEntity> _exerciseMap = [];
    private Dictionary<int, int> _planRestMap = [];
    private bool _isPageVisible;
    private bool _isBusy;
    private bool _isLoading;
    private bool _isPickerOpen;
    private bool _checkedNotificationPermission;
    private Task _pendingSaveTask = Task.CompletedTask;

    public ObservableCollection<StartPlanOption> Plans { get; } = [];
    public ObservableCollection<WorkoutExerciseGroupViewModel> ExerciseGroups { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool HasActiveSession { get; set; }

    public bool IsIdle => !HasActiveSession;

    [ObservableProperty]
    public partial bool HasPendingResumeSession { get; set; }

    [ObservableProperty]
    public partial string ResumeSessionTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ResumeSessionMeta { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SessionTitle { get; set; } = "Trening";

    [ObservableProperty]
    public partial string SessionDurationText { get; set; } = "00:00";

    [ObservableProperty]
    public partial string SessionNotes { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CompletedSetsSummary { get; set; } = "0 / 0";

    [ObservableProperty]
    public partial string WorkingVolumeText { get; set; } = "0 kg";

    [ObservableProperty]
    public partial bool HasNoPlans { get; set; } = true;

    [ObservableProperty]
    public partial bool HasNoExercisesInSession { get; set; } = true;

    [ObservableProperty]
    public partial bool IsTimerVisible { get; set; }

    [ObservableProperty]
    public partial bool IsTimerPaused { get; set; }

    [ObservableProperty]
    public partial string TimerText { get; set; } = "00:00";

    [ObservableProperty]
    public partial string TimerStatusText { get; set; } = "Przerwa";

    [ObservableProperty]
    public partial string PauseResumeSemanticText { get; set; } = "Wstrzymaj przerwę";

    [ObservableProperty]
    public partial Color TimerTextColor { get; set; } = Color.FromArgb("#F2F2F3");

    [ObservableProperty]
    public partial bool IsExerciseNoteModalVisible { get; set; }

    [ObservableProperty]
    public partial string EditingExerciseNoteTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string EditingExerciseNoteText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsFinishModalVisible { get; set; }

    [ObservableProperty]
    public partial string FinishCompletedSetsText { get; set; } = "0";

    [ObservableProperty]
    public partial string FinishVolumeText { get; set; } = "0 kg";

    [ObservableProperty]
    public partial string FinishDurationText { get; set; } = "00:00";

    [ObservableProperty]
    public partial string FinishSessionNotes { get; set; } = string.Empty;

    public WorkoutViewModel(
        IDatabaseService database,
        ProgressCalculator calculator,
        IRestTimerService restTimer,
        ISettingsService settings,
        ILocalNotificationService notifications,
        ExercisePickerService exercisePicker)
    {
        _database = database;
        _calculator = calculator;
        _restTimer = restTimer;
        _settings = settings;
        _notifications = notifications;
        _exercisePicker = exercisePicker;

        UpdateTimerDisplay();
    }

    public void OnPageAppearing()
    {
        _isPageVisible = true;
        _restTimer.StateChanged -= OnRestTimerStateChanged;
        _restTimer.StateChanged += OnRestTimerStateChanged;
        App.AppResumed -= OnAppResumed;
        App.AppResumed += OnAppResumed;
        UpdateKeepScreenOn();
        UpdateTimerDisplay();
        UpdateSessionDuration();
    }

    public void OnPageDisappearing()
    {
        _isPageVisible = false;
        _restTimer.StateChanged -= OnRestTimerStateChanged;
        App.AppResumed -= OnAppResumed;
        SetKeepScreenOn(false);
        _ = FlushPendingSavesAsync();
    }

    private void OnAppResumed(object? sender, EventArgs e)
    {
        if (_isPageVisible)
        {
            UpdateKeepScreenOn();
            UpdateSessionDuration();
        }
    }

    public async Task FlushPendingSavesAsync()
    {
        try
        {
            await _pendingSaveTask.ConfigureAwait(false);
        }
        catch
        {
            // Błędy zapisu obsługuje PersistQueuedAsync
        }
    }

    private Task EnqueueSaveAsync(WorkoutSetRowViewModel row)
    {
        var snapshot = new WorkoutSetEntity
        {
            Id = row.Entity.Id,
            SessionId = row.Entity.SessionId,
            ExerciseId = row.Entity.ExerciseId,
            ExerciseOrder = row.Entity.ExerciseOrder,
            SetOrder = row.Entity.SetOrder,
            WeightKg = row.Entity.WeightKg,
            Reps = row.Entity.Reps,
            IsWarmup = row.Entity.IsWarmup,
            IsCompleted = row.Entity.IsCompleted,
            EffortValue = row.Entity.EffortValue,
            EffortMode = row.Entity.EffortMode,
            Note = row.Entity.Note
        };

        var task = PersistQueuedAsync(snapshot);
        _pendingSaveTask = task;
        return task;
    }

    private async Task PersistQueuedAsync(WorkoutSetEntity snapshot)
    {
        await _saveQueueLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (snapshot.Id > 0)
                await _database.SaveSetAsync(snapshot).ConfigureAwait(false);
        }
        catch
        {
            // Ignoruj błąd zapisu serii usuniętej w międzyczasie lub przy zamykaniu
        }
        finally
        {
            _saveQueueLock.Release();
        }
    }

    public void TickTimer()
    {
        _restTimer.Tick();
        UpdateSessionDuration();
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (_isLoading || _isPickerOpen)
            return;

        _isLoading = true;
        try
        {
            await FlushPendingSavesAsync();

            var allExercises = await _database.GetExercisesAsync(includeArchived: true);
            _exerciseMap = allExercises.ToDictionary(e => e.Id);
            _completedSessions = await _database.GetCompletedSessionsAsync();

            var plans = await _database.GetPlansAsync();
            Plans.Clear();
            foreach (var plan in plans)
            {
                var items = await _database.GetPlanExercisesAsync(plan.Id);
                var totalSets = items.Sum(i => Math.Max(1, i.DefaultSets));
                var accent = Color.FromArgb("#9A9AA2");
                if (items.Count > 0 && _exerciseMap.TryGetValue(items[0].ExerciseId, out var firstEx))
                    accent = MuscleGroupUiHelper.GetAccentColor(firstEx.MuscleGroup);

                Plans.Add(new StartPlanOption(plan.Id, plan.Name, items.Count, totalSets, accent));
            }
            HasNoPlans = Plans.Count == 0;

            var active = await _database.GetActiveSessionAsync();
            if (active is null)
            {
                ClearActiveSessionView();
                ClearPendingResume();
            }
            else if (_activeSession?.Id == active.Id || (DateTimeOffset.UtcNow - active.StartedAtUtc) < TimeSpan.FromSeconds(10))
            {
                ClearPendingResume();
                await LoadActiveSessionAsync(active);
            }
            else
            {
                ClearActiveSessionView();
                await SetPendingResumeAsync(active);
            }

            UpdateKeepScreenOn();
        }
        finally
        {
            _isLoading = false;
        }
    }

    private async Task SetPendingResumeAsync(WorkoutSessionEntity session)
    {
        _pendingResumeSession = session;
        ResumeSessionTitle = session.PlanNameSnapshot;

        var sets = await _database.GetSessionSetsAsync(session.Id);
        var doneCount = sets.Count(s => s.IsCompleted);
        var startedLocal = session.StartedAtUtc.ToLocalTime().ToString("dd.MM, HH:mm", CultureInfo.InvariantCulture);
        ResumeSessionMeta = sets.Count > 0
            ? $"Start: {startedLocal} · {doneCount} z {sets.Count} serii zrobionych"
            : $"Start: {startedLocal} · brak serii";

        HasPendingResumeSession = true;
    }

    private void ClearPendingResume()
    {
        _pendingResumeSession = null;
        ResumeSessionTitle = string.Empty;
        ResumeSessionMeta = string.Empty;
        HasPendingResumeSession = false;
    }

    [RelayCommand]
    private async Task ResumePendingSessionAsync()
    {
        if (_isBusy || _pendingResumeSession is null)
            return;

        _isBusy = true;
        try
        {
            var session = _pendingResumeSession;
            ClearPendingResume();
            await LoadActiveSessionAsync(session);
            UpdateKeepScreenOn();
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task DiscardPendingSessionAsync()
    {
        if (_isBusy || _pendingResumeSession is null || Shell.Current is null)
            return;

        _isBusy = true;
        try
        {
            var confirmed = await Shell.Current.DisplayAlertAsync(
                "Porzucić trening?",
                $"Nieukończona sesja „{_pendingResumeSession.PlanNameSnapshot}” zostanie usunięta.",
                "Porzuć",
                "Anuluj");

            if (!confirmed)
                return;

            await _database.DeleteSessionAsync(_pendingResumeSession.Id);
            _restTimer.Skip();
            ClearPendingResume();
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task StartQuickWorkoutAsync() => await StartSessionWithCheckAsync(null);

    [RelayCommand]
    private async Task StartFromPlanAsync(StartPlanOption? option)
    {
        if (option is null)
            return;

        var plan = await _database.GetPlanByIdAsync(option.Id);
        if (plan is null)
            return;

        await StartSessionWithCheckAsync(plan);
    }

    private async Task StartSessionWithCheckAsync(WorkoutPlanEntity? plan)
    {
        if (_isBusy)
            return;

        _isBusy = true;
        try
        {
            var existing = await _database.GetActiveSessionAsync();
            var abandonExisting = false;

            if (existing is not null)
            {
                if (Shell.Current is null)
                    return;

                var choice = await Shell.Current.DisplayActionSheetAsync(
                    $"Masz niedokończony trening: {existing.PlanNameSnapshot}",
                    "Anuluj",
                    null,
                    "Wznów trening",
                    "Porzuć i zacznij nowy");

                if (choice == "Wznów trening")
                {
                    ClearPendingResume();
                    await LoadActiveSessionAsync(existing);
                    UpdateKeepScreenOn();
                    return;
                }

                if (choice != "Porzuć i zacznij nowy")
                    return;

                abandonExisting = true;
                _restTimer.Skip();
            }

            if (_settings.BackgroundNotificationEnabled && !_checkedNotificationPermission)
            {
                _checkedNotificationPermission = true;
                try
                {
                    await _notifications.RequestPermissionAsync();
                }
                catch
                {
                    // Nie blokuj startu treningu, jeśli system nie pozwala wyświetlić dialogu
                }
            }

            var session = await _database.StartSessionAsync(plan, DateTimeOffset.UtcNow, abandonExisting);
            ClearPendingResume();
            await LoadActiveSessionAsync(session);
            UpdateKeepScreenOn();
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task AddExerciseViaPickerAsync()
    {
        if (_isBusy || _activeSession is null)
            return;

        ExerciseEntity? picked;
        _isPickerOpen = true;
        try
        {
            picked = await _exercisePicker.PickAsync();
        }
        finally
        {
            _isPickerOpen = false;
        }

        if (picked is null)
            return;

        _isBusy = true;
        try
        {
            _exerciseMap[picked.Id] = picked;

            var nextOrder = ExerciseGroups.Count == 0
                ? 0
                : ExerciseGroups.Max(g => g.ExerciseOrder) + 1;

            var restSeconds = _planRestMap.TryGetValue(picked.Id, out var r)
                ? r
                : _settings.DefaultRestSeconds;

            var (hintText, hasHint, shortHint) = await BuildHintTextsAsync(picked.Id);

            var group = new WorkoutExerciseGroupViewModel(
                picked.Id,
                nextOrder,
                picked.Name,
                picked.MuscleGroup,
                restSeconds,
                hintText,
                hasHint,
                picked.Notes);

            var firstSet = new WorkoutSetEntity
            {
                SessionId = _activeSession.Id,
                ExerciseId = picked.Id,
                ExerciseOrder = nextOrder,
                SetOrder = 0,
                WeightKg = 0,
                Reps = 0,
                IsWarmup = false,
                IsCompleted = false
            };
            await _database.SaveSetAsync(firstSet);

            group.Sets.Add(CreateSetRow(firstSet, group, 1, shortHint));
            ExerciseGroups.Add(group);
            UpdateExerciseOrderFlags();

            HasNoExercisesInSession = ExerciseGroups.Count == 0;
            UpdateSummary();
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task AddSetAsync(WorkoutExerciseGroupViewModel? group)
    {
        if (_isBusy || _activeSession is null || group is null)
            return;

        _isBusy = true;
        try
        {
            var lastSet = group.Sets.LastOrDefault();
            var setEntity = new WorkoutSetEntity
            {
                SessionId = _activeSession.Id,
                ExerciseId = group.ExerciseId,
                ExerciseOrder = group.ExerciseOrder,
                SetOrder = group.Sets.Count,
                WeightKg = lastSet?.Entity.WeightKg ?? 0,
                Reps = lastSet?.Entity.Reps ?? 0,
                IsWarmup = false,
                IsCompleted = false
            };
            await _database.SaveSetAsync(setEntity);

            var shortHint = lastSet?.PreviousHint ?? "—";
            group.Sets.Add(CreateSetRow(setEntity, group, group.Sets.Count + 1, shortHint));
            group.RenumberSets();
            UpdateSummary();
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task RemoveSetAsync(WorkoutSetRowViewModel? row)
    {
        if (_isBusy || row is null)
            return;

        _isBusy = true;
        try
        {
            await FlushPendingSavesAsync();
            var group = row.Parent;
            await _database.DeleteSetAsync(row.Entity.Id);
            group.Sets.Remove(row);

            if (group.Sets.Count == 0)
            {
                ExerciseGroups.Remove(group);
                await PersistExerciseOrdersAsync();
            }
            else
            {
                group.RenumberSets();
            }

            UpdateExerciseOrderFlags();
            HasNoExercisesInSession = ExerciseGroups.Count == 0;
            UpdateSummary();
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task OpenExerciseOptionsAsync(WorkoutExerciseGroupViewModel? group)
    {
        if (_isBusy || group is null || Shell.Current is null)
            return;

        var actions = new List<string>();
        if (group.CanMoveUp)
            actions.Add("Przesuń w górę");
        if (group.CanMoveDown)
            actions.Add("Przesuń w dół");

        var choice = await Shell.Current.DisplayActionSheetAsync(
            group.Name,
            "Anuluj",
            "Usuń ćwiczenie z sesji",
            actions.ToArray());

        if (choice == "Przesuń w górę")
            await MoveExerciseGroupAsync(group, -1);
        else if (choice == "Przesuń w dół")
            await MoveExerciseGroupAsync(group, 1);
        else if (choice == "Usuń ćwiczenie z sesji")
            await RemoveExerciseGroupAsync(group);
    }

    private async Task MoveExerciseGroupAsync(WorkoutExerciseGroupViewModel group, int delta)
    {
        var index = ExerciseGroups.IndexOf(group);
        var target = index + delta;
        if (index < 0 || target < 0 || target >= ExerciseGroups.Count)
            return;

        _isBusy = true;
        try
        {
            await FlushPendingSavesAsync();
            ExerciseGroups.Move(index, target);
            await PersistExerciseOrdersAsync();
            UpdateExerciseOrderFlags();
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task RemoveExerciseGroupAsync(WorkoutExerciseGroupViewModel group)
    {
        if (Shell.Current is null)
            return;

        if (group.Sets.Any(s => s.IsCompleted))
        {
            var confirmed = await Shell.Current.DisplayAlertAsync(
                "Usuń ćwiczenie",
                $"Usunąć „{group.Name}” wraz ze wszystkimi seriami z bieżącej sesji?",
                "Usuń",
                "Anuluj");

            if (!confirmed)
                return;
        }

        _isBusy = true;
        try
        {
            await FlushPendingSavesAsync();
            foreach (var set in group.Sets.ToList())
                await _database.DeleteSetAsync(set.Entity.Id);

            ExerciseGroups.Remove(group);
            await PersistExerciseOrdersAsync();
            UpdateExerciseOrderFlags();
            HasNoExercisesInSession = ExerciseGroups.Count == 0;
            UpdateSummary();
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task PersistExerciseOrdersAsync()
    {
        for (var i = 0; i < ExerciseGroups.Count; i++)
        {
            var grp = ExerciseGroups[i];
            if (grp.ExerciseOrder == i)
                continue;

            grp.ExerciseOrder = i;
            foreach (var row in grp.Sets)
            {
                row.Entity.ExerciseOrder = i;
                await _database.SaveSetAsync(row.Entity);
            }
        }
    }

    private void UpdateExerciseOrderFlags()
    {
        for (var i = 0; i < ExerciseGroups.Count; i++)
        {
            ExerciseGroups[i].CanMoveUp = i > 0;
            ExerciseGroups[i].CanMoveDown = i < ExerciseGroups.Count - 1;
        }
    }

    [RelayCommand]
    private void OpenExerciseNoteModal(WorkoutExerciseGroupViewModel? group)
    {
        if (group is null)
            return;

        _noteEditingGroup = group;
        EditingExerciseNoteTitle = group.Name;
        EditingExerciseNoteText = group.ExerciseNotes ?? string.Empty;
        IsExerciseNoteModalVisible = true;
    }

    [RelayCommand]
    private void CloseExerciseNoteModal()
    {
        IsExerciseNoteModalVisible = false;
        _noteEditingGroup = null;
        EditingExerciseNoteText = string.Empty;
    }

    [RelayCommand]
    private async Task SaveExerciseNoteAsync()
    {
        if (_noteEditingGroup is null)
            return;

        var group = _noteEditingGroup;
        var trimmed = string.IsNullOrWhiteSpace(EditingExerciseNoteText)
            ? null
            : EditingExerciseNoteText.Trim();

        group.ExerciseNotes = trimmed;
        if (_exerciseMap.TryGetValue(group.ExerciseId, out var entity))
        {
            entity.Notes = trimmed;
            await _database.SaveExerciseAsync(entity);
        }

        CloseExerciseNoteModal();
    }

    [RelayCommand]
    private async Task OpenFinishModalAsync()
    {
        if (_isBusy || _activeSession is null || Shell.Current is null)
            return;

        foreach (var row in ExerciseGroups.SelectMany(g => g.Sets))
            row.CommitPendingInputs();

        await FlushPendingSavesAsync();

        var completedCount = ExerciseGroups
            .SelectMany(g => g.Sets)
            .Count(s => s.IsCompleted);

        if (completedCount == 0)
        {
            var choice = await Shell.Current.DisplayActionSheetAsync(
                "Nie masz jeszcze żadnej ukończonej serii.",
                "Wróć",
                "Porzuć trening");

            if (choice == "Porzuć trening")
                await AbandonWorkoutAsync();

            return;
        }

        UpdateSessionDuration();
        FinishCompletedSetsText = completedCount.ToString(CultureInfo.InvariantCulture);
        FinishVolumeText = WorkingVolumeText;
        FinishDurationText = SessionDurationText;
        FinishSessionNotes = SessionNotes;
        IsFinishModalVisible = true;
    }

    [RelayCommand]
    private void CloseFinishModal()
    {
        IsFinishModalVisible = false;
    }

    [RelayCommand]
    private async Task ConfirmCompleteWorkoutAsync()
    {
        if (_isBusy || _activeSession is null || Shell.Current is null)
            return;

        _isBusy = true;
        try
        {
            await FlushPendingSavesAsync();

            SessionNotes = FinishSessionNotes.Trim();
            await _database.CompleteSessionAsync(
                _activeSession.Id,
                DateTimeOffset.UtcNow,
                string.IsNullOrWhiteSpace(SessionNotes) ? null : SessionNotes);

            IsFinishModalVisible = false;
            _restTimer.Skip();
            ClearActiveSessionView();
            UpdateKeepScreenOn();

            _completedSessions = await _database.GetCompletedSessionsAsync();
            await Shell.Current.DisplayAlertAsync("Trening zapisany", "Wynik trafił do historii treningów.", "Zamknij");
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task AbandonWorkoutAsync()
    {
        if (_isBusy || _activeSession is null || Shell.Current is null)
            return;

        _isBusy = true;
        try
        {
            var confirmed = await Shell.Current.DisplayAlertAsync(
                "Porzucić trening?",
                "Bieżąca nieukończona sesja zostanie usunięta.",
                "Porzuć",
                "Anuluj");

            if (!confirmed)
                return;

            IsFinishModalVisible = false;
            await FlushPendingSavesAsync();
            await _database.DeleteSessionAsync(_activeSession.Id);
            _restTimer.Skip();
            ClearActiveSessionView();
            UpdateKeepScreenOn();
        }
        finally
        {
            _isBusy = false;
        }
    }

    public static string FormatEffortOption(EffortMode mode, double value)
    {
        var num = value.ToString("0.#", CultureInfo.GetCultureInfo("pl-PL"));
        var desc = GetEffortShortDescription(mode, value);
        return string.IsNullOrEmpty(desc) ? num : $"{num} — {desc}";
    }

    public static string GetEffortShortDescription(EffortMode mode, double value)
    {
        if (mode == EffortMode.Rpe)
        {
            return value switch
            {
                6.0 => "lekko",
                6.5 => "lekko z zapasem",
                7.0 => "umiarkowanie",
                7.5 => "umiarkowanie ciężko",
                8.0 => "ciężko",
                8.5 => "ciężko, mały zapas",
                9.0 => "bardzo ciężko",
                9.5 => "prawie maksimum",
                10.0 => "na maksimum",
                _ => string.Empty
            };
        }

        return value switch
        {
            0 => "brak zapasu (na maksimum)",
            1 => "1 powtórzenie w zapasie",
            2 => "2 powtórzenia w zapasie",
            3 => "3 powtórzenia w zapasie",
            4 => "4 powtórzenia w zapasie",
            5 => "5 powtórzeń w zapasie",
            _ => string.Empty
        };
    }

    [RelayCommand]
    private void TimerMinus15() => _restTimer.Adjust(-15);

    [RelayCommand]
    private void TimerPlus30() => _restTimer.Adjust(30);

    [RelayCommand]
    private void TimerTogglePause()
    {
        if (_restTimer.State == RestTimerState.Running)
            _restTimer.Pause();
        else if (_restTimer.State == RestTimerState.Paused)
            _restTimer.Resume();
    }

    [RelayCommand]
    private void TimerSkip() => _restTimer.Skip();

    private async Task LoadActiveSessionAsync(WorkoutSessionEntity session)
    {
        _activeSession = session;
        SessionTitle = session.PlanNameSnapshot;
        SessionNotes = session.Notes ?? string.Empty;
        HasActiveSession = true;
        UpdateSessionDuration();

        _planRestMap = [];
        if (session.PlanId.HasValue)
        {
            var planItems = await _database.GetPlanExercisesAsync(session.PlanId.Value);
            foreach (var item in planItems)
                _planRestMap[item.ExerciseId] = item.RestSeconds;
        }

        var sessionSets = await _database.GetSessionSetsAsync(session.Id);
        ExerciseGroups.Clear();

        foreach (var setGroup in sessionSets.GroupBy(s => new { s.ExerciseOrder, s.ExerciseId }).OrderBy(g => g.Key.ExerciseOrder))
        {
            var exId = setGroup.Key.ExerciseId;
            if (!_exerciseMap.TryGetValue(exId, out var ex))
                continue;

            var restSeconds = _planRestMap.TryGetValue(exId, out var r)
                ? r
                : _settings.DefaultRestSeconds;

            var (hintText, hasHint, shortHint) = await BuildHintTextsAsync(exId);

            var groupVm = new WorkoutExerciseGroupViewModel(
                exId,
                setGroup.Key.ExerciseOrder,
                ex.Name,
                ex.MuscleGroup,
                restSeconds,
                hintText,
                hasHint,
                ex.Notes);

            var workingNumber = 1;
            foreach (var set in setGroup.OrderBy(s => s.SetOrder))
            {
                var displayNum = set.IsWarmup ? 0 : workingNumber++;
                groupVm.Sets.Add(CreateSetRow(set, groupVm, displayNum, shortHint));
            }

            ExerciseGroups.Add(groupVm);
        }

        UpdateExerciseOrderFlags();
        HasNoExercisesInSession = ExerciseGroups.Count == 0;
        UpdateSummary();
    }

    private void ClearActiveSessionView()
    {
        _activeSession = null;
        _planRestMap = [];
        ExerciseGroups.Clear();
        HasActiveSession = false;
        HasNoExercisesInSession = true;
        IsExerciseNoteModalVisible = false;
        IsFinishModalVisible = false;
        SessionTitle = "Trening";
        SessionDurationText = "00:00";
        SessionNotes = string.Empty;
        UpdateSummary();
    }

    private WorkoutSetRowViewModel CreateSetRow(
        WorkoutSetEntity entity,
        WorkoutExerciseGroupViewModel group,
        int setNumber,
        string shortHint) =>
        new(
            entity,
            group,
            setNumber,
            shortHint,
            _settings.EffortMode,
            onSave: EnqueueSaveAsync,
            onCompleted: row =>
            {
                var restSeconds = row.Parent.RestSeconds > 0
                    ? row.Parent.RestSeconds
                    : _settings.DefaultRestSeconds;

                if (restSeconds > 0)
                    _restTimer.Start(restSeconds);
            },
            onSummaryChanged: UpdateSummary);

    private async Task<(string LongText, bool HasHint, string ShortText)> BuildHintTextsAsync(int exerciseId)
    {
        var historySets = await _database.GetCompletedSetsForExerciseAsync(exerciseId);
        var hint = _calculator.GetLastExerciseHint(_completedSessions, historySets, _activeSession?.Id);
        if (hint is null)
            return ("Ostatnio: brak poprzednich wyników", false, "—");

        var baseText = $"Ostatnio: {WeightParser.FormatKg(hint.WeightKg)} kg × {hint.Reps}";
        if (hint.EffortMode.HasValue && hint.EffortValue.HasValue)
        {
            var num = hint.EffortValue.Value.ToString("0.#", CultureInfo.GetCultureInfo("pl-PL"));
            var effortLabel = hint.EffortMode.Value switch
            {
                EffortMode.Rpe => $"trudność {num}",
                EffortMode.Rir => $"zapas {num}",
                _ => string.Empty
            };
            if (!string.IsNullOrEmpty(effortLabel))
                baseText = $"{baseText} · {effortLabel}";
        }

        return (baseText, true, $"{WeightParser.FormatKg(hint.WeightKg)} × {hint.Reps}");
    }

    private void UpdateSummary()
    {
        var allSets = ExerciseGroups.SelectMany(g => g.Sets).ToList();
        var done = allSets.Count(s => s.IsCompleted);
        CompletedSetsSummary = $"{done} / {allSets.Count}";

        var volume = _calculator.CalculateWorkingVolume(allSets.Select(s => s.Entity));
        WorkingVolumeText = $"{WeightParser.FormatKg(volume)} kg";
    }

    private void UpdateSessionDuration()
    {
        if (_activeSession is null)
        {
            SessionDurationText = "00:00";
            return;
        }

        var elapsed = DateTimeOffset.UtcNow - _activeSession.StartedAtUtc;
        if (elapsed < TimeSpan.Zero)
            elapsed = TimeSpan.Zero;

        SessionDurationText = elapsed.TotalHours >= 1
            ? $"{(int)elapsed.TotalHours}:{elapsed.Minutes:00}:{elapsed.Seconds:00}"
            : $"{(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00}";
    }

    private void OnRestTimerStateChanged(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(UpdateTimerDisplay);
    }

    private void UpdateTimerDisplay()
    {
        var state = _restTimer.State;
        IsTimerVisible = state is RestTimerState.Running or RestTimerState.Paused;
        IsTimerPaused = state == RestTimerState.Paused;

        var totalSeconds = Math.Max(0, (int)Math.Ceiling(_restTimer.Remaining.TotalSeconds));
        TimerText = FormatDuration(totalSeconds);

        switch (state)
        {
            case RestTimerState.Running:
                TimerStatusText = "Przerwa";
                PauseResumeSemanticText = "Wstrzymaj przerwę";
                TimerTextColor = Color.FromArgb("#F2F2F3");
                break;
            case RestTimerState.Paused:
                TimerStatusText = "Przerwa (pauza)";
                PauseResumeSemanticText = "Wznów przerwę";
                TimerTextColor = Color.FromArgb("#F59E0B");
                break;
            default:
                TimerStatusText = "Przerwa";
                PauseResumeSemanticText = "Wstrzymaj przerwę";
                TimerTextColor = Color.FromArgb("#F2F2F3");
                break;
        }
    }

    private void UpdateKeepScreenOn()
    {
        SetKeepScreenOn(_isPageVisible && HasActiveSession && _settings.KeepScreenOnEnabled);
    }

    private static void SetKeepScreenOn(bool keepOn)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                DeviceDisplay.Current.KeepScreenOn = keepOn;
            }
            catch
            {
                // Ignoruj na platformach bez wsparcia
            }
        });
    }

    private static string FormatDuration(int totalSeconds)
    {
        var ts = TimeSpan.FromSeconds(Math.Max(0, totalSeconds));
        return $"{(int)ts.TotalMinutes:00}:{ts.Seconds:00}";
    }
}
