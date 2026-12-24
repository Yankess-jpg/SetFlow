using Repbase.ViewModels;

namespace Repbase.Views;

public partial class ExercisePickerPage : ContentPage
{
    public ExercisePickerViewModel ViewModel { get; }

    public ExercisePickerPage(ExercisePickerViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = ViewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await ViewModel.LoadAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Błąd odczytu", ex.Message, "OK");
        }
    }

    protected override bool OnBackButtonPressed()
    {
        ViewModel.CompleteCancelled();
        return base.OnBackButtonPressed();
    }

    private void OnFilterChipTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: ExerciseFilterChip chip })
            ViewModel.SelectFilterChipCommand.Execute(chip);
    }

    private void OnNewMuscleChipTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: SelectableMuscleChip chip })
            ViewModel.SelectNewMuscleGroupCommand.Execute(chip);
    }

    private void OnExistingTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: ExercisePickerRow row })
            ViewModel.PickExistingCommand.Execute(row);
    }

    private void OnOpenCustomFormClicked(object? sender, EventArgs e)
    {
        ViewModel.OpenCustomFormCommand.Execute(null);
        CustomNameEntry.Focus();
    }
}
