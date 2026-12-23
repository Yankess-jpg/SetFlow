using Microsoft.Maui.Controls.Shapes;
using SetFlow.ViewModels;

namespace SetFlow.Views;

public partial class ProgressPage : ContentPage
{
    private readonly ProgressViewModel _viewModel;

    public ProgressPage(ProgressViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        ChartView.Drawable = _viewModel.ChartDrawable;
        BodyChartView.Drawable = _viewModel.BodyChartDrawable;
        HeatmapView.Drawable = _viewModel.HeatmapDrawable;

        ChartView.SizeChanged += (_, _) => ChartView.Invalidate();
        BodyChartView.SizeChanged += (_, _) => BodyChartView.Invalidate();
        HeatmapView.SizeChanged += (_, _) => HeatmapView.Invalidate();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.ChartUpdated -= OnChartUpdated;
        _viewModel.BodyChartUpdated -= OnBodyChartUpdated;
        _viewModel.HeatmapUpdated -= OnHeatmapUpdated;
        _viewModel.CalendarUpdated -= OnCalendarUpdated;

        _viewModel.ChartUpdated += OnChartUpdated;
        _viewModel.BodyChartUpdated += OnBodyChartUpdated;
        _viewModel.HeatmapUpdated += OnHeatmapUpdated;
        _viewModel.CalendarUpdated += OnCalendarUpdated;

        try
        {
            await _viewModel.LoadAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Błąd odczytu", ex.Message, "OK");
        }
    }

    protected override void OnDisappearing()
    {
        _viewModel.ChartUpdated -= OnChartUpdated;
        _viewModel.BodyChartUpdated -= OnBodyChartUpdated;
        _viewModel.HeatmapUpdated -= OnHeatmapUpdated;
        _viewModel.CalendarUpdated -= OnCalendarUpdated;
        base.OnDisappearing();
    }

    private void OnChartUpdated(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(() => ChartView.Invalidate());

    private void OnBodyChartUpdated(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(() => BodyChartView.Invalidate());

    private void OnHeatmapUpdated(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(() => HeatmapView.Invalidate());

    private void OnCalendarUpdated(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(RebuildMonthCalendarGrid);

    private void RebuildMonthCalendarGrid()
    {
        MonthCalendarGrid.Children.Clear();
        var cells = _viewModel.MonthCalendarCells;
        for (var i = 0; i < cells.Count && i < 42; i++)
        {
            var cell = cells[i];
            var border = new Border
            {
                BackgroundColor = cell.BackgroundColor,
                Stroke = new SolidColorBrush(cell.BorderColor),
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(4) },
                HeightRequest = 40,
                Padding = 0,
                BindingContext = cell
            };

            if (cell.IsInteractive)
            {
                var tap = new TapGestureRecognizer();
                tap.Tapped += OnCalendarDayTapped;
                border.GestureRecognizers.Add(tap);
            }

            var dayLabel = new Label
            {
                Text = cell.DayText,
                TextColor = cell.TextColor,
                FontSize = 11,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center
            };
            dayLabel.SetDynamicResource(Label.FontFamilyProperty, "MonoFont");
            border.Content = dayLabel;

            Grid.SetRow(border, i / 7);
            Grid.SetColumn(border, i % 7);
            MonthCalendarGrid.Children.Add(border);
        }
    }

    private void OnHeatmapStartInteraction(object? sender, TouchEventArgs e)
    {
        if (e.Touches.Length > 0)
            _viewModel.OnHeatmapTapped(e.Touches[0]);
    }

    private void OnCalendarDayTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: CalendarDayCell cell })
            _viewModel.SelectCalendarDayCommand.Execute(cell);
    }

    private void OnSessionTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: SessionHistoryItem item })
            _viewModel.OpenSessionDetailCommand.Execute(item);
    }

    private void OnDeleteSessionClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: SessionHistoryItem item })
            _viewModel.DeleteSessionCommand.Execute(item);
    }

    private void OnEditMeasurementClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: BodyMeasurementListItem item })
            _viewModel.StartEditMeasurementCommand.Execute(item);
    }

    private void OnDeleteMeasurementClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: BodyMeasurementListItem item })
            _viewModel.DeleteMeasurementCommand.Execute(item);
    }
}
