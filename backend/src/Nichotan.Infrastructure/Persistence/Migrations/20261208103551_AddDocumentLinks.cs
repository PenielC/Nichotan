using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nichotan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DocumentLinks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    LinkedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DocumentLinks_AdmissionApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "AdmissionApplications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentLinks_CandidateDocuments_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "CandidateDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentLinks_ApplicationId",
                table: "DocumentLinks",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentLinks_DocumentId_ApplicationId",
                table: "DocumentLinks",
                columns: new[] { "DocumentId", "ApplicationId" },
                unique: true);

            // Documents uploaded before every document had to belong to an application (BR-6.20): link each shared document to
            // every application the same student has. A student with no application keeps their documents, unlinked, for staff
            // to sort out; nothing is deleted. LinkedByUserId stays null: the system did this, not a person.
            migrationBuilder.Sql("""
                INSERT INTO "DocumentLinks" ("Id", "DocumentId", "ApplicationId", "LinkedByUserId", "CreatedAtUtc")
                SELECT gen_random_uuid(), d."Id", a."Id", NULL, now() AT TIME ZONE 'utc'
                FROM "CandidateDocuments" d
                JOIN "AdmissionApplications" a ON a."CandidateId" = d."CandidateId"
                WHERE d."ApplicationId" IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentLinks");
        }
    }
}
