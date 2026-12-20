using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NePerformance.Mobile.Services;

namespace NePerformance.Mobile.ViewModels;

public partial class LoginViewModel(AuthService auth, ApiClient api) : BaseViewModel
{
    [ObservableProperty] public partial string Email { get; set; } = "";
    [ObservableProperty] public partial string Password { get; set; } = "";
    [ObservableProperty] public partial bool ShowServer { get; set; }
    [ObservableProperty] public partial string ServerUrl { get; set; } = api.BaseUrl;

    [RelayCommand]
    private void ToggleServer() => ShowServer = !ShowServer;

    [RelayCommand]
    private Task LoginAsync() => RunAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            Error = "Fyll i mejl och lösenord.";
            return;
        }
        if (!string.IsNullOrWhiteSpace(ServerUrl)) api.BaseUrl = ServerUrl.Trim();
        await auth.LoginAsync(Email, Password);
        Password = "";
        await Shell.Current.GoToAsync("//main/home");
    });
}
