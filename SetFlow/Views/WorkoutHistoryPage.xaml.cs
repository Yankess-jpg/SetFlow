using SetFlow.ViewModels;

namespace SetFlow.Views;

public partial class WorkoutHistoryPage : ContentPage
{
    private readonly WorkoutHistoryViewModel _viewModel;

    public WorkoutHistoryPage(WorkoutHistoryViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await _viewModel.LoadAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Błąd odczytu", ex.Message, "OK");
        }
    }

    private void OnSessionTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: SessionHistoryItem item })
            _viewModel.OpenSessionDetailCommand.Execute(item);
    }

    private void OnDeleteSessionTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: SessionHistoryItem item })
            _viewModel.DeleteSessionCommand.Execute(item);
    }
}
