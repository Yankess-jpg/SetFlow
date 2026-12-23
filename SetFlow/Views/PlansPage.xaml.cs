using SetFlow.ViewModels;

namespace SetFlow.Views;

public partial class PlansPage : ContentPage
{
    private readonly PlansViewModel _viewModel;

    public PlansPage(PlansViewModel viewModel)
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

    private void OnPlanTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: PlanListItem item })
            _viewModel.EditPlanCommand.Execute(item);
    }

    private void OnEditPlanTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: PlanListItem item })
            _viewModel.EditPlanCommand.Execute(item);
    }

    private void OnDeletePlanTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: PlanListItem item })
            _viewModel.DeletePlanCommand.Execute(item);
    }

    private void OnStartPlanClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: PlanListItem item })
            _viewModel.StartPlanCommand.Execute(item);
    }
}
