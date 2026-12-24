using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Repbase.Controls;
using Repbase.Core.Helpers;
using Repbase.Core.Models;
using Repbase.Core.Services;
using Repbase.Helpers;
using Repbase.Services;

namespace Repbase.ViewModels;

public sealed record CalendarDayCell(
    DateOnly? Date,
    string DayText,
    Color BackgroundColor,
    Color TextColor,
    Color BorderColor,
    bool IsInteractive);

public partial class ActivityCalendarViewModel : ObservableObject
{
    private readonly IDatabaseService _database;
    private readonly ProgressCalculator _calculator;
    private readonly ActivityCalendarCalculator _activityCalculator;
    private readonly ISettingsService _settings;

    private List<WorkoutSessionEntity> _completedSessions = [];
    private List<WorkoutSetEntity> _allSets = [];
    private Dictionary<int, ExerciseEntity> _exerciseMap = [];
    private Dictionary<DateOnly, ActivityDayDto> _activityDayMap = [];
    private List<SessionHistoryItem> _sessionItems = [];
    private int _displayYear;
    private int _displayMonth;
    private DateOnly? _selectedActivityDate;
    private bool _isLoading;

    public ActivityHeatmapDrawable HeatmapDrawable { get; } = new();
    public event EventHandler? HeatmapUpdated;
    public event EventHandler? CalendarUpdated;

    public ObservableCollection<CalendarDayCell> MonthCalendarCells { get; } = [];
    public ObservableCollection<SessionHistoryItem> SelectedDaySessions { get; } = [];

    [ObservableProperty] public partial string CurrentDayStreakText { get; set; } = "0 dni";
    [ObservableProperty] public partial string LongestDayStreakText { get; set; } = "najdłużej: 0 dni";
    [ObservableProperty] public partial string CurrentWeeklyStreakText { get; set; } = "0 tygodni";
    [ObservableProperty] public partial string WeeklyGoalSubText { get; set; } = "cel: 3 na tydzień";
    [ObservableProperty] public partial string WorkoutsThisMonthText { get; set; } = "0";
    [ObservableProperty] public partial string MonthTitle { get; set; } = string.Empty;
    [ObservableProperty] public partial string SelectedDayTitle { get; set; } = "Wybierz dzień";
    [ObservableProperty] public partial string SelectedDaySummary { get; set; } = "Dotknij dnia na mapie lub w kalendarzu.";
    [ObservableProperty] public partial bool HasSelectedDaySessions { get; set; }

    public ActivityCalendarViewModel(
        IDatabaseService database,
        ProgressCalculator calculator,
        ActivityCalendarCalculator activityCalculator,
        ISettingsService settings)
    {
        _database = database;
        _calculator = calculator;
        _activityCalculator = activityCalculator;
        _settings = settings;

        var todayLocal = DateOnly.FromDateTime(DateTime.Now);
        _displayYear = todayLocal.Year;
        _displayMonth = todayLocal.Month;
        _selectedActivityDate = todayLocal;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (_isLoading)
            return;

        _isLoading = true;
        try
        {
            var exercises = await _database.GetExercisesAsync(includeArchived: true);
            _exerciseMap = exercises.ToDictionary(e => e.Id);
            _completedSessions = await _database.GetCompletedSessionsAsync();
            _allSets = await _database.GetSetsForSessionsAsync(_completedSessions.Select(s => s.Id).ToList());

            var setsBySession = _allSets
                .GroupBy(s => s.SessionId)
                .ToDictionary(g => g.Key, g => g.ToList());

            _sessionItems = _completedSessions.Select(session =>
            {
                var sets = setsBySession.TryGetValue(session.Id, out var sList) ? sList : [];
                var completedSets = sets.Count(s => s.IsCompleted);
                var volume = _calculator.CalculateWorkingVolume(sets);

                var accent = Color.FromArgb("#9A9AA2");
                var firstSet = sets.OrderBy(s => s.ExerciseOrder).FirstOrDefault();
                if (firstSet is not null && _exerciseMap.TryGetValue(firstSet.ExerciseId, out var ex))
                    accent = MuscleGroupUiHelper.GetAccentColor(ex.MuscleGroup);

                var localDate = (session.FinishedAtUtc ?? session.StartedAtUtc).ToLocalTime();
                return new SessionHistoryItem(
                    session.Id,
                    session.PlanNameSnapshot,
                    localDate.ToString("dd.MM.yyyy · HH:mm", CultureInfo.InvariantCulture),
                    $"{PlanListItem.FormatCount(completedSets, "seria", "serie", "serii")} · {WeightParser.FormatKg(volume)} kg",
                    accent);
            }).ToList();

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

    [RelayCommand]
    private Task OpenSessionDetailAsync(SessionHistoryItem? item) =>
        item is null || Shell.Current is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync($"sessiondetail?sessionId={item.Id}");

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
            _allSets,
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

        foreach (var item in _sessionItems.Where(s => idSet.Contains(s.Id)))
            SelectedDaySessions.Add(item);

        HasSelectedDaySessions = SelectedDaySessions.Count > 0;
    }
}
