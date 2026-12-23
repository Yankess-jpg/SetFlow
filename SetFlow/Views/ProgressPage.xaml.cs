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
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.ChartUpdated += OnChartUpdated;
        _viewModel.BodyChartUpdated += OnBodyChartUpdated;
        _viewModel.HeatmapUpdated += OnHeatmapUpdated;
        await _viewModel.LoadAsync();
    }

    protected override void OnDisappearing()
    {
        _viewModel.ChartUpdated -= OnChartUpdated;
        _viewModel.BodyChartUpdated -= OnBodyChartUpdated;
        _viewModel.HeatmapUpdated -= OnHeatmapUpdated;
        base.OnDisappearing();
    }

    private void OnChartUpdated(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(() => ChartView.Invalidate());

    private void OnBodyChartUpdated(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(() => BodyChartView.Invalidate());

    private void OnHeatmapUpdated(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(() => HeatmapView.Invalidate());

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
