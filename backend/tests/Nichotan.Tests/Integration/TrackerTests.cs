using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;

namespace Nichotan.Tests.Integration;

[Collection(ApiCollection.Name)]
public class TrackerTests(ApiFactory api)
{
    private static string Name() => $"Tracker Person {Guid.NewGuid():N}"[..30];

    // A search by the name keeps each check to the rows the test made, whatever else is in the shared database.
    private static async Task<JsonElement> ListAsync(HttpClient client, string kind, string? search = null, int page = 1, int pageSize = 100) =>
        (await (await client.GetAsync($"/api/tracker?kind={kind}&page={page}&pageSize={pageSize}&search={Uri.EscapeDataString(search ?? "")}")).Read<JsonElement>()).GetProperty("items");

    private static async Task<JsonElement> PageAsync(HttpClient client, string kind, string search, int page, int pageSize) =>
        await (await client.GetAsync($"/api/tracker?kind={kind}&page={page}&pageSize={pageSize}&search={Uri.EscapeDataString(search)}")).Read<JsonElement>();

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

        Has(await ListAsync(admin, "Visa", visaName), visaName, "InProgress").Should().BeTrue();
        Has(await ListAsync(admin, "Visa", admissionName), admissionName, "Submitted").Should().BeFalse();
        Has(await ListAsync(admin, "Admission", admissionName), admissionName, "Submitted").Should().BeTrue();
        Has(await ListAsync(admin, "Admission", visaName), visaName, "InProgress").Should().BeFalse();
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
        Has(await ListAsync(admin, "Visa", name), name, "Waiting for the embassy to call").Should().BeTrue();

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
        Has(await ListAsync(admin, "Admission", name), name, "Offer granted").Should().BeTrue();
    }

    [Fact]
    public async Task The_list_can_be_searched_by_name_phone_or_status_and_comes_back_in_pages()
    {
        var admin = await Flows.AdminAsync(api);
        var tag = Guid.NewGuid().ToString("N")[..10];
        var phone = "07" + Random.Shared.Next(10000000, 99999999);
        for (var i = 1; i <= 5; i++)
        {
            (await admin.PostAsJsonAsync("/api/tracker", new { kind = "Admission", fullName = $"Pager {tag} {i}", status = "In progress" })).StatusCode.Should().Be(HttpStatusCode.OK);
        }
        (await admin.PostAsJsonAsync("/api/tracker", new { kind = "Admission", fullName = $"Caller {tag}", phoneNumber = $"{phone[..4]} {phone[4..]}", status = $"Awaiting {tag} reference" })).StatusCode.Should().Be(HttpStatusCode.OK);

        var first = await PageAsync(admin, "Admission", $"pager {tag.ToUpperInvariant()}", 1, 2);
        first.GetProperty("total").GetInt32().Should().Be(5, "the search ignores case");
        first.GetProperty("items").GetArrayLength().Should().Be(2);
        var third = await PageAsync(admin, "Admission", $"Pager {tag}", 3, 2);
        third.GetProperty("items").GetArrayLength().Should().Be(1);
        var seen = new List<string>();
        for (var page = 1; page <= 3; page++)
        {
            seen.AddRange((await PageAsync(admin, "Admission", $"Pager {tag}", page, 2)).GetProperty("items").EnumerateArray().Select(e => e.GetProperty("fullName").GetString()!));
        }
        seen.Should().OnlyHaveUniqueItems().And.HaveCount(5);
        seen[0].Should().Be($"Pager {tag} 5", "the newest comes first");

        (await PageAsync(admin, "Admission", phone, 1, 25)).GetProperty("total").GetInt32().Should().Be(1, "a phone number matches with or without its spaces");
        (await PageAsync(admin, "Admission", $"awaiting {tag}", 1, 25)).GetProperty("total").GetInt32().Should().Be(1, "the status is searched too");
        (await PageAsync(admin, "Visa", $"Pager {tag}", 1, 25)).GetProperty("total").GetInt32().Should().Be(0, "each tab searches only its own kind");
    }

    [Fact]
    public async Task The_summary_counts_admissions_done_and_visas_submitted_against_the_rest()
    {
        var admin = await Flows.AdminAsync(api);
        var before = await (await admin.GetAsync("/api/tracker/summary?kind=Admission")).Read<JsonElement>();
        foreach (var status in new[] { "Done", "Trent (Done - 17/11/2026), VIU (Awaiting Documents)", "Not done", "Awaiting Documents" })
        {
            (await admin.PostAsJsonAsync("/api/tracker", new { kind = "Admission", fullName = Name(), status })).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var after = await (await admin.GetAsync("/api/tracker/summary?kind=Admission")).Read<JsonElement>();
        after.GetProperty("milestone").GetString().Should().Be("done");
        (after.GetProperty("reached").GetInt32() - before.GetProperty("reached").GetInt32()).Should().Be(2);
        (after.GetProperty("notReached").GetInt32() - before.GetProperty("notReached").GetInt32()).Should().Be(2);
        after.GetProperty("total").GetInt32().Should().Be(after.GetProperty("reached").GetInt32() + after.GetProperty("notReached").GetInt32());

        var visaBefore = await (await admin.GetAsync("/api/tracker/summary?kind=Visa")).Read<JsonElement>();
        (await admin.PostAsJsonAsync("/api/tracker", new { kind = "Visa", fullName = Name(), status = "Submitted to Border Pass" })).StatusCode.Should().Be(HttpStatusCode.OK);
        var visaAfter = await (await admin.GetAsync("/api/tracker/summary?kind=Visa")).Read<JsonElement>();
        visaAfter.GetProperty("milestone").GetString().Should().Be("submitted");
        (visaAfter.GetProperty("reached").GetInt32() - visaBefore.GetProperty("reached").GetInt32()).Should().Be(1);

        var (candidate, _, _, _) = await Flows.RegisterCandidateAsync(api);
        (await candidate.GetAsync("/api/tracker/summary?kind=Visa")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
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

        Has(await ListAsync(admin, "Admission", name), name, "InProgress").Should().BeFalse();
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
