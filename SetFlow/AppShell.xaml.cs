using SetFlow.Views;

namespace SetFlow;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        Routing.RegisterRoute("planeditor", typeof(PlanEditorPage));
        Routing.RegisterRoute("exercises", typeof(ExercisesPage));
        Routing.RegisterRoute("exerciseeditor", typeof(ExerciseEditorPage));
        Routing.RegisterRoute("sessiondetail", typeof(SessionDetailPage));
        Routing.RegisterRoute("exerciseprogress", typeof(ExerciseProgressPage));
        Routing.RegisterRoute("bodymetrics", typeof(BodyMetricsPage));
        Routing.RegisterRoute("activitycalendar", typeof(ActivityCalendarPage));
        Routing.RegisterRoute("workouthistory", typeof(WorkoutHistoryPage));
    }
}
