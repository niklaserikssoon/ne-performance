using System.Text.Json;
using System.Text.Json.Serialization;

namespace NePerformance.Shared;

/// <summary>
/// Källgenererad JSON-metadata för alla DTO:er. Krävs för att mobilappen ska fungera
/// stabilt i Release på iOS, där koden förkompileras (AOT) och trimmas – då går
/// reflektionsbaserad JSON inte att lita på.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(LoginRequest))]
[JsonSerializable(typeof(AcceptInviteRequest))]
[JsonSerializable(typeof(AuthResponse))]
[JsonSerializable(typeof(UserDto))]
[JsonSerializable(typeof(ExerciseDto))]
[JsonSerializable(typeof(List<ExerciseDto>))]
[JsonSerializable(typeof(WorkoutSummaryDto))]
[JsonSerializable(typeof(ProgramDto))]
[JsonSerializable(typeof(WorkoutExerciseDto))]
[JsonSerializable(typeof(WorkoutDetailDto))]
[JsonSerializable(typeof(StartSessionRequest))]
[JsonSerializable(typeof(LogSetRequest))]
[JsonSerializable(typeof(CompleteSessionRequest))]
[JsonSerializable(typeof(AddExerciseToSessionRequest))]
[JsonSerializable(typeof(SetLogDto))]
[JsonSerializable(typeof(SessionExerciseDto))]
[JsonSerializable(typeof(SessionDto))]
[JsonSerializable(typeof(SaveWorkoutRequest))]
[JsonSerializable(typeof(SavedWorkoutDto))]
[JsonSerializable(typeof(List<SavedWorkoutDto>))]
[JsonSerializable(typeof(SessionHistoryDto))]
[JsonSerializable(typeof(List<SessionHistoryDto>))]
[JsonSerializable(typeof(ScheduleItemDto))]
[JsonSerializable(typeof(List<ScheduleItemDto>))]
[JsonSerializable(typeof(PersonalRecordDto))]
[JsonSerializable(typeof(List<PersonalRecordDto>))]
[JsonSerializable(typeof(ClientDashboardDto))]
[JsonSerializable(typeof(AnnouncementDto))]
[JsonSerializable(typeof(ServicePackageDto))]
[JsonSerializable(typeof(ClientInfoDto))]
public partial class AppJsonContext : JsonSerializerContext;
