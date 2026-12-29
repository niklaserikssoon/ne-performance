using Microsoft.EntityFrameworkCore;
using NePerformance.Shared;

namespace NePerformance.Core.Services;

/// <summary>Allt som klienten gör: se sitt program, logga pass, se schema och rekord.</summary>
public class ClientTrainingService(AppDbContext db, ExerciseService exerciseBank)
{
    public async Task<TrainingProgram?> GetActiveProgramAsync(string clientId) =>
        await db.Programs
            .Include(p => p.Coach)
            .Include(p => p.Workouts.OrderBy(w => w.Order)).ThenInclude(w => w.Exercises)
            .Where(p => p.ClientId == clientId && p.IsActive)
            .OrderByDescending(p => p.CreatedAt)
            .FirstOrDefaultAsync();

    public async Task<ProgramDto?> GetProgramAsync(string clientId)
    {
        var p = await GetActiveProgramAsync(clientId);
        return p is null ? null : new ProgramDto(p.Id, p.Name, p.Description, p.Coach?.FullName ?? "",
            p.Workouts.Select(ToSummary).ToList());
    }

    public static WorkoutSummaryDto ToSummary(WorkoutTemplate w) =>
        new(w.Id, w.Name, w.Focus, w.Exercises.Count, w.EstimatedMinutes, w.PlannedDay);

    public async Task<WorkoutDetailDto?> GetWorkoutAsync(string clientId, int workoutId)
    {
        var w = await db.WorkoutTemplates
            .Include(x => x.Exercises.OrderBy(e => e.Order)).ThenInclude(e => e.Exercise)
            .FirstOrDefaultAsync(x => x.Id == workoutId && x.Program!.ClientId == clientId);
        if (w is null) return null;

        var exerciseIds = w.Exercises.Select(e => e.ExerciseId).ToList();
        var last = await LastPerformanceAsync(clientId, exerciseIds, excludeSessionId: null);

        return new WorkoutDetailDto(w.Id, w.Name, w.Focus, w.Notes, w.EstimatedMinutes,
            w.Exercises.Select(e => new WorkoutExerciseDto(
                e.ExerciseId, e.Exercise!.Name, e.Exercise.MuscleGroup, e.Exercise.ImageUrl,
                e.Sets, e.Reps, e.TargetWeightKg, e.RestSeconds, e.Notes,
                last.TryGetValue(e.ExerciseId, out var sets) ? FormatSets(sets) : null)).ToList());
    }

    /// <summary>Senaste genomförda set per övning – visas direkt vid varje övning.</summary>
    private async Task<Dictionary<int, List<SetLog>>> LastPerformanceAsync(string clientId, List<int> exerciseIds, int? excludeSessionId)
    {
        var logs = await db.SetLogs
            .Where(s => exerciseIds.Contains(s.ExerciseId)
                        && s.Session!.ClientId == clientId
                        && s.Session.CompletedAt != null
                        && s.WorkoutSessionId != excludeSessionId)
            .Select(s => new { s.ExerciseId, s.WorkoutSessionId, s.Session!.CompletedAt, Log = s })
            .ToListAsync();

        return logs
            .GroupBy(x => x.ExerciseId)
            .ToDictionary(g => g.Key, g =>
            {
                var lastSession = g.OrderByDescending(x => x.CompletedAt).First().WorkoutSessionId;
                return g.Where(x => x.WorkoutSessionId == lastSession).Select(x => x.Log).OrderBy(x => x.SetNumber).ToList();
            });
    }

    private static string FormatSets(List<SetLog> sets) =>
        string.Join(", ", sets.Select(s => $"{s.WeightKg:0.##}kg×{s.Reps}"));

    // ---------------- Pass ----------------

