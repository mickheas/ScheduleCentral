using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ScheduleCentral.Migrations
{
    /// <inheritdoc />
    public partial class AddMultiTenantInstitutions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Courses_Code",
                table: "Courses");

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "YearLevels",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "YearBatches",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "UserNotifications",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "SemesterAssignments",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "Sections",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "SectionRoomRequirements",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "ScheduleSwapRequests",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "SchedulePublications",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "ScheduleMeetings",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "ScheduleGrids",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "ScheduleEmailSubscriptions",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "ScheduleChangeLogs",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "RoomTypes",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "Rooms",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "InstructorQualifications",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "Departments",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "Courses",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "CourseOfferingYearLevels",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "CourseOfferingSections",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "CourseOfferingSectionInstructors",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "CourseOfferings",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "CourseOfferingBatches",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "Batches",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "AspNetUsers",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsPlatformSuperAdmin",
                table: "AspNetUsers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "InstitutionId",
                table: "AcademicPeriods",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "Institutions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    WorkspacePasscodeHash = table.Column<string>(type: "text", nullable: false),
                    ContactEmail = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Institutions", x => x.Id);
                });

            migrationBuilder.UpdateData(
                table: "AspNetUsers",
                keyColumn: "Id",
                keyValue: "b1f8e5d0-8b1e-45a7-86f2-8c9a6d0c73e0",
                columns: new[] { "ConcurrencyStamp", "InstitutionId", "IsPlatformSuperAdmin", "PasswordHash" },
                values: new object[] { "bfc597ee-cc81-45f1-9a06-15550d71050f", 1, true, "AQAAAAIAAYagAAAAEJPsOhCmAJEhuQ469bFNhrH4Aap+OMaotRxXlrjV14L35gsw19L3BD1uqjrG6xo/bQ==" });

            migrationBuilder.InsertData(
                table: "Institutions",
                columns: new[] { "Id", "Code", "ContactEmail", "CreatedAtUtc", "IsActive", "Name", "WorkspacePasscodeHash" },
                values: new object[] { 1, "DEFAULT", "mikyasabebe76@gmail.com", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), true, "ScheduleCentral Default Institution", "" });

            migrationBuilder.UpdateData(
                table: "RoomTypes",
                keyColumn: "Id",
                keyValue: 1,
                column: "InstitutionId",
                value: 1);

            migrationBuilder.UpdateData(
                table: "RoomTypes",
                keyColumn: "Id",
                keyValue: 2,
                column: "InstitutionId",
                value: 1);

            migrationBuilder.UpdateData(
                table: "RoomTypes",
                keyColumn: "Id",
                keyValue: 3,
                column: "InstitutionId",
                value: 1);

            migrationBuilder.UpdateData(
                table: "RoomTypes",
                keyColumn: "Id",
                keyValue: 4,
                column: "InstitutionId",
                value: 1);

            migrationBuilder.UpdateData(
                table: "RoomTypes",
                keyColumn: "Id",
                keyValue: 5,
                column: "InstitutionId",
                value: 1);

            migrationBuilder.CreateIndex(
                name: "IX_Courses_InstitutionId_Code",
                table: "Courses",
                columns: new[] { "InstitutionId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_InstitutionId",
                table: "AspNetUsers",
                column: "InstitutionId");

            migrationBuilder.CreateIndex(
                name: "IX_Institutions_Code",
                table: "Institutions",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AspNetUsers_Institutions_InstitutionId",
                table: "AspNetUsers",
                column: "InstitutionId",
                principalTable: "Institutions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""UPDATE "AspNetUsers" SET "InstitutionId" = 1 WHERE "InstitutionId" IS NULL;""");
            migrationBuilder.Sql("""SELECT setval(pg_get_serial_sequence('"Institutions"', 'Id'), COALESCE((SELECT MAX("Id") FROM "Institutions"), 1), true);""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AspNetUsers_Institutions_InstitutionId",
                table: "AspNetUsers");

            migrationBuilder.DropTable(
                name: "Institutions");

            migrationBuilder.DropIndex(
                name: "IX_Courses_InstitutionId_Code",
                table: "Courses");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_InstitutionId",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "YearLevels");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "YearBatches");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "UserNotifications");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "SemesterAssignments");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "Sections");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "SectionRoomRequirements");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "ScheduleSwapRequests");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "SchedulePublications");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "ScheduleMeetings");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "ScheduleGrids");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "ScheduleEmailSubscriptions");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "ScheduleChangeLogs");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "RoomTypes");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "InstructorQualifications");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "CourseOfferingYearLevels");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "CourseOfferingSections");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "CourseOfferingSectionInstructors");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "CourseOfferings");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "CourseOfferingBatches");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "Batches");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "IsPlatformSuperAdmin",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "InstitutionId",
                table: "AcademicPeriods");

            migrationBuilder.UpdateData(
                table: "AspNetUsers",
                keyColumn: "Id",
                keyValue: "b1f8e5d0-8b1e-45a7-86f2-8c9a6d0c73e0",
                columns: new[] { "ConcurrencyStamp", "PasswordHash" },
                values: new object[] { "942d5100-1192-42b1-b6db-c792303455a0", "AQAAAAIAAYagAAAAENoqNe8h5eaezJCm5tDAND95W61inlq95SRS73TG58OUCf9LjKVClbezfdT+BlcDMg==" });

            migrationBuilder.CreateIndex(
                name: "IX_Courses_Code",
                table: "Courses",
                column: "Code",
                unique: true);
        }
    }
}
