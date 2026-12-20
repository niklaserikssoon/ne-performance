using NePerformance.Mobile.Pages;
using NePerformance.Mobile.Services;

namespace NePerformance.Mobile;

public partial class AppShell : Shell
{
    private readonly AuthService auth;
    private bool started;

    public AppShell(AuthService auth, ApiClient api)
    {
        InitializeComponent();
        this.auth = auth;
        Routing.RegisterRoute("workout", typeof(WorkoutDetailPage));
        Routing.RegisterRoute("session", typeof(SessionPage));

        // Utgången/ogiltig token → tillbaka till inloggning
        api.Unauthorized += () => MainThread.BeginInvokeOnMainThread(async () =>
        {
            auth.Logout();
            await GoToAsync("//login");
        });
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (started) return;
        started = true;
        try
        {
            if (await auth.TryRestoreAsync()) await GoToAsync("//main/home");
        }
        catch (Exception ex) { CrashLog.Save(ex, "Start"); }
    }
}