    public async Task<SessionDto> StartSessionAsync(string clientId, StartSessionRequest req)
    {
        // Återuppta ett redan påbörjat pass för samma mall / samma sparade pass
        var savedId = req.WorkoutTemplateId is null ? req.SavedWorkoutId : null;
        var existing = await db.WorkoutSessions.FirstOrDefaultAsync(s =>
            s.ClientId == clientId && s.CompletedAt == null && s.WorkoutTemplateId == req.WorkoutTemplateId
            && s.SavedWorkoutId == savedId
            && s.StartedAt > DateTime.UtcNow.AddHours(-12));
        if (existing is not null) return (await GetSessionAsync(clientId, existing.Id))!;

        var session = new WorkoutSession { ClientId = clientId, StartedAt = DateTime.UtcNow };
        if (req.WorkoutTemplateId is int tid)
        {
            var template = await db.WorkoutTemplates.Include(t => t.Program)
                .FirstOrDefaultAsync(t => t.Id == tid && t.Program!.ClientId == clientId)
                ?? throw new InvalidOperationException("Passet finns inte i ditt program.");
            session.WorkoutTemplateId = tid;
            session.Name = template.Name;
            session.Kind = SessionKind.PT;
        }
        else if (savedId is int sid)
        {
            var saved = await db.SavedWorkouts.Include(w => w.Exercises)
                .FirstOrDefaultAsync(w => w.Id == sid && w.ClientId == clientId)
                ?? throw new InvalidOperationException("Det sparade passet finns inte längre.");
            session.SavedWorkoutId = sid;
            session.Name = saved.Name;
            session.Kind = SessionKind.Private;
            session.ExtraExercises = saved.Exercises.OrderBy(e => e.Order).Select((e, i) => new SessionExtraExercise
            {
                ExerciseId = e.ExerciseId, Order = i,
                TargetSets = e.Sets, TargetReps = e.Reps, TargetWeightKg = e.WeightKg
            }).ToList();
        }
        else
        {
            session.Name = string.IsNullOrWhiteSpace(req.Name) ? "Eget pass" : req.Name.Trim();
            session.Kind = SessionKind.Private;
        }
        db.WorkoutSessions.Add(session);
        await db.SaveChangesAsync();
        return (await GetSessionAsync(clientId, session.Id))!;
    }

    public async Task<SessionDto?> GetSessionAsync(string clientId, int sessionId)
    {
        var s = await db.WorkoutSessions
            .Include(x => x.Sets)
            .Include(x => x.ExtraExercises).ThenInclude(e => e.Exercise)
            .Include(x => x.WorkoutTemplate).ThenInclude(t => t!.Exercises).ThenInclude(e => e.Exercise)
            .FirstOrDefaultAsync(x => x.Id == sessionId && x.ClientId == clientId);
        return s is null ? null : await ToSessionDtoAsync(s, clientId);
    }

    internal async Task<SessionDto> ToSessionDtoAsync(WorkoutSession s, string clientId)
    {
        var planned = s.WorkoutTemplate?.Exercises.OrderBy(e => e.Order).ToList() ?? [];
        var exerciseIds = planned.Select(e => e.ExerciseId)
            .Concat(s.ExtraExercises.Select(e => e.ExerciseId))
            .Concat(s.Sets.Select(x => x.ExerciseId)).Distinct().ToList();
        var prev = await LastPerformanceAsync(clientId, exerciseIds, s.Id);
        var exerciseInfo = await db.Exercises.Where(e => exerciseIds.Contains(e.Id)).ToDictionaryAsync(e => e.Id);

        List<SetLogDto> SetsFor(int exId) => s.Sets.Where(x => x.ExerciseId == exId).OrderBy(x => x.SetNumber)
            .Select(ToDto).ToList();
        List<SetLogDto> PrevFor(int exId) => prev.TryGetValue(exId, out var p) ? p.Select(ToDto).ToList() : [];

        var list = planned.Select(e => new SessionExerciseDto(
            e.ExerciseId, e.Exercise!.Name, e.Exercise.MuscleGroup, e.Exercise.ImageUrl,
            e.Sets, e.Reps, e.TargetWeightKg, e.RestSeconds, e.Notes, SetsFor(e.ExerciseId), PrevFor(e.ExerciseId))).ToList();

        var extraIds = s.ExtraExercises.OrderBy(e => e.Order).Select(e => e.ExerciseId)
            .Concat(s.Sets.Select(x => x.ExerciseId))
            .Distinct().Where(id => list.All(l => l.ExerciseId != id));
        foreach (var id in extraIds)
        {
            var ex = exerciseInfo[id];
            var target = s.ExtraExercises.FirstOrDefault(e => e.ExerciseId == id);
            list.Add(new SessionExerciseDto(id, ex.Name, ex.MuscleGroup, ex.ImageUrl,
                target?.TargetSets ?? 3, target?.TargetReps ?? "8-12", target?.TargetWeightKg, 90, null, SetsFor(id), PrevFor(id)));
        }

        var status = s.CompletedAt is null ? SessionStatus.InProgress : SessionStatus.Completed;
        return new SessionDto(s.Id, s.Name, s.Kind, status, s.StartedAt, s.CompletedAt, s.SharedWithCoach, s.Notes, s.CoachComment, list, s.SavedWorkoutId);
    }

