using Microsoft.EntityFrameworkCore;

namespace NePerformance.Core.Services;

/// <summary>Programbyggare: mallar, individuella program och tilldelning.</summary>
public class ProgramService(AppDbContext db)
{
    public Task<List<TrainingProgram>> GetProgramsAsync(string coachId) =>
        db.Programs.Include(p => p.Client).Include(p => p.Workouts).ThenInclude(w => w.Exercises)
            .Where(p => p.CoachId == coachId)
            .OrderBy(p => p.ClientId != null).ThenBy(p => p.Name)
            .ToListAsync();

    public Task<TrainingProgram?> GetProgramAsync(string coachId, int id) =>
        db.Programs.Include(p => p.Client)
            .Include(p => p.Workouts.OrderBy(w => w.Order)).ThenInclude(w => w.Exercises.OrderBy(e => e.Order)).ThenInclude(e => e.Exercise)
            .FirstOrDefaultAsync(p => p.Id == id && p.CoachId == coachId);

    public async Task<TrainingProgram> CreateAsync(string coachId, string name, string description, string? clientId)
    {
        var p = new TrainingProgram { CoachId = coachId, Name = name.Trim(), Description = description.Trim(), ClientId = clientId };
        if (clientId is not null) await DeactivateOtherAsync(clientId);
        db.Programs.Add(p);
        await db.SaveChangesAsync();
        return p;
    }

    public async Task UpdateAsync(string coachId, int id, string name, string description)
    {
        var p = await db.Programs.FirstOrDefaultAsync(x => x.Id == id && x.CoachId == coachId);
        if (p is null) return;
        p.Name = name.Trim();
        p.Description = description.Trim();
        await db.SaveChangesAsync();
    }

    public async Task<WorkoutTemplate?> AddWorkoutAsync(string coachId, int programId, string name, string focus, DayOfWeek? day, int minutes)
    {
        var p = await db.Programs.Include(x => x.Workouts).FirstOrDefaultAsync(x => x.Id == programId && x.CoachId == coachId);
        if (p is null) return null;
        var w = new WorkoutTemplate { Name = name.Trim(), Focus = focus.Trim(), PlannedDay = day, EstimatedMinutes = minutes, Order = p.Workouts.Count };
        p.Workouts.Add(w);
        await db.SaveChangesAsync();
        return w;
    }

    public async Task UpdateWorkoutAsync(string coachId, WorkoutTemplate updated)
    {
        var w = await db.WorkoutTemplates.FirstOrDefaultAsync(x => x.Id == updated.Id && x.Program!.CoachId == coachId);
        if (w is null) return;
        w.Name = updated.Name; w.Focus = updated.Focus; w.PlannedDay = updated.PlannedDay;
        w.EstimatedMinutes = updated.EstimatedMinutes; w.Notes = updated.Notes;
        await db.SaveChangesAsync();
    }

    public async Task RemoveWorkoutAsync(string coachId, int workoutId)
    {
        var w = await db.WorkoutTemplates.FirstOrDefaultAsync(x => x.Id == workoutId && x.Program!.CoachId == coachId);
        if (w is null) return;
        db.WorkoutTemplates.Remove(w);
        await db.SaveChangesAsync();
    }

    public async Task AddExerciseAsync(string coachId, int workoutId, int exerciseId, int sets, string reps, decimal? weight, int rest, string? notes)
    {
        var w = await db.WorkoutTemplates.Include(x => x.Exercises)
            .FirstOrDefaultAsync(x => x.Id == workoutId && x.Program!.CoachId == coachId);
        if (w is null) return;
        w.Exercises.Add(new WorkoutTemplateExercise
        {
            ExerciseId = exerciseId, Sets = sets, Reps = reps, TargetWeightKg = weight,
            RestSeconds = rest, Notes = notes, Order = w.Exercises.Count
        });
        await db.SaveChangesAsync();
    }

    public async Task UpdateExerciseAsync(string coachId, int id, int sets, string reps, decimal? weight, int rest, string? notes)
    {
        var e = await db.WorkoutTemplateExercises.FirstOrDefaultAsync(x => x.Id == id &&
            db.WorkoutTemplates.Any(w => w.Id == x.WorkoutTemplateId && w.Program!.CoachId == coachId));
        if (e is null) return;
        e.Sets = sets; e.Reps = reps; e.TargetWeightKg = weight; e.RestSeconds = rest; e.Notes = notes;
        await db.SaveChangesAsync();
    }

    public async Task RemoveExerciseAsync(string coachId, int id)
    {
        var e = await db.WorkoutTemplateExercises.FirstOrDefaultAsync(x => x.Id == id &&
            db.WorkoutTemplates.Any(w => w.Id == x.WorkoutTemplateId && w.Program!.CoachId == coachId));
        if (e is null) return;
        db.WorkoutTemplateExercises.Remove(e);
        await db.SaveChangesAsync();
    }

    /// <summary>Kopierar en mall till en klient (individuell anpassning görs sedan på kopian).</summary>
    public async Task<TrainingProgram?> AssignTemplateAsync(string coachId, int templateId, string clientId)
    {
        var t = await GetProgramAsync(coachId, templateId);
        if (t is null || !await db.Users.AnyAsync(u => u.Id == clientId && u.CoachId == coachId)) return null;

        await DeactivateOtherAsync(clientId);
        var copy = new TrainingProgram
        {
            CoachId = coachId, ClientId = clientId, Name = t.Name, Description = t.Description, CopiedFromTemplateId = t.Id,
            Workouts = t.Workouts.Select(w => new WorkoutTemplate
            {
                Name = w.Name, Focus = w.Focus, Notes = w.Notes, Order = w.Order, PlannedDay = w.PlannedDay, EstimatedMinutes = w.EstimatedMinutes,
                Exercises = w.Exercises.Select(e => new WorkoutTemplateExercise
                {
                    ExerciseId = e.ExerciseId, Order = e.Order, Sets = e.Sets, Reps = e.Reps,
                    TargetWeightKg = e.TargetWeightKg, RestSeconds = e.RestSeconds, Notes = e.Notes
                }).ToList()
            }).ToList()
        };
        db.Programs.Add(copy);
        await db.SaveChangesAsync();
        return copy;
    }

    private async Task DeactivateOtherAsync(string clientId) =>
        await db.Programs.Where(p => p.ClientId == clientId && p.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsActive, false));
}

public class ExerciseService(AppDbContext db)
{
    public Task<List<Exercise>> GetAllAsync(string? search = null) =>
        db.Exercises
            .Where(e => search == null || e.Name.Contains(search) || e.MuscleGroup.Contains(search))
            .OrderBy(e => e.MuscleGroup).ThenBy(e => e.Name)
            .ToListAsync();

    public Task<Exercise?> GetAsync(int id) => db.Exercises.FirstOrDefaultAsync(e => e.Id == id);

    public async Task SaveAsync(Exercise e, string coachId)
    {
        if (e.Id == 0)
        {
            e.CreatedById = coachId;
            db.Exercises.Add(e);
        }
        else
        {
            db.Exercises.Update(e);
        }
        await db.SaveChangesAsync();
    }
}

public class LeadService(AppDbContext db)
{
    public async Task SubmitAsync(Lead lead)
    {
        db.Leads.Add(lead);
        await db.SaveChangesAsync();
    }
}
