using System;
using ClinicReservationSystem.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ClinicReservationSystem.Migrations;

// 復旧用再構成版。元のMigrationと同一のソースではありません。
[DbContext(typeof(ClinicDbContext))]
[Migration("20261203151914_AddSlotClosureV3")]
public partial class AddSlotClosureV3 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ClinicClosures",
            columns: table => new
            {
                ClinicClosureId = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Date = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                SlotStartAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                DepartmentId = table.Column<int>(type: "integer", nullable: true),
                Reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ClinicClosures", x => x.ClinicClosureId);
                table.ForeignKey(
                    name: "FK_ClinicClosures_Departments_DepartmentId", column: x => x.DepartmentId,
                    principalTable: "Departments", principalColumn: "DepartmentId", onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex(
            name: "IX_ClinicClosures_DepartmentId", table: "ClinicClosures", column: "DepartmentId");
        migrationBuilder.CreateIndex(
            name: "IX_ClinicClosures_Date_DepartmentId_SlotStartAt", table: "ClinicClosures",
            columns: new[] { "Date", "DepartmentId", "SlotStartAt" });
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("ClinicClosures");
    }
}
