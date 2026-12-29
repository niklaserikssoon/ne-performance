using Microsoft.AspNetCore.Identity;
using NePerformance.Shared;

namespace NePerformance.Core;

public class AppUser : IdentityUser
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Klientens coach (null för coacher).</summary>
    public string? CoachId { get; set; }
    public AppUser? Coach { get; set; }

    public string FullName => $"{FirstName} {LastName}".Trim();
    public string Initials => $"{FirstName.FirstOrDefault()}{LastName.FirstOrDefault()}".ToUpperInvariant();
}

public class Invitation
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Token { get; set; } = "";
    public string CoachId { get; set; } = "";
    /// <summary>Roll som kontot får vid aktivering. Coach-inbjudan används bara vid första uppstart i produktion.</summary>
    public string Role { get; set; } = Roles.Client;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? AcceptedAt { get; set; }
}

public class Exercise
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string MuscleGroup { get; set; } = "";
    public string Equipment { get; set; } = "";
    public string Instructions { get; set; } = "";
    public string? ImageUrl { get; set; }
    public string? VideoUrl { get; set; }
    /// <summary>Null = global övning. Annars skapad av en coach.</summary>
    public string? CreatedById { get; set; }
}

/// <summary>Ett träningsprogram. ClientId == null betyder återanvändbar mall.</summary>
public class TrainingProgram
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string CoachId { get; set; } = "";
    public AppUser? Coach { get; set; }
    public string? ClientId { get; set; }
    public AppUser? Client { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int? CopiedFromTemplateId { get; set; }
    public List<WorkoutTemplate> Workouts { get; set; } = [];

    public bool IsTemplate => ClientId is null;
}

public class WorkoutTemplate
{
    public int Id { get; set; }
    public int ProgramId { get; set; }
    public TrainingProgram? Program { get; set; }
    public string Name { get; set; } = "";
    public string Focus { get; set; } = "";
    public string? Notes { get; set; }
    public int Order { get; set; }
    public DayOfWeek? PlannedDay { get; set; }
    public int EstimatedMinutes { get; set; } = 60;
    public List<WorkoutTemplateExercise> Exercises { get; set; } = [];
}

public class WorkoutTemplateExercise
{
    public int Id { get; set; }
    public int WorkoutTemplateId { get; set; }
    public int ExerciseId { get; set; }
    public Exercise? Exercise { get; set; }
    public int Order { get; set; }
    public int Sets { get; set; } = 3;
    public string Reps { get; set; } = "8-10";
    public decimal? TargetWeightKg { get; set; }
    public int RestSeconds { get; set; } = 90;
    public string? Notes { get; set; }
}

