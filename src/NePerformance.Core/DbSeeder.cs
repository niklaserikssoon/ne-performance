using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NePerformance.Core.Services;
using NePerformance.Shared;

namespace NePerformance.Core;

/// <summary>Skapar databas, roller och (i utveckling) demodata så att alla vyer har innehåll direkt.</summary>
public static class DbSeeder
{
    public const string DemoPassword = "Demo123!";
    public const string CoachEmail = "coach@neperformance.se";

    public static async Task MigrateAndSeedAsync(IServiceProvider services, bool includeDemoData)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        await db.Database.MigrateAsync();

        foreach (var r in new[] { Roles.Coach, Roles.Client })
            if (!await roles.RoleExistsAsync(r)) await roles.CreateAsync(new IdentityRole(r));

        if (!await db.Exercises.AnyAsync())
        {
            db.Exercises.AddRange(ExerciseBank());
            await db.SaveChangesAsync();
        }

        // Hemsidans innehåll (redigeras sedan i adminpanelen). Inga omdömen läggs in – de skrivs in när de finns.
        if (!await db.SiteSettings.AnyAsync())
        {
            db.SiteSettings.Add(Services.SiteContentDefaults.Settings());
            if (!await db.ServicePackages.AnyAsync()) db.ServicePackages.AddRange(Services.SiteContentDefaults.Packages());
            await db.SaveChangesAsync();
        }

        // Produktion: skapa en engångs-aktiveringslänk för första coachen (Bootstrap:CoachEmail i konfigurationen).
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var bootstrapEmail = config["Bootstrap:CoachEmail"];
        if (!includeDemoData && !string.IsNullOrWhiteSpace(bootstrapEmail))
        {
            var invites = scope.ServiceProvider.GetRequiredService<InvitationService>();
            var token = await invites.EnsureCoachInvitationAsync(bootstrapEmail,
                config["Bootstrap:CoachFirstName"] ?? "Coach", config["Bootstrap:CoachLastName"] ?? "");
            if (token is not null)
                scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Bootstrap")
                    .LogWarning("COACH-AKTIVERING: {Url}/aktivera?token={Token}", (config["PublicBaseUrl"] ?? "").TrimEnd('/'), token);
        }

        if (!includeDemoData || await users.FindByEmailAsync(CoachEmail) is not null) return;

        var coach = await CreateUser(users, CoachEmail, "NE", "Coach", Roles.Coach, null);
        var alex = await CreateUser(users, "alex@example.com", "Alex", "Johansson", Roles.Client, coach.Id);
        var emma = await CreateUser(users, "emma@example.com", "Emma", "Lindberg", Roles.Client, coach.Id);
        var johan = await CreateUser(users, "johan@example.com", "Johan", "Andersson", Roles.Client, coach.Id);

        var ex = await db.Exercises.ToDictionaryAsync(e => e.Name, e => e.Id);
        var programs = scope.ServiceProvider.GetRequiredService<ProgramService>();

        var upperLower = Template(coach.Id, "Överkropp / Underkropp", "4 pass i veckan med fokus på styrka och muskelmassa.",
        [
            ("Överkropp A", "Bröst, rygg", DayOfWeek.Monday, [("Bänkpress", 4, "6-8", 70m), ("Skivstångsrodd", 4, "8-10", 60m), ("Axelpress med hantlar", 3, "8-10", 20m), ("Latsdrag", 3, "10-12", 55m)]),
            ("Underkropp A", "Ben, säte", DayOfWeek.Tuesday, [("Knäböj", 4, "5-6", 90m), ("Rumänska marklyft", 3, "8-10", 80m), ("Bulgarian split squat", 3, "10", 16m), ("Vadpress", 3, "12-15", 60m)]),
            ("Överkropp B", "Axlar, armar", DayOfWeek.Thursday, [("Lutande hantelpress", 4, "8-10", 26m), ("Chins", 4, "6-8", 0m), ("Sidolyft", 3, "12-15", 10m), ("Bicepscurl", 3, "10-12", 14m)]),
            ("Underkropp B", "Ben, core", DayOfWeek.Saturday, [("Marklyft", 4, "4-5", 120m), ("Benpress", 3, "10-12", 160m), ("Hip thrust", 3, "8-10", 100m), ("Planka", 3, "45 s", null)]),
        ], ex);

