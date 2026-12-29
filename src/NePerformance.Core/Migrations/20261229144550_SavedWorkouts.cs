using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NePerformance.Core.Migrations
{
    /// <inheritdoc />
    public partial class SavedWorkouts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SavedWorkoutId",
                table: "WorkoutSessions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TargetReps",
                table: "SessionExtraExercises",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TargetSets",
                table: "SessionExtraExercises",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TargetWeightKg",
                table: "SessionExtraExercises",
                type: "decimal(6,2)",
                precision: 6,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SavedWorkouts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClientId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavedWorkouts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SavedWorkouts_AspNetUsers_ClientId",
                        column: x => x.ClientId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SavedWorkoutExercises",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SavedWorkoutId = table.Column<int>(type: "int", nullable: false),
                    ExerciseId = table.Column<int>(type: "int", nullable: false),
                    Order = table.Column<int>(type: "int", nullable: false),
                    Sets = table.Column<int>(type: "int", nullable: false),
                    Reps = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    WeightKg = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavedWorkoutExercises", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SavedWorkoutExercises_Exercises_ExerciseId",
                        column: x => x.ExerciseId,
                        principalTable: "Exercises",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SavedWorkoutExercises_SavedWorkouts_SavedWorkoutId",
                        column: x => x.SavedWorkoutId,
                        principalTable: "SavedWorkouts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SavedWorkoutExercises_ExerciseId",
                table: "SavedWorkoutExercises",
                column: "ExerciseId");

            migrationBuilder.CreateIndex(
                name: "IX_SavedWorkoutExercises_SavedWorkoutId",
                table: "SavedWorkoutExercises",
                column: "SavedWorkoutId");

            migrationBuilder.CreateIndex(
                name: "IX_SavedWorkouts_ClientId",
                table: "SavedWorkouts",
                column: "ClientId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SavedWorkoutExercises");

            migrationBuilder.DropTable(
                name: "SavedWorkouts");

            migrationBuilder.DropColumn(
                name: "SavedWorkoutId",
                table: "WorkoutSessions");

            migrationBuilder.DropColumn(
                name: "TargetReps",
                table: "SessionExtraExercises");

            migrationBuilder.DropColumn(
                name: "TargetSets",
                table: "SessionExtraExercises");

            migrationBuilder.DropColumn(
                name: "TargetWeightKg",
                table: "SessionExtraExercises");
        }
    }
}
