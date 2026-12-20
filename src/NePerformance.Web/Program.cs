using Microsoft.AspNetCore.Identity;
using NePerformance.Core;
using NePerformance.Shared;
using NePerformance.Web.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddNePerformanceCore(builder.Configuration);

// Samma konton och samma databas som API:t – webben använder cookie-inloggning.
builder.Services.AddIdentity<AppUser, IdentityRole>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 8;
        o.SignIn.RequireConfirmedAccount = false;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/logga-in";
    o.AccessDeniedPath = "/logga-in";
    o.ExpireTimeSpan = TimeSpan.FromDays(14);
    o.SlidingExpiration = true;
});
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

// Webben äger databasmigreringarna (även i produktion). Demodata endast i utveckling.
await DbSeeder.MigrateAndSeedAsync(app.Services, includeDemoData: app.Environment.IsDevelopment());

app.UseRequestLocalization(o =>
{
    o.SetDefaultCulture("sv-SE");
    o.AddSupportedCultures("sv-SE");
    o.AddSupportedUICultures("sv-SE");
});

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapPost("/konto/logga-ut", async (SignInManager<AppUser> signIn) =>
{
    await signIn.SignOutAsync();
    return Results.LocalRedirect("/");
});

app.Run();
