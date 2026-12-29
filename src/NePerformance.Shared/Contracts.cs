namespace NePerformance.Shared;

public static class Roles
{
    public const string Coach = "Coach";
    public const string Client = "Client";
}

/// <summary>PT = skapat av coachen och synligt för coachen. Private = klientens egen träning.</summary>
public enum SessionKind { PT = 0, Private = 1 }

public enum SessionStatus { Planned = 0, InProgress = 1, Completed = 2, Missed = 3 }

// ---------- Auth ----------
public record LoginRequest(string Email, string Password);
public record AcceptInviteRequest(string Token, string Password);
public record UserDto(string Id, string FirstName, string LastName, string Email, string Role)
{
    public string FullName => $"{FirstName} {LastName}".Trim();
    public string Initials => $"{(FirstName.Length > 0 ? FirstName[0] : ' ')}{(LastName.Length > 0 ? LastName[0] : ' ')}".Trim().ToUpperInvariant();
}
public record AuthResponse(string Token, DateTime ExpiresAtUtc, UserDto User);

// ---------- Övningar ----------
public record ExerciseDto(int Id, string Name, string MuscleGroup, string Equipment, string Instructions, string? ImageUrl, string? VideoUrl);

// ---------- Program / pass-mallar ----------
public record WorkoutSummaryDto(int Id, string Name, string Focus, int ExerciseCount, int EstimatedMinutes, DayOfWeek? PlannedDay);

public record ProgramDto(int Id, string Name, string Description, string CoachName, List<WorkoutSummaryDto> Workouts);

public record WorkoutExerciseDto(
    int ExerciseId, string Name, string MuscleGroup, string? ImageUrl,
    int Sets, string Reps, decimal? TargetWeightKg, int RestSeconds, string? Notes,
    string? LastPerformance);

public record WorkoutDetailDto(int Id, string Name, string Focus, string? Notes, int EstimatedMinutes, List<WorkoutExerciseDto> Exercises);

// ---------- Loggade pass ----------
/// <summary>Ange WorkoutTemplateId (PT-pass), SavedWorkoutId (eget sparat pass) eller bara Name (nytt eget pass).</summary>
public record StartSessionRequest(int? WorkoutTemplateId, string? Name, int? SavedWorkoutId = null);
public record LogSetRequest(int ExerciseId, int SetNumber, decimal WeightKg, int Reps, decimal? Rpe);
public record CompleteSessionRequest(string? Notes);
/// <summary>Ange ExerciseId för en befintlig övning, eller Name – nya namn sparas automatiskt i övningsbanken.</summary>
public record AddExerciseToSessionRequest(int? ExerciseId, string? Name = null);

public record SetLogDto(int Id, int ExerciseId, int SetNumber, decimal WeightKg, int Reps, decimal? Rpe);

public record SessionExerciseDto(
    int ExerciseId, string Name, string MuscleGroup, string? ImageUrl,
    int TargetSets, string TargetReps, decimal? TargetWeightKg, int RestSeconds, string? Notes,
    List<SetLogDto> Sets, List<SetLogDto> PreviousSets);

public record SessionDto(
    int Id, string Name, SessionKind Kind, SessionStatus Status,
    DateTime StartedAt, DateTime? CompletedAt, bool SharedWithCoach,
    string? Notes, string? CoachComment, List<SessionExerciseDto> Exercises,
    int? SavedWorkoutId = null);

// ---------- Sparade pass (klientens egna favoriter) ----------
public record SaveWorkoutRequest(string Name);
public record SavedWorkoutDto(int Id, string Name, int ExerciseCount, string ExerciseNames, DateTime CreatedAt);

public record SessionHistoryDto(int Id, string Name, SessionKind Kind, DateTime Date, int SetCount, decimal VolumeKg, bool SharedWithCoach, string? CoachComment);

// ---------- Schema / dashboard ----------
public record ScheduleItemDto(DateOnly Date, string Name, SessionKind Kind, SessionStatus Status, int? WorkoutTemplateId, int? SessionId, int EstimatedMinutes);

public record PersonalRecordDto(int ExerciseId, string ExerciseName, decimal WeightKg, int Reps, decimal Estimated1Rm, DateTime Date);

public record ClientDashboardDto(
    UserDto User,
    string? CoachName,
    string? ProgramName,
    int SessionsThisWeek,
    int SessionsTargetThisWeek,
    decimal VolumeThisWeekKg,
    int MinutesThisWeek,
    WorkoutSummaryDto? NextWorkout,
    List<ScheduleItemDto> Upcoming,
    List<PersonalRecordDto> RecentRecords,
    string? LatestCoachComment);

// ---------- Info från coachen (adminpanelen) ----------
public record AnnouncementDto(int Id, string Title, string Message, DateTime CreatedAt);

public record ServicePackageDto(string Name, string PriceText, string Period, string Description, List<string> Features, bool IsFeatured);

public record ClientInfoDto(List<AnnouncementDto> Announcements, List<ServicePackageDto> Packages, string ContactEmail, string? Phone);
