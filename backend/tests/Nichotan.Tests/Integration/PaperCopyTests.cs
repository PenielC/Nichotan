using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;

namespace Nichotan.Tests.Integration;

/// <summary>The log of paper copies destroyed (BR-12.7).</summary>
[Collection(ApiCollection.Name)]
public class PaperCopyTests(ApiFactory api)
{
    private static readonly string Today = DateTime.UtcNow.ToString("yyyy-MM-dd");

    private static object Entry(string destroyedOn, string reason = "Withdrawn", string description = "Signed paper form and passport photocopy") =>
        new { destroyedOn, reason, method = "Burned", description };

    private async Task<(HttpClient Admin, HttpClient Counsellor, HttpClient Student, Guid CandidateId)> SetUpAsync()
    {
        var admin = await Flows.AdminAsync(api);
        var (counsellor, _, _, _) = await Flows.NewStaffAsync(api, admin, "AdmissionsCounsellor");
        var (student, _, _, _) = await Flows.RegisterCandidateAsync(api);
        var candidateId = (await (await student.GetAsync("/api/candidates/me")).Read<ProfileDto>()).Id;
        return (admin, counsellor, student, candidateId);
    }

    [Fact]
    public async Task Staff_record_a_destruction_on_the_students_record_and_it_shows_on_their_timeline_and_in_the_audit_log()
    {
        var (admin, counsellor, _, candidateId) = await SetUpAsync();

        var created = await counsellor.PostAsJsonAsync($"/api/candidates/{candidateId}/paper-copies", Entry(Today, "CaseClosed", "  Signed paper form  "));
        created.StatusCode.Should().Be(HttpStatusCode.OK);
        var entry = await created.Read<JsonElement>();
        entry.GetProperty("destroyedOn").GetString().Should().Be(Today);
        entry.GetProperty("reason").GetString().Should().Be("CaseClosed");
        entry.GetProperty("method").GetString().Should().Be("Burned");
        entry.GetProperty("description").GetString().Should().Be("Signed paper form");
        entry.GetProperty("destroyedBy").GetString().Should().NotBeNullOrEmpty("the staff member who recorded it is the one who destroyed the copies");

        var list = await (await counsellor.GetAsync($"/api/candidates/{candidateId}/paper-copies")).Read<JsonElement>();
        list.GetArrayLength().Should().Be(1);
        (await admin.GetAsync($"/api/candidates/{candidateId}/paper-copies")).StatusCode.Should().Be(HttpStatusCode.OK);

        var timeline = await (await counsellor.GetAsync($"/api/candidates/{candidateId}/timeline")).Read<JsonElement>();
        timeline.EnumerateArray().Should().Contain(t => t.GetProperty("kind").GetString() == "Paper copies"
            && t.GetProperty("title").GetString() == "Paper copies destroyed (burned): Signed paper form"
            && t.GetProperty("detail").GetString() == "Case closed");

        var audit = await (await admin.GetAsync($"/api/audit-events?action=PaperCopiesDestroyed&entityId={candidateId}")).Read<PageDto<AuditDto>>();
        audit.Items.Should().ContainSingle();
        audit.Items[0].Details.Should().Contain("Burned").And.NotContain("Signed paper form", "staff type the description, so it stays out of the audit log");
    }

