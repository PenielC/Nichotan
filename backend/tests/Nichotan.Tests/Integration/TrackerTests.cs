using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;

namespace Nichotan.Tests.Integration;

[Collection(ApiCollection.Name)]
public class TrackerTests(ApiFactory api)
{
    private static string Name() => $"Tracker Person {Guid.NewGuid():N}"[..30];

    private static async Task<JsonElement> ListAsync(HttpClient client, string kind) => await (await client.GetAsync($"/api/tracker?kind={kind}")).Read<JsonElement>();

    private static bool Has(JsonElement list, string name, string status) =>
        list.EnumerateArray().Any(e => e.GetProperty("fullName").GetString() == name && e.GetProperty("status").GetString() == status);

    [Fact]
    public async Task A_counsellor_can_add_a_visa_and_an_admission_and_each_shows_only_in_its_own_list()
    {
        var admin = await Flows.AdminAsync(api);
        var (counsellor, _, _, _) = await Flows.NewStaffAsync(api, admin, "AdmissionsCounsellor");
        var visaName = Name();
        var admissionName = Name();

        (await counsellor.PostAsJsonAsync("/api/tracker", new { kind = "Visa", fullName = visaName, status = "InProgress" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await counsellor.PostAsJsonAsync("/api/tracker", new { kind = "Admission", fullName = admissionName, status = "Submitted" })).StatusCode.Should().Be(HttpStatusCode.OK);

        var visas = await ListAsync(admin, "Visa");
        var admissions = await ListAsync(admin, "Admission");
        Has(visas, visaName, "InProgress").Should().BeTrue();
        Has(visas, admissionName, "Submitted").Should().BeFalse();
        Has(admissions, admissionName, "Submitted").Should().BeTrue();
        Has(admissions, visaName, "InProgress").Should().BeFalse();
    }

    [Fact]
    public async Task The_status_is_free_text_and_phone_and_date_submitted_are_kept_and_can_be_changed()
    {
        var admin = await Flows.AdminAsync(api);
        var name = Name();
        var created = await (await admin.PostAsJsonAsync("/api/tracker", new { kind = "Visa", fullName = name, phoneNumber = "+263 77 123 4567", dateSubmitted = "2026-11-20", status = "Waiting for the embassy to call" })).Read<JsonElement>();
        var id = created.GetProperty("id").GetGuid();
        created.GetProperty("phoneNumber").GetString().Should().Be("+263 77 123 4567");
        created.GetProperty("dateSubmitted").GetString().Should().Be("2026-11-20");
        Has(await ListAsync(admin, "Visa"), name, "Waiting for the embassy to call").Should().BeTrue();

        var changed = await (await admin.PutAsJsonAsync($"/api/tracker/{id}", new { kind = "Visa", fullName = name, phoneNumber = (string?)null, dateSubmitted = (string?)null, status = "Visa granted" })).Read<JsonElement>();
        changed.GetProperty("status").GetString().Should().Be("Visa granted");
        changed.GetProperty("phoneNumber").ValueKind.Should().Be(JsonValueKind.Null);
        changed.GetProperty("dateSubmitted").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Phone_and_date_are_optional_and_an_admission_takes_any_status_text()
    {
        var admin = await Flows.AdminAsync(api);
        var name = Name();
        (await admin.PostAsJsonAsync("/api/tracker", new { kind = "Admission", fullName = name, status = "Offer granted" })).StatusCode.Should().Be(HttpStatusCode.OK);
        Has(await ListAsync(admin, "Admission"), name, "Offer granted").Should().BeTrue();
    }

    [Fact]
    public async Task A_status_is_required()
    {
        var admin = await Flows.AdminAsync(api);
        (await admin.PostAsJsonAsync("/api/tracker", new { kind = "Visa", fullName = Name(), status = "  " })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_name_is_required()
    {
        var admin = await Flows.AdminAsync(api);
        (await admin.PostAsJsonAsync("/api/tracker", new { kind = "Visa", fullName = "   ", status = "InProgress" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task An_entry_can_be_deleted()
    {
        var admin = await Flows.AdminAsync(api);
        var name = Name();
        var created = await (await admin.PostAsJsonAsync("/api/tracker", new { kind = "Admission", fullName = name, status = "InProgress" })).Read<JsonElement>();
        var id = created.GetProperty("id").GetGuid();

        (await admin.DeleteAsync($"/api/tracker/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        Has(await ListAsync(admin, "Admission"), name, "InProgress").Should().BeFalse();
        (await admin.DeleteAsync($"/api/tracker/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Candidates_and_signed_out_visitors_cannot_see_or_change_the_tracker()
    {
        var admin = await Flows.AdminAsync(api);
        var created = await (await admin.PostAsJsonAsync("/api/tracker", new { kind = "Visa", fullName = Name(), status = "InProgress" })).Read<JsonElement>();
        var id = created.GetProperty("id").GetGuid();
        var (candidate, _, _, _) = await Flows.RegisterCandidateAsync(api);
        var anonymous = api.NewClient();

        foreach (var client in new[] { candidate, anonymous })
        {
            var expected = ReferenceEquals(client, anonymous) ? HttpStatusCode.Unauthorized : HttpStatusCode.Forbidden;
            (await client.GetAsync("/api/tracker?kind=Visa")).StatusCode.Should().Be(expected);
            (await client.PostAsJsonAsync("/api/tracker", new { kind = "Visa", fullName = "X Y", status = "InProgress" })).StatusCode.Should().Be(expected);
            (await client.PutAsJsonAsync($"/api/tracker/{id}", new { kind = "Visa", fullName = "X Y", status = "VisaGranted" })).StatusCode.Should().Be(expected);
            (await client.DeleteAsync($"/api/tracker/{id}")).StatusCode.Should().Be(expected);
        }
    }
}
