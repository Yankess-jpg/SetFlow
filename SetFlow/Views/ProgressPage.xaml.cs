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
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.ChartUpdated += OnChartUpdated;
        await _viewModel.LoadAsync();
    }

    protected override void OnDisappearing()
    {
        _viewModel.ChartUpdated -= OnChartUpdated;
        base.OnDisappearing();
    }

    private void OnChartUpdated(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() => ChartView.Invalidate());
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
}