    [Fact]
    public async Task Administrators_read_the_whole_register_and_can_filter_it_by_the_day_destroyed()
    {
        var (admin, counsellor, _, candidateId) = await SetUpAsync();
        var (otherStudent, _, _, _) = await Flows.RegisterCandidateAsync(api);
        var otherId = (await (await otherStudent.GetAsync("/api/candidates/me")).Read<ProfileDto>()).Id;
        (await counsellor.PostAsJsonAsync($"/api/candidates/{candidateId}/paper-copies", Entry("2025-03-10", "Arrived"))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await admin.PostAsJsonAsync($"/api/candidates/{otherId}/paper-copies", Entry("2025-03-20"))).StatusCode.Should().Be(HttpStatusCode.OK);

        var march = await (await admin.GetAsync("/api/paper-copies?from=2025-03-01&to=2025-03-31&pageSize=200")).Read<JsonElement>();
        var items = march.GetProperty("items").EnumerateArray().ToList();
        items.Should().Contain(i => i.GetProperty("candidateId").GetGuid() == candidateId && i.GetProperty("reason").GetString() == "Arrived");
        items.Should().Contain(i => i.GetProperty("candidateId").GetGuid() == otherId);
        items.Should().OnlyContain(i => string.CompareOrdinal(i.GetProperty("destroyedOn").GetString(), "2025-03-01") >= 0 && string.CompareOrdinal(i.GetProperty("destroyedOn").GetString(), "2025-03-31") <= 0);
        items.Select(i => i.GetProperty("destroyedOn").GetString()).Should().BeInDescendingOrder(StringComparer.Ordinal);
        items.Single(i => i.GetProperty("candidateId").GetGuid() == candidateId).GetProperty("candidateName").GetString().Should().NotBeNullOrWhiteSpace();

        var onlyEarly = await (await admin.GetAsync("/api/paper-copies?from=2025-03-01&to=2025-03-15&pageSize=200")).Read<JsonElement>();
        onlyEarly.GetProperty("items").EnumerateArray().Should().NotContain(i => i.GetProperty("candidateId").GetGuid() == otherId);
        (await admin.GetAsync("/api/paper-copies?from=2025-04-01&to=2025-03-01")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Only_staff_record_only_administrators_read_the_register_and_entries_cannot_be_changed()
    {
        var (_, counsellor, student, candidateId) = await SetUpAsync();

        (await student.PostAsJsonAsync($"/api/candidates/{candidateId}/paper-copies", Entry(Today))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await student.GetAsync($"/api/candidates/{candidateId}/paper-copies")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await student.GetAsync("/api/paper-copies")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await counsellor.GetAsync("/api/paper-copies")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await api.NewClient().GetAsync("/api/paper-copies")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await api.NewClient().PostAsJsonAsync($"/api/candidates/{candidateId}/paper-copies", Entry(Today))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var entry = await (await counsellor.PostAsJsonAsync($"/api/candidates/{candidateId}/paper-copies", Entry(Today))).Read<JsonElement>();
        var id = entry.GetProperty("id").GetGuid();
        (await counsellor.PutAsJsonAsync($"/api/candidates/{candidateId}/paper-copies/{id}", Entry(Today, "Arrived"))).StatusCode.Should().NotBe(HttpStatusCode.OK);
        (await counsellor.DeleteAsync($"/api/candidates/{candidateId}/paper-copies/{id}")).StatusCode.Should().NotBe(HttpStatusCode.OK).And.NotBe(HttpStatusCode.NoContent);
        var list = await (await counsellor.GetAsync($"/api/candidates/{candidateId}/paper-copies")).Read<JsonElement>();
        list.EnumerateArray().Single().GetProperty("reason").GetString().Should().Be("Withdrawn");
    }

    [Fact]
    public async Task A_destruction_needs_a_past_date_a_reason_and_a_description()
    {
        var (_, counsellor, _, candidateId) = await SetUpAsync();
        var url = $"/api/candidates/{candidateId}/paper-copies";
        var tomorrow = DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd");

        (await counsellor.PostAsJsonAsync(url, Entry(tomorrow))).StatusCode.Should().Be(HttpStatusCode.BadRequest, "copies can't be destroyed in the future");
        (await counsellor.PostAsJsonAsync(url, Entry(Today, description: "   "))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await counsellor.PostAsJsonAsync(url, Entry(Today, description: new string('x', 501)))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await counsellor.PostAsJsonAsync(url, new { reason = "Withdrawn", method = "Burned", description = "Form" })).StatusCode.Should().Be(HttpStatusCode.BadRequest, "the day destroyed is required");
        (await counsellor.PostAsJsonAsync(url, Entry(Today, reason: "Lost"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await counsellor.PostAsJsonAsync(url, new { destroyedOn = Today, reason = "Withdrawn", method = "Shredded", description = "Form" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await counsellor.PostAsJsonAsync($"/api/candidates/{Guid.NewGuid()}/paper-copies", Entry(Today))).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var list = await (await counsellor.GetAsync(url)).Read<JsonElement>();
        list.GetArrayLength().Should().Be(0, "nothing invalid was recorded");
    }
}
