using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SetFlow.Core.Helpers;
using SetFlow.Core.Models;
using SetFlow.Core.Services;
using SetFlow.Helpers;
using SetFlow.Services;

namespace SetFlow.ViewModels;

public sealed record StartPlanOption(
    int Id,
    string Name,
    int ExerciseCount,
    Color AccentColor)
{
    public string ExerciseCountText => $"{ExerciseCount} ćw.";
    public Brush AccentBrush { get; } = new SolidColorBrush(AccentColor);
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

    [ObservableProperty]
    private int _setNumber;

    [ObservableProperty]
    private string _weightInput;

    [ObservableProperty]
    private string _repsInput;

    [ObservableProperty]
    private bool _isWarmup;

    [ObservableProperty]
    private bool _isCompleted;

    [ObservableProperty]
    private double? _effortValue;

    [ObservableProperty]
    private EffortMode? _effortMode;

    [ObservableProperty]
    private string? _note;

    private readonly EffortMode _activeEffortMode;

    public bool ShowEffortBadge => _activeEffortMode != Core.Models.EffortMode.Off || EffortValue.HasValue;

    public string EffortBadgeText
    {
        get
        {
            var effectiveMode = EffortMode ?? _activeEffortMode;
            if (EffortValue.HasValue && effectiveMode != Core.Models.EffortMode.Off)
                return EffortHelper.FormatBadge(effectiveMode, EffortValue);

            return _activeEffortMode switch
            {
                Core.Models.EffortMode.Rpe => "RPE",
                Core.Models.EffortMode.Rir => "RIR",
                _ => string.Empty
            };
        }
    }

    public Color EffortBadgeTextColor
    {
        get
        {
            var effectiveMode = EffortMode ?? _activeEffortMode;
            if (!EffortValue.HasValue)
                return Color.FromArgb("#76767F");

            return EffortHelper.IsHighIntensity(effectiveMode, EffortValue)
                ? Color.FromArgb("#F59E0B")
                : Color.FromArgb("#9A9AA2");
        }
    }

    public bool HasNote => !string.IsNullOrWhiteSpace(Note);
    public Color NoteIconColor => HasNote ? Color.FromArgb("#F2F2F3") : Color.FromArgb("#76767F");
    public Brush NoteIconBrush => new SolidColorBrush(NoteIconColor);
    public string NotePreview => HasNote ? Note!.Trim() : "Notatka";

    public string SetBadgeText => IsWarmup ? "R" : SetNumber.ToString(CultureInfo.InvariantCulture);

    public Color SetBadgeTextColor => IsWarmup
        ? Color.FromArgb("#F59E0B")
        : Color.FromArgb("#9A9AA2");

    public Color CompletionBackgroundColor => IsCompleted
        ? Color.FromArgb("#34D399")
        : Color.FromArgb("#212124");

    public Color CompletionTextColor => IsCompleted
        ? Color.FromArgb("#0F0F10")
        : Color.FromArgb("#9A9AA2");

    public string CompletionText => IsCompleted ? "OK" : "—";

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
        _setNumber = setNumber;
        _weightInput = entity.WeightKg > 0 ? WeightParser.FormatKg(entity.WeightKg) : string.Empty;
        _repsInput = entity.Reps > 0 ? entity.Reps.ToString(CultureInfo.InvariantCulture) : string.Empty;
        _isWarmup = entity.IsWarmup;
        _isCompleted = entity.IsCompleted;
        _effortValue = entity.EffortValue;
        _effortMode = entity.EffortMode;
        _note = entity.Note;
        _suppressCallbacks = false;
    }

    partial void OnEffortValueChanged(double? value)
    {
        Entity.EffortValue = value;
        OnPropertyChanged(nameof(ShowEffortBadge));
        OnPropertyChanged(nameof(EffortBadgeText));
        OnPropertyChanged(nameof(EffortBadgeTextColor));
        if (!_suppressCallbacks)
            _ = _onSave(this);
    }

    partial void OnEffortModeChanged(EffortMode? value)
    {
        Entity.EffortMode = value;
        OnPropertyChanged(nameof(EffortBadgeText));
        OnPropertyChanged(nameof(EffortBadgeTextColor));
    }

    partial void OnNoteChanged(string? value)
    {
        Entity.Note = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        OnPropertyChanged(nameof(HasNote));
        OnPropertyChanged(nameof(NoteIconColor));
        OnPropertyChanged(nameof(NoteIconBrush));
        OnPropertyChanged(nameof(NotePreview));
        if (!_suppressCallbacks)
            _ = _onSave(this);
    }

    partial void OnSetNumberChanged(int value) => OnPropertyChanged(nameof(SetBadgeText));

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
        OnPropertyChanged(nameof(SetBadgeTextColor));
        _onSummaryChanged();

        if (!_suppressCallbacks)
            _ = _onSave(this);
    }

    partial void OnIsCompletedChanged(bool value)
    {
        Entity.IsCompleted = value;
        OnPropertyChanged(nameof(CompletionBackgroundColor));
        OnPropertyChanged(nameof(CompletionTextColor));
        OnPropertyChanged(nameof(CompletionText));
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
}

