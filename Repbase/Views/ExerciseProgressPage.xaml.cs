using Repbase.ViewModels;

namespace Repbase.Views;

public partial class ExerciseProgressPage : ContentPage
{
    private readonly ExerciseProgressViewModel _viewModel;

    public ExerciseProgressPage(ExerciseProgressViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        ChartView.Drawable = _viewModel.ChartDrawable;
        ChartView.SizeChanged += (_, _) => ChartView.Invalidate();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.ChartUpdated -= OnChartUpdated;
        _viewModel.ChartUpdated += OnChartUpdated;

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
        base.OnDisappearing();
    }

    private void OnChartUpdated(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(() => ChartView.Invalidate());
}
