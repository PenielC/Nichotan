using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nichotan.Infrastructure.Persistence;

namespace Nichotan.Tests.Integration;

[Collection(ApiCollection.Name)]
public class AgreementTests(ApiFactory api)
{
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task Nothing_is_taken_unless_the_terms_are_accepted_and_consent_is_given(bool acceptTerms, bool acceptDataConsent)
    {
        var anon = api.NewClient();

        var register = await anon.PostAsJsonAsync("/api/auth/register", new { firstName = "A", lastName = "B", email = Flows.NewEmail(), password = "Candidate-Pass-2026", acceptTerms, acceptDataConsent });
        var enquiry = await anon.PostAsJsonAsync("/api/enquiries", new { name = "No Tick", email = "a@example.test", highestQualification = "Diploma", graduationYear = 2022, openToGuidance = true, destinationInterest = "Both", acceptTerms, acceptDataConsent });
        var message = await anon.PostAsJsonAsync("/api/enquiries/website", new { name = "No Tick", email = "a@example.test", message = "Hello", acceptTerms, acceptDataConsent });

        register.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        enquiry.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        message.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Registering_records_when_the_student_agreed()
    {
        var (client, _, _, _) = await Flows.RegisterCandidateAsync(api);

        var profile = await (await client.GetAsync("/api/candidates/me")).Read<JsonElement>();

        profile.GetProperty("agreedAtUtc").ValueKind.Should().Be(JsonValueKind.String);
    }

    [Fact]
    public async Task A_student_whose_account_staff_created_has_not_agreed_until_they_do_so_themselves()
    {
        var admin = await Flows.AdminAsync(api);
        var email = Flows.NewEmail("walkin");
        const string password = "Walk-In-Student-1";
        var created = await (await admin.PostAsJsonAsync("/api/candidates", new { firstName = "Walk", lastName = "In", email, password, sendInvitation = false })).Read<JsonElement>();
        created.GetProperty("agreedAtUtc").ValueKind.Should().Be(JsonValueKind.Null);

        var student = api.NewClient();
        var login = await Flows.LoginAsync(student, email, password);
        student.UseToken(login.Session!.AccessToken);

        (await student.PostAsJsonAsync("/api/candidates/me/agreement", new { acceptTerms = true, acceptDataConsent = false })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var agreed = await (await student.PostAsJsonAsync("/api/candidates/me/agreement", new { acceptTerms = true, acceptDataConsent = true })).Read<JsonElement>();

        agreed.GetProperty("agreedAtUtc").ValueKind.Should().Be(JsonValueKind.String);
        agreed.GetProperty("agreementIsCurrent").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task A_student_who_agreed_to_an_earlier_version_must_agree_again()
    {
        var (client, _, email, _) = await Flows.RegisterCandidateAsync(api);
        (await (await client.GetAsync("/api/candidates/me")).Read<JsonElement>()).GetProperty("agreementIsCurrent").GetBoolean().Should().BeTrue();

        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.CandidateProfiles.Where(p => p.Email == email).ExecuteUpdateAsync(s => s.SetProperty(p => p.AgreedVersion, "2026-12-11"));
        }

        var before = await (await client.GetAsync("/api/candidates/me")).Read<JsonElement>();
        before.GetProperty("agreedAtUtc").ValueKind.Should().Be(JsonValueKind.String);
        before.GetProperty("agreementIsCurrent").GetBoolean().Should().BeFalse();

        var after = await (await client.PostAsJsonAsync("/api/candidates/me/agreement", new { acceptTerms = true, acceptDataConsent = true })).Read<JsonElement>();
        after.GetProperty("agreementIsCurrent").GetBoolean().Should().BeTrue();
    }
}
