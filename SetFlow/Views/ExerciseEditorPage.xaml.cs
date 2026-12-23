using SetFlow.ViewModels;

namespace SetFlow.Views;

public partial class ExerciseEditorPage : ContentPage
{
    private readonly ExerciseEditorViewModel _viewModel;

    public ExerciseEditorPage(ExerciseEditorViewModel viewModel)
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

    private void OnMuscleChipTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: SelectableMuscleChip chip })
            _viewModel.SelectMuscleChipCommand.Execute(chip);
    }
}
