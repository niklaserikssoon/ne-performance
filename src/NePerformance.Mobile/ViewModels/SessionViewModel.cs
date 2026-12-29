using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NePerformance.Mobile.Services;
using NePerformance.Shared;

namespace NePerformance.Mobile.ViewModels;

/// <summary>En rad = ett set. Fylls i förväg med målvikt eller förra passets vikt.</summary>
public partial class SetRowViewModel : ObservableObject
{
    public required ExerciseCardViewModel Parent { get; init; }
    public int SetNumber { get; init; }
    public string Previous { get; set; } = "–";

    [ObservableProperty] public partial int? LogId { get; set; }
    [ObservableProperty] public partial string Weight { get; set; } = "";
    [ObservableProperty] public partial string Reps { get; set; } = "";
    [ObservableProperty] public partial string Rpe { get; set; } = "";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(RowColor))] public partial bool IsDone { get; set; }

    public Color RowColor => IsDone ? Color.FromArgb("#1FD7FF3F") : Colors.Transparent;
}

public partial class ExerciseCardViewModel : ObservableObject
{
    public required SessionExerciseDto Dto { get; init; }
    public ObservableCollection<SetRowViewModel> Sets { get; } = [];

    public string Name => Dto.Name;
    public string Target => $"{Dto.TargetSets} × {Dto.TargetReps}" + (Dto.TargetWeightKg is > 0 ? $" · {Dto.TargetWeightKg.Value.ToString("0.#", BaseViewModel.Sv)} kg" : "");
    public string Rest => $"Vila {Dto.RestSeconds} s";
    public bool HasNotes => !string.IsNullOrWhiteSpace(Dto.Notes);

    [ObservableProperty] public partial string Progress { get; set; } = "";

    public void UpdateProgress() => Progress = $"{Sets.Count(s => s.IsDone)}/{Sets.Count}";
}

public partial class SessionViewModel(ApiClient api) : BaseViewModel, IQueryAttributable
{
    private IDispatcherTimer? restTimer;
    private IDispatcherTimer? clock;
    private int restLeft;

    [ObservableProperty] public partial SessionDto? Session { get; set; }
    [ObservableProperty] public partial string Elapsed { get; set; } = "00:00";
    [ObservableProperty] public partial bool IsResting { get; set; }
    [ObservableProperty] public partial string RestText { get; set; } = "";
    [ObservableProperty] public partial double RestProgress { get; set; }
    [ObservableProperty] public partial string DoneText { get; set; } = "";
    private int restTotal;

    public ObservableCollection<ExerciseCardViewModel> Exercises { get; } = [];
    public bool IsPrivate => Session?.Kind == SessionKind.Private;
    public string KindText => IsPrivate ? "Privat pass" : "PT-pass";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (!query.TryGetValue("id", out var v) || !int.TryParse(v?.ToString(), out var id)) return;
        query.Clear();
        // iOS kan anropa detta igen när appen vaknar (t.ex. efter skärmlås). Är passet redan
        // inläst ska det INTE laddas om – då skulle det som skrivits in men inte bockats av försvinna.
        if (Session?.Id == id && Exercises.Count > 0) return;
        _ = RunAsync(async () => Bind(await api.GetSessionAsync(id)));
    }

    private bool binding;

    private void Bind(SessionDto? s)
    {
        binding = true;
        Session = s;
        OnPropertyChanged(nameof(IsPrivate));
        OnPropertyChanged(nameof(KindText));
        Exercises.Clear();
        if (s is null) { binding = false; return; }

        // Det som skrivits in tidigare under passet (sparat lokalt) går före förslagsvärdena.
        var draft = s.Status == SessionStatus.InProgress ? SessionDraft.Load(s.Id) : [];
        if (s.Status == SessionStatus.InProgress) SessionDraft.ActiveSessionId = s.Id;

        foreach (var e in s.Exercises)
        {
            var card = new ExerciseCardViewModel { Dto = e };
            var draftSets = draft.Keys.Where(k => k.ExerciseId == e.ExerciseId).Select(k => k.SetNumber).DefaultIfEmpty(0).Max();
            var count = Math.Max(Math.Max(Math.Max(e.TargetSets, e.Sets.Count), draftSets), 1);
            var targetReps = e.TargetReps.Split('-')[0].Trim();
            for (var n = 1; n <= count; n++)
            {
                var logged = e.Sets.FirstOrDefault(x => x.SetNumber == n);
                var prev = e.PreviousSets.FirstOrDefault(x => x.SetNumber == n) ?? e.PreviousSets.LastOrDefault();
                var suggestedWeight = prev?.WeightKg ?? e.TargetWeightKg;
                var row = NewRow(card, n);
                row.Previous = prev is null ? "–" : $"{prev.WeightKg.ToString("0.#", Sv)}×{prev.Reps}";
                row.LogId = logged?.Id;
                row.IsDone = logged is not null;
                if (logged is null && draft.TryGetValue((e.ExerciseId, n), out var d))
                {
                    row.Weight = d.Weight; row.Reps = d.Reps; row.Rpe = d.Rpe;
                }
                else
                {
                    row.Weight = (logged?.WeightKg ?? suggestedWeight)?.ToString("0.##", Sv) ?? "";
                    row.Reps = logged?.Reps.ToString() ?? (int.TryParse(targetReps, out _) ? targetReps : "");
                    row.Rpe = logged?.Rpe?.ToString("0.#", Sv) ?? "";
                }
                card.Sets.Add(row);
            }
            card.UpdateProgress();
            Exercises.Add(card);
        }
        binding = false;
        SaveDraft();
        UpdateDone();
        StartClock();
    }

