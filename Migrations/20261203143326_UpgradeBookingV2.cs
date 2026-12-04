using System;
using ClinicReservationSystem.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ClinicReservationSystem.Migrations;

// 復旧用再構成版。元のMigrationと同一のソースではありません。
// 既存データベースには同一IDが適用済みなのでUp/Downは実行されません。
[DbContext(typeof(ClinicDbContext))]
[Migration("20261203143326_UpgradeBookingV2")]
public partial class UpgradeBookingV2 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsActive", table: "Departments", type: "boolean", nullable: false, defaultValue: true);
        migrationBuilder.AddColumn<bool>(
            name: "IsPublished", table: "WaitTimes", type: "boolean", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<int>(
            name: "RequestedDepartmentId", table: "ChangeRequests", type: "integer", nullable: true);
        migrationBuilder.AddColumn<DateTime>(
            name: "RequestedReservationDateTime", table: "ChangeRequests", type: "timestamp without time zone", nullable: true);
        migrationBuilder.AddColumn<DateTime>(
            name: "CreatedAt", table: "ChangeRequests", type: "timestamp without time zone", nullable: true);
        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                AppUserId = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Username = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                PasswordHash = table.Column<string>(type: "text", nullable: false),
                Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                PatientId = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.AppUserId);
                table.ForeignKey(
                    name: "FK_Users_Patients_PatientId", column: x => x.PatientId,
                    principalTable: "Patients", principalColumn: "PatientId", onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex(
            name: "IX_Users_Username", table: "Users", column: "Username", unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_Users_PatientId", table: "Users", column: "PatientId");
        migrationBuilder.CreateIndex(
            name: "IX_ChangeRequests_RequestedDepartmentId", table: "ChangeRequests", column: "RequestedDepartmentId");
        migrationBuilder.AddForeignKey(
            name: "FK_ChangeRequests_Departments_RequestedDepartmentId", table: "ChangeRequests",
            column: "RequestedDepartmentId", principalTable: "Departments", principalColumn: "DepartmentId",
            onDelete: ReferentialAction.Restrict);
        migrationBuilder.DropIndex(name: "IX_Reservations_PatientId", table: "Reservations");
        migrationBuilder.CreateIndex(
            name: "IX_Reservations_PatientId_ReservationDateTime", table: "Reservations",
            columns: new[] { "PatientId", "ReservationDateTime" });
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey("FK_ChangeRequests_Departments_RequestedDepartmentId", "ChangeRequests");
        migrationBuilder.DropTable("Users");
        migrationBuilder.DropIndex("IX_ChangeRequests_RequestedDepartmentId", "ChangeRequests");
        migrationBuilder.DropIndex("IX_Reservations_PatientId_ReservationDateTime", "Reservations");
        migrationBuilder.CreateIndex("IX_Reservations_PatientId", "Reservations", "PatientId");
        migrationBuilder.DropColumn("IsActive", "Departments");
        migrationBuilder.DropColumn("IsPublished", "WaitTimes");
        migrationBuilder.DropColumn("RequestedDepartmentId", "ChangeRequests");
        migrationBuilder.DropColumn("RequestedReservationDateTime", "ChangeRequests");
        migrationBuilder.DropColumn("CreatedAt", "ChangeRequests");
    }
}
