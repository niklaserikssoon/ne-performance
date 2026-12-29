using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using NePerformance.Shared;

namespace NePerformance.Mobile.Services;

public class ApiException(string message, HttpStatusCode? status = null) : Exception(message)
{
    public HttpStatusCode? Status { get; } = status;
}

/// <summary>Typad klient mot NePerformance.Api. Samma DTO:er (NePerformance.Shared) som backend.</summary>
public class ApiClient
{
    // Källgenererad metadata först (AOT-säkert på iOS), reflektion bara som reserv.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = System.Text.Json.Serialization.Metadata.JsonTypeInfoResolver.Combine(
            AppJsonContext.Default, new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver()),
    };
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private string? token;

    public const string ProductionUrl = "https://nep-api-jpd3w.azurewebsites.net";

    /// <summary>
    /// Release (TestFlight/butik) → Azure. Debug → lokal dev-server
    /// (Android-emulatorn når datorns localhost via 10.0.2.2).
    /// </summary>
    public static string DefaultBaseUrl =>
#if DEBUG
        DeviceInfo.Platform == DevicePlatform.Android && DeviceInfo.DeviceType == DeviceType.Virtual
            ? "http://10.0.2.2:5225"
            : "http://localhost:5225";
#else
        ProductionUrl;
#endif

    public string BaseUrl
    {
        get => Preferences.Get("api_url", DefaultBaseUrl);
        set => Preferences.Set("api_url", value.TrimEnd('/'));
    }

    public event Action? Unauthorized;

    public void SetToken(string? value) => token = value;

    private async Task<T?> SendAsync<T>(HttpMethod method, string path, object? body = null)
    {
        using var req = new HttpRequestMessage(method, BaseUrl + path);
        if (token is not null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        // Serialisera direkt i vår kod (inte lat i iOS nätverkstråd, där ett fel kraschar appen).
        if (body is not null)
            req.Content = new StringContent(JsonSerializer.Serialize(body, body.GetType(), Json), System.Text.Encoding.UTF8, "application/json");

        HttpResponseMessage res;
        try { res = await http.SendAsync(req); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new ApiException("Kunde inte nå servern. Kontrollera din anslutning.");
        }

        using (res)
        {
            if (res.StatusCode == HttpStatusCode.Unauthorized && token is not null) Unauthorized?.Invoke();
            if (!res.IsSuccessStatusCode)
            {
                var text = await res.Content.ReadAsStringAsync();
                throw new ApiException(res.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => "Fel mejl eller lösenord.",
                    HttpStatusCode.Forbidden => "Ditt konto har inte åtkomst. Kontakta din coach.",
                    HttpStatusCode.NotFound => "Hittades inte.",
                    _ => string.IsNullOrWhiteSpace(text) || text.Length > 200 ? "Något gick fel. Försök igen." : text.Trim('"')
                }, res.StatusCode);
            }
            if (res.StatusCode == HttpStatusCode.NoContent || typeof(T) == typeof(object)) return default;
            var json = await res.Content.ReadAsStringAsync();
            return string.IsNullOrWhiteSpace(json) ? default : JsonSerializer.Deserialize<T>(json, Json);
        }
    }

    // ---- Auth ----
    public Task<AuthResponse?> LoginAsync(string email, string password) =>
        SendAsync<AuthResponse>(HttpMethod.Post, "/api/auth/login", new LoginRequest(email, password));

    // ---- Klient ----
    public Task<ClientDashboardDto?> GetDashboardAsync() => SendAsync<ClientDashboardDto>(HttpMethod.Get, "/api/client/dashboard");

    /// <summary>Meddelanden, paket/priser och kontaktuppgifter som coachen styr från adminpanelen.</summary>
    public Task<ClientInfoDto?> GetInfoAsync() => SendAsync<ClientInfoDto>(HttpMethod.Get, "/api/client/info");
    public Task<ProgramDto?> GetProgramAsync() => SendAsync<ProgramDto>(HttpMethod.Get, "/api/client/program");
    public Task<WorkoutDetailDto?> GetWorkoutAsync(int id) => SendAsync<WorkoutDetailDto>(HttpMethod.Get, $"/api/client/workouts/{id}");
    public Task<List<ScheduleItemDto>?> GetScheduleAsync(DateOnly from, DateOnly to) =>
        SendAsync<List<ScheduleItemDto>>(HttpMethod.Get, $"/api/client/schedule?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");
    public Task<List<SessionHistoryDto>?> GetHistoryAsync() => SendAsync<List<SessionHistoryDto>>(HttpMethod.Get, "/api/client/history");
    public Task<List<PersonalRecordDto>?> GetRecordsAsync() => SendAsync<List<PersonalRecordDto>>(HttpMethod.Get, "/api/client/records");
    public Task<List<ExerciseDto>?> GetExercisesAsync() => SendAsync<List<ExerciseDto>>(HttpMethod.Get, "/api/client/exercises");

    public Task<SessionDto?> StartSessionAsync(int? workoutId, string? name = null, int? savedWorkoutId = null) =>
        SendAsync<SessionDto>(HttpMethod.Post, "/api/client/sessions", new StartSessionRequest(workoutId, name, savedWorkoutId));

    // ---- Sparade pass ----
    public Task<SavedWorkoutDto?> SaveSessionAsync(int sessionId, string name) =>
        SendAsync<SavedWorkoutDto>(HttpMethod.Post, $"/api/client/sessions/{sessionId}/save", new SaveWorkoutRequest(name));
    public Task<List<SavedWorkoutDto>?> GetSavedWorkoutsAsync() => SendAsync<List<SavedWorkoutDto>>(HttpMethod.Get, "/api/client/saved-workouts");
    public Task DeleteSavedWorkoutAsync(int id) => SendAsync<object>(HttpMethod.Delete, $"/api/client/saved-workouts/{id}");
    public Task<SessionDto?> GetSessionAsync(int id) => SendAsync<SessionDto>(HttpMethod.Get, $"/api/client/sessions/{id}");
    public Task<SetLogDto?> LogSetAsync(int sessionId, LogSetRequest req) =>
        SendAsync<SetLogDto>(HttpMethod.Post, $"/api/client/sessions/{sessionId}/sets", req);
    public Task DeleteSetAsync(int sessionId, int setId) =>
        SendAsync<object>(HttpMethod.Delete, $"/api/client/sessions/{sessionId}/sets/{setId}");
    /// <summary>Befintlig övning (exerciseId) eller nytt namn – nya namn sparas i övningsbanken av servern.</summary>
    public Task AddExerciseAsync(int sessionId, int? exerciseId, string? name = null) =>
        SendAsync<object>(HttpMethod.Post, $"/api/client/sessions/{sessionId}/exercises", new AddExerciseToSessionRequest(exerciseId, name));
    public Task<SessionDto?> CompleteSessionAsync(int sessionId, string? notes) =>
        SendAsync<SessionDto>(HttpMethod.Post, $"/api/client/sessions/{sessionId}/complete", new CompleteSessionRequest(notes));
    public Task ShareSessionAsync(int sessionId, bool shared) =>
        SendAsync<object>(HttpMethod.Post, $"/api/client/sessions/{sessionId}/share?shared={shared.ToString().ToLowerInvariant()}");
}
