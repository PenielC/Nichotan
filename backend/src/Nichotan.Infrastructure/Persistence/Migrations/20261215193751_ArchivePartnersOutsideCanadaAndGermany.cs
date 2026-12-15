using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nichotan.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Nicho Tan recruits for institutions in Canada and Germany only (BR-5.3a, decided 15 December 2026). Archives every partner
    /// listed elsewhere: SEGi, MAHSA and Asia Pacific universities (Malaysia), Arden University (United Kingdom) and Westcliff
    /// University (United States), plus any staff added. Nothing is deleted: archived institutions stay in the directory for the
    /// record. Down restores only the partners the seed migration added, since earlier archive states aren't recorded.
    /// </summary>
    public partial class ArchivePartnersOutsideCanadaAndGermany : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "Institutions" SET "IsArchived" = TRUE
                WHERE "Country" NOT IN ('Canada', 'Germany') AND NOT "IsArchived";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                UPDATE "Institutions" SET "IsArchived" = FALSE
                WHERE "Country" NOT IN ('Canada', 'Germany') AND "Notes" = '{SeedPartnerInstitutions.Note}';
                """);
        }
    }
}