    public static SetLogDto ToDto(SetLog x) => new(x.Id, x.ExerciseId, x.SetNumber, x.WeightKg, x.Reps, x.Rpe);

    public async Task<SetLogDto?> LogSetAsync(string clientId, int sessionId, LogSetRequest req)
    {
        var session = await db.WorkoutSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.ClientId == clientId);
        if (session is null) return null;
        if (req.Reps < 0 || req.WeightKg < 0 || req.Rpe is < 1 or > 10)
            throw new ArgumentException("Ogiltiga värden för set.");

        var existing = await db.SetLogs.FirstOrDefaultAsync(x =>
            x.WorkoutSessionId == sessionId && x.ExerciseId == req.ExerciseId && x.SetNumber == req.SetNumber);
        if (existing is null)
        {
            existing = new SetLog { WorkoutSessionId = sessionId, ExerciseId = req.ExerciseId, SetNumber = req.SetNumber };
            db.SetLogs.Add(existing);
        }
        existing.WeightKg = req.WeightKg;
        existing.Reps = req.Reps;
        existing.Rpe = req.Rpe;
        existing.LoggedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return ToDto(existing);
    }

    public async Task<bool> DeleteSetAsync(string clientId, int sessionId, int setId)
    {
        var set = await db.SetLogs.FirstOrDefaultAsync(x =>
            x.Id == setId && x.WorkoutSessionId == sessionId && x.Session!.ClientId == clientId);
        if (set is null) return false;
        db.SetLogs.Remove(set);
        await db.SaveChangesAsync();
        return true;
    }

    /// <summary>
    /// Lägger till en övning i passet – antingen en befintlig (id) eller via namn.
    /// Ett namn som inte finns i övningsbanken sparas där automatiskt.
    /// </summary>
    public async Task<bool> AddExerciseAsync(string clientId, int sessionId, int? exerciseId, string? name)
    {
        var session = await db.WorkoutSessions.Include(s => s.ExtraExercises)
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.ClientId == clientId);
        if (session is null) return false;

        if (exerciseId is null)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Ange en övning.");
            exerciseId = (await exerciseBank.GetOrCreateAsync(name, clientId)).Id;
        }
        else if (!await db.Exercises.AnyAsync(e => e.Id == exerciseId)) return false;
        if (session.ExtraExercises.All(e => e.ExerciseId != exerciseId))
            session.ExtraExercises.Add(new SessionExtraExercise { ExerciseId = exerciseId.Value, Order = session.ExtraExercises.Count });
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<SessionDto?> CompleteSessionAsync(string clientId, int sessionId, string? notes)
    {
        var session = await db.WorkoutSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.ClientId == clientId);
        if (session is null) return null;
        session.CompletedAt ??= DateTime.UtcNow;
        session.Notes = notes;
        await db.SaveChangesAsync();
        return await GetSessionAsync(clientId, sessionId);
    }

    public async Task<bool> SetSharedAsync(string clientId, int sessionId, bool shared)
    {
        var session = await db.WorkoutSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.ClientId == clientId);
        if (session is null || session.Kind == SessionKind.PT) return false;
        session.SharedWithCoach = shared;
        await db.SaveChangesAsync();
        return true;
    }

    // ---------------- Sparade pass ----------------

    /// <summary>
    /// Sparar ett pass som klienten gillade. Övningarna tas i samma ordning som i passet,
    /// med antal set, reps och tyngsta vikt från det som faktiskt loggades.
    /// </summary>
    public async Task<SavedWorkoutDto?> SaveSessionAsWorkoutAsync(string clientId, int sessionId, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Ge passet ett namn.");
        var dto = await GetSessionAsync(clientId, sessionId);
        if (dto is null) return null;

        var exercises = dto.Exercises.Where(e => e.Sets.Count > 0).Select((e, i) => new SavedWorkoutExercise
        {
            ExerciseId = e.ExerciseId,
            Order = i,
            Sets = e.Sets.Count,
            Reps = RepsText(e.Sets.Select(x => x.Reps).ToList()),
            WeightKg = e.Sets.Max(x => x.WeightKg) is > 0 and var w ? w : null
        }).ToList();
        if (exercises.Count == 0) throw new ArgumentException("Passet har inga loggade set att spara.");

        var saved = new SavedWorkout { ClientId = clientId, Name = name.Trim()[..Math.Min(name.Trim().Length, 100)], Exercises = exercises };
        db.SavedWorkouts.Add(saved);
        await db.SaveChangesAsync();
        return new SavedWorkoutDto(saved.Id, saved.Name, exercises.Count,
            string.Join(", ", dto.Exercises.Where(e => e.Sets.Count > 0).Select(e => e.Name)), saved.CreatedAt);
    }

    /// <summary>"10" om alla set hade samma reps, annars spannet, t.ex. "8-10".</summary>
    private static string RepsText(List<int> reps)
    {
        var (min, max) = (reps.Min(), reps.Max());
        return min == max ? min.ToString() : $"{min}-{max}";
    }

    public async Task<List<SavedWorkoutDto>> GetSavedWorkoutsAsync(string clientId)
    {
        var list = await db.SavedWorkouts
            .Where(w => w.ClientId == clientId)
            .OrderByDescending(w => w.CreatedAt)
            .Select(w => new
            {
                w.Id, w.Name, w.CreatedAt,
                Names = w.Exercises.OrderBy(e => e.Order).Select(e => e.Exercise!.Name).ToList()
            })
            .ToListAsync();
        return list.Select(w => new SavedWorkoutDto(w.Id, w.Name, w.Names.Count, string.Join(", ", w.Names), w.CreatedAt)).ToList();
    }

    public async Task<bool> DeleteSavedWorkoutAsync(string clientId, int id)
    {
        var w = await db.SavedWorkouts.FirstOrDefaultAsync(x => x.Id == id && x.ClientId == clientId);
        if (w is null) return false;
        db.SavedWorkouts.Remove(w);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<List<SessionHistoryDto>> GetHistoryAsync(string clientId, int take = 30) =>
        await db.WorkoutSessions
            .Where(s => s.ClientId == clientId && s.CompletedAt != null)
            .OrderByDescending(s => s.CompletedAt)
            .Take(take)
            .Select(s => new SessionHistoryDto(s.Id, s.Name, s.Kind, s.CompletedAt!.Value, s.Sets.Count,
                s.Sets.Sum(x => x.WeightKg * x.Reps), s.SharedWithCoach, s.CoachComment))
            .ToListAsync();

    // ---------------- Rekord / schema / dashboard ----------------

    /// <summary>Personliga rekord = högsta uppskattade 1RM (Epley) per övning.</summary>
    public async Task<List<PersonalRecordDto>> GetPersonalRecordsAsync(string clientId)
    {
        var sets = await db.SetLogs
            .Where(s => s.Session!.ClientId == clientId && s.Session.CompletedAt != null && s.Reps > 0 && s.WeightKg > 0)
            .Select(s => new { s.ExerciseId, s.Exercise!.Name, s.WeightKg, s.Reps, s.LoggedAt })
            .ToListAsync();

        return sets.GroupBy(s => s.ExerciseId)
            .Select(g => g.Select(s => new PersonalRecordDto(s.ExerciseId, s.Name, s.WeightKg, s.Reps, Epley(s.WeightKg, s.Reps), s.LoggedAt))
                .MaxBy(p => p.Estimated1Rm)!)
            .OrderByDescending(p => p.Date)
            .ToList();
    }

    public static decimal Epley(decimal weight, int reps) =>
        reps <= 1 ? weight : Math.Round(weight * (1 + reps / 30m), 1);

    public async Task<List<ScheduleItemDto>> GetScheduleAsync(string clientId, DateOnly from, DateOnly to)
    {
        var program = await GetActiveProgramAsync(clientId);
        var fromDt = from.ToDateTime(TimeOnly.MinValue);
        var toDt = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var sessions = await db.WorkoutSessions
            .Include(s => s.WorkoutTemplate)
            .Where(s => s.ClientId == clientId && s.StartedAt >= fromDt && s.StartedAt < toDt)
            .ToListAsync();
        return ScheduleBuilder.Build(program, sessions, from, to, DateOnly.FromDateTime(DateTime.Today));
    }

    public async Task<ClientDashboardDto> GetDashboardAsync(AppUser user, string role = Roles.Client)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var weekStart = ScheduleBuilder.StartOfWeek(today);
        var weekStartDt = weekStart.ToDateTime(TimeOnly.MinValue);
        var program = await GetActiveProgramAsync(user.Id);

        var weekSessions = await db.WorkoutSessions
            .Where(s => s.ClientId == user.Id && s.CompletedAt != null && s.StartedAt >= weekStartDt)
            .Select(s => new { s.StartedAt, s.CompletedAt, Volume = s.Sets.Sum(x => x.WeightKg * x.Reps) })
            .ToListAsync();

        var schedule = await GetScheduleAsync(user.Id, today, today.AddDays(13));
        var next = schedule.FirstOrDefault(s => s.Status == SessionStatus.Planned && s.WorkoutTemplateId != null);
        var nextWorkout = next is null ? null : program?.Workouts.FirstOrDefault(w => w.Id == next.WorkoutTemplateId);

        var latestComment = await db.WorkoutSessions
            .Where(s => s.ClientId == user.Id && s.CoachComment != null)
            .OrderByDescending(s => s.CoachCommentAt)
            .Select(s => s.CoachComment)
            .FirstOrDefaultAsync();

        var records = await GetPersonalRecordsAsync(user.Id);

        return new ClientDashboardDto(
            new UserDto(user.Id, user.FirstName, user.LastName, user.Email ?? "", role),
            program?.Coach?.FullName,
            program?.Name,
            weekSessions.Count,
            program?.Workouts.Count(w => w.PlannedDay != null) ?? 0,
            weekSessions.Sum(s => s.Volume),
            (int)weekSessions.Sum(s => (s.CompletedAt!.Value - s.StartedAt).TotalMinutes),
            nextWorkout is null ? null : ToSummary(nextWorkout),
            schedule.Where(s => s.Status == SessionStatus.Planned).Take(5).ToList(),
            records.Take(3).ToList(),
            latestComment);
    }
}

