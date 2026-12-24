using Repbase.ViewModels;

namespace Repbase.Views;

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

    private void OnStartPlanClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: StartPlanOption option })
            _viewModel.StartFromPlanCommand.Execute(option);
    }

    private void OnToggleCompletedTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: WorkoutSetRowViewModel row })
            row.ToggleCompleted();
    }

    private void OnWeightEntryUnfocused(object? sender, FocusEventArgs e)
    {
        if (sender is BindableObject { BindingContext: WorkoutSetRowViewModel row })
            row.CommitPendingInputs();
    }

    private void OnToggleSetDetailsTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: WorkoutSetRowViewModel row })
            row.ToggleExpanded();
    }

    private void OnToggleWarmupTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: WorkoutSetRowViewModel row })
            row.ToggleWarmup();
    }

    private void OnRemoveSetTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: WorkoutSetRowViewModel row })
            _viewModel.RemoveSetCommand.Execute(row);
    }

    private void OnEffortChipTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not BindableObject { BindingContext: SelectableEffortChip chip })
            return;

        var element = sender as Element;
        while (element is not null)
        {
            if (element.BindingContext is WorkoutSetRowViewModel row)
            {
                row.SelectEffort(chip.Value);
                return;
            }
            element = element.Parent;
        }
    }

    private void OnAddSetClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: WorkoutExerciseGroupViewModel group })
            _viewModel.AddSetCommand.Execute(group);
    }

    private void OnExerciseNoteTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: WorkoutExerciseGroupViewModel group })
            _viewModel.OpenExerciseNoteModalCommand.Execute(group);
    }

    private void OnExerciseOptionsTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: WorkoutExerciseGroupViewModel group })
            _viewModel.OpenExerciseOptionsCommand.Execute(group);
    }
}
