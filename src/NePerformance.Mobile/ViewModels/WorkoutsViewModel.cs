using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NePerformance.Mobile.Services;
using NePerformance.Shared;

namespace NePerformance.Mobile.ViewModels;

public partial class WorkoutsViewModel(ApiClient api) : BaseViewModel
{
    [ObservableProperty] public partial ProgramDto? Program { get; set; }

    public bool HasProgram => Program is not null;
    public bool NoProgram => !IsBusy && Program is null;

    partial void OnProgramChanged(ProgramDto? value) { OnPropertyChanged(nameof(HasProgram)); OnPropertyChanged(nameof(NoProgram)); }

    /// <summary>Pass som klienten själv sparat efter att ha gillat dem.</summary>
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasSaved))] public partial List<SavedWorkoutDto> Saved { get; set; } = [];
    public bool HasSaved => Saved.Count > 0;

    [RelayCommand]
    public Task LoadAsync() => RunAsync(async () =>
    {
        Program = await api.GetProgramAsync();
        Saved = await api.GetSavedWorkoutsAsync() ?? [];
    });

    [RelayCommand]
    private Task OpenAsync(WorkoutSummaryDto w) => Shell.Current.GoToAsync($"workout?id={w.Id}");

    [RelayCommand]
    private async Task StartSavedAsync(SavedWorkoutDto w)
    {
        if (!await Shell.Current.DisplayAlertAsync(w.Name, w.ExerciseNames, "Starta pass", "Avbryt")) return;
        await RunAsync(async () =>
        {
            var s = await api.StartSessionAsync(null, w.Name, w.Id);
            if (s is not null) await Shell.Current.GoToAsync($"session?id={s.Id}");
        });
    }

    [RelayCommand]
    private async Task DeleteSavedAsync(SavedWorkoutDto w)
    {
        if (!await Shell.Current.DisplayAlertAsync("Ta bort sparat pass?", $"\"{w.Name}\" tas bort från Mina sparade pass. Dina loggade pass påverkas inte.", "Ta bort", "Avbryt")) return;
        await RunAsync(async () =>
        {
            await api.DeleteSavedWorkoutAsync(w.Id);
            Saved = Saved.Where(x => x.Id != w.Id).ToList();
        });
    }

    /// <summary>Privat pass – syns inte för coachen om klienten inte delar det.</summary>
    [RelayCommand]
    private async Task StartPrivateAsync()
    {
        var name = await Shell.Current.DisplayPromptAsync("Eget pass", "Vad vill du kalla passet?", "Starta", "Avbryt", "t.ex. Armar & core", 40);
        if (name is null) return;
        await RunAsync(async () =>
        {
            var s = await api.StartSessionAsync(null, name);
            if (s is not null) await Shell.Current.GoToAsync($"session?id={s.Id}");
        });
    }
}

public partial class WorkoutDetailViewModel(ApiClient api) : BaseViewModel, IQueryAttributable
{
    [ObservableProperty] public partial WorkoutDetailDto? Workout { get; set; }
    [ObservableProperty] public partial string? CoachName { get; set; }

    public string SetsSummary => Workout is null ? "" : $"{Workout.Exercises.Count} övningar · {Workout.Exercises.Sum(e => e.Sets)} set";

    partial void OnWorkoutChanged(WorkoutDetailDto? value) => OnPropertyChanged(nameof(SetsSummary));

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var v) && int.TryParse(v?.ToString(), out var id))
            _ = RunAsync(async () =>
            {
                Workout = await api.GetWorkoutAsync(id);
                CoachName ??= (await api.GetProgramAsync())?.CoachName;
            });
    }

    [RelayCommand]
    private Task StartAsync() => RunAsync(async () =>
    {
        if (Workout is null) return;
        var s = await api.StartSessionAsync(Workout.Id);
        if (s is not null) await Shell.Current.GoToAsync($"session?id={s.Id}");
    });
}