public static class ScheduleBuilder
{
    public static DateOnly StartOfWeek(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));

    /// <summary>
    /// Bygger schemat från programmets planerade veckodagar + faktiskt loggade pass.
    /// Planerade pass i det förflutna som inte genomförts markeras som missade.
    /// </summary>
    public static List<ScheduleItemDto> Build(TrainingProgram? program, List<WorkoutSession> sessions, DateOnly from, DateOnly to, DateOnly today)
    {
        var items = new List<ScheduleItemDto>();
        var programStart = program is null ? today : DateOnly.FromDateTime(program.CreatedAt.ToLocalTime());

        for (var d = from; d <= to; d = d.AddDays(1))
        {
            var day = d;
            var daySessions = sessions.Where(s => DateOnly.FromDateTime(s.StartedAt.ToLocalTime()) == day).ToList();

            foreach (var s in daySessions)
                items.Add(new ScheduleItemDto(day, s.Name, s.Kind,
                    s.CompletedAt is null ? SessionStatus.InProgress : SessionStatus.Completed,
                    s.WorkoutTemplateId, s.Id, s.WorkoutTemplate?.EstimatedMinutes ?? 60));

            if (program is null || day < programStart) continue;
            foreach (var w in program.Workouts.Where(w => w.PlannedDay == day.DayOfWeek))
            {
                if (daySessions.Any(s => s.WorkoutTemplateId == w.Id)) continue;
                var status = day < today ? SessionStatus.Missed : SessionStatus.Planned;
                items.Add(new ScheduleItemDto(day, w.Name, SessionKind.PT, status, w.Id, null, w.EstimatedMinutes));
            }
        }
        return items;
    }
}