/// <summary>Ett genomfört (eller pågående) träningspass loggat av klienten.</summary>
public class WorkoutSession
{
    public int Id { get; set; }
    public string ClientId { get; set; } = "";
    public AppUser? Client { get; set; }
    public int? WorkoutTemplateId { get; set; }
    public WorkoutTemplate? WorkoutTemplate { get; set; }
    public string Name { get; set; } = "";
    public SessionKind Kind { get; set; }
    /// <summary>Klienten kan aktivt dela ett privat pass med coachen.</summary>
    public bool SharedWithCoach { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public string? Notes { get; set; }
    public string? CoachComment { get; set; }
    public DateTime? CoachCommentAt { get; set; }
    public List<SetLog> Sets { get; set; } = [];
    /// <summary>Extra övningar som klienten lagt till (privata pass).</summary>
    public List<SessionExtraExercise> ExtraExercises { get; set; } = [];
    /// <summary>Det sparade passet som passet startades från (om något).</summary>
    public int? SavedWorkoutId { get; set; }
}

public class SessionExtraExercise
{
    public int Id { get; set; }
    public int WorkoutSessionId { get; set; }
    public int ExerciseId { get; set; }
    public Exercise? Exercise { get; set; }
    public int Order { get; set; }
    /// <summary>Mål från ett sparat pass. Null = standard (3 × 8-12).</summary>
    public int? TargetSets { get; set; }
    public string? TargetReps { get; set; }
    public decimal? TargetWeightKg { get; set; }
}

/// <summary>Ett pass som klienten gillade och sparade för att kunna köra igen.</summary>
public class SavedWorkout
{
    public int Id { get; set; }
    public string ClientId { get; set; } = "";
    public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<SavedWorkoutExercise> Exercises { get; set; } = [];
}

public class SavedWorkoutExercise
{
    public int Id { get; set; }
    public int SavedWorkoutId { get; set; }
    public int ExerciseId { get; set; }
    public Exercise? Exercise { get; set; }
    public int Order { get; set; }
    public int Sets { get; set; } = 3;
    public string Reps { get; set; } = "8-12";
    public decimal? WeightKg { get; set; }
}

public class SetLog
{
    public int Id { get; set; }
    public int WorkoutSessionId { get; set; }
    public WorkoutSession? Session { get; set; }
    public int ExerciseId { get; set; }
    public Exercise? Exercise { get; set; }
    public int SetNumber { get; set; }
    public decimal WeightKg { get; set; }
    public int Reps { get; set; }
    public decimal? Rpe { get; set; }
    public DateTime LoggedAt { get; set; } = DateTime.UtcNow;
}

public class BodyMeasurement
{
    public int Id { get; set; }
    public string ClientId { get; set; } = "";
    public DateOnly Date { get; set; }
    public decimal? WeightKg { get; set; }
    public decimal? BodyFatPercent { get; set; }
    public decimal? WaistCm { get; set; }
}

public class ClientGoal
{
    public int Id { get; set; }
    public string ClientId { get; set; } = "";
    public string Title { get; set; } = "";
    public DateOnly? TargetDate { get; set; }
    public bool IsAchieved { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class CoachNote
{
    public int Id { get; set; }
    public string CoachId { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class WeeklyCheckIn
{
    public int Id { get; set; }
    public string ClientId { get; set; } = "";
    public DateOnly WeekStart { get; set; }
    public int Energy { get; set; }
    public int Sleep { get; set; }
    public int Stress { get; set; }
    public string? Comment { get; set; }
    public string? CoachReply { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class ChatMessage
{
    public int Id { get; set; }
    public string SenderId { get; set; } = "";
    public string RecipientId { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
}

/// <summary>Intresseanmälan från den publika hemsidan.</summary>
public class Lead
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Phone { get; set; }
    public string? Service { get; set; }
    public string? Message { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool Handled { get; set; }
}

// ---------- Adminpanel: innehåll som coachen redigerar själv ----------

/// <summary>Hemsidans texter och kontaktuppgifter. Det finns alltid exakt en rad (Id = 1).</summary>
public class SiteSettings
{
    public int Id { get; set; } = 1;
    public string HeroEyebrow { get; set; } = "Personlig träning";
    public string HeroTitle { get; set; } = "Bli starkare.";
    public string HeroTitleAccent { get; set; } = "Varje vecka.";
    public string HeroText { get; set; } = "";
    public string AboutTitle { get; set; } = "";
    public string AboutText { get; set; } = "";
    /// <summary>En punkt per rad, visas som små etiketter under presentationen.</summary>
    public string AboutFacts { get; set; } = "";
    public string? AboutImageUrl { get; set; }
    public string ContactEmail { get; set; } = "";
    public string? Phone { get; set; }
    public string Location { get; set; } = "";
    public string? InstagramUrl { get; set; }
    public bool AcceptingClients { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public string[] AboutFactList => Lines(AboutFacts);
    internal static string[] Lines(string? s) =>
        (s ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

/// <summary>Ett tjänstepaket med pris (visas på hemsidan och i appen).</summary>
public class ServicePackage
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Pris i hela kronor.</summary>
    public int Price { get; set; }
    /// <summary>T.ex. "/mån", "engångs", "/pass".</summary>
    public string Period { get; set; } = "/mån";
    public string Description { get; set; } = "";
    /// <summary>En punkt per rad.</summary>
    public string Features { get; set; } = "";
    public bool IsFeatured { get; set; }
    public bool IsVisible { get; set; } = true;
    public int SortOrder { get; set; }

    public string[] FeatureList => SiteSettings.Lines(Features);
    public string PriceText => Price.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("sv-SE")) + " kr";
}

/// <summary>Kundomdöme. Visas bara på hemsidan när det är publicerat.</summary>
public class Testimonial
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Text { get; set; } = "";
    /// <summary>Kort resultat, t.ex. "+20 kg i knäböj".</summary>
    public string? Result { get; set; }
    public int Rating { get; set; } = 5;
    public bool IsPublished { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Meddelande från coachen som visas för alla klienter i appen (t.ex. semester, nya tider, kampanj).</summary>
public class Announcement
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    /// <summary>Döljs automatiskt efter detta datum (valfritt).</summary>
    public DateTime? ExpiresAt { get; set; }
}

/// <summary>Licens, certifiering eller utbildning som visas på sidan "Om mig".</summary>
public class Credential
{
    public int Id { get; set; }
    /// <summary>T.ex. "PT-licens".</summary>
    public string Title { get; set; } = "";
    /// <summary>Utfärdare, t.ex. "Active Sweden".</summary>
    public string Issuer { get; set; } = "";
    public int? Year { get; set; }
    public string? Description { get; set; }
    /// <summary>Länk till intyg/diplom eller utfärdarens sida (valfritt).</summary>
    public string? Url { get; set; }
    public int SortOrder { get; set; }
}
