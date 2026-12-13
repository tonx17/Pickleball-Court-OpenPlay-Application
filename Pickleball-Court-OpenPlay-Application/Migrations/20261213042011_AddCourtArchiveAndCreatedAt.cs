using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pickleball_Court_OpenPlay_Application.Migrations;

/// <inheritdoc />
public partial class _20261213042011_AddCourtArchiveAndCreatedAt : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "CreatedAt",
            table: "Courts",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "GETDATE()");

        migrationBuilder.AddColumn<bool>(
            name: "IsArchived",
            table: "Courts",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTime>(
            name: "BookingDate",
            table: "CourtBookings",
            type: "datetime2",
            nullable: false,
            defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

        migrationBuilder.AddColumn<string>(
            name: "BookingStatus",
            table: "CourtBookings",
            type: "nvarchar(30)",
            maxLength: 30,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<bool>(
            name: "IsArchived",
            table: "CourtBookings",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "PaymentStatus",
            table: "CourtBookings",
            type: "nvarchar(30)",
            maxLength: 30,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<decimal>(
            name: "TotalAmount",
            table: "CourtBookings",
            type: "decimal(10,2)",
            nullable: false,
            defaultValue: 0m);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CreatedAt",
            table: "Courts");

        migrationBuilder.DropColumn(
            name: "IsArchived",
            table: "Courts");

        migrationBuilder.DropColumn(
            name: "BookingDate",
            table: "CourtBookings");

        migrationBuilder.DropColumn(
            name: "BookingStatus",
            table: "CourtBookings");

        migrationBuilder.DropColumn(
            name: "IsArchived",
            table: "CourtBookings");

        migrationBuilder.DropColumn(
            name: "PaymentStatus",
            table: "CourtBookings");

        migrationBuilder.DropColumn(
            name: "TotalAmount",
            table: "CourtBookings");
    }
}