        var fullBody = Template(coach.Id, "Helkropp", "3 helkroppspass i veckan – perfekt för att bygga en stabil grund.",
        [
            ("Helkropp 1", "Hela kroppen", DayOfWeek.Monday, [("Knäböj", 3, "8", 50m), ("Bänkpress", 3, "8", 40m), ("Skivstångsrodd", 3, "10", 35m)]),
            ("Helkropp 2", "Hela kroppen", DayOfWeek.Wednesday, [("Rumänska marklyft", 3, "10", 50m), ("Axelpress med hantlar", 3, "10", 10m), ("Latsdrag", 3, "12", 35m)]),
            ("Helkropp 3", "Hela kroppen", DayOfWeek.Friday, [("Hip thrust", 3, "10", 70m), ("Lutande hantelpress", 3, "10", 14m), ("Sidoplanka", 3, "30 s", null)]),
        ], ex);

        var strength = Template(coach.Id, "Styrkeprogram", "Basövningar med låga reps och tunga vikter.",
        [
            ("Knäböj-dag", "Ben", DayOfWeek.Monday, [("Knäböj", 5, "5", 100m), ("Benpress", 3, "8", 180m)]),
            ("Bänk-dag", "Bröst", DayOfWeek.Tuesday, [("Bänkpress", 5, "5", 85m), ("Dips", 3, "8-10", 0m)]),
            ("Mark-dag", "Rygg, baksida", DayOfWeek.Thursday, [("Marklyft", 5, "3", 140m), ("Skivstångsrodd", 3, "8", 70m)]),
            ("Press-dag", "Axlar", DayOfWeek.Friday, [("Militärpress", 5, "5", 50m), ("Chins", 3, "max", 0m)]),
        ], ex);

        db.Programs.AddRange(upperLower, fullBody, strength);
        await db.SaveChangesAsync();

        var created = DateTime.UtcNow.AddDays(-35);
        foreach (var (client, template, adherence) in new[] { (alex, upperLower, 0.8), (emma, fullBody, 1.0), (johan, strength, 0.3) })
        {
            var p = await programs.AssignTemplateAsync(coach.Id, template.Id, client.Id);
            p!.CreatedAt = created;
            await db.SaveChangesAsync();
            await SeedHistory(db, client, p, adherence);
        }

        // En privat (odelad) och en delad privat session – visar integritetsskyddet
        db.WorkoutSessions.Add(PrivateSession(alex.Id, "Löpning + core", ex["Planka"], shared: false, daysAgo: 3));
        db.WorkoutSessions.Add(PrivateSession(alex.Id, "Extra armpass", ex["Bicepscurl"], shared: true, daysAgo: 6));

        db.ClientGoals.AddRange(
            new ClientGoal { ClientId = alex.Id, Title = "Bänkpress 100 kg", TargetDate = DateOnly.FromDateTime(DateTime.Today.AddMonths(3)) },
            new ClientGoal { ClientId = alex.Id, Title = "Träna 4 ggr/vecka i 8 veckor", TargetDate = DateOnly.FromDateTime(DateTime.Today.AddMonths(1)) },
            new ClientGoal { ClientId = emma.Id, Title = "Knäböj med kroppsvikt", TargetDate = DateOnly.FromDateTime(DateTime.Today.AddMonths(2)) },
            new ClientGoal { ClientId = johan.Id, Title = "Marklyft 180 kg" });

        var monday = ScheduleBuilder.StartOfWeek(DateOnly.FromDateTime(DateTime.Today));
        db.CheckIns.AddRange(
            new WeeklyCheckIn { ClientId = alex.Id, WeekStart = monday.AddDays(-7), Energy = 4, Sleep = 3, Stress = 2, Comment = "Bra vecka! Lite stel i ländryggen efter marken.", CoachReply = "Bra jobbat! Vi sänker marken 5 kg nästa pass." },
            new WeeklyCheckIn { ClientId = alex.Id, WeekStart = monday, Energy = 5, Sleep = 4, Stress = 2, Comment = "Känns starkt, ny PR på bänken." },
            new WeeklyCheckIn { ClientId = johan.Id, WeekStart = monday, Energy = 2, Sleep = 2, Stress = 4, Comment = "Mycket på jobbet, svårt att hinna." });

        db.CoachNotes.AddRange(
            new CoachNote { CoachId = coach.Id, ClientId = alex.Id, Text = "Gammal axelskada vänster sida – undvik bred grepp i bänk.", CreatedAt = DateTime.UtcNow.AddDays(-30) },
            new CoachNote { CoachId = coach.Id, ClientId = johan.Id, Text = "Behöver kortare pass – testa 45 min-varianter.", CreatedAt = DateTime.UtcNow.AddDays(-2) });

        for (var i = 0; i < 6; i++)
            db.BodyMeasurements.Add(new BodyMeasurement
            {
                ClientId = alex.Id, Date = DateOnly.FromDateTime(DateTime.Today.AddDays(-7 * (5 - i))),
                WeightKg = 84.5m - i * 0.4m, BodyFatPercent = 18.5m - i * 0.3m, WaistCm = 88 - i * 0.5m
            });

