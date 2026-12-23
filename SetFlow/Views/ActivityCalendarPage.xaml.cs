using Microsoft.Maui.Controls.Shapes;
using SetFlow.ViewModels;

namespace SetFlow.Views;

public partial class ActivityCalendarPage : ContentPage
{
    private readonly ActivityCalendarViewModel _viewModel;

    public ActivityCalendarPage(ActivityCalendarViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        HeatmapView.Drawable = _viewModel.HeatmapDrawable;
        HeatmapView.SizeChanged += (_, _) => HeatmapView.Invalidate();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.HeatmapUpdated -= OnHeatmapUpdated;
        _viewModel.CalendarUpdated -= OnCalendarUpdated;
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
        _viewModel.HeatmapUpdated -= OnHeatmapUpdated;
        _viewModel.CalendarUpdated -= OnCalendarUpdated;
        base.OnDisappearing();
    }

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
}
