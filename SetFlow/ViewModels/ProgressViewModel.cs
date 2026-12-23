using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SetFlow.Controls;
using SetFlow.Core.Helpers;
using SetFlow.Core.Models;
using SetFlow.Core.Services;
using SetFlow.Helpers;
using SetFlow.Services;

namespace SetFlow.ViewModels;

public enum ProgressSection
{
    Exercises = 0,
    Activity = 1,
    Measurements = 2
}

public sealed record SessionHistoryItem(
    int Id,
    string Title,
    string DateText,
    string SummaryText,
    Color AccentColor)
{
    public Brush AccentBrush { get; } = new SolidColorBrush(AccentColor);
}

public sealed record BodyMeasurementListItem(
    BodyMeasurementEntity Entity,
    string DateText,
    string SummaryText,
    string? Note)
{
    public bool HasNote => !string.IsNullOrWhiteSpace(Note);
}

public sealed record BodyMetricOption(BodyMetricType Type, string Label, string Unit);

public sealed record CalendarDayCell(
    DateOnly? Date,
    string DayText,
    Color BackgroundColor,
    Color TextColor,
    Color BorderColor,
    bool IsInteractive);

public partial class ProgressViewModel : ObservableObject
{
    private readonly IDatabaseService _database;
    private readonly ProgressCalculator _calculator;
    private readonly BodyMetricsCalculator _bodyCalculator;
    private readonly ActivityCalendarCalculator _activityCalculator;
    private readonly ISettingsService _settings;

    private List<WorkoutSessionEntity> _completedSessions = [];
    private List<WorkoutSetEntity> _allCompletedSessionSets = [];
    private Dictionary<int, ExerciseEntity> _exerciseMap = [];
    private List<BodyMeasurementEntity> _allMeasurements = [];
    private Dictionary<DateOnly, ActivityDayDto> _activityDayMap = [];
    private int _editingMeasurementId;
    private DateTimeOffset _editingMeasurementDateUtc;
    private int _displayYear;
    private int _displayMonth;
    private DateOnly? _selectedActivityDate;
    private int _chartRequestVersion;
    private bool _isLoading;
    private bool _isBusy;
    private bool _suppressExerciseChange;

    public LineChartDrawable ChartDrawable { get; } = new();
    public LineChartDrawable BodyChartDrawable { get; } = new() { LineColor = Color.FromArgb("#60A5FA") };
    public ActivityHeatmapDrawable HeatmapDrawable { get; } = new();

    public event EventHandler? ChartUpdated;
    public event EventHandler? BodyChartUpdated;
    public event EventHandler? HeatmapUpdated;
    public event EventHandler? CalendarUpdated;

    public ObservableCollection<ExerciseEntity> Exercises { get; } = [];
    public ObservableCollection<SessionHistoryItem> CompletedSessions { get; } = [];
    public ObservableCollection<BodyMeasurementListItem> MeasurementItems { get; } = [];
    public ObservableCollection<CalendarDayCell> MonthCalendarCells { get; } = [];
    public ObservableCollection<SessionHistoryItem> SelectedDaySessions { get; } = [];

    public IReadOnlyList<BodyMetricOption> BodyMetricOptions { get; } = Enum
        .GetValues<BodyMetricType>()
        .Select(t => new BodyMetricOption(t, BodyMetricsCalculator.GetPolishLabel(t), BodyMetricsCalculator.GetUnit(t)))
        .ToList();

