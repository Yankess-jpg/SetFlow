using SetFlow.ViewModels;

namespace SetFlow.Views;

public partial class ExercisesPage : ContentPage
{
    private readonly ExercisesViewModel _viewModel;

    public ExercisesPage(ExercisesViewModel viewModel)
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

    private void OnEditClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: ExerciseListItem item })
            _viewModel.StartEditCommand.Execute(item);
    }

    private void OnDeleteClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: ExerciseListItem item })
            _viewModel.DeleteExerciseCommand.Execute(item);
    }
}
