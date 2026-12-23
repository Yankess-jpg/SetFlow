using SetFlow.ViewModels;

namespace SetFlow.Views;

public partial class BodyMetricsPage : ContentPage
{
    private readonly BodyMetricsViewModel _viewModel;

    public BodyMetricsPage(BodyMetricsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        BodyChartView.Drawable = _viewModel.BodyChartDrawable;
        BodyChartView.SizeChanged += (_, _) => BodyChartView.Invalidate();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.BodyChartUpdated -= OnBodyChartUpdated;
        _viewModel.BodyChartUpdated += OnBodyChartUpdated;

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
        _viewModel.BodyChartUpdated -= OnBodyChartUpdated;
        base.OnDisappearing();
    }

    private void OnBodyChartUpdated(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(() => BodyChartView.Invalidate());

    private void OnEditMeasurementTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: BodyMeasurementListItem item })
            _viewModel.StartEditMeasurementCommand.Execute(item);
    }

    private void OnDeleteMeasurementTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: BodyMeasurementListItem item })
            _viewModel.DeleteMeasurementCommand.Execute(item);
    }
}
