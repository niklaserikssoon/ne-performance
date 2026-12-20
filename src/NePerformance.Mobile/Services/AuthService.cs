using System.Text.Json;
using NePerformance.Shared;

namespace NePerformance.Mobile.Services;

/// <summary>Håller inloggad användare. Token sparas krypterat i SecureStorage.</summary>
public class AuthService(ApiClient api)
{
    private const string Key = "auth";
    public UserDto? User { get; private set; }

    public async Task<bool> TryRestoreAsync()
    {
        try
        {
            var json = await SecureStorage.Default.GetAsync(Key);
            if (json is null) return false;
            var auth = JsonSerializer.Deserialize(json, AppJsonContext.Default.AuthResponse);
            if (auth is null || auth.ExpiresAtUtc < DateTime.UtcNow) return false;
            api.SetToken(auth.Token);
            User = auth.User;
            return true;
        }
        catch
        {
            SecureStorage.Default.Remove(Key);
            return false;
        }
    }

    public async Task LoginAsync(string email, string password)
    {
        var auth = await api.LoginAsync(email.Trim(), password) ?? throw new ApiException("Inloggningen misslyckades.");
        if (auth.User.Role != Roles.Client)
            throw new ApiException("Appen är för klienter. Som coach använder du coachportalen på webben.");
        api.SetToken(auth.Token);
        User = auth.User;
        await SecureStorage.Default.SetAsync(Key, JsonSerializer.Serialize(auth, AppJsonContext.Default.AuthResponse));
    }

    public void Logout()
    {
        SecureStorage.Default.Remove(Key);
        api.SetToken(null);
        User = null;
    }
}
