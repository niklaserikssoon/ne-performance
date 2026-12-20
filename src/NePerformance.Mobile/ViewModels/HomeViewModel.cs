using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NePerformance.Mobile.Services;
using NePerformance.Shared;

namespace NePerformance.Mobile.ViewModels;

public partial class HomeViewModel(ApiClient api) : BaseViewModel
{
    [ObservableProperty] public partial ClientDashboardDto? Data { get; set; }
    [ObservableProperty] public partial bool IsRefreshing { get; set; }
    /// <summary>Aktiva meddelanden från coachen (Admin → Meddelanden i appen).</summary>
    [ObservableProperty] public partial List<AnnouncementDto> Announcements { get; set; } = [];
    public bool HasAnnouncements => Announcements.Count > 0;
    partial void OnAnnouncementsChanged(List<AnnouncementDto> value) => OnPropertyChanged(nameof(HasAnnouncements));

    public string Greeting => DateTime.Now.Hour switch { < 10 => "God morgon", < 18 => "Välkommen tillbaka", _ => "God kväll" };
    public string FirstName => Data?.User.FirstName ?? "";
    public string Initials => Data?.User.Initials ?? "";
    public string WeekText => Data is null ? "" : $"{Data.SessionsThisWeek} / {Math.Max(Data.SessionsTargetThisWeek, Data.SessionsThisWeek)}";
    public double WeekProgress => Data is null || Data.SessionsTargetThisWeek == 0 ? 0 : Math.Min(1, (double)Data.SessionsThisWeek / Data.SessionsTargetThisWeek);
    public string Volume => Data is null ? "–" : Kg(Data.VolumeThisWeekKg);
    public string Minutes => Data is null ? "–" : $"{Data.MinutesThisWeek / 60}h {Data.MinutesThisWeek % 60}m";
    public bool HasNext => Data?.NextWorkout is not null;
    public string NextName => Data?.NextWorkout?.Name ?? "";
    public string NextFocus => Data?.NextWorkout?.Focus ?? "";
    public string NextMinutes => $"{Data?.NextWorkout?.EstimatedMinutes ?? 0} min";
    public string NextDay
    {
        get
        {
            var first = Data?.Upcoming.FirstOrDefault(u => u.WorkoutTemplateId == Data.NextWorkout?.Id);
            if (first is null) return "Nästa pass";
            var today = DateOnly.FromDateTime(DateTime.Today);
            return first.Date == today ? "Idag" : first.Date == today.AddDays(1) ? "Imorgon" : first.Date.ToString("dddd", Sv);
        }
    }
    /// <summary>Coachen använder appen för sin egen träning – klienthantering sker på webben.</summary>
    public bool IsCoach => Data?.User.Role == Roles.Coach;
    public bool IsClient => Data is not null && !IsCoach;

    [RelayCommand]
    private Task OpenCoachPortalAsync() => CoachPortal.OpenAsync();

    public bool HasCoachComment => !string.IsNullOrEmpty(Data?.LatestCoachComment);
    public IEnumerable<ScheduleItemDto> Upcoming => Data?.Upcoming.Skip(1).Take(3) ?? [];
    public IEnumerable<PersonalRecordDto> Records => Data?.RecentRecords ?? [];

    partial void OnDataChanged(ClientDashboardDto? value) => OnPropertyChanged(string.Empty);

    [RelayCommand]
    public Task LoadAsync() => RunAsync(LoadAllAsync);

    private async Task LoadAllAsync()
    {
        Data = await api.GetDashboardAsync();
        // Meddelanden är ett tillägg – ett fel här ska inte stoppa startsidan.
        try { Announcements = (await api.GetInfoAsync())?.Announcements ?? []; } catch { }
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        await RunAsync(LoadAllAsync, showBusy: false);
        IsRefreshing = false;
    }

    [RelayCommand]
    private Task OpenNextAsync() =>
        Data?.NextWorkout is { } w ? Shell.Current.GoToAsync($"workout?id={w.Id}") : Task.CompletedTask;
}
