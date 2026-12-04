using System;
using ClinicReservationSystem.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ClinicReservationSystem.Migrations;

/// <inheritdoc />
[DbContext(typeof(ClinicDbContext))]
[Migration("20260826160000_InitialCreate")]
public partial class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Departments",
            columns: table => new
            {
                DepartmentId = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                DepartmentName = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                AvailableTime = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Departments", x => x.DepartmentId);
            });

        migrationBuilder.CreateTable(
            name: "Patients",
            columns: table => new
            {
                PatientId = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Contact = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Patients", x => x.PatientId);
            });

        migrationBuilder.CreateTable(
            name: "WaitTimes",
            columns: table => new
            {
                WaitTimeId = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                DepartmentId = table.Column<int>(type: "integer", nullable: false),
                WaitMinutes = table.Column<int>(type: "integer", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WaitTimes", x => x.WaitTimeId);
                table.ForeignKey(
                    name: "FK_WaitTimes_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "DepartmentId",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Reservations",
            columns: table => new
            {
                ReservationId = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                PatientId = table.Column<int>(type: "integer", nullable: false),
                ReservationDateTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                DepartmentId = table.Column<int>(type: "integer", nullable: false),
                ReservationStatus = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Reservations", x => x.ReservationId);
                table.ForeignKey(
                    name: "FK_Reservations_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "DepartmentId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Reservations_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "PatientId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ChangeRequests",
            columns: table => new
            {
                ChangeRequestId = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ReservationId = table.Column<int>(type: "integer", nullable: false),
                ChangeContent = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                ApprovalStatus = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChangeRequests", x => x.ChangeRequestId);
                table.ForeignKey(
                    name: "FK_ChangeRequests_Reservations_ReservationId",
                    column: x => x.ReservationId,
                    principalTable: "Reservations",
                    principalColumn: "ReservationId",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ChangeRequests_ReservationId",
            table: "ChangeRequests",
            column: "ReservationId");

        migrationBuilder.CreateIndex(
            name: "IX_Departments_DepartmentName",
            table: "Departments",
            column: "DepartmentName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Reservations_DepartmentId_ReservationDateTime_ReservationStatus",
            table: "Reservations",
            columns: new[] { "DepartmentId", "ReservationDateTime", "ReservationStatus" });

        migrationBuilder.CreateIndex(
            name: "IX_Reservations_PatientId",
            table: "Reservations",
            column: "PatientId");

        migrationBuilder.CreateIndex(
            name: "IX_WaitTimes_DepartmentId",
            table: "WaitTimes",
            column: "DepartmentId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ChangeRequests");
        migrationBuilder.DropTable(name: "Reservations");
        migrationBuilder.DropTable(name: "WaitTimes");
        migrationBuilder.DropTable(name: "Departments");
        migrationBuilder.DropTable(name: "Patients");
    }
}
