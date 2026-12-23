using SetFlow.Core.Models;
using SetFlow.ViewModels;

namespace SetFlow.Views;

public partial class WorkoutPage : ContentPage
{
    private readonly WorkoutViewModel _viewModel;
    private IDispatcherTimer? _uiTimer;
    private bool _isVisible;

    public WorkoutPage(WorkoutViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _isVisible = true;
        _viewModel.OnPageAppearing();
        try
        {
            await _viewModel.LoadAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Błąd odczytu", ex.Message, "OK");
        }

        if (_isVisible)
            StartUiTimer();
    }

    protected override void OnDisappearing()
    {
        _isVisible = false;
        StopUiTimer();
        _viewModel.OnPageDisappearing();
        base.OnDisappearing();
    }

    private void StartUiTimer()
    {
        if (_uiTimer is null)
        {
            _uiTimer = Dispatcher.CreateTimer();
            _uiTimer.Interval = TimeSpan.FromMilliseconds(500);
            _uiTimer.Tick += (_, _) => _viewModel.TickTimer();
        }

        if (!_uiTimer.IsRunning)
            _uiTimer.Start();
    }

    private void StopUiTimer()
    {
        _uiTimer?.Stop();
    }

    private void OnStartPlanTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: StartPlanOption option })
            _viewModel.StartFromPlanCommand.Execute(option);
    }

    private void OnToggleCompletedClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: WorkoutSetRowViewModel row })
            row.ToggleCompleted();
    }

    private void OnWeightEntryUnfocused(object? sender, FocusEventArgs e)
    {
        if (sender is BindableObject { BindingContext: WorkoutSetRowViewModel row })
            row.CommitPendingInputs();
    }

    private void OnSetOptionsClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: WorkoutSetRowViewModel row })
            _viewModel.OpenSetOptionsCommand.Execute(row);
    }

    private void OnAddSetClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: WorkoutExerciseGroupViewModel group })
            _viewModel.AddSetCommand.Execute(group);
    }

    private void OnExerciseOptionsClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: WorkoutExerciseGroupViewModel group })
            _viewModel.OpenExerciseOptionsCommand.Execute(group);
    }

    private void OnExerciseSuggestionTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: ExerciseEntity exercise })
            _viewModel.SelectExerciseSuggestionCommand.Execute(exercise);
    }
}
