using Microsoft.Extensions.Logging;
using Repbase.Core.Services;
using Repbase.Services;
using Repbase.ViewModels;
using Repbase.Views;

namespace Repbase;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

#if DEBUG
        builder.Logging.AddDebug();
#endif

        var dbPath = Path.Combine(FileSystem.AppDataDirectory, "repbase.db3");
        builder.Services.AddSingleton<IDatabaseService>(_ => new DatabaseService(dbPath));
        builder.Services.AddSingleton<ProgressCalculator>();
        builder.Services.AddSingleton<BodyMetricsCalculator>();
        builder.Services.AddSingleton<ActivityCalendarCalculator>();
        builder.Services.AddSingleton<ISettingsService, SettingsService>();
        builder.Services.AddSingleton<BackupService>();
        builder.Services.AddSingleton<ExercisePickerService>();
        builder.Services.AddSingleton<IVibrationService, VibrationService>();
        builder.Services.AddSingleton<ILocalNotificationService, LocalNotificationService>();
        builder.Services.AddSingleton<IRestTimerStateStore, PreferencesRestTimerStateStore>();
        builder.Services.AddSingleton<IRestTimerService>(sp =>
        {
            var settings = sp.GetRequiredService<ISettingsService>();
            return new RestTimerService(
                TimeProvider.System,
                sp.GetRequiredService<IVibrationService>(),
                sp.GetRequiredService<IRestTimerStateStore>(),
                () => settings.VibrationEnabled,
                sp.GetRequiredService<ILocalNotificationService>(),
                () => settings.SoundEnabled,
                () => settings.BackgroundNotificationEnabled);
        });

        builder.Services.AddTransient<WorkoutViewModel>();
        builder.Services.AddTransient<PlansViewModel>();
        builder.Services.AddTransient<PlanEditorViewModel>();
        builder.Services.AddTransient<ExercisesViewModel>();
        builder.Services.AddTransient<ExerciseEditorViewModel>();
        builder.Services.AddTransient<ProgressViewModel>();
        builder.Services.AddTransient<ExerciseProgressViewModel>();
        builder.Services.AddTransient<BodyMetricsViewModel>();
        builder.Services.AddTransient<ActivityCalendarViewModel>();
        builder.Services.AddTransient<WorkoutHistoryViewModel>();
        builder.Services.AddTransient<SessionDetailViewModel>();
        builder.Services.AddTransient<SettingsViewModel>();

        builder.Services.AddTransient<WorkoutPage>();
        builder.Services.AddTransient<PlansPage>();
        builder.Services.AddTransient<PlanEditorPage>();
        builder.Services.AddTransient<ExercisesPage>();
        builder.Services.AddTransient<ExerciseEditorPage>();
        builder.Services.AddTransient<ProgressPage>();
        builder.Services.AddTransient<ExerciseProgressPage>();
        builder.Services.AddTransient<BodyMetricsPage>();
        builder.Services.AddTransient<ActivityCalendarPage>();
        builder.Services.AddTransient<WorkoutHistoryPage>();
        builder.Services.AddTransient<SessionDetailPage>();
        builder.Services.AddTransient<SettingsPage>();

        return builder.Build();
    }
}
