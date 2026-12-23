using SetFlow.Views;

namespace SetFlow;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        Routing.RegisterRoute("planeditor", typeof(PlanEditorPage));
        Routing.RegisterRoute("exercises", typeof(ExercisesPage));
        Routing.RegisterRoute("sessiondetail", typeof(SessionDetailPage));
    }
}