        db.ChatMessages.AddRange(
            new ChatMessage { SenderId = alex.Id, RecipientId = coach.Id, Text = "Ska jag köra 4 eller 5 set på bänken idag?" },
            new ChatMessage { SenderId = johan.Id, RecipientId = coach.Id, Text = "Hinner bara 2 pass denna vecka, vilka ska jag prioritera?" },
            new ChatMessage { SenderId = emma.Id, RecipientId = coach.Id, Text = "Tack för programmet! 💪" });

        db.Leads.Add(new Lead { Name = "Sara Nilsson", Email = "sara@example.com", Service = "Personlig träning 1:1", Message = "Hej! Jag vill komma igång med styrketräning efter graviditet." });

        await db.SaveChangesAsync();
    }

    private static async Task<AppUser> CreateUser(UserManager<AppUser> users, string email, string first, string last, string role, string? coachId)
    {
        var u = new AppUser { UserName = email, Email = email, EmailConfirmed = true, FirstName = first, LastName = last, CoachId = coachId };
        var res = await users.CreateAsync(u, DemoPassword);
        if (!res.Succeeded) throw new InvalidOperationException(string.Join(", ", res.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(u, role);
        return u;
    }

    private static TrainingProgram Template(string coachId, string name, string desc,
        List<(string Name, string Focus, DayOfWeek Day, List<(string Ex, int Sets, string Reps, decimal? Kg)> Exercises)> workouts,
        Dictionary<string, int> ex) =>
        new()
        {
            CoachId = coachId, Name = name, Description = desc,
            Workouts = workouts.Select((w, i) => new WorkoutTemplate
            {
                Name = w.Name, Focus = w.Focus, PlannedDay = w.Day, Order = i, EstimatedMinutes = 45 + w.Exercises.Count * 5,
                Exercises = w.Exercises.Select((e, j) => new WorkoutTemplateExercise
                {
                    ExerciseId = ex[e.Ex], Sets = e.Sets, Reps = e.Reps, TargetWeightKg = e.Kg, Order = j,
                    RestSeconds = e.Reps.Length <= 2 && int.TryParse(e.Reps, out var r) && r <= 5 ? 180 : 90
                }).ToList()
            }).ToList()
        };

    private static async Task SeedHistory(AppDbContext db, AppUser client, TrainingProgram program, double adherence)
    {
        var rnd = new Random(client.Email!.GetHashCode());
        var today = DateOnly.FromDateTime(DateTime.Today);
        var start = DateOnly.FromDateTime(program.CreatedAt.ToLocalTime());
        var templates = await db.WorkoutTemplates.Include(w => w.Exercises).Where(w => w.ProgramId == program.Id).ToListAsync();

        for (var d = start; d < today; d = d.AddDays(1))
        {
            foreach (var w in templates.Where(t => t.PlannedDay == d.DayOfWeek))
            {
                if (rnd.NextDouble() > adherence) continue;
                var weeks = (d.DayNumber - start.DayNumber) / 7;
                var startedAt = d.ToDateTime(new TimeOnly(17, 30)).ToUniversalTime();
                var s = new WorkoutSession
                {
                    ClientId = client.Id, WorkoutTemplateId = w.Id, Name = w.Name, Kind = SessionKind.PT,
                    StartedAt = startedAt, CompletedAt = startedAt.AddMinutes(w.EstimatedMinutes + rnd.Next(-10, 10))
                };
                foreach (var e in w.Exercises)
                {
                    var target = e.TargetWeightKg ?? 0;
                    var reps = int.TryParse(e.Reps.Split('-')[0], out var r) ? r : 10;
                    var weight = target == 0 ? 0 : Math.Round((target * 0.9m + weeks * 2.5m) / 2.5m) * 2.5m;
                    for (var set = 1; set <= e.Sets; set++)
                        s.Sets.Add(new SetLog { ExerciseId = e.ExerciseId, SetNumber = set, WeightKg = weight, Reps = reps + rnd.Next(0, 2), Rpe = 7 + rnd.Next(0, 3), LoggedAt = s.CompletedAt.Value });
                }
                db.WorkoutSessions.Add(s);
            }
        }
        await db.SaveChangesAsync();
    }

    private static WorkoutSession PrivateSession(string clientId, string name, int exerciseId, bool shared, int daysAgo)
    {
        var start = DateTime.UtcNow.Date.AddDays(-daysAgo).AddHours(7);
        return new WorkoutSession
        {
            ClientId = clientId, Name = name, Kind = SessionKind.Private, SharedWithCoach = shared, StartedAt = start, CompletedAt = start.AddMinutes(40),
            Sets = [new SetLog { ExerciseId = exerciseId, SetNumber = 1, WeightKg = shared ? 14 : 0, Reps = shared ? 12 : 60, LoggedAt = start.AddMinutes(30) }]
        };
    }

    private static List<Exercise> ExerciseBank() =>
    [
        new() { Name = "Knäböj", MuscleGroup = "Ben", Equipment = "Skivstång", Instructions = "Stå axelbrett, stången på övre ryggen. Böj i höft och knä till minst parallellt, håll bröstet uppe och tryck upp genom hela foten." },
        new() { Name = "Marklyft", MuscleGroup = "Rygg", Equipment = "Skivstång", Instructions = "Stången över mitten av foten. Greppa strax utanför benen, spänn ryggen och res dig genom att trycka golvet ifrån dig." },
        new() { Name = "Rumänska marklyft", MuscleGroup = "Baksida lår", Equipment = "Skivstång", Instructions = "Lätt böjda knän. Fäll i höften med rak rygg tills du känner stretch i baksida lår, res dig genom att föra fram höften." },
        new() { Name = "Bänkpress", MuscleGroup = "Bröst", Equipment = "Skivstång", Instructions = "Skulderbladen ihop och ned. Sänk stången kontrollerat till nedre bröstet och pressa upp." },
        new() { Name = "Lutande hantelpress", MuscleGroup = "Bröst", Equipment = "Hantlar", Instructions = "Bänk i 30–45°. Pressa hantlarna upp och lätt inåt, sänk kontrollerat." },
        new() { Name = "Militärpress", MuscleGroup = "Axlar", Equipment = "Skivstång", Instructions = "Stående, spänd mage och säte. Pressa stången rakt upp över huvudet." },
        new() { Name = "Axelpress med hantlar", MuscleGroup = "Axlar", Equipment = "Hantlar", Instructions = "Sittande eller stående. Pressa hantlarna upp över huvudet utan att svanka." },
        new() { Name = "Sidolyft", MuscleGroup = "Axlar", Equipment = "Hantlar", Instructions = "Lyft hantlarna ut åt sidorna till axelhöjd med lätt böjda armbågar." },
        new() { Name = "Skivstångsrodd", MuscleGroup = "Rygg", Equipment = "Skivstång", Instructions = "Framåtlutad med rak rygg. Dra stången mot naveln och för ihop skulderbladen." },
        new() { Name = "Latsdrag", MuscleGroup = "Rygg", Equipment = "Kabel", Instructions = "Dra stången ned mot övre bröstet, led med armbågarna." },
        new() { Name = "Chins", MuscleGroup = "Rygg", Equipment = "Kroppsvikt", Instructions = "Underhandsgrepp. Dra dig upp tills hakan är över stången, sänk kontrollerat." },
        new() { Name = "Dips", MuscleGroup = "Bröst", Equipment = "Kroppsvikt", Instructions = "Sänk kroppen tills överarmarna är parallella med golvet och pressa upp." },
        new() { Name = "Bicepscurl", MuscleGroup = "Armar", Equipment = "Hantlar", Instructions = "Armbågarna intill kroppen. Curla upp och sänk långsamt." },
        new() { Name = "Triceps pushdown", MuscleGroup = "Armar", Equipment = "Kabel", Instructions = "Armbågarna fixerade. Pressa ned tills armarna är raka." },
        new() { Name = "Benpress", MuscleGroup = "Ben", Equipment = "Maskin", Instructions = "Fötterna axelbrett på plattan. Sänk tills knäna är ca 90°, pressa upp utan att låsa knäna." },
        new() { Name = "Bulgarian split squat", MuscleGroup = "Ben", Equipment = "Hantlar", Instructions = "Bakre foten på bänk. Sänk bakre knät mot golvet, tryck upp genom främre hälen." },
        new() { Name = "Hip thrust", MuscleGroup = "Säte", Equipment = "Skivstång", Instructions = "Övre ryggen mot bänk. Pressa upp höften tills kroppen är rak, kläm ihop sätet." },
        new() { Name = "Vadpress", MuscleGroup = "Ben", Equipment = "Maskin", Instructions = "Gå upp på tå så högt det går, sänk långsamt till full stretch." },
        new() { Name = "Planka", MuscleGroup = "Core", Equipment = "Kroppsvikt", Instructions = "Underarmarna i golvet, kroppen rak från huvud till häl. Spänn mage och säte." },
        new() { Name = "Sidoplanka", MuscleGroup = "Core", Equipment = "Kroppsvikt", Instructions = "Ligg på sidan på underarmen, lyft höften så kroppen blir rak." },
        new() { Name = "Seated knee raise", MuscleGroup = "Core", Equipment = "Kroppsvikt", Instructions = "Sitt på bänkkanten, luta bakåt och dra knäna mot bröstet." },
    ];
}
