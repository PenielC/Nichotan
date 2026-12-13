using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nichotan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TermsAgreement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AgreedAtUtc",
                table: "Enquiries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AgreedVersion",
                table: "Enquiries",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AgreedAtUtc",
                table: "CandidateProfiles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AgreedVersion",
                table: "CandidateProfiles",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AgreedAtUtc",
                table: "Enquiries");

            migrationBuilder.DropColumn(
                name: "AgreedVersion",
                table: "Enquiries");

            migrationBuilder.DropColumn(
                name: "AgreedAtUtc",
                table: "CandidateProfiles");

            migrationBuilder.DropColumn(
                name: "AgreedVersion",
                table: "CandidateProfiles");
        }
    }
}
