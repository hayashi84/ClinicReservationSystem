using System;
using ClinicReservationSystem.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClinicReservationSystem.Migrations;

// このIDは既存DBの履歴に合わせた復旧用コードです。元のDesigner.csは未取得です。
[DbContext(typeof(ClinicDbContext))]
[Migration("20261204144842_SecureAccountV4")]
public partial class SecureAccountV4 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "Email", table: "Users",
            type: "character varying(254)", maxLength: 254, nullable: true);
        migrationBuilder.AddColumn<bool>(name: "EmailVerified", table: "Users",
            type: "boolean", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<bool>(name: "IsDeleted", table: "Users",
            type: "boolean", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<bool>(name: "IsDisabled", table: "Users",
            type: "boolean", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<DateTime>(name: "ResetTokenExpiresAt", table: "Users",
            type: "timestamp without time zone", nullable: true);
        migrationBuilder.AddColumn<string>(name: "ResetTokenHash", table: "Users",
            type: "text", nullable: true);
        migrationBuilder.AddColumn<string>(name: "SecurityStamp", table: "Users",
            type: "character varying(64)", maxLength: 64, nullable: false, defaultValue: "");
        migrationBuilder.AddColumn<DateTime>(name: "VerificationTokenExpiresAt", table: "Users",
            type: "timestamp without time zone", nullable: true);
        migrationBuilder.AddColumn<string>(name: "VerificationTokenHash", table: "Users",
            type: "text", nullable: true);
        migrationBuilder.CreateIndex(name: "IX_Users_Email", table: "Users", column: "Email", unique: true);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex("IX_Users_Email", "Users");
        foreach (var name in new[] { "Email", "EmailVerified", "IsDeleted", "IsDisabled",
            "ResetTokenExpiresAt", "ResetTokenHash", "SecurityStamp", "VerificationTokenExpiresAt", "VerificationTokenHash" })
            migrationBuilder.DropColumn(name, "Users");
    }
}
