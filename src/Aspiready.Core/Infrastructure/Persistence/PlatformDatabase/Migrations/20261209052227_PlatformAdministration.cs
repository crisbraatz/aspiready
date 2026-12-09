using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Aspiready.Core.Infrastructure.Persistence.PlatformDatabase.Migrations
{
    /// <inheritdoc />
    public partial class PlatformAdministration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AdministrationVersion",
                table: "AspNetUsers",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastAccessAt",
                table: "AspNetUsers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "AspNetUsers" AS account
                SET "LastAccessAt" = COALESCE(
                    (SELECT MAX(session."LastUsedAt") FROM "DeviceSessions" AS session WHERE session."AccountId" = account."Id"),
                    (SELECT MAX(entry."OccurredAt") FROM "AuditEntries" AS entry WHERE entry."ActorAccountId" = account."Id" AND entry."Action" = 'SignedIn'))
                """);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_Name_Id",
                table: "AspNetUsers",
                columns: new[] { "Name", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_Name_Id",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "AdministrationVersion",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "LastAccessAt",
                table: "AspNetUsers");
        }
    }
}
