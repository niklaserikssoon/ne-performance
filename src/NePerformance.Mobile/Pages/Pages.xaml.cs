using NePerformance.Mobile.ViewModels;

namespace NePerformance.Mobile.Pages;

// Code-behind för alla sidor: sätter ViewModel (via DI) och laddar data när sidan visas.

public partial class LoginPage : ContentPage
{
    public LoginPage(LoginViewModel vm) { InitializeComponent(); BindingContext = vm; }
}

public partial class HomePage : ContentPage
{
    private readonly HomeViewModel vm;
    public HomePage(HomeViewModel vm) { InitializeComponent(); BindingContext = this.vm = vm; }
    protected override void OnAppearing() { base.OnAppearing(); vm.LoadCommand.Execute(null); }
}

public partial class WorkoutsPage : ContentPage
{
    private readonly WorkoutsViewModel vm;
    public WorkoutsPage(WorkoutsViewModel vm) { InitializeComponent(); BindingContext = this.vm = vm; }
    protected override void OnAppearing() { base.OnAppearing(); vm.LoadCommand.Execute(null); }
}

public partial class WorkoutDetailPage : ContentPage
{
    public WorkoutDetailPage(WorkoutDetailViewModel vm) { InitializeComponent(); BindingContext = vm; }
}

public partial class SessionPage : ContentPage
{
    private readonly SessionViewModel vm;
    public SessionPage(SessionViewModel vm) { InitializeComponent(); BindingContext = this.vm = vm; }
    protected override void OnDisappearing() { base.OnDisappearing(); if (!Navigation.NavigationStack.Contains(this)) vm.Stop(); }
}

public partial class SchedulePage : ContentPage
{
    private readonly ScheduleViewModel vm;
    public SchedulePage(ScheduleViewModel vm) { InitializeComponent(); BindingContext = this.vm = vm; }
    protected override void OnAppearing() { base.OnAppearing(); vm.LoadCommand.Execute(null); }
}

public partial class ProgressPage : ContentPage
{
    private readonly ProgressViewModel vm;
    public ProgressPage(ProgressViewModel vm) { InitializeComponent(); BindingContext = this.vm = vm; }
    protected override void OnAppearing() { base.OnAppearing(); vm.LoadCommand.Execute(null); }
}

public partial class ProfilePage : ContentPage
{
    private readonly ProfileViewModel vm;
    public ProfilePage(ProfileViewModel vm) { InitializeComponent(); BindingContext = this.vm = vm; }
    protected override void OnAppearing() { base.OnAppearing(); vm.Refresh(); }
}
