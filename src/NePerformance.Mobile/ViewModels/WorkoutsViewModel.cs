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

    [RelayCommand]
    public Task LoadAsync() => RunAsync(async () => Program = await api.GetProgramAsync());

    [RelayCommand]
    private Task OpenAsync(WorkoutSummaryDto w) => Shell.Current.GoToAsync($"workout?id={w.Id}");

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
