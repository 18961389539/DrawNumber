using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DigitalPainting.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddEvaluationWeightConfig : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EvaluationWeightConfigs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Process = table.Column<double>(type: "REAL", nullable: false),
                    Task = table.Column<double>(type: "REAL", nullable: false),
                    Exam = table.Column<double>(type: "REAL", nullable: false),
                    Homework = table.Column<double>(type: "REAL", nullable: false),
                    Attendance = table.Column<double>(type: "REAL", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedBy = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvaluationWeightConfigs", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EvaluationWeightConfigs");
        }
    }
}
