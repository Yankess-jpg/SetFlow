using SetFlow.Core.Models;
using SetFlow.Core.Services;
using SetFlow.Views;

namespace SetFlow.Services;

public sealed class ExercisePickerService
{
    private readonly IDatabaseService _database;

    public ExercisePickerService(IDatabaseService database)
    {
        _database = database;
    }

    public async Task<ExerciseEntity?> PickAsync()
    {
        if (Shell.Current is null)
            return null;

        var vm = new ViewModels.ExercisePickerViewModel(_database);
        var tcs = new TaskCompletionSource<ExerciseEntity?>();
        vm.AttachCompletionSource(tcs);

        var page = new ExercisePickerPage(vm);
        await Shell.Current.Navigation.PushModalAsync(page);

        var result = await tcs.Task;

        if (Shell.Current.Navigation.ModalStack.Contains(page))
            await Shell.Current.Navigation.PopModalAsync();

        return result;
    }
}
