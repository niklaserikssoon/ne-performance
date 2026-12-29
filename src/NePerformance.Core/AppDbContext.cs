using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using NePerformance.Shared;

namespace NePerformance.Core;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<TrainingProgram> Programs => Set<TrainingProgram>();
    public DbSet<WorkoutTemplate> WorkoutTemplates => Set<WorkoutTemplate>();
    public DbSet<WorkoutTemplateExercise> WorkoutTemplateExercises => Set<WorkoutTemplateExercise>();
    public DbSet<WorkoutSession> WorkoutSessions => Set<WorkoutSession>();
    public DbSet<SessionExtraExercise> SessionExtraExercises => Set<SessionExtraExercise>();
    public DbSet<SetLog> SetLogs => Set<SetLog>();
    public DbSet<SavedWorkout> SavedWorkouts => Set<SavedWorkout>();
    public DbSet<SavedWorkoutExercise> SavedWorkoutExercises => Set<SavedWorkoutExercise>();
    public DbSet<BodyMeasurement> BodyMeasurements => Set<BodyMeasurement>();
    public DbSet<ClientGoal> ClientGoals => Set<ClientGoal>();
    public DbSet<CoachNote> CoachNotes => Set<CoachNote>();
    public DbSet<WeeklyCheckIn> CheckIns => Set<WeeklyCheckIn>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<SiteSettings> SiteSettings => Set<SiteSettings>();
    public DbSet<ServicePackage> ServicePackages => Set<ServicePackage>();
    public DbSet<Testimonial> Testimonials => Set<Testimonial>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<Credential> Credentials => Set<Credential>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<SiteSettings>(e => e.Property(x => x.Id).ValueGeneratedNever());
        b.Entity<ServicePackage>(e => e.Property(x => x.Name).HasMaxLength(100));
        b.Entity<Testimonial>(e => e.Property(x => x.Name).HasMaxLength(100));
        b.Entity<Announcement>(e => e.Property(x => x.Title).HasMaxLength(150));
        b.Entity<Credential>(e => { e.Property(x => x.Title).HasMaxLength(150); e.Property(x => x.Issuer).HasMaxLength(150); });

        b.Entity<AppUser>(e =>
        {
            e.Property(x => x.FirstName).HasMaxLength(100);
            e.Property(x => x.LastName).HasMaxLength(100);
            e.HasOne(x => x.Coach).WithMany().HasForeignKey(x => x.CoachId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Invitation>(e =>
        {
            e.HasIndex(x => x.Token).IsUnique();
            e.Property(x => x.Token).HasMaxLength(100);
            e.Property(x => x.Email).HasMaxLength(256);
        });

        // Unikt namn = en gemensam övningsbank utan dubbletter (SQL Servers standardsortering är skiftlägesokänslig).
        b.Entity<Exercise>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(150);
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<TrainingProgram>(e =>
        {
            e.HasOne(x => x.Coach).WithMany().HasForeignKey(x => x.CoachId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Client).WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Workouts).WithOne(x => x.Program).HasForeignKey(x => x.ProgramId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<WorkoutTemplate>(e =>
            e.HasMany(x => x.Exercises).WithOne().HasForeignKey(x => x.WorkoutTemplateId).OnDelete(DeleteBehavior.Cascade));

        b.Entity<WorkoutTemplateExercise>(e => e.Property(x => x.TargetWeightKg).HasPrecision(6, 2));

        b.Entity<WorkoutSession>(e =>
        {
            e.HasOne(x => x.Client).WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.WorkoutTemplate).WithMany().HasForeignKey(x => x.WorkoutTemplateId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(x => x.Sets).WithOne(x => x.Session).HasForeignKey(x => x.WorkoutSessionId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.ExtraExercises).WithOne().HasForeignKey(x => x.WorkoutSessionId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ClientId, x.StartedAt });
        });

        b.Entity<SessionExtraExercise>(e =>
        {
            e.Property(x => x.TargetWeightKg).HasPrecision(6, 2);
            e.Property(x => x.TargetReps).HasMaxLength(20);
        });

        b.Entity<SavedWorkout>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Exercises).WithOne().HasForeignKey(x => x.SavedWorkoutId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.ClientId);
        });

        b.Entity<SavedWorkoutExercise>(e =>
        {
            e.Property(x => x.WeightKg).HasPrecision(6, 2);
            e.Property(x => x.Reps).HasMaxLength(20);
        });

        b.Entity<SetLog>(e =>
        {
            e.Property(x => x.WeightKg).HasPrecision(6, 2);
            e.Property(x => x.Rpe).HasPrecision(3, 1);
            e.HasIndex(x => x.ExerciseId);
        });

        b.Entity<BodyMeasurement>(e =>
        {
            e.Property(x => x.WeightKg).HasPrecision(5, 2);
            e.Property(x => x.BodyFatPercent).HasPrecision(4, 1);
            e.Property(x => x.WaistCm).HasPrecision(5, 1);
        });
    }
}

public static class PrivacyExtensions
{
    /// <summary>
    /// Backend-skydd för privat träning: en coach ser endast PT-pass och pass som klienten
    /// aktivt delat – och bara för sina egna klienter. Använd ALLTID detta i coach-frågor.
    /// </summary>
    public static IQueryable<WorkoutSession> VisibleToCoach(this IQueryable<WorkoutSession> q, string coachId) =>
        q.Where(s => s.Client!.CoachId == coachId && (s.Kind == SessionKind.PT || s.SharedWithCoach));
}
