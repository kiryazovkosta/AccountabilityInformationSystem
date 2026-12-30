using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccountabilityInformationSystem.Api.Infrastructure.Migrations.Application;

/// <inheritdoc />
public partial class IncreaseDensityPrecision : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<decimal>(
            name: "AverageReferenceDensity",
            schema: "flow",
            table: "MeasurementPointData",
            type: "decimal(18,6)",
            precision: 18,
            scale: 6,
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "decimal(18,3)",
            oldPrecision: 18,
            oldScale: 3,
            oldNullable: true);

        migrationBuilder.AlterColumn<decimal>(
            name: "AverageObservableDensity",
            schema: "flow",
            table: "MeasurementPointData",
            type: "decimal(18,6)",
            precision: 18,
            scale: 6,
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "decimal(18,3)",
            oldPrecision: 18,
            oldScale: 3,
            oldNullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<decimal>(
            name: "AverageReferenceDensity",
            schema: "flow",
            table: "MeasurementPointData",
            type: "decimal(18,3)",
            precision: 18,
            scale: 3,
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "decimal(18,6)",
            oldPrecision: 18,
            oldScale: 6,
            oldNullable: true);

        migrationBuilder.AlterColumn<decimal>(
            name: "AverageObservableDensity",
            schema: "flow",
            table: "MeasurementPointData",
            type: "decimal(18,3)",
            precision: 18,
            scale: 3,
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "decimal(18,6)",
            oldPrecision: 18,
            oldScale: 6,
            oldNullable: true);
    }
}
