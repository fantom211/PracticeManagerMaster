using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PracticeManager.Staff.Infrastructure.Data;

#nullable disable

namespace PracticeManager.Staff.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(AppDbContext))]
    [Migration("20261210120000_PracticeGroupsAndCodes")]
    public partial class PracticeGroupsAndCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "code",
                table: "practice_types",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "code",
                table: "practices",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "professional_module_id",
                table: "practices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "group_id",
                table: "practices",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "code",
                table: "practice_stages",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "assigned_group_id",
                table: "participant_stages",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "practice_groups",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_practice_groups", x => x.id);
                    table.ForeignKey(
                        name: "FK_practice_groups_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_practice_groups_student_groups_group_id",
                        column: x => x.group_id,
                        principalTable: "student_groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stage_groups",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    stage_id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stage_groups", x => x.id);
                    table.ForeignKey(
                        name: "FK_stage_groups_practice_stages_stage_id",
                        column: x => x.stage_id,
                        principalTable: "practice_stages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_stage_groups_student_groups_group_id",
                        column: x => x.group_id,
                        principalTable: "student_groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                UPDATE practice_types
                SET code = CASE
                    WHEN name ILIKE '%преддиплом%' THEN 'ПД'
                    WHEN name ILIKE '%производ%' THEN 'ПП'
                    ELSE 'УП'
                END;
                """);

            migrationBuilder.Sql("""
                UPDATE practices p
                SET code = COALESCE(NULLIF(pt.code, ''), 'ПП')
                    || LPAD(COALESCE(NULLIF(regexp_replace(COALESCE(pm.code, p.professional_module, ''), '\D', '', 'g'), ''), '01'), 2, '0')
                FROM practices base
                LEFT JOIN practice_types pt ON pt.id = base.practice_type_id
                LEFT JOIN professional_modules pm ON pm.id = base.professional_module_id
                WHERE base.id = p.id;
                """);

            migrationBuilder.Sql("""
                UPDATE practices p
                SET professional_module_id = cp.professional_module_id
                FROM curriculum_practices cp
                WHERE p.curriculum_practice_id = cp.id
                  AND p.professional_module_id IS NULL;
                """);

            migrationBuilder.Sql("""
                UPDATE practice_stages s
                SET code = p.code || '.' || LPAD(s."order"::text, 2, '0'),
                    name = p.code || '.' || LPAD(s."order"::text, 2, '0')
                FROM practices p
                WHERE p.id = s.practice_id;
                """);

            migrationBuilder.Sql("""
                INSERT INTO practice_groups (id, practice_id, group_id)
                SELECT gen_random_uuid(), p.id, p.group_id
                FROM practices p
                WHERE p.group_id IS NOT NULL;
                """);

            migrationBuilder.Sql("""
                INSERT INTO stage_groups (id, stage_id, group_id)
                SELECT gen_random_uuid(), s.id, pg.group_id
                FROM practice_stages s
                JOIN practice_groups pg ON pg.practice_id = s.practice_id;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_practice_groups_practice_id_group_id",
                table: "practice_groups",
                columns: new[] { "practice_id", "group_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_practice_groups_group_id",
                table: "practice_groups",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "IX_stage_groups_stage_id_group_id",
                table: "stage_groups",
                columns: new[] { "stage_id", "group_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_stage_groups_group_id",
                table: "stage_groups",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "IX_practices_professional_module_id",
                table: "practices",
                column: "professional_module_id");

            migrationBuilder.CreateIndex(
                name: "IX_participant_stages_assigned_group_id",
                table: "participant_stages",
                column: "assigned_group_id");

            migrationBuilder.AddForeignKey(
                name: "FK_practices_professional_modules_professional_module_id",
                table: "practices",
                column: "professional_module_id",
                principalTable: "professional_modules",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_participant_stages_student_groups_assigned_group_id",
                table: "participant_stages",
                column: "assigned_group_id",
                principalTable: "student_groups",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_practices_professional_modules_professional_module_id",
                table: "practices");

            migrationBuilder.DropForeignKey(
                name: "FK_participant_stages_student_groups_assigned_group_id",
                table: "participant_stages");

            migrationBuilder.DropTable(name: "stage_groups");
            migrationBuilder.DropTable(name: "practice_groups");

            migrationBuilder.DropIndex(
                name: "IX_practices_professional_module_id",
                table: "practices");

            migrationBuilder.DropIndex(
                name: "IX_participant_stages_assigned_group_id",
                table: "participant_stages");

            migrationBuilder.DropColumn(name: "assigned_group_id", table: "participant_stages");
            migrationBuilder.DropColumn(name: "code", table: "practice_stages");
            migrationBuilder.DropColumn(name: "professional_module_id", table: "practices");
            migrationBuilder.DropColumn(name: "code", table: "practices");
            migrationBuilder.DropColumn(name: "code", table: "practice_types");

            migrationBuilder.AlterColumn<Guid>(
                name: "group_id",
                table: "practices",
                type: "uuid",
                nullable: false,
                defaultValue: Guid.Empty,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
