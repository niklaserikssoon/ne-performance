using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using NePerformance.Mobile.Services;

namespace NePerformance.Mobile.ViewModels;

public abstract partial class BaseViewModel : ObservableObject
{
    public static readonly CultureInfo Sv = new("sv-SE");

    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial string? Error { get; set; }

    /// <summary>Kör en åtgärd med laddningsindikator och användarvänligt felmeddelande.</summary>
    protected async Task RunAsync(Func<Task> action, bool showBusy = true)
    {
        if (showBusy && IsBusy) return;
        try
        {
            if (showBusy) IsBusy = true;
            Error = null;
            await action();
        }
        catch (ApiException ex) { Error = ex.Message; }
        catch (Exception ex) { Error = "Något gick fel: " + ex.Message; CrashLog.Save(ex, GetType().Name); }
        finally { if (showBusy) IsBusy = false; }
    }

    protected static Task AlertAsync(string title, string message) =>
        Shell.Current.DisplayAlertAsync(title, message, "OK");

    public static string Kg(decimal v) => v >= 1000 ? $"{(v / 1000).ToString("0.#", Sv)} ton" : $"{v.ToString("0.#", Sv)} kg";
}
