using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Repbase.Controls;
using Repbase.Core.Helpers;
using Repbase.Core.Models;
using Repbase.Core.Services;

namespace Repbase.ViewModels;

public sealed record BodyMeasurementListItem(
    BodyMeasurementEntity Entity,
    string DateText,
    string SummaryText,
    string? Note)
{
    public bool HasNote => !string.IsNullOrWhiteSpace(Note);
}

public sealed record BodyMetricOption(BodyMetricType Type, string Label, string Unit);

public partial class BodyMetricsViewModel : ObservableObject
{
    private readonly IDatabaseService _database;
    private readonly BodyMetricsCalculator _bodyCalculator;

    private List<BodyMeasurementEntity> _allMeasurements = [];
    private int _editingMeasurementId;
    private DateTimeOffset _editingMeasurementDateUtc;
    private bool _isLoading;
    private bool _isBusy;

    public LineChartDrawable BodyChartDrawable { get; } = new() { LineColor = Color.FromArgb("#60A5FA") };
    public event EventHandler? BodyChartUpdated;

    public ObservableCollection<BodyMeasurementListItem> MeasurementItems { get; } = [];

    public IReadOnlyList<BodyMetricOption> BodyMetricOptions { get; } = Enum
        .GetValues<BodyMetricType>()
        .Select(t => new BodyMetricOption(t, BodyMetricsCalculator.GetPolishLabel(t), BodyMetricsCalculator.GetUnit(t)))
        .ToList();

    [ObservableProperty] public partial BodyMetricOption? SelectedBodyMetricOption { get; set; }
    [ObservableProperty] public partial DateRangeFilter SelectedDateRange { get; set; } = DateRangeFilter.ThreeMonths;
    [ObservableProperty] public partial string BodyLatestLabel { get; set; } = "Waga";
    [ObservableProperty] public partial string BodyLatestValueText { get; set; } = "—";
    [ObservableProperty] public partial string BodyDeltaPrevText { get; set; } = "brak wpisów";
    [ObservableProperty] public partial Color BodyDeltaPrevColor { get; set; } = Color.FromArgb("#76767F");
    [ObservableProperty] public partial string BodyDeltaPeriodText { get; set; } = "—";
    [ObservableProperty] public partial string BodyChartHintText { get; set; } = "Dodaj pierwszy pomiar, aby zobaczyć zmiany.";
    [ObservableProperty] public partial bool ShowBodyChartHint { get; set; } = true;
    [ObservableProperty] public partial bool HasNoMeasurements { get; set; } = true;

    [ObservableProperty] public partial Color Range1MBg { get; set; } = Colors.Transparent;
    [ObservableProperty] public partial Color Range1MText { get; set; } = Color.FromArgb("#9A9AA2");
    [ObservableProperty] public partial Color Range3MBg { get; set; } = Color.FromArgb("#212124");
    [ObservableProperty] public partial Color Range3MText { get; set; } = Color.FromArgb("#F2F2F3");
    [ObservableProperty] public partial Color Range6MBg { get; set; } = Colors.Transparent;
    [ObservableProperty] public partial Color Range6MText { get; set; } = Color.FromArgb("#9A9AA2");
    [ObservableProperty] public partial Color Range1YBg { get; set; } = Colors.Transparent;
    [ObservableProperty] public partial Color Range1YText { get; set; } = Color.FromArgb("#9A9AA2");
    [ObservableProperty] public partial Color RangeAllBg { get; set; } = Colors.Transparent;
    [ObservableProperty] public partial Color RangeAllText { get; set; } = Color.FromArgb("#9A9AA2");

    [ObservableProperty] public partial bool IsMeasurementFormVisible { get; set; }
    [ObservableProperty] public partial string MeasurementFormTitle { get; set; } = "Nowy pomiar";
    [ObservableProperty] public partial string InputWeight { get; set; } = string.Empty;
    [ObservableProperty] public partial string InputWaist { get; set; } = string.Empty;
    [ObservableProperty] public partial string InputChest { get; set; } = string.Empty;
    [ObservableProperty] public partial string InputBicep { get; set; } = string.Empty;
    [ObservableProperty] public partial string InputThigh { get; set; } = string.Empty;
    [ObservableProperty] public partial string InputHips { get; set; } = string.Empty;
    [ObservableProperty] public partial string InputMeasurementNote { get; set; } = string.Empty;

    public BodyMetricsViewModel(IDatabaseService database, BodyMetricsCalculator bodyCalculator)
    {
        _database = database;
        _bodyCalculator = bodyCalculator;
        SelectedBodyMetricOption = BodyMetricOptions[0];
    }

    partial void OnSelectedBodyMetricOptionChanged(BodyMetricOption? value) => RefreshBodyMetricsView();

    partial void OnSelectedDateRangeChanged(DateRangeFilter value)
    {
        UpdateDateRangeTabStyles();
        RefreshBodyMetricsView();
    }

    [RelayCommand] private void SelectRange1M() => SelectedDateRange = DateRangeFilter.OneMonth;
    [RelayCommand] private void SelectRange3M() => SelectedDateRange = DateRangeFilter.ThreeMonths;
    [RelayCommand] private void SelectRange6M() => SelectedDateRange = DateRangeFilter.SixMonths;
    [RelayCommand] private void SelectRange1Y() => SelectedDateRange = DateRangeFilter.OneYear;
    [RelayCommand] private void SelectRangeAll() => SelectedDateRange = DateRangeFilter.All;

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (_isLoading)
            return;

        _isLoading = true;
        try
        {
            await LoadMeasurementsInternalAsync();
        }
        finally
        {
            _isLoading = false;
        }
    }

    private async Task LoadMeasurementsInternalAsync()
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

        if (!TryParseOptionalPositive(InputWeight, out var weight) ||
            !TryParseOptionalPositive(InputWaist, out var waist) ||
            !TryParseOptionalPositive(InputChest, out var chest) ||
            !TryParseOptionalPositive(InputBicep, out var bicep) ||
            !TryParseOptionalPositive(InputThigh, out var thigh) ||
            !TryParseOptionalPositive(InputHips, out var hips))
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
            await LoadMeasurementsInternalAsync();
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
            await LoadMeasurementsInternalAsync();
        }
        finally
        {
            _isBusy = false;
        }
    }

    private void RefreshBodyMetricsView()
    {
        var metric = SelectedBodyMetricOption?.Type ?? BodyMetricType.WeightKg;
        var unit = BodyMetricsCalculator.GetUnit(metric);
        BodyLatestLabel = BodyMetricsCalculator.GetPolishLabel(metric);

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
            BodyChartHintText = "Dodaj jeszcze 1 pomiar, aby zobaczyć linię trendu.";
            ShowBodyChartHint = true;
        }
        else
        {
            BodyChartHintText = string.Empty;
            ShowBodyChartHint = false;
        }

        BodyChartUpdated?.Invoke(this, EventArgs.Empty);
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

    private static bool TryParseOptionalPositive(string? text, out double? value)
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
