using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Aspiready.Core.Infrastructure.Persistence.PlatformDatabase.Migrations
{
    /// <inheritdoc />
    public partial class AccountRecovery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AccountRecoveries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    EmailHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Stage = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    StateVersion = table.Column<Guid>(type: "uuid", nullable: false),
                    CodeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CodeRequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CodeIssuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    FailedAttempts = table.Column<int>(type: "integer", nullable: false),
                    TotpRequired = table.Column<bool>(type: "boolean", nullable: false),
                    PasskeyChallengeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    PendingPasskey = table.Column<string>(type: "jsonb", nullable: true),
                    PendingTotpKey = table.Column<string>(type: "text", nullable: true),
                    TotpFailedAttempts = table.Column<int>(type: "integer", nullable: false),
                    TotpConfirmedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountRecoveries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccountRecoveries_AspNetUsers_AccountId",
                        column: x => x.AccountId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountRecoveries_AccountId",
                table: "AccountRecoveries",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountRecoveries_ExpiresAt",
                table: "AccountRecoveries",
                column: "ExpiresAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccountRecoveries");
        }
    }
}