    // Górny przełącznik segmentowy (Ćwiczenia | Aktywność | Pomiary)
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExercisesSection))]
    [NotifyPropertyChangedFor(nameof(IsActivitySection))]
    [NotifyPropertyChangedFor(nameof(IsMeasurementsSection))]
    private ProgressSection _activeSection = ProgressSection.Exercises;

    public bool IsExercisesSection => ActiveSection == ProgressSection.Exercises;
    public bool IsActivitySection => ActiveSection == ProgressSection.Activity;
    public bool IsMeasurementsSection => ActiveSection == ProgressSection.Measurements;

    [ObservableProperty] private Color _sectionExercisesBg = Color.FromArgb("#212124");
    [ObservableProperty] private Color _sectionExercisesText = Color.FromArgb("#F2F2F3");
    [ObservableProperty] private Color _sectionActivityBg = Colors.Transparent;
    [ObservableProperty] private Color _sectionActivityText = Color.FromArgb("#9A9AA2");
    [ObservableProperty] private Color _sectionMeasurementsBg = Colors.Transparent;
    [ObservableProperty] private Color _sectionMeasurementsText = Color.FromArgb("#9A9AA2");

    // --- Sekcja: Ćwiczenia ---
    [ObservableProperty] private ExerciseEntity? _selectedExercise;
    [ObservableProperty] private ProgressMetric _selectedMetric = ProgressMetric.EstimatedOneRepMax;
    [ObservableProperty] private string _metricLabel = "Maks na 1 powtórzenie";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MetricAccentBrush))]
    private Color _metricAccentColor = Color.FromArgb("#34D399");

    public Brush MetricAccentBrush => new SolidColorBrush(MetricAccentColor);
    [ObservableProperty] private bool _hasRecords;
    [ObservableProperty] private string _prMaxWeightText = "— kg";
    [ObservableProperty] private string _prMaxWeightSubText = "brak serii";
    [ObservableProperty] private string _prOneRmText = "— kg";
    [ObservableProperty] private string _prVolumeText = "— kg";
    [ObservableProperty] private string _chartHintText = "Wybierz ćwiczenie, aby zobaczyć trend.";
    [ObservableProperty] private bool _showChartHint = true;
    [ObservableProperty] private bool _hasNoSessions = true;

    [ObservableProperty] private Color _maxWeightTabBg = Colors.Transparent;
    [ObservableProperty] private Color _maxWeightTabText = Color.FromArgb("#9A9AA2");
    [ObservableProperty] private Color _oneRmTabBg = Color.FromArgb("#212124");
    [ObservableProperty] private Color _oneRmTabText = Color.FromArgb("#F2F2F3");
    [ObservableProperty] private Color _volumeTabBg = Colors.Transparent;
    [ObservableProperty] private Color _volumeTabText = Color.FromArgb("#9A9AA2");

    // --- Sekcja: Pomiary ciała ---
    [ObservableProperty] private BodyMetricOption? _selectedBodyMetricOption;
    [ObservableProperty] private DateRangeFilter _selectedDateRange = DateRangeFilter.ThreeMonths;
    [ObservableProperty] private string _bodyLatestLabel = "WAGA";
    [ObservableProperty] private string _bodyLatestValueText = "—";
    [ObservableProperty] private string _bodyDeltaPrevText = "brak wpisów";
    [ObservableProperty] private Color _bodyDeltaPrevColor = Color.FromArgb("#76767F");
    [ObservableProperty] private string _bodyDeltaPeriodText = "—";
    [ObservableProperty] private string _bodyChartHintText = "Dodaj pierwszy pomiar, aby zobaczyć trend.";
    [ObservableProperty] private bool _showBodyChartHint = true;
    [ObservableProperty] private bool _hasNoMeasurements = true;

    [ObservableProperty] private Color _range1MBg = Colors.Transparent;
    [ObservableProperty] private Color _range1MText = Color.FromArgb("#9A9AA2");
    [ObservableProperty] private Color _range3MBg = Color.FromArgb("#212124");
    [ObservableProperty] private Color _range3MText = Color.FromArgb("#F2F2F3");
    [ObservableProperty] private Color _range6MBg = Colors.Transparent;
    [ObservableProperty] private Color _range6MText = Color.FromArgb("#9A9AA2");
    [ObservableProperty] private Color _range1YBg = Colors.Transparent;
    [ObservableProperty] private Color _range1YText = Color.FromArgb("#9A9AA2");
    [ObservableProperty] private Color _rangeAllBg = Colors.Transparent;
    [ObservableProperty] private Color _rangeAllText = Color.FromArgb("#9A9AA2");

    // --- Sekcja: Aktywność ---
    [ObservableProperty] private string _currentDayStreakText = "0 dni";
    [ObservableProperty] private string _longestDayStreakText = "rekord życiowy: 0 dni";
    [ObservableProperty] private string _currentWeeklyStreakText = "0 tygodni";
    [ObservableProperty] private string _weeklyGoalSubText = "cel: 3 na tydzień";
    [ObservableProperty] private string _workoutsThisMonthText = "0";
    [ObservableProperty] private string _monthTitle = string.Empty;
    [ObservableProperty] private string _selectedDayTitle = "Wybierz dzień";
    [ObservableProperty] private string _selectedDaySummary = "Dotknij dnia na mapie lub w kalendarzu.";
    [ObservableProperty] private bool _hasSelectedDaySessions;

    // Formularz dodawania / edycji pomiaru
    [ObservableProperty] private bool _isMeasurementFormVisible;
    [ObservableProperty] private string _measurementFormTitle = "Nowy pomiar";
    [ObservableProperty] private string _inputWeight = string.Empty;
    [ObservableProperty] private string _inputWaist = string.Empty;
    [ObservableProperty] private string _inputChest = string.Empty;
    [ObservableProperty] private string _inputBicep = string.Empty;
    [ObservableProperty] private string _inputThigh = string.Empty;
    [ObservableProperty] private string _inputHips = string.Empty;
    [ObservableProperty] private string _inputMeasurementNote = string.Empty;

    public ProgressViewModel(
        IDatabaseService database,
        ProgressCalculator calculator,
        BodyMetricsCalculator bodyCalculator,
        ActivityCalendarCalculator activityCalculator,
        ISettingsService settings)
    {
        _database = database;
        _calculator = calculator;
        _bodyCalculator = bodyCalculator;
        _activityCalculator = activityCalculator;
        _settings = settings;
        _selectedBodyMetricOption = BodyMetricOptions[0];

        var todayLocal = DateOnly.FromDateTime(DateTime.Now);
        _displayYear = todayLocal.Year;
        _displayMonth = todayLocal.Month;
        _selectedActivityDate = todayLocal;
    }

    partial void OnActiveSectionChanged(ProgressSection value)
    {
        UpdateSectionTabStyles();
        if (value == ProgressSection.Measurements)
            RefreshBodyMetricsView();
        else if (value == ProgressSection.Activity)
            RefreshActivityView();
        else if (value == ProgressSection.Exercises)
            ChartUpdated?.Invoke(this, EventArgs.Empty);
    }

    partial void OnSelectedExerciseChanged(ExerciseEntity? value)
    {
        if (!_suppressExerciseChange)
            _ = RefreshChartAndRecordsAsync();
    }

    partial void OnSelectedMetricChanged(ProgressMetric value)
    {
        UpdateMetricTabStyles();
        _ = RefreshChartAndRecordsAsync();
    }

    partial void OnSelectedBodyMetricOptionChanged(BodyMetricOption? value) => RefreshBodyMetricsView();

    partial void OnSelectedDateRangeChanged(DateRangeFilter value)
    {
        UpdateDateRangeTabStyles();
        RefreshBodyMetricsView();
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (_isLoading)
            return;

        _isLoading = true;
        try
        {
            var previousExerciseId = SelectedExercise?.Id;

            var allExercises = await _database.GetExercisesAsync(includeArchived: true);
            _exerciseMap = allExercises.ToDictionary(e => e.Id);

            _completedSessions = await _database.GetCompletedSessionsAsync();

            _allCompletedSessionSets = await _database.GetSetsForSessionsAsync(_completedSessions.Select(s => s.Id).ToList());
            var exerciseIdsWithHistory = _allCompletedSessionSets
                .Where(s => s.IsCompleted)
                .Select(s => s.ExerciseId)
                .ToHashSet();

            var visibleExercises = allExercises
                .Where(e => !e.IsArchived || exerciseIdsWithHistory.Contains(e.Id))
                .ToList();

            var existingIds = Exercises.Select(e => e.Id).ToList();
            var nextIds = visibleExercises.Select(e => e.Id).ToList();

            _suppressExerciseChange = true;
            try
            {
                if (!existingIds.SequenceEqual(nextIds))
                {
                    Exercises.Clear();
                    foreach (var ex in visibleExercises)
                        Exercises.Add(ex);
                }

                if (previousExerciseId.HasValue)
                    SelectedExercise = Exercises.FirstOrDefault(e => e.Id == previousExerciseId.Value) ?? Exercises.FirstOrDefault();
                else if (SelectedExercise is null && Exercises.Count > 0)
                    SelectedExercise = Exercises[0];
            }
            finally
            {
                _suppressExerciseChange = false;
            }

            var setsBySession = _allCompletedSessionSets
                .GroupBy(s => s.SessionId)
                .ToDictionary(g => g.Key, g => g.ToList());

            CompletedSessions.Clear();
            foreach (var session in _completedSessions)
            {
                var sets = setsBySession.TryGetValue(session.Id, out var sessionSets) ? sessionSets : [];
                var completedSets = sets.Count(s => s.IsCompleted);
                var volume = _calculator.CalculateWorkingVolume(sets);

                var accent = Color.FromArgb("#9A9AA2");
                var firstSet = sets.OrderBy(s => s.ExerciseOrder).FirstOrDefault();
                if (firstSet is not null && _exerciseMap.TryGetValue(firstSet.ExerciseId, out var ex))
                    accent = MuscleGroupUiHelper.GetAccentColor(ex.MuscleGroup);

                var localDate = (session.FinishedAtUtc ?? session.StartedAtUtc).ToLocalTime();
                CompletedSessions.Add(new SessionHistoryItem(
                    session.Id,
                    session.PlanNameSnapshot,
                    localDate.ToString("dd.MM.yyyy · HH:mm", CultureInfo.InvariantCulture),
                    $"{PlanListItem.FormatCount(completedSets, "seria", "serie", "serii")} · {WeightParser.FormatKg(volume)} kg",
                    accent));
            }

            HasNoSessions = CompletedSessions.Count == 0;

            await RefreshChartAndRecordsAsync();
            await LoadMeasurementsAsync();
            RefreshActivityView();
        }
        finally
        {
            _isLoading = false;
        }
    }

    public void OnHeatmapTapped(PointF point)
    {
        var date = HeatmapDrawable.HitTest(point);
        if (date.HasValue)
            SelectActivityDate(date.Value);
    }

    [RelayCommand]
    private void PrevMonth()
    {
        var dt = new DateTime(_displayYear, _displayMonth, 1).AddMonths(-1);
        _displayYear = dt.Year;
        _displayMonth = dt.Month;
        RefreshActivityView();
    }

    [RelayCommand]
    private void NextMonth()
    {
        var dt = new DateTime(_displayYear, _displayMonth, 1).AddMonths(1);
        _displayYear = dt.Year;
        _displayMonth = dt.Month;
        RefreshActivityView();
    }

    [RelayCommand]
    private void SelectCalendarDay(CalendarDayCell? cell)
    {
        if (cell?.Date is DateOnly date)
            SelectActivityDate(date);
    }

    private void SelectActivityDate(DateOnly date)
    {
        _selectedActivityDate = date;
        HeatmapDrawable.SelectedDate = date;
        RefreshSelectedDayDetails();
        BuildMonthCalendarCells();
        HeatmapUpdated?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshActivityView()
    {
        var summary = _activityCalculator.Calculate(
            _completedSessions,
            _allCompletedSessionSets,
            _settings.WeeklyWorkoutGoal,
            DateTimeOffset.UtcNow,
            TimeZoneInfo.Local,
            heatmapWeeks: 14,
            displayYear: _displayYear,
            displayMonth: _displayMonth);

        CurrentDayStreakText = PlanListItem.FormatCount(summary.CurrentDayStreak, "dzień", "dni", "dni");
        LongestDayStreakText = $"najdłużej: {PlanListItem.FormatCount(summary.LongestDayStreak, "dzień", "dni", "dni")}";
        CurrentWeeklyStreakText = PlanListItem.FormatCount(summary.CurrentWeeklyStreak, "tydzień", "tygodnie", "tygodni");
        WeeklyGoalSubText = $"cel: {summary.WeeklyGoal} na tydzień";
        WorkoutsThisMonthText = summary.WorkoutsThisMonth.ToString(CultureInfo.InvariantCulture);

        var pl = CultureInfo.GetCultureInfo("pl-PL");
        var monthDate = new DateTime(_displayYear, _displayMonth, 1);
        MonthTitle = pl.TextInfo.ToTitleCase(monthDate.ToString("MMMM yyyy", pl));

        _activityDayMap = summary.HeatmapDays
            .Concat(summary.MonthDays)
            .GroupBy(d => d.Date)
            .ToDictionary(g => g.Key, g => g.First());

        HeatmapDrawable.Days = summary.HeatmapDays;
        HeatmapDrawable.SelectedDate = _selectedActivityDate;

        BuildMonthCalendarCells();
        RefreshSelectedDayDetails();
        HeatmapUpdated?.Invoke(this, EventArgs.Empty);
    }

    private void BuildMonthCalendarCells()
    {
        MonthCalendarCells.Clear();
        var firstDay = new DateOnly(_displayYear, _displayMonth, 1);
        var leadingBlanks = ((int)firstDay.DayOfWeek + 6) % 7;

        for (var i = 0; i < leadingBlanks; i++)
        {
            MonthCalendarCells.Add(new CalendarDayCell(
                null,
                string.Empty,
                Colors.Transparent,
                Colors.Transparent,
                Colors.Transparent,
                false));
        }

        var daysInMonth = DateTime.DaysInMonth(_displayYear, _displayMonth);
        for (var d = 1; d <= daysInMonth; d++)
        {
            var date = new DateOnly(_displayYear, _displayMonth, d);
            var level = _activityDayMap.TryGetValue(date, out var day) ? day.IntensityLevel : 0;
            var isSelected = _selectedActivityDate == date;
            var bg = ActivityHeatmapDrawable.GetLevelColor(level);
            var text = level >= 3 ? Color.FromArgb("#0F0F10") : Color.FromArgb("#F2F2F3");
            var border = isSelected ? Color.FromArgb("#F2F2F3") : Color.FromArgb("#2A2A2E");

            MonthCalendarCells.Add(new CalendarDayCell(
                date,
                d.ToString(CultureInfo.InvariantCulture),
                bg,
                text,
                border,
                true));
        }

        CalendarUpdated?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshSelectedDayDetails()
    {
        SelectedDaySessions.Clear();
        if (!_selectedActivityDate.HasValue)
        {
            SelectedDayTitle = "Wybierz dzień";
            SelectedDaySummary = "Dotknij dnia na mapie lub w kalendarzu.";
            HasSelectedDaySessions = false;
            return;
        }

        var date = _selectedActivityDate.Value;
        SelectedDayTitle = date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        if (!_activityDayMap.TryGetValue(date, out var day) || day.SessionCount == 0)
        {
            SelectedDaySummary = "Brak treningów tego dnia.";
            HasSelectedDaySessions = false;
            return;
        }

        SelectedDaySummary = $"{PlanListItem.FormatCount(day.SessionCount, "trening", "treningi", "treningów")} · {PlanListItem.FormatCount(day.WorkingSetsCount, "seria robocza", "serie robocze", "serii roboczych")}";
        var idSet = day.SessionIds.ToHashSet();

        foreach (var item in CompletedSessions.Where(s => idSet.Contains(s.Id)))
            SelectedDaySessions.Add(item);

        HasSelectedDaySessions = SelectedDaySessions.Count > 0;
    }

    private async Task LoadMeasurementsAsync()
    {
        _allMeasurements = await _database.GetBodyMeasurementsAsync();
        MeasurementItems.Clear();

        foreach (var m in _allMeasurements)
        {
            var parts = new List<string>();
            if (m.WeightKg.HasValue) parts.Add($"Waga {WeightParser.FormatKg(m.WeightKg.Value)} kg");
            if (m.WaistCm.HasValue) parts.Add($"Pas {WeightParser.FormatKg(m.WaistCm.Value)} cm");
            if (m.ChestCm.HasValue) parts.Add($"Klatka {WeightParser.FormatKg(m.ChestCm.Value)} cm");
            if (m.BicepCm.HasValue) parts.Add($"Biceps {WeightParser.FormatKg(m.BicepCm.Value)} cm");
            if (m.ThighCm.HasValue) parts.Add($"Udo {WeightParser.FormatKg(m.ThighCm.Value)} cm");
            if (m.HipsCm.HasValue) parts.Add($"Biodra {WeightParser.FormatKg(m.HipsCm.Value)} cm");

            var summary = parts.Count > 0 ? string.Join(" · ", parts) : "Tylko notatka";
            MeasurementItems.Add(new BodyMeasurementListItem(
                m,
                m.MeasuredAtUtc.ToLocalTime().ToString("dd.MM.yyyy · HH:mm", CultureInfo.InvariantCulture),
                summary,
                m.Note));
        }

        HasNoMeasurements = MeasurementItems.Count == 0;
        RefreshBodyMetricsView();
    }

    [RelayCommand] private void ShowExercisesSection() => ActiveSection = ProgressSection.Exercises;
    [RelayCommand] private void ShowActivitySection() => ActiveSection = ProgressSection.Activity;
    [RelayCommand] private void ShowMeasurementsSection() => ActiveSection = ProgressSection.Measurements;

    [RelayCommand] private void SelectMaxWeight() => SelectedMetric = ProgressMetric.MaxWeight;
    [RelayCommand] private void SelectOneRm() => SelectedMetric = ProgressMetric.EstimatedOneRepMax;
    [RelayCommand] private void SelectVolume() => SelectedMetric = ProgressMetric.WorkingVolume;

    [RelayCommand] private void SelectRange1M() => SelectedDateRange = DateRangeFilter.OneMonth;
    [RelayCommand] private void SelectRange3M() => SelectedDateRange = DateRangeFilter.ThreeMonths;
    [RelayCommand] private void SelectRange6M() => SelectedDateRange = DateRangeFilter.SixMonths;
    [RelayCommand] private void SelectRange1Y() => SelectedDateRange = DateRangeFilter.OneYear;
    [RelayCommand] private void SelectRangeAll() => SelectedDateRange = DateRangeFilter.All;

    [RelayCommand]
    private void StartAddMeasurement()
    {
        _editingMeasurementId = 0;
        _editingMeasurementDateUtc = DateTimeOffset.UtcNow;
        MeasurementFormTitle = "Nowy pomiar";
        ClearMeasurementInputs();
        IsMeasurementFormVisible = true;
    }

    [RelayCommand]
    private void StartEditMeasurement(BodyMeasurementListItem? item)
    {
        if (item is null)
            return;

        var m = item.Entity;
        _editingMeasurementId = m.Id;
        _editingMeasurementDateUtc = m.MeasuredAtUtc;
        MeasurementFormTitle = "Edytuj pomiar";
        InputWeight = m.WeightKg.HasValue ? WeightParser.FormatKg(m.WeightKg.Value) : string.Empty;
        InputWaist = m.WaistCm.HasValue ? WeightParser.FormatKg(m.WaistCm.Value) : string.Empty;
        InputChest = m.ChestCm.HasValue ? WeightParser.FormatKg(m.ChestCm.Value) : string.Empty;
        InputBicep = m.BicepCm.HasValue ? WeightParser.FormatKg(m.BicepCm.Value) : string.Empty;
        InputThigh = m.ThighCm.HasValue ? WeightParser.FormatKg(m.ThighCm.Value) : string.Empty;
        InputHips = m.HipsCm.HasValue ? WeightParser.FormatKg(m.HipsCm.Value) : string.Empty;
        InputMeasurementNote = m.Note ?? string.Empty;
        IsMeasurementFormVisible = true;
    }

    [RelayCommand]
    private void CancelMeasurementForm() => IsMeasurementFormVisible = false;

    [RelayCommand]
    private async Task SaveMeasurementAsync()
    {
        if (_isBusy || Shell.Current is null)
            return;

        if (!TryParseOptionalPositive(InputWeight, "Waga", out var weight) ||
            !TryParseOptionalPositive(InputWaist, "Pas", out var waist) ||
            !TryParseOptionalPositive(InputChest, "Klatka", out var chest) ||
            !TryParseOptionalPositive(InputBicep, "Biceps", out var bicep) ||
            !TryParseOptionalPositive(InputThigh, "Udo", out var thigh) ||
            !TryParseOptionalPositive(InputHips, "Biodra", out var hips))
        {
            await Shell.Current.DisplayAlertAsync("Błędna wartość", "Wpisz dodatnią liczbę (przecinek lub kropka).", "OK");
            return;
        }

        _isBusy = true;
        try
        {
            var entity = new BodyMeasurementEntity
            {
                Id = _editingMeasurementId,
                MeasuredAtUtc = _editingMeasurementId == 0 ? DateTimeOffset.UtcNow : _editingMeasurementDateUtc,
                WeightKg = weight,
                WaistCm = waist,
                ChestCm = chest,
                BicepCm = bicep,
                ThighCm = thigh,
                HipsCm = hips,
                Note = string.IsNullOrWhiteSpace(InputMeasurementNote) ? null : InputMeasurementNote.Trim()
            };

            await _database.SaveBodyMeasurementAsync(entity);
            IsMeasurementFormVisible = false;
            await LoadMeasurementsAsync();
        }
        catch (ArgumentException ex)
        {
            await Shell.Current.DisplayAlertAsync("Brak danych", ex.Message, "OK");
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private async Task DeleteMeasurementAsync(BodyMeasurementListItem? item)
    {
        if (_isBusy || item is null || Shell.Current is null)
            return;

        _isBusy = true;
        try
        {
            var confirmed = await Shell.Current.DisplayAlertAsync(
                "Usuń pomiar",
                $"Usunąć pomiar z dnia {item.DateText}?",
                "Usuń",
                "Anuluj");

            if (!confirmed)
                return;

            await _database.DeleteBodyMeasurementAsync(item.Entity.Id);
            await LoadMeasurementsAsync();
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private Task OpenSessionDetailAsync(SessionHistoryItem? item) =>
        item is null || Shell.Current is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync($"sessiondetail?sessionId={item.Id}");

    [RelayCommand]
    private async Task DeleteSessionAsync(SessionHistoryItem? item)
    {
        if (_isBusy || item is null || Shell.Current is null)
            return;

        _isBusy = true;
        try
        {
            var confirmed = await Shell.Current.DisplayAlertAsync(
                "Usuń sesję",
                $"Usunąć trening „{item.Title}” z dnia {item.DateText}?",
                "Usuń",
                "Anuluj");

            if (!confirmed)
                return;

            await _database.DeleteSessionAsync(item.Id);
            _isBusy = false;
            await LoadAsync();
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task RefreshChartAndRecordsAsync()
    {
        var version = Interlocked.Increment(ref _chartRequestVersion);

        if (SelectedExercise is null)
        {
            HasRecords = false;
            PrMaxWeightText = "— kg";
            PrMaxWeightSubText = Exercises.Count == 0 ? "brak ćwiczeń" : "brak wybranego ćwiczenia";
            PrOneRmText = "— kg";
            PrVolumeText = "— kg";
            ChartDrawable.Points = [];
            ChartHintText = Exercises.Count == 0
                ? "Nie masz jeszcze ćwiczeń. Dodaj je w zakładce Plany albo w trakcie treningu."
                : "Wybierz ćwiczenie powyżej, aby zobaczyć wykres zmian.";
            ShowChartHint = true;
            ChartUpdated?.Invoke(this, EventArgs.Empty);
            return;
        }

        List<WorkoutSetEntity> sets;
        try
        {
            sets = await _database.GetCompletedSetsForExerciseAsync(SelectedExercise.Id);
        }
        catch
        {
            return;
        }

        if (version != Volatile.Read(ref _chartRequestVersion))
            return;

        var pr = _calculator.CalculatePersonalRecords(_completedSessions, sets);

        if (pr is null)
        {
            HasRecords = false;
            PrMaxWeightText = "— kg";
            PrMaxWeightSubText = "brak ukończonych serii";
            PrOneRmText = "— kg";
            PrVolumeText = "— kg";
        }
        else
        {
            HasRecords = true;
            PrMaxWeightText = $"{WeightParser.FormatKg(pr.MaxWeightKg)} kg";
            PrMaxWeightSubText = PlanListItem.FormatCount(pr.BestRepsAtMaxWeight, "powtórzenie", "powtórzenia", "powtórzeń");
            PrOneRmText = $"{WeightParser.FormatKg(pr.BestEstimatedOneRepMaxKg)} kg";
            PrVolumeText = $"{WeightParser.FormatKg(pr.BestSessionVolumeKg)} kg";
        }

        var points = _calculator.BuildProgressSeries(_completedSessions, sets, SelectedMetric);
        ChartDrawable.Points = points;
        ChartDrawable.LineColor = MetricAccentColor;
        ChartDrawable.UnitSuffix = "kg";
        ChartDrawable.DateFormat = "dd.MM";

        if (points.Count == 0)
        {
            ChartHintText = "Brak ukończonych serii roboczych dla tego ćwiczenia.";
            ShowChartHint = true;
        }
        else if (points.Count == 1)
        {
            ChartHintText = "Zapisz jeszcze 1 sesję, aby zobaczyć linię trendu.";
            ShowChartHint = true;
        }
        else
        {
            ChartHintText = string.Empty;
            ShowChartHint = false;
        }

        ChartUpdated?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshBodyMetricsView()
    {
        var metric = SelectedBodyMetricOption?.Type ?? BodyMetricType.WeightKg;
        var unit = BodyMetricsCalculator.GetUnit(metric);
        BodyLatestLabel = BodyMetricsCalculator.GetPolishLabel(metric).ToUpperInvariant();

        var stats = _bodyCalculator.CalculateStats(_allMeasurements, metric, SelectedDateRange);

        if (!stats.LatestValue.HasValue)
        {
            BodyLatestValueText = $"— {unit}";
            BodyDeltaPrevText = "brak wpisów";
            BodyDeltaPrevColor = Color.FromArgb("#76767F");
            BodyDeltaPeriodText = "—";
        }
        else
        {
            BodyLatestValueText = $"{WeightParser.FormatKg(stats.LatestValue.Value)} {unit}";
            if (stats.DeltaFromPrevious.HasValue)
            {
                var d = stats.DeltaFromPrevious.Value;
                if (Math.Abs(d) < 0.001)
                {
                    BodyDeltaPrevText = "bez zmiany wobec ostatniego";
                    BodyDeltaPrevColor = Color.FromArgb("#76767F");
                }
                else
                {
                    var abs = WeightParser.FormatKg(Math.Abs(d));
                    BodyDeltaPrevText = d > 0
                        ? $"+{abs} {unit} więcej niż ostatnio"
                        : $"-{abs} {unit} mniej niż ostatnio";
                    BodyDeltaPrevColor = Color.FromArgb("#34D399");
                }
            }
            else
            {
                BodyDeltaPrevText = "pierwszy wpis";
                BodyDeltaPrevColor = Color.FromArgb("#76767F");
            }

            BodyDeltaPeriodText = stats.DeltaInPeriod.HasValue
                ? $"{(stats.DeltaInPeriod.Value > 0 ? "+" : string.Empty)}{WeightParser.FormatKg(stats.DeltaInPeriod.Value)} {unit}"
                : "—";
        }

        BodyChartDrawable.Points = stats.Points
            .Select(p => new ProgressPointDto(p.MeasuredAtUtc, p.MeasurementId, p.Value))
            .ToList();
        BodyChartDrawable.UnitSuffix = unit;
        BodyChartDrawable.LineColor = Color.FromArgb("#60A5FA");
        BodyChartDrawable.DateFormat = SelectedDateRange is DateRangeFilter.OneYear or DateRangeFilter.All
            ? "dd.MM.yy"
            : "dd.MM";

        if (stats.Points.Count == 0)
        {
            BodyChartHintText = "Brak pomiarów tej metryki w wybranym zakresie.";
            ShowBodyChartHint = true;
        }
        else if (stats.Points.Count == 1)
        {
            BodyChartHintText = "Dodaj jeszcze 1 pomiar, aby zobaczyć trend.";
            ShowBodyChartHint = true;
        }
        else
        {
            BodyChartHintText = string.Empty;
            ShowBodyChartHint = false;
        }

        BodyChartUpdated?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateSectionTabStyles()
    {
        var activeBg = Color.FromArgb("#212124");
        var activeText = Color.FromArgb("#F2F2F3");
        var inactiveBg = Colors.Transparent;
        var inactiveText = Color.FromArgb("#9A9AA2");

        SectionExercisesBg = ActiveSection == ProgressSection.Exercises ? activeBg : inactiveBg;
        SectionExercisesText = ActiveSection == ProgressSection.Exercises ? activeText : inactiveText;
        SectionActivityBg = ActiveSection == ProgressSection.Activity ? activeBg : inactiveBg;
        SectionActivityText = ActiveSection == ProgressSection.Activity ? activeText : inactiveText;
        SectionMeasurementsBg = ActiveSection == ProgressSection.Measurements ? activeBg : inactiveBg;
        SectionMeasurementsText = ActiveSection == ProgressSection.Measurements ? activeText : inactiveText;
    }

    private void UpdateMetricTabStyles()
    {
        var activeBg = Color.FromArgb("#212124");
        var activeText = Color.FromArgb("#F2F2F3");
        var inactiveBg = Colors.Transparent;
        var inactiveText = Color.FromArgb("#9A9AA2");

        MaxWeightTabBg = SelectedMetric == ProgressMetric.MaxWeight ? activeBg : inactiveBg;
        MaxWeightTabText = SelectedMetric == ProgressMetric.MaxWeight ? activeText : inactiveText;
        OneRmTabBg = SelectedMetric == ProgressMetric.EstimatedOneRepMax ? activeBg : inactiveBg;
        OneRmTabText = SelectedMetric == ProgressMetric.EstimatedOneRepMax ? activeText : inactiveText;
        VolumeTabBg = SelectedMetric == ProgressMetric.WorkingVolume ? activeBg : inactiveBg;
        VolumeTabText = SelectedMetric == ProgressMetric.WorkingVolume ? activeText : inactiveText;

        (MetricLabel, MetricAccentColor) = SelectedMetric switch
        {
            ProgressMetric.MaxWeight => ("Największy ciężar", Color.FromArgb("#F59E0B")),
            ProgressMetric.WorkingVolume => ("Łączny ciężar", Color.FromArgb("#60A5FA")),
            _ => ("Maks na 1 powtórzenie", Color.FromArgb("#34D399"))
        };
    }

    private void UpdateDateRangeTabStyles()
    {
        var activeBg = Color.FromArgb("#212124");
        var activeText = Color.FromArgb("#F2F2F3");
        var inactiveBg = Colors.Transparent;
        var inactiveText = Color.FromArgb("#9A9AA2");

        Range1MBg = SelectedDateRange == DateRangeFilter.OneMonth ? activeBg : inactiveBg;
        Range1MText = SelectedDateRange == DateRangeFilter.OneMonth ? activeText : inactiveText;
        Range3MBg = SelectedDateRange == DateRangeFilter.ThreeMonths ? activeBg : inactiveBg;
        Range3MText = SelectedDateRange == DateRangeFilter.ThreeMonths ? activeText : inactiveText;
        Range6MBg = SelectedDateRange == DateRangeFilter.SixMonths ? activeBg : inactiveBg;
        Range6MText = SelectedDateRange == DateRangeFilter.SixMonths ? activeText : inactiveText;
        Range1YBg = SelectedDateRange == DateRangeFilter.OneYear ? activeBg : inactiveBg;
        Range1YText = SelectedDateRange == DateRangeFilter.OneYear ? activeText : inactiveText;
        RangeAllBg = SelectedDateRange == DateRangeFilter.All ? activeBg : inactiveBg;
        RangeAllText = SelectedDateRange == DateRangeFilter.All ? activeText : inactiveText;
    }

    private void ClearMeasurementInputs()
    {
        InputWeight = string.Empty;
        InputWaist = string.Empty;
        InputChest = string.Empty;
        InputBicep = string.Empty;
        InputThigh = string.Empty;
        InputHips = string.Empty;
        InputMeasurementNote = string.Empty;
    }

    private static bool TryParseOptionalPositive(string? text, string _, out double? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;

        if (!WeightParser.TryParseKg(text, out var parsed) || parsed <= 0)
            return false;

        value = parsed;
        return true;
    }
}
