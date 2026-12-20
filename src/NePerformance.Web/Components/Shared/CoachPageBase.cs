using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace NePerformance.Web.Components.Shared;

/// <summary>Bas för coachsidor: ger inloggad coachs användar-id.</summary>
public abstract class CoachPageBase : ComponentBase
{
    [CascadingParameter] private Task<AuthenticationState> AuthState { get; set; } = default!;

    protected string CoachId { get; private set; } = "";

    protected override async Task OnInitializedAsync()
    {
        var state = await AuthState;
        CoachId = state.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    }

    // Laddar i OnParametersSet så att sidan uppdateras även när bara route-parametern ändras.
    protected override Task OnParametersSetAsync() => LoadAsync();

    protected abstract Task LoadAsync();

    protected static string Ago(DateTime? utc)
    {
        if (utc is null) return "Aldrig";
        var d = DateTime.UtcNow - utc.Value;
        return d.TotalMinutes < 60 ? $"{Math.Max(1, (int)d.TotalMinutes)} min sedan"
             : d.TotalHours < 24 ? $"{(int)d.TotalHours} h sedan"
             : d.TotalDays < 2 ? "Igår"
             : $"{(int)d.TotalDays} dagar sedan";
    }

    protected static string Kg(decimal v) => v >= 1000 ? $"{v / 1000:0.#} t" : $"{v:0.#} kg";

    protected static readonly string[] SvDays = ["Sön", "Mån", "Tis", "Ons", "Tors", "Fre", "Lör"];
    protected static string Day(DayOfWeek? d) => d is null ? "Valfri dag" : SvDays[(int)d];
}
