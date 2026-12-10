using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PracticeManager.Staff.Infrastructure.Data;

#nullable disable

namespace PracticeManager.Staff.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(AppDbContext))]
    [Migration("20261210150000_StageTeacher")]
    public partial class StageTeacher : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "teacher_id",
                table: "practice_stages",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_practice_stages_teacher_id",
                table: "practice_stages",
                column: "teacher_id");

            migrationBuilder.AddForeignKey(
                name: "FK_practice_stages_teachers_teacher_id",
                table: "practice_stages",
                column: "teacher_id",
                principalTable: "teachers",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_practice_stages_teachers_teacher_id",
                table: "practice_stages");

            migrationBuilder.DropIndex(
                name: "IX_practice_stages_teacher_id",
                table: "practice_stages");

            migrationBuilder.DropColumn(
                name: "teacher_id",
                table: "practice_stages");
        }
    }
}
