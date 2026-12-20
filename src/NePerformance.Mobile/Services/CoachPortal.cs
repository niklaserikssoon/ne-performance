namespace NePerformance.Mobile.Services;

/// <summary>Genväg från appen till coachportalen på webben (klienter, program, admin).</summary>
public static class CoachPortal
{
    public const string Url = "https://nep-web-jpd3w.azurewebsites.net/coach";

    public static async Task OpenAsync()
    {
        try { await Browser.Default.OpenAsync(Url, BrowserLaunchMode.SystemPreferred); }
        catch { await Shell.Current.DisplayAlertAsync("Coachportalen", Url, "OK"); }
    }
}
