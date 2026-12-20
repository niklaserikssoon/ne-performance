namespace NePerformance.Mobile.Services;

/// <summary>
/// Fångar fel som annars kraschar appen utan förklaring och sparar dem i en fil.
/// Nästa gång appen startar visas felet på inloggningssidan så att det kan rapporteras.
/// </summary>
public static class CrashLog
{
    private static string FilePath => Path.Combine(FileSystem.AppDataDirectory, "senaste-fel.txt");

    public static void Install()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Save(e.ExceptionObject as Exception, "Ohanterat fel");
        TaskScheduler.UnobservedTaskException += (_, e) => { Save(e.Exception, "Bakgrundsuppgift"); e.SetObserved(); };
#if IOS || MACCATALYST
        // Fel som passerar gränsen till iOS egen kod – logga och låt .NET hantera dem.
        ObjCRuntime.Runtime.MarshalManagedException += (_, e) =>
        {
            Save(e.Exception, "iOS");
            e.ExceptionMode = ObjCRuntime.MarshalManagedExceptionMode.UnwindNativeCode;
        };
#endif
    }

    public static void Save(Exception? ex, string source)
    {
        if (ex is null) return;
        try
        {
            var text = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} · {source} · version {AppInfo.Current.VersionString} ({AppInfo.Current.BuildString})\n" +
                       $"{ex.GetType().FullName}: {ex.Message}\n{ex.StackTrace}";
            for (var inner = ex.InnerException; inner is not null; inner = inner.InnerException)
                text += $"\n--- Inre fel: {inner.GetType().FullName}: {inner.Message}\n{inner.StackTrace}";
            File.WriteAllText(FilePath, text);
        }
        catch
        {
            // Får aldrig själv orsaka en krasch.
        }
    }

    /// <summary>Senaste sparade fel, eller null.</summary>
    public static string? Read()
    {
        try { return File.Exists(FilePath) ? File.ReadAllText(FilePath) : null; }
        catch { return null; }
    }

    public static void Clear()
    {
        try { File.Delete(FilePath); } catch { }
    }
}
