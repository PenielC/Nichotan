using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nichotan.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Adds the partner institutions listed on the Nichotan website (website/src/components/PartnerLogos.tsx, December 2026) to the
    /// directory, once. A partner is skipped when the directory already has an institution of that name in that country, so
    /// entries staff typed themselves are not duplicated. Administrators maintain the list from here on (BR-5.3). No schema change:
    /// the institution country column already holds text, and Malaysia, UnitedKingdom and UnitedStates are new values in it.
    /// </summary>
    public partial class SeedPartnerInstitutions : Migration
    {
        internal const string Note = "Partner listed on the Nichotan website. Added automatically in December 2026.";

        private static readonly (string Name, string Country)[] Partners =
        [
            ("University of Manitoba", "Canada"),
            ("University of Northern British Columbia", "Canada"),
            ("Trent University", "Canada"),
            ("Ontario Tech University", "Canada"),
            ("University of Windsor", "Canada"),
            ("Simon Fraser University", "Canada"),
            ("Thompson Rivers University", "Canada"),
            ("Kwantlen Polytechnic University", "Canada"),
            ("North Island College", "Canada"),
            ("Saskatchewan Polytechnic", "Canada"),
            ("Northern Lights College", "Canada"),
            ("College of New Caledonia", "Canada"),
            ("Centennial College", "Canada"),
            ("Alexander College", "Canada"),
            ("Columbia College", "Canada"),
            ("Huron University", "Canada"),
            ("Cape Breton University", "Canada"),
            ("Okanagan College", "Canada"),
            ("University of Alberta", "Canada"),
            ("Douglas College", "Canada"),
            ("Vancouver Island University", "Canada"),
            ("Bodwell High School", "Canada"),
            ("Golden Hills High School", "Canada"),
            ("IU International University of Applied Sciences", "Germany"),
            ("SRH University", "Germany"),
            ("University of Europe", "Germany"),
            ("SEGi University", "Malaysia"),
            ("MAHSA University", "Malaysia"),
            ("Asia Pacific University", "Malaysia"),
            ("Arden University", "UnitedKingdom"),
            ("Westcliff University", "UnitedStates"),
        ];

        private static string Values() =>
            string.Join(",\n    ", Partners.Select(p => $"('{p.Name.Replace("'", "''")}', '{p.Country}')"));

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                INSERT INTO "Institutions" ("Id", "Name", "Country", "Website", "Notes", "IsArchived", "CreatedAtUtc")
                SELECT gen_random_uuid(), p.name, p.country, NULL, '{Note}', FALSE, now() AT TIME ZONE 'UTC'
                FROM (VALUES
                    {Values()}
                ) AS p(name, country)
                WHERE NOT EXISTS (
                    SELECT 1 FROM "Institutions" i WHERE i."Country" = p.country AND lower(i."Name") = lower(p.name)
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Removes only seeded rows that are untouched (still carry the note) and that nothing refers to.
            migrationBuilder.Sql($"""
                DELETE FROM "Institutions" i
                USING (VALUES
                    {Values()}
                ) AS p(name, country)
                WHERE i."Country" = p.country AND i."Name" = p.name AND i."Notes" = '{Note}'
                  AND NOT EXISTS (SELECT 1 FROM "Programmes" x WHERE x."InstitutionId" = i."Id")
                  AND NOT EXISTS (SELECT 1 FROM "AdmissionApplications" x WHERE x."InstitutionId" = i."Id")
                  AND NOT EXISTS (SELECT 1 FROM "DocumentRequirements" x WHERE x."InstitutionId" = i."Id");
                """);
        }
    }
}
