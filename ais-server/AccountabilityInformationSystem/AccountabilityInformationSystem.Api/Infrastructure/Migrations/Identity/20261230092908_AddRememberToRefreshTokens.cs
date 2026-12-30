using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccountabilityInformationSystem.Api.Infrastructure.Migrations.Identity;

/// <inheritdoc />
public partial class AddRememberToRefreshTokens : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // True for the sessions that exist now: their cookies were set to survive closing the browser (AIS-075).
        migrationBuilder.AddColumn<bool>(
            name: "Remember",
            schema: "identity",
            table: "RefreshTokens",
            type: "bit",
            nullable: false,
            defaultValue: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Remember",
            schema: "identity",
            table: "RefreshTokens");
    }
}