public sealed partial class WorkoutExerciseGroupViewModel : ObservableObject
{
    public int ExerciseId { get; }
    public int ExerciseOrder { get; }
    public string Name { get; }
    public string MuscleGroupName { get; }
    public Color AccentColor { get; }
    public Brush AccentBrush { get; }
    public int RestSeconds { get; }
    public string LastHintText { get; }
    public ObservableCollection<WorkoutSetRowViewModel> Sets { get; } = [];

    [ObservableProperty]
    private string? _exerciseNotes;

    public bool HasExerciseNotes => !string.IsNullOrWhiteSpace(ExerciseNotes);
    public Color ExerciseNoteIconColor => HasExerciseNotes ? Color.FromArgb("#F2F2F3") : Color.FromArgb("#76767F");
    public Brush ExerciseNoteIconBrush => new SolidColorBrush(ExerciseNoteIconColor);

    public WorkoutExerciseGroupViewModel(
        int exerciseId,
        int exerciseOrder,
        string name,
        MuscleGroup muscleGroup,
        int restSeconds,
        string lastHintText,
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
        _exerciseNotes = exerciseNotes;
    }

    partial void OnExerciseNotesChanged(string? value)
    {
        OnPropertyChanged(nameof(HasExerciseNotes));
        OnPropertyChanged(nameof(ExerciseNoteIconColor));
        OnPropertyChanged(nameof(ExerciseNoteIconBrush));
    }

