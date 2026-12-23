using SetFlow.ViewModels;

namespace SetFlow.Views;

public partial class SessionDetailPage : ContentPage
{
    private readonly SessionDetailViewModel _viewModel;

    public SessionDetailPage(SessionDetailViewModel viewModel)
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
}
