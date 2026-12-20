using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NePerformance.Mobile.Services;
using NePerformance.Shared;

namespace NePerformance.Mobile.ViewModels;

public partial class DayViewModel(DateOnly date) : ObservableObject
{
    public DateOnly Date { get; } = date;
    public string DayNumber => Date.Day.ToString();
    public string DayName => Date.ToString("ddd", BaseViewModel.Sv).TrimEnd('.').ToUpperInvariant();
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Bg), nameof(Fg))] public partial bool IsSelected { get; set; }
    [ObservableProperty] public partial bool HasWorkout { get; set; }
    public Color Bg => IsSelected ? Color.FromArgb("#D7FF3F") : Color.FromArgb("#161616");
    public Color Fg => IsSelected ? Color.FromArgb("#0E0E0E") : Color.FromArgb("#F5F5F5");
}

public record ScheduleRow(ScheduleItemDto Item)
{
    public string Name => Item.Name;
    public string Sub => $"{Item.EstimatedMinutes} min · {(Item.Kind == SessionKind.PT ? "PT-pass" : "Eget pass")}";
    public string StatusText => Item.Status switch
    {
        SessionStatus.Completed => "Klart ✓", SessionStatus.Missed => "Missat",
        SessionStatus.InProgress => "Fortsätt", _ => "Starta"
    };
    public Color StatusColor => Item.Status switch
    {
        SessionStatus.Completed => Color.FromArgb("#D7FF3F"), SessionStatus.Missed => Color.FromArgb("#FF6B6B"),
        _ => Color.FromArgb("#F5F5F5")
    };
}

public partial class ScheduleViewModel(ApiClient api) : BaseViewModel
{
    private List<ScheduleItemDto> all = [];
    public ObservableCollection<DayViewModel> Days { get; } = [];
    public ObservableCollection<ScheduleRow> Items { get; } = [];
    [ObservableProperty] public partial string SelectedTitle { get; set; } = "";
    [ObservableProperty] public partial bool IsEmpty { get; set; }

    [RelayCommand]
    public Task LoadAsync() => RunAsync(async () =>
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var from = today.AddDays(-(((int)today.DayOfWeek + 6) % 7)); // måndag denna vecka
        var to = from.AddDays(13);
        all = await api.GetScheduleAsync(from, to) ?? [];
        var selected = Days.FirstOrDefault(d => d.IsSelected)?.Date ?? today;
        Days.Clear();
        for (var d = from; d <= to; d = d.AddDays(1))
            Days.Add(new DayViewModel(d) { HasWorkout = all.Any(i => i.Date == d) });
        Select(Days.First(d => d.Date == selected));
    });

    [RelayCommand]
    private void Select(DayViewModel day)
    {
        foreach (var d in Days) d.IsSelected = d == day;
        Items.Clear();
        foreach (var i in all.Where(i => i.Date == day.Date)) Items.Add(new ScheduleRow(i));
        IsEmpty = Items.Count == 0;
        var today = DateOnly.FromDateTime(DateTime.Today);
        SelectedTitle = day.Date == today ? "Dagens pass" : day.Date.ToString("dddd d MMMM", Sv);
    }

    [RelayCommand]
    private Task OpenAsync(ScheduleRow row) => row.Item switch
    {
        { SessionId: int sid } => Shell.Current.GoToAsync($"session?id={sid}"),
        { WorkoutTemplateId: int wid } => Shell.Current.GoToAsync($"workout?id={wid}"),
        _ => Task.CompletedTask
    };
}

public partial class HistoryRow(SessionHistoryDto dto, ApiClient api) : ObservableObject
{
    public SessionHistoryDto Dto { get; } = dto;
    public string Name => Dto.Name;
    public string Sub => $"{Dto.Date.ToLocalTime().ToString("ddd d MMM", BaseViewModel.Sv)} · {Dto.SetCount} set · {BaseViewModel.Kg(Dto.VolumeKg)}";
    public bool IsPrivate => Dto.Kind == SessionKind.Private;
    public bool HasComment => !string.IsNullOrEmpty(Dto.CoachComment);
    [ObservableProperty] public partial bool Shared { get; set; } = dto.SharedWithCoach;

    async partial void OnSharedChanged(bool value)
    {
        try { await api.ShareSessionAsync(Dto.Id, value); }
        catch { /* återställs vid nästa laddning */ }
    }
}

public partial class ProgressViewModel(ApiClient api) : BaseViewModel
{
    public ObservableCollection<PersonalRecordDto> Records { get; } = [];
    public ObservableCollection<HistoryRow> History { get; } = [];

    [RelayCommand]
    public Task LoadAsync() => RunAsync(async () =>
    {
        var records = await api.GetRecordsAsync() ?? [];
        var history = await api.GetHistoryAsync() ?? [];
        Records.Clear();
        foreach (var r in records.OrderByDescending(r => r.Estimated1Rm).Take(8)) Records.Add(r);
        History.Clear();
        foreach (var h in history) History.Add(new HistoryRow(h, api));
    });
}

public partial class ProfileViewModel(AuthService auth, ApiClient api) : BaseViewModel
{
    public string Name => auth.User?.FullName ?? "";
    public string Email => auth.User?.Email ?? "";
    public string Initials => auth.User?.Initials ?? "";
    public string Server => api.BaseUrl;
    public bool IsCoach => auth.User?.Role == Roles.Coach;
    public bool IsClient => auth.User is not null && !IsCoach;

    [RelayCommand]
    private Task OpenCoachPortalAsync() => CoachPortal.OpenAsync();

    public string Version => $"Version {AppInfo.Current.VersionString}";

    /// <summary>Paket, priser och kontakt – styrs av coachen i adminpanelen.</summary>
    [ObservableProperty] public partial ClientInfoDto? Info { get; set; }
    public bool HasPackages => Info?.Packages.Count > 0;
    public bool HasPhone => !string.IsNullOrEmpty(Info?.Phone);

    public void Refresh()
    {
        OnPropertyChanged(string.Empty);
        _ = RunAsync(async () => { Info = await api.GetInfoAsync(); OnPropertyChanged(string.Empty); }, showBusy: false);
    }

    [RelayCommand]
    private async Task EmailCoachAsync()
    {
        if (string.IsNullOrEmpty(Info?.ContactEmail)) return;
        try { await Launcher.Default.OpenAsync($"mailto:{Info.ContactEmail}"); } catch { await AlertAsync("Mejl", Info.ContactEmail); }
    }

    [RelayCommand]
    private async Task CallCoachAsync()
    {
        if (string.IsNullOrEmpty(Info?.Phone)) return;
        try { await Launcher.Default.OpenAsync($"tel:{new string(Info.Phone.Where(c => char.IsDigit(c) || c == '+').ToArray())}"); }
        catch { await AlertAsync("Telefon", Info.Phone); }
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        if (!await Shell.Current.DisplayAlertAsync("Logga ut", "Vill du logga ut?", "Logga ut", "Avbryt")) return;
        auth.Logout();
        await Shell.Current.GoToAsync("//login");
    }
}
