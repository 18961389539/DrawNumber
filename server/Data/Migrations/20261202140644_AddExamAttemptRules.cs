using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DigitalPainting.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddExamAttemptRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DeadlineAt",
                table: "ExamRecords",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastResetAt",
                table: "ExamRecords",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ResetBy",
                table: "ExamRecords",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ResetCount",
                table: "ExamRecords",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartedAt",
                table: "ExamRecords",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SubmittedLate",
                table: "ExamRecords",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_StudyHeartbeats_UserId",
                table: "StudyHeartbeats",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StudyHeartbeats_UserId",
                table: "StudyHeartbeats");

            migrationBuilder.DropColumn(
                name: "DeadlineAt",
                table: "ExamRecords");

            migrationBuilder.DropColumn(
                name: "LastResetAt",
                table: "ExamRecords");

            migrationBuilder.DropColumn(
                name: "ResetBy",
                table: "ExamRecords");

            migrationBuilder.DropColumn(
                name: "ResetCount",
                table: "ExamRecords");

            migrationBuilder.DropColumn(
                name: "StartedAt",
                table: "ExamRecords");

            migrationBuilder.DropColumn(
                name: "SubmittedLate",
                table: "ExamRecords");
        }
    }
}
