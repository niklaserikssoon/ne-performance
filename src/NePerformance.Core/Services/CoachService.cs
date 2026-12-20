using Microsoft.EntityFrameworkCore;
using NePerformance.Shared;

namespace NePerformance.Core.Services;

public record CoachDashboard(int ActiveClients, int CompletedSessionsThisWeek, int UnreadMessages, int MissedThisWeek, List<ClientRow> Clients, List<ActivityItem> RecentActivity, int NewLeads);

public record ClientRow(string Id, string Name, string Initials, string Email, string? ProgramName, int DoneThisWeek, int PlannedThisWeek, DateTime? LastWorkout, bool IsActive);

public record ActivityItem(int SessionId, string ClientId, string ClientName, string SessionName, DateTime CompletedAt, int SetCount, decimal VolumeKg, bool HasComment, bool IsSharedPrivate);

public record ProgressPoint(DateTime Date, decimal Value);

public record ExerciseProgress(int ExerciseId, string ExerciseName, List<ProgressPoint> Points);

public record ClientDetail(
    AppUser Client,
    TrainingProgram? Program,
    List<ScheduleItemDto> ThisWeek,
    List<SessionHistoryDto> History,
    List<ExerciseProgress> Progress,
    List<PersonalRecordDto> Records,
    List<ClientGoal> Goals,
    List<WeeklyCheckIn> CheckIns,
    List<CoachNote> Notes,
    List<BodyMeasurement> Measurements);

/// <summary>Coachens arbetsyta. Alla frågor om pass går via <see cref="PrivacyExtensions.VisibleToCoach"/>.</summary>
public class CoachService(AppDbContext db)
{
    public async Task<CoachDashboard> GetDashboardAsync(string coachId)
    {
        var clients = await GetClientsAsync(coachId);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var weekStart = ScheduleBuilder.StartOfWeek(today).ToDateTime(TimeOnly.MinValue);

        var recent = await db.WorkoutSessions.VisibleToCoach(coachId)
            .Where(s => s.CompletedAt != null)
            .OrderByDescending(s => s.CompletedAt)
            .Take(8)
            .Select(s => new ActivityItem(s.Id, s.ClientId, s.Client!.FirstName + " " + s.Client.LastName, s.Name, s.CompletedAt!.Value,
                s.Sets.Count, s.Sets.Sum(x => x.WeightKg * x.Reps), s.CoachComment != null, s.Kind == SessionKind.Private))
            .ToListAsync();

        var completedThisWeek = await db.WorkoutSessions.VisibleToCoach(coachId)
            .CountAsync(s => s.CompletedAt != null && s.StartedAt >= weekStart);

        var unread = await db.ChatMessages.CountAsync(m => m.RecipientId == coachId && m.ReadAt == null);
        var leads = await db.Leads.CountAsync(l => !l.Handled);

        var missed = 0;
        foreach (var c in clients.Where(c => c.IsActive))
            missed += (await GetWeekScheduleAsync(coachId, c.Id)).Count(s => s.Status == SessionStatus.Missed);

        return new CoachDashboard(clients.Count(c => c.IsActive), completedThisWeek, unread, missed, clients, recent, leads);
    }

    public async Task<List<ClientRow>> GetClientsAsync(string coachId)
    {
        var clients = await db.Users.Where(u => u.CoachId == coachId).OrderBy(u => u.FirstName).ToListAsync();
        var rows = new List<ClientRow>();
        foreach (var c in clients)
        {
            var program = await db.Programs.Where(p => p.ClientId == c.Id && p.IsActive)
                .OrderByDescending(p => p.CreatedAt).Select(p => p.Name).FirstOrDefaultAsync();
            var week = await GetWeekScheduleAsync(coachId, c.Id);
            var last = await db.WorkoutSessions.VisibleToCoach(coachId)
                .Where(s => s.ClientId == c.Id && s.CompletedAt != null)
                .MaxAsync(s => s.CompletedAt);
            rows.Add(new ClientRow(c.Id, c.FullName, c.Initials, c.Email ?? "", program,
                week.Count(s => s.Kind == SessionKind.PT && s.Status == SessionStatus.Completed),
                // Mål = antal pass med planerad veckodag i programmet (extra pass höjer inte målet)
                await db.WorkoutTemplates.CountAsync(w => w.Program!.ClientId == c.Id && w.Program.IsActive && w.PlannedDay != null),
                last, c.IsActive));
        }
        return rows;
    }