    private SetRowViewModel NewRow(ExerciseCardViewModel card, int setNumber)
    {
        var row = new SetRowViewModel { Parent = card, SetNumber = setNumber };
        row.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SetRowViewModel.Weight) or nameof(SetRowViewModel.Reps) or nameof(SetRowViewModel.Rpe))
                SaveDraft();
        };
        return row;
    }

    /// <summary>Sparar alla rader lokalt direkt vid varje ändring – överlever skärmlås och att iOS stänger appen.</summary>
    private void SaveDraft()
    {
        if (binding || Session is not { Status: SessionStatus.InProgress } s) return;
        SessionDraft.Save(s.Id, Exercises.SelectMany(c => c.Sets.Select(r => (c.Dto.ExerciseId, r.SetNumber, r.Weight, r.Reps, r.Rpe))));
    }

    private void StartClock()
    {
        clock?.Stop();
        clock = Application.Current!.Dispatcher.CreateTimer();
        clock.Interval = TimeSpan.FromSeconds(1);
        clock.Tick += (_, _) =>
        {
            if (Session is null) return;
            var t = (Session.CompletedAt ?? DateTime.UtcNow) - Session.StartedAt;
            Elapsed = t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"mm\:ss");
        };
        clock.Start();
    }

    private void UpdateDone()
    {
        var total = Exercises.Sum(e => e.Sets.Count);
        var done = Exercises.Sum(e => e.Sets.Count(s => s.IsDone));
        DoneText = $"{done} av {total} set";
    }

    private static decimal? ParseDec(string s) =>
        decimal.TryParse(s.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;

    /// <summary>Bocka av ett set: sparas direkt i backend och startar vilotimern.</summary>
    [RelayCommand]
    private async Task ToggleSetAsync(SetRowViewModel row)
    {
        if (Session is null) return;
        if (row.IsDone)
        {
            if (row.LogId is int id) await RunAsync(() => api.DeleteSetAsync(Session.Id, id), showBusy: false);
            row.IsDone = false; row.LogId = null;
        }
        else
        {
            var weight = ParseDec(row.Weight) ?? 0;
            if (!int.TryParse(row.Reps, out var reps) || reps <= 0) { await AlertAsync("Reps saknas", "Fyll i antal repetitioner."); return; }
            var rpe = ParseDec(row.Rpe);
            if (rpe is < 1 or > 10) { await AlertAsync("RPE", "RPE anges mellan 1 och 10."); return; }

            SetLogDto? saved = null;
            await RunAsync(async () => saved = await api.LogSetAsync(Session.Id, new LogSetRequest(row.Parent.Dto.ExerciseId, row.SetNumber, weight, reps, rpe)), showBusy: false);
            if (saved is null) return;
            row.LogId = saved.Id;
            row.IsDone = true;
            try { HapticFeedback.Default.Perform(HapticFeedbackType.Click); } catch { /* ej stöd */ }
            StartRest(row.Parent.Dto.RestSeconds);
        }
        row.Parent.UpdateProgress();
        UpdateDone();
    }

    [RelayCommand]
    private void AddSet(ExerciseCardViewModel card)
    {
        var last = card.Sets.LastOrDefault();
        var row = NewRow(card, (last?.SetNumber ?? 0) + 1);
        row.Weight = last?.Weight ?? "";
        row.Reps = last?.Reps ?? "";
        card.Sets.Add(row);
        card.UpdateProgress();
        UpdateDone();
        SaveDraft();
    }

    // ---------- Vilotimer ----------
    private void StartRest(int seconds)
    {
        if (seconds <= 0) return;
        restTotal = restLeft = seconds;
        IsResting = true;
        UpdateRest();
        restTimer?.Stop();
        restTimer = Application.Current!.Dispatcher.CreateTimer();
        restTimer.Interval = TimeSpan.FromSeconds(1);
        restTimer.Tick += (_, _) =>
        {
            restLeft--;
            UpdateRest();
            if (restLeft <= 0)
            {
                restTimer?.Stop();
                IsResting = false;
                try { Vibration.Default.Vibrate(TimeSpan.FromMilliseconds(400)); } catch { /* ej stöd */ }
            }
        };
        restTimer.Start();
    }

    private void UpdateRest()
    {
        RestText = TimeSpan.FromSeconds(Math.Max(0, restLeft)).ToString(@"m\:ss");
        RestProgress = restTotal == 0 ? 0 : 1 - (double)restLeft / restTotal;
    }

    [RelayCommand] private void AddRest() { restLeft += 15; restTotal += 15; UpdateRest(); }

    [RelayCommand] private void SkipRest() { restTimer?.Stop(); IsResting = false; }

    // ---------- Extra övning (främst privata pass) ----------
    [RelayCommand]
    private async Task AddExerciseAsync()
    {
        if (Session is null) return;
        List<ExerciseDto>? bank = null;
        await RunAsync(async () => bank = await api.GetExercisesAsync());
        if (bank is null) return;
        const string newOption = "✏️  Ny övning…";
        var choice = await Shell.Current.DisplayActionSheetAsync("Lägg till övning", "Avbryt", null,
            [newOption, .. bank.Select(b => b.Name)]);
        if (choice is null || choice == "Avbryt") return;

        int? exerciseId = null;
        string? name = null;
        if (choice == newOption)
        {
            // Finns namnet redan i övningsbanken återanvänds det, annars sparas det som ny övning.
            name = await Shell.Current.DisplayPromptAsync("Ny övning", "Vad heter övningen?", "Lägg till", "Avbryt", "t.ex. Face pulls", 150);
            if (string.IsNullOrWhiteSpace(name)) return;
        }
        else
        {
            exerciseId = bank.FirstOrDefault(b => b.Name == choice)?.Id;
            if (exerciseId is null) return;
        }

        await RunAsync(async () =>
        {
            await api.AddExerciseAsync(Session.Id, exerciseId, name);
            Bind(await api.GetSessionAsync(Session.Id));
        });
    }

    [RelayCommand]
    private async Task FinishAsync()
    {
        if (Session is null) return;
        if (!Exercises.Any(e => e.Sets.Any(s => s.IsDone)))
        {
            await AlertAsync("Inga set", "Bocka av minst ett set innan du avslutar passet.");
            return;
        }
        var notes = await Shell.Current.DisplayPromptAsync("Bra jobbat! 💪", "Vill du lämna en kommentar till din coach? (valfritt)", "Avsluta pass", "Fortsätt träna", "Hur kändes passet?", 500);
        if (notes is null) return;

        var session = Session;
        var completed = false;
        await RunAsync(async () =>
        {
            await api.CompleteSessionAsync(session.Id, string.IsNullOrWhiteSpace(notes) ? null : notes);
            completed = true;
            restTimer?.Stop(); clock?.Stop();
            SessionDraft.Clear(session.Id);
            if (session.Kind == SessionKind.Private)
            {
                var share = await Shell.Current.DisplayAlertAsync("Dela med coach?", "Det här är ett privat pass. Vill du dela det med din coach så att hen kan se resultatet och ge feedback?", "Dela", "Håll privat");
                if (share) await api.ShareSessionAsync(session.Id, true);
            }
        });
        if (!completed) return;

        // Gillade du passet? Spara det så att det går att köra igen (inte om det redan startades från ett sparat pass).
        if (session.SavedWorkoutId is null)
        {
            var name = await Shell.Current.DisplayPromptAsync("Spara passet?",
                "Gillade du passet? Spara det så kan du köra det igen.",
                "Spara", "Nej tack", "Namn på passet", 100, initialValue: session.Name);
            if (!string.IsNullOrWhiteSpace(name))
            {
                SavedWorkoutDto? saved = null;
                await RunAsync(async () => saved = await api.SaveSessionAsync(session.Id, name));
                if (saved is not null) await AlertAsync("Sparat ✓", $"\"{saved.Name}\" finns nu under Mina sparade pass i fliken Pass.");
            }
        }
        await RunAsync(() => Shell.Current.GoToAsync("//main/home"));
    }

    public void Stop() { restTimer?.Stop(); clock?.Stop(); }
}
