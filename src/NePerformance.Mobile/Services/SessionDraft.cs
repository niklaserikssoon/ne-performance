namespace NePerformance.Mobile.Services;

/// <summary>
/// Sparar det klienten skriver in under ett pågående pass (vikt, reps, RPE) lokalt i telefonen.
/// iOS kan ladda om sidan eller stänga appen när telefonen låses – då återställs värdena härifrån
/// i stället för att skrivas över med förslagsvärden.
/// </summary>
public static class SessionDraft
{
    private const string ActiveKey = "active_session_id";

    public record Row(string Weight, string Reps, string Rpe);

    private static string Key(int sessionId) => $"session_draft_{sessionId}";

    /// <summary>Format: en rad per set, "övningsId;setnummer;vikt;reps;rpe".</summary>
    public static void Save(int sessionId, IEnumerable<(int ExerciseId, int SetNumber, string Weight, string Reps, string Rpe)> rows)
    {
        try
        {
            static string Clean(string s) => (s ?? "").Replace(";", "").Replace("\n", "").Trim();
            var text = string.Join("\n", rows.Select(r => $"{r.ExerciseId};{r.SetNumber};{Clean(r.Weight)};{Clean(r.Reps)};{Clean(r.Rpe)}"));
            Preferences.Set(Key(sessionId), text);
        }
        catch (Exception ex) { CrashLog.Save(ex, "SessionDraft.Save"); }
    }

    public static Dictionary<(int ExerciseId, int SetNumber), Row> Load(int sessionId)
    {
        var result = new Dictionary<(int, int), Row>();
        try
        {
            foreach (var line in Preferences.Get(Key(sessionId), "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var p = line.Split(';');
                if (p.Length == 5 && int.TryParse(p[0], out var ex) && int.TryParse(p[1], out var set))
                    result[(ex, set)] = new Row(p[2], p[3], p[4]);
            }
        }
        catch (Exception ex) { CrashLog.Save(ex, "SessionDraft.Load"); }
        return result;
    }

    public static void Clear(int sessionId)
    {
        Preferences.Remove(Key(sessionId));
        if (ActiveSessionId == sessionId) ActiveSessionId = null;
    }

    /// <summary>Passet som pågår just nu – så att det går att fortsätta från startsidan om appen stängts.</summary>
    public static int? ActiveSessionId
    {
        get { var id = Preferences.Get(ActiveKey, 0); return id > 0 ? id : null; }
        set { if (value is int id) Preferences.Set(ActiveKey, id); else Preferences.Remove(ActiveKey); }
    }
}