    private async Task<List<ScheduleItemDto>> GetWeekScheduleAsync(string coachId, string clientId)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var from = ScheduleBuilder.StartOfWeek(today);
        var to = from.AddDays(6);
        var program = await db.Programs.Include(p => p.Workouts)
            .Where(p => p.ClientId == clientId && p.CoachId == coachId && p.IsActive)
            .OrderByDescending(p => p.CreatedAt).FirstOrDefaultAsync();
        var fromDt = from.ToDateTime(TimeOnly.MinValue);
        var toDt = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var sessions = await db.WorkoutSessions.VisibleToCoach(coachId).Include(s => s.WorkoutTemplate)
            .Where(s => s.ClientId == clientId && s.StartedAt >= fromDt && s.StartedAt < toDt)
            .ToListAsync();
        return ScheduleBuilder.Build(program, sessions, from, to, today);
    }

    public async Task<ClientDetail?> GetClientDetailAsync(string coachId, string clientId)
    {
        var client = await db.Users.FirstOrDefaultAsync(u => u.Id == clientId && u.CoachId == coachId);
        if (client is null) return null;

        var program = await db.Programs
            .Include(p => p.Workouts.OrderBy(w => w.Order)).ThenInclude(w => w.Exercises.OrderBy(e => e.Order)).ThenInclude(e => e.Exercise)
            .Where(p => p.ClientId == clientId && p.IsActive)
            .OrderByDescending(p => p.CreatedAt).FirstOrDefaultAsync();

        var visible = db.WorkoutSessions.VisibleToCoach(coachId).Where(s => s.ClientId == clientId);

        var history = await visible.Where(s => s.CompletedAt != null)
            .OrderByDescending(s => s.CompletedAt).Take(30)
            .Select(s => new SessionHistoryDto(s.Id, s.Name, s.Kind, s.CompletedAt!.Value, s.Sets.Count,
                s.Sets.Sum(x => x.WeightKg * x.Reps), s.SharedWithCoach, s.CoachComment))
            .ToListAsync();

        // Progression: bästa uppskattade 1RM per pass och övning – endast synliga pass
        var sets = await db.SetLogs
            .Where(x => visible.Any(s => s.Id == x.WorkoutSessionId && s.CompletedAt != null) && x.Reps > 0)
            .Select(x => new { x.ExerciseId, x.Exercise!.Name, x.WeightKg, x.Reps, x.WorkoutSessionId, x.Session!.CompletedAt })
            .ToListAsync();

        var progress = sets.GroupBy(x => new { x.ExerciseId, x.Name })
            .Select(g => new ExerciseProgress(g.Key.ExerciseId, g.Key.Name,
                g.GroupBy(x => x.WorkoutSessionId)
                 .Select(sg => new ProgressPoint(sg.First().CompletedAt!.Value, sg.Max(x => ClientTrainingService.Epley(x.WeightKg, x.Reps))))
                 .OrderBy(p => p.Date).ToList()))
            .Where(p => p.Points.Count > 1)
            .OrderByDescending(p => p.Points.Count)
            .ToList();

        var records = sets.GroupBy(x => x.ExerciseId)
            .Select(g => g.Select(x => new PersonalRecordDto(x.ExerciseId, x.Name, x.WeightKg, x.Reps, ClientTrainingService.Epley(x.WeightKg, x.Reps), x.CompletedAt!.Value))
                .MaxBy(p => p.Estimated1Rm)!)
            .OrderByDescending(p => p.Estimated1Rm).ToList();

        return new ClientDetail(
            client, program,
            await GetWeekScheduleAsync(coachId, clientId),
            history, progress, records,
            await db.ClientGoals.Where(g => g.ClientId == clientId).OrderBy(g => g.IsAchieved).ThenBy(g => g.TargetDate).ToListAsync(),
            await db.CheckIns.Where(c => c.ClientId == clientId).OrderByDescending(c => c.WeekStart).Take(8).ToListAsync(),
            await db.CoachNotes.Where(n => n.ClientId == clientId && n.CoachId == coachId).OrderByDescending(n => n.CreatedAt).ToListAsync(),
            await db.BodyMeasurements.Where(m => m.ClientId == clientId).OrderBy(m => m.Date).ToListAsync());
    }

    public async Task<WorkoutSession?> GetSessionAsync(string coachId, int sessionId) =>
        await db.WorkoutSessions.VisibleToCoach(coachId)
            .Include(s => s.Client)
            .Include(s => s.Sets.OrderBy(x => x.ExerciseId).ThenBy(x => x.SetNumber)).ThenInclude(x => x.Exercise)
            .FirstOrDefaultAsync(s => s.Id == sessionId);

    public async Task<bool> CommentSessionAsync(string coachId, int sessionId, string comment)
    {
        var s = await db.WorkoutSessions.VisibleToCoach(coachId).FirstOrDefaultAsync(x => x.Id == sessionId);
        if (s is null) return false;
        s.CoachComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        s.CoachCommentAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task AddNoteAsync(string coachId, string clientId, string text)
    {
        if (!await IsMyClient(coachId, clientId) || string.IsNullOrWhiteSpace(text)) return;
        db.CoachNotes.Add(new CoachNote { CoachId = coachId, ClientId = clientId, Text = text.Trim() });
        await db.SaveChangesAsync();
    }

    public async Task AddGoalAsync(string coachId, string clientId, string title, DateOnly? target)
    {
        if (!await IsMyClient(coachId, clientId) || string.IsNullOrWhiteSpace(title)) return;
        db.ClientGoals.Add(new ClientGoal { ClientId = clientId, Title = title.Trim(), TargetDate = target });
        await db.SaveChangesAsync();
    }

    public async Task ToggleGoalAsync(string coachId, int goalId)
    {
        var g = await db.ClientGoals.FirstOrDefaultAsync(x => x.Id == goalId);
        if (g is null || !await IsMyClient(coachId, g.ClientId)) return;
        g.IsAchieved = !g.IsAchieved;
        await db.SaveChangesAsync();
    }

    public async Task ReplyCheckInAsync(string coachId, int checkInId, string reply)
    {
        var c = await db.CheckIns.FirstOrDefaultAsync(x => x.Id == checkInId);
        if (c is null || !await IsMyClient(coachId, c.ClientId)) return;
        c.CoachReply = reply.Trim();
        await db.SaveChangesAsync();
    }

    public async Task SetClientActiveAsync(string coachId, string clientId, bool active)
    {
        var u = await db.Users.FirstOrDefaultAsync(x => x.Id == clientId && x.CoachId == coachId);
        if (u is null) return;
        u.IsActive = active;
        await db.SaveChangesAsync();
    }

    public Task<List<Lead>> GetLeadsAsync() => db.Leads.OrderBy(l => l.Handled).ThenByDescending(l => l.CreatedAt).ToListAsync();

    public async Task MarkLeadHandledAsync(int id)
    {
        var l = await db.Leads.FindAsync(id);
        if (l is null) return;
        l.Handled = true;
        await db.SaveChangesAsync();
    }

    private Task<bool> IsMyClient(string coachId, string clientId) =>
        db.Users.AnyAsync(u => u.Id == clientId && u.CoachId == coachId);
}
