using SetFlow.Core.Models;
using SetFlow.ViewModels;

namespace SetFlow.Views;

public partial class PlanEditorPage : ContentPage
{
    private readonly PlanEditorViewModel _viewModel;

    public PlanEditorPage(PlanEditorViewModel viewModel)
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

    private void OnMoveUpClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: PlanExerciseRowViewModel row })
            _viewModel.MoveUpCommand.Execute(row);
    }

    private void OnMoveDownClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: PlanExerciseRowViewModel row })
            _viewModel.MoveDownCommand.Execute(row);
    }

    private void OnRemoveClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: PlanExerciseRowViewModel row })
            _viewModel.RemoveExerciseCommand.Execute(row);
    }

    private void OnDecrementSetsClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: PlanExerciseRowViewModel row })
            _viewModel.DecrementSetsCommand.Execute(row);
    }

    private void OnIncrementSetsClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: PlanExerciseRowViewModel row })
            _viewModel.IncrementSetsCommand.Execute(row);
    }

    private void OnDecreaseRestClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: PlanExerciseRowViewModel row })
            _viewModel.DecreaseRestCommand.Execute(row);
    }

    private void OnIncreaseRestClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: PlanExerciseRowViewModel row })
            _viewModel.IncreaseRestCommand.Execute(row);
    }

    private void OnExerciseSuggestionTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: ExerciseEntity exercise })
            _viewModel.SelectExerciseSuggestionCommand.Execute(exercise);
    }
}