    public void RenumberSets()
    {
        var workingNumber = 1;
        for (var i = 0; i < Sets.Count; i++)
        {
            Sets[i].Entity.SetOrder = i;
            if (Sets[i].IsWarmup)
                Sets[i].SetNumber = 0;
            else
                Sets[i].SetNumber = workingNumber++;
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
    private readonly SemaphoreSlim _saveQueueLock = new(1, 1);

    private WorkoutSessionEntity? _activeSession;
    private List<WorkoutSessionEntity> _completedSessions = [];
    private Dictionary<int, ExerciseEntity> _exerciseMap = [];
    private Dictionary<int, int> _planRestMap = [];
    private bool _isPageVisible;
    private bool _isBusy;
    private bool _isLoading;
    private bool _checkedNotificationPermission;
    private Task _pendingSaveTask = Task.CompletedTask;

    public ObservableCollection<StartPlanOption> Plans { get; } = [];
    public ObservableCollection<ExerciseEntity> AvailableExercises { get; } = [];
    public ObservableCollection<WorkoutExerciseGroupViewModel> ExerciseGroups { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    private bool _hasActiveSession;

    public bool IsIdle => !HasActiveSession;

    [ObservableProperty]
    private string _sessionTitle = "Trening";

    [ObservableProperty]
    private string _sessionNotes = string.Empty;

    [ObservableProperty]
    private string _defaultRestText = "01:30";

    [ObservableProperty]
    private string _plansCountText = "0";

    [ObservableProperty]
    private string _completedSetsSummary = "0 / 0";

    [ObservableProperty]
    private string _workingVolumeText = "0 kg";

    [ObservableProperty]
    private bool _hasNoPlans = true;

    [ObservableProperty]
    private bool _hasNoExercisesInSession = true;

    [ObservableProperty]
    private ExerciseEntity? _selectedExerciseToAdd;

    [ObservableProperty]
    private bool _isTimerVisible;

    [ObservableProperty]
    private string _timerText = "00:00";

    [ObservableProperty]
    private string _timerStatusText = "PRZERWA";

    [ObservableProperty]
    private string _pauseResumeText = "Pauza";

    [ObservableProperty]
    private Color _timerTextColor = Color.FromArgb("#F2F2F3");

    public WorkoutViewModel(
        IDatabaseService database,
        ProgressCalculator calculator,
        IRestTimerService restTimer,
        ISettingsService settings,
        ILocalNotificationService notifications)
    {
        _database = database;
        _calculator = calculator;
        _restTimer = restTimer;
        _settings = settings;
        _notifications = notifications;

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
            UpdateKeepScreenOn();
    }

    public async Task FlushPendingSavesAsync()
    {
        try
        {
            await _pendingSaveTask.ConfigureAwait(false);
        }
        catch
        {
            // Błędy zapisu obsługuje EnqueueSave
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

    public void TickTimer() => _restTimer.Tick();

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (_isLoading)
            return;

        _isLoading = true;
        try
        {
            await FlushPendingSavesAsync();
            DefaultRestText = FormatDuration(_settings.DefaultRestSeconds);

            var allExercises = await _database.GetExercisesAsync(includeArchived: true);
            _exerciseMap = allExercises.ToDictionary(e => e.Id);

            AvailableExercises.Clear();
            foreach (var ex in allExercises.Where(e => !e.IsArchived))
                AvailableExercises.Add(ex);

            _completedSessions = await _database.GetCompletedSessionsAsync();

            var plans = await _database.GetPlansAsync();
            Plans.Clear();
            foreach (var plan in plans)
            {
                var items = await _database.GetPlanExercisesAsync(plan.Id);
                var accent = Color.FromArgb("#9A9AA2");
                if (items.Count > 0 && _exerciseMap.TryGetValue(items[0].ExerciseId, out var firstEx))
                    accent = MuscleGroupUiHelper.GetAccentColor(firstEx.MuscleGroup);

                Plans.Add(new StartPlanOption(plan.Id, plan.Name, items.Count, accent));
            }
            HasNoPlans = Plans.Count == 0;
            PlansCountText = Plans.Count.ToString(CultureInfo.InvariantCulture);

            var active = await _database.GetActiveSessionAsync();
            if (active is not null)
                await LoadActiveSessionAsync(active);
            else
                ClearActiveSessionView();

            UpdateKeepScreenOn();
        }
        finally
        {
            _isLoading = false;
        }
    }

    [RelayCommand]
    private async Task StartQuickWorkoutAsync()
    {
        await StartSessionWithCheckAsync(null);
    }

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
                    $"Masz aktywny trening: {existing.PlanNameSnapshot}",
                    "Anuluj",
                    null,
                    "Wznów aktywny",
                    "Porzuć i zacznij nowy");

                if (choice == "Wznów aktywny")
                {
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
                    // Nie blokuj startu treningu, jeśli OS nie pozwala wyświetlić dialogu
                }
            }

            var session = await _database.StartSessionAsync(plan, DateTimeOffset.UtcNow, abandonExisting);
            await LoadActiveSessionAsync(session);
            UpdateKeepScreenOn();
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task AddExerciseToSessionAsync()
    {
        if (_isBusy || _activeSession is null || SelectedExerciseToAdd is null)
            return;

        _isBusy = true;
        var exercise = SelectedExerciseToAdd;
        SelectedExerciseToAdd = null;

        try
        {
            var nextOrder = ExerciseGroups.Count == 0
                ? 0
                : ExerciseGroups.Max(g => g.ExerciseOrder) + 1;

            var restSeconds = _planRestMap.TryGetValue(exercise.Id, out var r)
                ? r
                : _settings.DefaultRestSeconds;

            var (hintText, shortHint) = await BuildHintTextsAsync(exercise.Id);

            var group = new WorkoutExerciseGroupViewModel(
                exercise.Id,
                nextOrder,
                exercise.Name,
                exercise.MuscleGroup,
                restSeconds,
                hintText,
                exercise.Notes);

            var firstSet = new WorkoutSetEntity
            {
                SessionId = _activeSession.Id,
                ExerciseId = exercise.Id,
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
                ExerciseGroups.Remove(group);
            else
                group.RenumberSets();

            HasNoExercisesInSession = ExerciseGroups.Count == 0;
            UpdateSummary();
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task CompleteWorkoutAsync()
    {
        if (_isBusy || _activeSession is null || Shell.Current is null)
            return;

        _isBusy = true;
        try
        {
            foreach (var row in ExerciseGroups.SelectMany(g => g.Sets))
                row.CommitPendingInputs();

            await FlushPendingSavesAsync();

            var completedCount = ExerciseGroups
                .SelectMany(g => g.Sets)
                .Count(s => s.IsCompleted);

            if (completedCount == 0)
            {
                await Shell.Current.DisplayAlertAsync(
                    "Pusta sesja",
                    "Odhacz co najmniej jedną serię przed zakończeniem treningu.",
                    "OK");
                return;
            }

            await _database.CompleteSessionAsync(
                _activeSession.Id,
                DateTimeOffset.UtcNow,
                string.IsNullOrWhiteSpace(SessionNotes) ? null : SessionNotes.Trim());
            _restTimer.Skip();
            ClearActiveSessionView();
            UpdateKeepScreenOn();

            _completedSessions = await _database.GetCompletedSessionsAsync();
            await Shell.Current.DisplayAlertAsync("Gotowe", "Trening zapisany w historii.", "OK");
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task PickEffortAsync(WorkoutSetRowViewModel? row)
    {
        if (row is null || Shell.Current is null)
            return;

        var mode = _settings.EffortMode != EffortMode.Off ? _settings.EffortMode : row.EffortMode ?? EffortMode.Off;
        if (mode == EffortMode.Off)
            return;

        var options = EffortHelper.GetOptions(mode)
            .Select(v => EffortHelper.FormatBadge(mode, v))
            .ToArray();

        var choice = await Shell.Current.DisplayActionSheetAsync(
            EffortHelper.GetModeLabel(mode),
            "Anuluj",
            row.EffortValue.HasValue ? "Wyczyść" : null,
            options);

        if (choice == "Wyczyść")
        {
            row.EffortMode = null;
            row.EffortValue = null;
            return;
        }

        var selected = EffortHelper.GetOptions(mode)
            .Cast<double?>()
            .FirstOrDefault(v => EffortHelper.FormatBadge(mode, v) == choice);

        if (selected.HasValue)
        {
            row.EffortMode = mode;
            row.EffortValue = selected.Value;
        }
    }

    [RelayCommand]
    private async Task EditSetNoteAsync(WorkoutSetRowViewModel? row)
    {
        if (row is null || Shell.Current is null)
            return;

        var result = await Shell.Current.DisplayPromptAsync(
            "Notatka serii",
            $"Seria {row.SetBadgeText} · {row.Parent.Name}",
            "Zapisz",
            "Anuluj",
            placeholder: "np. lekki zapas, pauza na dole",
            initialValue: row.Note ?? string.Empty);

        if (result is null)
            return;

        row.Note = string.IsNullOrWhiteSpace(result) ? null : result.Trim();
    }

    [RelayCommand]
    private async Task EditExerciseNoteAsync(WorkoutExerciseGroupViewModel? group)
    {
        if (group is null || Shell.Current is null)
            return;

        var result = await Shell.Current.DisplayPromptAsync(
            "Notatka techniczna",
            group.Name,
            "Zapisz",
            "Anuluj",
            placeholder: "np. chwyt na szerokość barków",
            initialValue: group.ExerciseNotes ?? string.Empty);

        if (result is null)
            return;

        var trimmed = string.IsNullOrWhiteSpace(result) ? null : result.Trim();
        group.ExerciseNotes = trimmed;

        if (_exerciseMap.TryGetValue(group.ExerciseId, out var entity))
        {
            entity.Notes = trimmed;
            await _database.SaveExerciseAsync(entity);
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

            var (hintText, shortHint) = await BuildHintTextsAsync(exId);

            var groupVm = new WorkoutExerciseGroupViewModel(
                exId,
                setGroup.Key.ExerciseOrder,
                ex.Name,
                ex.MuscleGroup,
                restSeconds,
                hintText,
                ex.Notes);

            var workingNumber = 1;
            foreach (var set in setGroup.OrderBy(s => s.SetOrder))
            {
                var displayNum = set.IsWarmup ? 0 : workingNumber++;
                groupVm.Sets.Add(CreateSetRow(set, groupVm, displayNum, shortHint));
            }

            ExerciseGroups.Add(groupVm);
        }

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
        SessionTitle = "Trening";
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

    private async Task<(string LongText, string ShortText)> BuildHintTextsAsync(int exerciseId)
    {
        var historySets = await _database.GetCompletedSetsForExerciseAsync(exerciseId);
        var hint = _calculator.GetLastExerciseHint(_completedSessions, historySets, _activeSession?.Id);
        if (hint is null)
            return ("Brak poprzednich wyników", "—");

        return (hint.DisplayText, $"{WeightParser.FormatKg(hint.WeightKg)}x{hint.Reps}");
    }

    private void UpdateSummary()
    {
        var allSets = ExerciseGroups.SelectMany(g => g.Sets).ToList();
        var done = allSets.Count(s => s.IsCompleted);
        CompletedSetsSummary = $"{done} / {allSets.Count}";

        var volume = _calculator.CalculateWorkingVolume(allSets.Select(s => s.Entity));
        WorkingVolumeText = $"{WeightParser.FormatKg(volume)} kg";
    }

    private void OnRestTimerStateChanged(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(UpdateTimerDisplay);
    }

    private void UpdateTimerDisplay()
    {
        var state = _restTimer.State;
        IsTimerVisible = state is RestTimerState.Running or RestTimerState.Paused or RestTimerState.Finished;

        var totalSeconds = Math.Max(0, (int)Math.Ceiling(_restTimer.Remaining.TotalSeconds));
        TimerText = FormatDuration(totalSeconds);

        switch (state)
        {
            case RestTimerState.Running:
                TimerStatusText = "PRZERWA";
                PauseResumeText = "Pauza";
                TimerTextColor = Color.FromArgb("#F2F2F3");
                break;
            case RestTimerState.Paused:
                TimerStatusText = "PAUZA";
                PauseResumeText = "Wznów";
                TimerTextColor = Color.FromArgb("#F59E0B");
                break;
            case RestTimerState.Finished:
                TimerStatusText = "KONIEC PRZERWY";
                PauseResumeText = "Pauza";
                TimerTextColor = Color.FromArgb("#FB7185");
                break;
            default:
                TimerStatusText = "PRZERWA";
                PauseResumeText = "Pauza";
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
