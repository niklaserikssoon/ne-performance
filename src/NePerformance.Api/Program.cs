using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using NePerformance.Api;
using NePerformance.Core;
using NePerformance.Core.Services;
using NePerformance.Shared;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddNePerformanceCore(builder.Configuration);
builder.Services.AddIdentityCore<AppUser>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 8;
        o.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>();

var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? throw new InvalidOperationException("Jwt-konfiguration saknas.");
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<TokenService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            NameClaimType = JwtRegisteredClaimNames.Sub,
            RoleClaimType = "role"
        };
    });
builder.Services.AddAuthorizationBuilder()
    // Träningsdelen av appen: klienter, och coachen själv för sin egen träning (samma konto som på webben).
    .AddPolicy("Training", p => p.RequireRole(Roles.Client, Roles.Coach))
    .AddPolicy("Coach", p => p.RequireRole(Roles.Coach));
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    await DbSeeder.MigrateAndSeedAsync(app.Services, includeDemoData: true);
}

app.UseAuthentication();
app.UseAuthorization();

// ---------------- Auth ----------------
var auth = app.MapGroup("/api/auth");

auth.MapPost("/login", async (LoginRequest req, UserManager<AppUser> users, TokenService tokens) =>
{
    var user = await users.FindByEmailAsync(req.Email.Trim());
    if (user is null || !user.IsActive || await users.IsLockedOutAsync(user)) return Results.Unauthorized();
    if (!await users.CheckPasswordAsync(user, req.Password))
    {
        await users.AccessFailedAsync(user);
        return Results.Unauthorized();
    }
    await users.ResetAccessFailedCountAsync(user);
    var role = (await users.GetRolesAsync(user)).FirstOrDefault() ?? Roles.Client;
    return Results.Ok(tokens.Create(user, role));
});

auth.MapPost("/accept-invite", async (AcceptInviteRequest req, InvitationService invites, TokenService tokens) =>
{
    var (user, errors) = await invites.AcceptAsync(req.Token, req.Password);
    return user is null
        ? Results.ValidationProblem(new Dictionary<string, string[]> { ["password"] = errors.ToArray() })
        : Results.Ok(tokens.Create(user, Roles.Client));
});

// ---------------- Klient ----------------
var client = app.MapGroup("/api/client").RequireAuthorization("Training")
    .AddEndpointFilter(async (ctx, next) =>
    {
        // Inaktiverade klientkonton spärras direkt, även om token fortfarande är giltig.
        var users = ctx.HttpContext.RequestServices.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByIdAsync(ctx.HttpContext.User.Identity!.Name!);
        if (user is null || !user.IsActive) return Results.Forbid();
        ctx.HttpContext.Items["user"] = user;
        return await next(ctx);
    });

static string Uid(HttpContext http) => http.User.Identity!.Name!;

client.MapGet("/dashboard", (HttpContext http, ClientTrainingService svc) =>
    svc.GetDashboardAsync((AppUser)http.Items["user"]!, http.User.IsInRole(Roles.Coach) ? Roles.Coach : Roles.Client));

client.MapGet("/program", async (HttpContext http, ClientTrainingService svc) =>
    await svc.GetProgramAsync(Uid(http)) is { } p ? Results.Ok(p) : Results.NoContent());

client.MapGet("/workouts/{id:int}", async (int id, HttpContext http, ClientTrainingService svc) =>
    await svc.GetWorkoutAsync(Uid(http), id) is { } w ? Results.Ok(w) : Results.NotFound());

client.MapGet("/schedule", async (DateOnly from, DateOnly to, HttpContext http, ClientTrainingService svc) =>
    to < from || to.DayNumber - from.DayNumber > 62
        ? Results.BadRequest("Ogiltigt datumintervall.")
        : Results.Ok(await svc.GetScheduleAsync(Uid(http), from, to)));

// Meddelanden, priser och kontaktuppgifter som coachen styr från adminpanelen.
client.MapGet("/info", (SiteContentService svc) => svc.GetClientInfoAsync());

client.MapGet("/history",(HttpContext http, ClientTrainingService svc) => svc.GetHistoryAsync(Uid(http)));

client.MapGet("/records", (HttpContext http, ClientTrainingService svc) => svc.GetPersonalRecordsAsync(Uid(http)));

client.MapGet("/exercises", async (string? search, ExerciseService svc) =>
    (await svc.GetAllAsync(search)).Select(e => new ExerciseDto(e.Id, e.Name, e.MuscleGroup, e.Equipment, e.Instructions, e.ImageUrl, e.VideoUrl)));

client.MapPost("/sessions", async (StartSessionRequest req, HttpContext http, ClientTrainingService svc) =>
{
    try { return Results.Ok(await svc.StartSessionAsync(Uid(http), req)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(ex.Message); }
});

client.MapGet("/sessions/{id:int}", async (int id, HttpContext http, ClientTrainingService svc) =>
    await svc.GetSessionAsync(Uid(http), id) is { } s ? Results.Ok(s) : Results.NotFound());

client.MapPost("/sessions/{id:int}/sets", async (int id, LogSetRequest req, HttpContext http, ClientTrainingService svc) =>
{
    try { return await svc.LogSetAsync(Uid(http), id, req) is { } s ? Results.Ok(s) : Results.NotFound(); }
    catch (ArgumentException ex) { return Results.BadRequest(ex.Message); }
});

client.MapDelete("/sessions/{id:int}/sets/{setId:int}", async (int id, int setId, HttpContext http, ClientTrainingService svc) =>
    await svc.DeleteSetAsync(Uid(http), id, setId) ? Results.NoContent() : Results.NotFound());

client.MapPost("/sessions/{id:int}/exercises", async (int id, AddExerciseToSessionRequest req, HttpContext http, ClientTrainingService svc) =>
{
    try { return await svc.AddExerciseAsync(Uid(http), id, req.ExerciseId, req.Name) ? Results.NoContent() : Results.NotFound(); }
    catch (ArgumentException ex) { return Results.BadRequest(ex.Message); }
});

client.MapPost("/sessions/{id:int}/complete", async (int id, CompleteSessionRequest req, HttpContext http, ClientTrainingService svc) =>
    await svc.CompleteSessionAsync(Uid(http), id, req.Notes) is { } s ? Results.Ok(s) : Results.NotFound());

// Sparade pass: klienten sparar ett pass den gillade och kan starta det igen.
client.MapPost("/sessions/{id:int}/save", async (int id, SaveWorkoutRequest req, HttpContext http, ClientTrainingService svc) =>
{
    try { return await svc.SaveSessionAsWorkoutAsync(Uid(http), id, req.Name) is { } w ? Results.Ok(w) : Results.NotFound(); }
    catch (ArgumentException ex) { return Results.BadRequest(ex.Message); }
});

client.MapGet("/saved-workouts", (HttpContext http, ClientTrainingService svc) => svc.GetSavedWorkoutsAsync(Uid(http)));

client.MapDelete("/saved-workouts/{id:int}", async (int id, HttpContext http, ClientTrainingService svc) =>
    await svc.DeleteSavedWorkoutAsync(Uid(http), id) ? Results.NoContent() : Results.NotFound());

client.MapPost("/sessions/{id:int}/share", async (int id, bool shared, HttpContext http, ClientTrainingService svc) =>
    await svc.SetSharedAsync(Uid(http), id, shared) ? Results.NoContent() : Results.BadRequest("Endast privata pass kan delas."));

app.Run();
