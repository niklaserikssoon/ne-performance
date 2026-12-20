using Microsoft.Extensions.Logging;
using NePerformance.Mobile.Pages;
using NePerformance.Mobile.Services;
using NePerformance.Mobile.ViewModels;

namespace NePerformance.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        CrashLog.Install();
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        // Tjänster
        builder.Services.AddSingleton<ApiClient>();
        builder.Services.AddSingleton<AuthService>();
        builder.Services.AddSingleton<AppShell>();

        // Sidor + ViewModels
        builder.Services.AddTransient<LoginPage>().AddTransient<LoginViewModel>();
        builder.Services.AddTransient<HomePage>().AddTransient<HomeViewModel>();
        builder.Services.AddTransient<WorkoutsPage>().AddTransient<WorkoutsViewModel>();
        builder.Services.AddTransient<WorkoutDetailPage>().AddTransient<WorkoutDetailViewModel>();
        builder.Services.AddTransient<SessionPage>().AddTransient<SessionViewModel>();
        builder.Services.AddTransient<SchedulePage>().AddTransient<ScheduleViewModel>();
        builder.Services.AddTransient<ProgressPage>().AddTransient<ProgressViewModel>();
        builder.Services.AddTransient<ProfilePage>().AddTransient<ProfileViewModel>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
