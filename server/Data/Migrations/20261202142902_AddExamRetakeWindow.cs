using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DigitalPainting.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddExamRetakeWindow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "RetakeOpenUntil",
                table: "ExamRecords",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RetakeOpenUntil",
                table: "ExamRecords");
        }
    }
}
