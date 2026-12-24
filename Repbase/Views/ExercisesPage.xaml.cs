using Repbase.ViewModels;

namespace Repbase.Views;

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

    private void OnFilterChipTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: ExerciseFilterChip chip })
            _viewModel.SelectFilterChipCommand.Execute(chip);
    }

    private void OnNoteTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: ExerciseListItem item })
            _viewModel.ShowNoteCommand.Execute(item);
    }

    private void OnEditTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: ExerciseListItem item })
            _viewModel.StartEditCommand.Execute(item);
    }

    private void OnDeleteTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: ExerciseListItem item })
            _viewModel.DeleteExerciseCommand.Execute(item);
    }
}
