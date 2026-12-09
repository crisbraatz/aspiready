using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Aspiready.Core.Infrastructure.Persistence.PlatformDatabase.Migrations
{
    /// <inheritdoc />
    public partial class MembersAndRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Memberships_OrganizationId",
                table: "Memberships");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "BlockedAt",
                table: "Memberships",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "JoinedAt",
                table: "Memberships",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.Sql("UPDATE \"Memberships\" SET \"JoinedAt\" = \"CreatedAt\"");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RemovedAt",
                table: "Memberships",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Memberships",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateIndex(
                name: "IX_Memberships_OrganizationId_Status",
                table: "Memberships",
                columns: new[] { "OrganizationId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Invitations_PendingMember",
                table: "Invitations",
                columns: new[] { "OrganizationId", "NormalizedEmail" },
                unique: true,
                filter: "\"Kind\" = 'Member' AND \"State\" = 'Pending'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Memberships_OrganizationId_Status",
                table: "Memberships");

            migrationBuilder.DropIndex(
                name: "IX_Invitations_PendingMember",
                table: "Invitations");

            migrationBuilder.DropColumn(
                name: "BlockedAt",
                table: "Memberships");

            migrationBuilder.DropColumn(
                name: "JoinedAt",
                table: "Memberships");

            migrationBuilder.DropColumn(
                name: "RemovedAt",
                table: "Memberships");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Memberships");

            migrationBuilder.CreateIndex(
                name: "IX_Memberships_OrganizationId",
                table: "Memberships",
                column: "OrganizationId");
        }
    }
}
