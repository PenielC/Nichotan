using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;

namespace Nichotan.Tests.Integration;

/// <summary>Staff entering a Nichotan form the student signed on paper, and creating walk-in students (BR-4.21, BR-3.9).</summary>
[Collection(ApiCollection.Name)]
public class PaperFormTests(ApiFactory api)
{
    private static byte[] Pdf(string text = "x") => Encoding.ASCII.GetBytes("%PDF-1.4\n" + text + new string(' ', 200));

    private static object Data(string firstName = "Tanaka") => new
    {
        personal = new { firstName, middleNames = "", lastName = "Moyo", gender = "Female", birthDate = "2004-05-17", citizenshipCountry = "Zimbabwe" },
        contact = new
        {
            homeAddress = "1 Test Road", city = "Harare", country = "Zimbabwe", email = "tanaka@example.test", phone = "+263770000000",
            nextOfKinName = "Rudo Moyo", nextOfKinEmail = "rudo@example.test",
        },
        program = new
        {
            destinationCountry = "Canada", programLevel = "Bachelors", startYear = DateTime.UtcNow.Year + 1, startTerm = "Fall",
            institutions = new[] { "University of Toronto" }, programChoices = new[] { "Computer Science" },
        },
        academic = new
        {
            highSchools = new[] { new { name = "Harare High", provinceCountry = "Harare, Zimbabwe", started = "2016-01", completed = "2021-11", grade = "TwelveOrEquivalent" } },
            postSecondary = Array.Empty<object>(),
        },
    };

    private static async Task<Guid> PaperTypeAsync(HttpClient staff) =>
        (await (await staff.GetAsync("/api/document-types")).Read<JsonElement>()).EnumerateArray()
            .Single(t => t.GetProperty("purpose").GetString() == "PaperApplicationForm").GetProperty("id").GetGuid();

    private static async Task<HttpResponseMessage> UploadScanAsync(HttpClient client, Guid typeId, Guid candidateId)
    {
        var form = new MultipartFormDataContent { { new StringContent(typeId.ToString()), "DocumentTypeId" }, { new StringContent(candidateId.ToString()), "CandidateId" } };
        form.Add(new ByteArrayContent(Pdf("signed form")), "File", "paper-form.pdf");
        return await client.PostAsync("/api/documents", form);
    }

    private static object Paper(Guid scan, object? data = null, string signedOn = "2026-12-01", bool confirmed = true, bool consented = true) =>
        new { data = data ?? Data(), signerName = "Tanaka Moyo", signedOn, scanDocumentId = scan, signatureConfirmed = confirmed, consentConfirmed = consented, declarationVersion = "3" };

    private static async Task<Guid> CandidateIdAsync(HttpClient candidate) => (await (await candidate.GetAsync("/api/candidates/me")).Read<JsonElement>()).GetProperty("id").GetGuid();

    [Fact]
    public async Task Staff_enter_a_paper_form_with_its_scan_and_it_counts_as_signed()
    {
        var admin = await Flows.AdminAsync(api);
        var (candidate, _, _, _) = await Flows.RegisterCandidateAsync(api);
        var candidateId = await CandidateIdAsync(candidate);

        // The student started online; staff see their answers to choose from.
        await candidate.PutAsJsonAsync("/api/application-form", new { personal = new { firstName = "Tana" } });
        var entry = await (await admin.GetAsync($"/api/application-forms/{candidateId}/for-entry")).Read<JsonElement>();
        entry.GetProperty("data").GetProperty("personal").GetProperty("firstName").GetString().Should().Be("Tana");

        // The scan first. With no application yet, it starts one, like any first upload. Students can't add it.
        var type = await PaperTypeAsync(admin);
        (await UploadScanAsync(candidate, type, candidateId)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var scan = (await (await UploadScanAsync(admin, type, candidateId)).Read<JsonElement>()).GetProperty("id").GetGuid();

        // Staff must confirm the signature, and the answers must be complete.
        (await admin.PostAsJsonAsync($"/api/application-forms/{candidateId}/paper", Paper(scan, confirmed: false))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync($"/api/application-forms/{candidateId}/paper", Paper(scan, consented: false))).StatusCode.Should().Be(HttpStatusCode.BadRequest, "an older paper form without the consent can't be recorded");
        (await admin.PostAsJsonAsync($"/api/application-forms/{candidateId}/paper", Paper(scan, data: new { personal = new { firstName = "Tanaka" } }))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync($"/api/application-forms/{candidateId}/paper", Paper(scan, signedOn: DateTime.UtcNow.AddDays(2).ToString("yyyy-MM-dd")))).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var signed = await (await admin.PostAsJsonAsync($"/api/application-forms/{candidateId}/paper", Paper(scan))).Read<JsonElement>();
        signed.GetProperty("status").GetString().Should().Be("Submitted");
        signed.GetProperty("data").GetProperty("personal").GetProperty("firstName").GetString().Should().Be("Tanaka", "the paper answer was chosen");
        var version = signed.GetProperty("versions").EnumerateArray().Single();
        version.GetProperty("provider").GetString().Should().Be("Paper");
        version.GetProperty("scanDocumentId").GetGuid().Should().Be(scan);
        version.GetProperty("signedAtUtc").GetDateTime().Date.Should().Be(new DateTime(2026, 12, 1));

        // Locked for the student, as if they'd signed online; the form requirement is met and the PDF says it was signed on paper.
        var mine = await (await candidate.GetAsync("/api/application-form")).Read<JsonElement>();
        mine.GetProperty("isEditable").GetBoolean().Should().BeFalse();
        var documents = await (await candidate.GetAsync("/api/documents/mine")).Read<JsonElement>();
        documents.GetProperty("slots").EnumerateArray().Single(s => s.GetProperty("typeName").GetString() == "Nichotan application form").GetProperty("status").GetString().Should().Be("Accepted");
        documents.GetProperty("slots").EnumerateArray().Should().NotContain(s => s.GetProperty("purpose").GetString() == "PaperApplicationForm", "the scan is shown with the form");
        (await admin.GetAsync($"/api/application-forms/{candidateId}/versions/1/pdf")).StatusCode.Should().Be(HttpStatusCode.OK);

        // The scan is settled, not waiting in the review queue; and a signed form can't be entered over.
        (await (await admin.GetAsync($"/api/documents/{scan}")).Read<JsonElement>()).GetProperty("status").GetString().Should().Be("Accepted");
        var again = await admin.PostAsJsonAsync($"/api/application-forms/{candidateId}/paper", Paper(scan));
        (await again.Content.ReadAsStringAsync()).Should().Contain("Reopen it first");
    }

    [Fact]
    public async Task A_scan_must_be_this_students_paper_form()
    {
        var admin = await Flows.AdminAsync(api);
        var (candidate, _, _, _) = await Flows.RegisterCandidateAsync(api);
        var (other, _, _, _) = await Flows.RegisterCandidateAsync(api);
        var candidateId = await CandidateIdAsync(candidate);
        var otherScan = (await (await UploadScanAsync(admin, await PaperTypeAsync(admin), await CandidateIdAsync(other))).Read<JsonElement>()).GetProperty("id").GetGuid();

        var refused = await admin.PostAsJsonAsync($"/api/application-forms/{candidateId}/paper", Paper(otherScan));
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("Upload the scan");
        (await candidate.PostAsJsonAsync($"/api/application-forms/{candidateId}/paper", Paper(otherScan))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private static async Task<HttpClient> SignInWithLinkAsync(ApiFactory api, string token, bool expectHasPassword)
    {
        var client = api.NewClient();
        var response = await client.PostAsJsonAsync("/api/auth/sign-in-link", new { token });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Read<JsonElement>();
        body.GetProperty("hasPassword").GetBoolean().Should().Be(expectHasPassword);
        client.UseToken(body.GetProperty("session").GetProperty("accessToken").GetString()!);
        return client;
    }

    [Fact]
    public async Task Staff_set_a_walk_ins_password_and_email_a_link_that_signs_them_in()
    {
        var admin = await Flows.AdminAsync(api);
        var email = Flows.NewEmail("walkin");
        (await admin.PostAsJsonAsync("/api/candidates", new { firstName = "Walk", lastName = "In", email, password = "short" })).StatusCode.Should().Be(HttpStatusCode.BadRequest, "staff passwords follow the same rules");
        var created = await admin.PostAsJsonAsync("/api/candidates", new { firstName = "Walk", lastName = "In", email, phone = "+263771234567", password = "Walk-In-Student-1", sendInvitation = true });
        created.StatusCode.Should().Be(HttpStatusCode.OK);
        var candidateId = (await created.Read<JsonElement>()).GetProperty("id").GetGuid();

        // The same email can't be used twice.
        (await admin.PostAsJsonAsync("/api/candidates", new { firstName = "Walk", lastName = "In", email })).StatusCode.Should().Be(HttpStatusCode.Conflict);

        // The password staff set works straight away.
        (await Flows.LoginAsync(api.NewClient(), email, "Walk-In-Student-1")).MfaRequired.Should().BeFalse();

        // The emailed link signs them in, once, and only as a student.
        var token = api.Emails.LinkToken(email, "/welcome");
        (await api.NewClient().PostAsJsonAsync("/api/auth/accept-invitation", new { token, password = "Walk-In-Student-1" })).StatusCode.Should().Be(HttpStatusCode.BadRequest, "a student link isn't a staff invitation");
        var student = await SignInWithLinkAsync(api, token, expectHasPassword: true);
        (await student.GetAsync("/api/candidates/me")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await api.NewClient().PostAsJsonAsync("/api/auth/sign-in-link", new { token })).StatusCode.Should().Be(HttpStatusCode.BadRequest, "a link works once");
        (await student.PostAsJsonAsync("/api/auth/choose-password", new { password = "Another-Pass-12" })).StatusCode.Should().Be(HttpStatusCode.BadRequest, "they have a password already");

        // Staff can send a fresh link whenever needed, even once there's a password.
        (await admin.PostAsync($"/api/candidates/{candidateId}/resend-invitation", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var audit = await (await admin.GetAsync($"/api/audit-events?action=CandidateCreatedByStaff&entityId={candidateId}")).Read<PageDto<AuditDto>>();
        audit.Items.Single().Details.Should().Contain("passwordSetByStaff").And.NotContain("Walk-In-Student-1");
    }

    [Fact]
    public async Task A_student_without_a_password_signs_in_by_link_and_can_choose_one()
    {
        var admin = await Flows.AdminAsync(api);
        var email = Flows.NewEmail("linkonly");
        (await admin.PostAsJsonAsync("/api/candidates", new { firstName = "Link", lastName = "Only", email, sendInvitation = true })).StatusCode.Should().Be(HttpStatusCode.OK);

        var student = await SignInWithLinkAsync(api, api.Emails.LinkToken(email, "/welcome"), expectHasPassword: false);
        (await student.PostAsJsonAsync("/api/auth/choose-password", new { password = "weak" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await student.PostAsJsonAsync("/api/auth/choose-password", new { password = "Link-Only-Pass-1" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Flows.LoginAsync(api.NewClient(), email, "Link-Only-Pass-1")).MfaRequired.Should().BeFalse();
        (await api.NewClient().PostAsJsonAsync("/api/auth/choose-password", new { password = "Link-Only-Pass-1" })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Students_cannot_create_accounts_or_enter_paper_forms()
    {
        var (candidate, _, _, _) = await Flows.RegisterCandidateAsync(api);
        (await candidate.PostAsJsonAsync("/api/candidates", new { firstName = "A", lastName = "B", email = Flows.NewEmail("x") })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await candidate.GetAsync($"/api/application-forms/{await CandidateIdAsync(candidate)}/for-entry")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
    [Fact]
    public async Task Staff_read_a_scan_to_prefill_the_form_and_nothing_is_saved()
    {
        var admin = await Flows.AdminAsync(api);
        var (candidate, _, _, _) = await Flows.RegisterCandidateAsync(api);
        var candidateId = await CandidateIdAsync(candidate);
        var scan = (await (await UploadScanAsync(admin, await PaperTypeAsync(admin), candidateId)).Read<JsonElement>()).GetProperty("id").GetGuid();
        api.ScanReader.Result = new([new("First name", "Farai", 0.97), new("Gender", ":unselected: Male :selected: Female", 0.7), new("Birthdate (dd/mm/yyyy)", "02/03/2005", 0.9)], []);

        (await (await admin.GetAsync("/api/application-forms/scan-reading")).Read<JsonElement>()).GetProperty("available").GetBoolean().Should().BeTrue();
        var read = await admin.PostAsync($"/api/application-forms/scans/{scan}/read", null);
        read.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await read.Read<JsonElement>();
        var personal = result.GetProperty("data").GetProperty("personal");
        personal.GetProperty("firstName").GetString().Should().Be("Farai");
        personal.GetProperty("gender").GetString().Should().Be("Female");
        personal.GetProperty("birthDate").GetString().Should().Be("2005-03-02");
        result.GetProperty("answers").EnumerateArray().Single(a => a.GetProperty("path").GetString() == "personal.gender").GetProperty("confidence").GetDouble().Should().Be(0.7);

        // Reading suggests answers only; the form is untouched. Sending the scan out is on record.
        (await (await admin.GetAsync($"/api/application-forms/{candidateId}/for-entry")).Read<JsonElement>()).GetProperty("data").GetProperty("personal").GetProperty("firstName").GetString().Should().NotBe("Farai");
        var audit = await (await admin.GetAsync($"/api/audit-events?action=ApplicationFormScanRead&entityId={scan}")).Read<PageDto<AuditDto>>();
        audit.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task Only_staff_read_scans_and_only_paper_form_scans()
    {
        var admin = await Flows.AdminAsync(api);
        var (candidate, _, _, _) = await Flows.RegisterCandidateAsync(api);
        var candidateId = await CandidateIdAsync(candidate);
        var scan = (await (await UploadScanAsync(admin, await PaperTypeAsync(admin), candidateId)).Read<JsonElement>()).GetProperty("id").GetGuid();

        (await candidate.GetAsync("/api/application-forms/scan-reading")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await candidate.PostAsync($"/api/application-forms/scans/{scan}/read", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Another kind of document (here, one the student uploaded) isn't sent for reading.
        var passport = (await (await admin.GetAsync("/api/document-types")).Read<JsonElement>()).EnumerateArray().Single(t => t.GetProperty("name").GetString() == "Passport").GetProperty("id").GetGuid();
        var upload = new MultipartFormDataContent { { new StringContent(passport.ToString()), "DocumentTypeId" } };
        upload.Add(new ByteArrayContent(Pdf()), "File", "other.pdf");
        var other = (await (await candidate.PostAsync("/api/documents", upload)).Read<JsonElement>()).GetProperty("id").GetGuid();
        var reads = api.ScanReader.Reads;
        (await admin.PostAsync($"/api/application-forms/scans/{other}/read", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        api.ScanReader.Reads.Should().Be(reads);
    }

    [Fact]
    public async Task Without_a_reading_service_staff_enter_the_answers_by_hand()
    {
        var admin = await Flows.AdminAsync(api);
        var (candidate, _, _, _) = await Flows.RegisterCandidateAsync(api);
        var scan = (await (await UploadScanAsync(admin, await PaperTypeAsync(admin), await CandidateIdAsync(candidate))).Read<JsonElement>()).GetProperty("id").GetGuid();
        api.ScanReader.IsAvailable = false;
        try
        {
            (await (await admin.GetAsync("/api/application-forms/scan-reading")).Read<JsonElement>()).GetProperty("available").GetBoolean().Should().BeFalse();
            var refused = await admin.PostAsync($"/api/application-forms/scans/{scan}/read", null);
            refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await refused.Content.ReadAsStringAsync()).Should().Contain("by hand");
        }
        finally
        {
            api.ScanReader.IsAvailable = true;
        }
    }
    [Fact]
    public async Task Staff_set_up_a_walk_in_with_documents_and_a_draft_form_before_emailing_them()
    {
        var admin = await Flows.AdminAsync(api);
        var email = Flows.NewEmail("quiet");
        var created = await admin.PostAsJsonAsync("/api/candidates", new { firstName = "Quiet", lastName = "Start", email, sendInvitation = false });
        created.StatusCode.Should().Be(HttpStatusCode.OK);
        var candidateId = (await created.Read<JsonElement>()).GetProperty("id").GetGuid();
        api.Emails.Sent.Should().NotContain(m => m.To == email, "staff chose not to email them yet");

        // Passport and academic records, before any form or application (the first upload starts one, BR-6.21).
        var types = (await (await admin.GetAsync("/api/document-types")).Read<JsonElement>()).EnumerateArray().ToList();
        foreach (var name in new[] { "Passport", "Academic records" })
        {
            var typeId = types.Single(t => t.GetProperty("name").GetString() == name).GetProperty("id").GetGuid();
            var upload = new MultipartFormDataContent { { new StringContent(typeId.ToString()), "DocumentTypeId" }, { new StringContent(candidateId.ToString()), "CandidateId" } };
            upload.Add(new ByteArrayContent(Pdf(name)), "File", "scan.pdf");
            (await admin.PostAsync("/api/documents", upload)).StatusCode.Should().Be(HttpStatusCode.OK);
        }
        var overview = await (await admin.GetAsync($"/api/documents/candidate/{candidateId}")).Read<JsonElement>();
        overview.GetProperty("slots").EnumerateArray().Where(x => x.GetProperty("typeName").GetString() is "Passport" or "Academic records")
            .Should().HaveCount(2).And.OnlyContain(x => x.GetProperty("status").GetString() == "Uploaded");

        // Staff fill in the form without a signature or scan. Incomplete is fine: it's a draft.
        var draft = await admin.PutAsJsonAsync($"/api/application-forms/{candidateId}/draft", new { personal = new { firstName = "Quiet", lastName = "Start" }, program = new { destinationCountry = "Germany" } });
        draft.StatusCode.Should().Be(HttpStatusCode.OK);
        var saved = await draft.Read<JsonElement>();
        saved.GetProperty("status").GetString().Should().Be("Draft");
        saved.GetProperty("draftSavedByStaff").GetBoolean().Should().BeTrue();
        (await (await admin.GetAsync($"/api/application-forms/{candidateId}/for-entry")).Read<JsonElement>()).GetProperty("draftSavedByStaff").GetBoolean().Should().BeTrue();
        var audit = await (await admin.GetAsync($"/api/audit-events?action=ApplicationFormDraftSavedByStaff&entityId={saved.GetProperty("id").GetGuid()}")).Read<PageDto<AuditDto>>();
        audit.Items.Should().ContainSingle();

        // Later the student is emailed, signs in, and finds the form waiting for them to check and sign.
        (await admin.PostAsync($"/api/candidates/{candidateId}/resend-invitation", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var token = api.Emails.LinkToken(email, "/welcome");
        var student = await SignInWithLinkAsync(api, token, expectHasPassword: false);
        var mine = await (await student.GetAsync("/api/application-form")).Read<JsonElement>();
        mine.GetProperty("isEditable").GetBoolean().Should().BeTrue();
        mine.GetProperty("data").GetProperty("program").GetProperty("destinationCountry").GetString().Should().Be("Germany");
        var theirs = await (await student.PutAsJsonAsync("/api/application-form", new { personal = new { firstName = "Quiet", lastName = "Start" }, program = new { destinationCountry = "Canada" } })).Read<JsonElement>();
        theirs.GetProperty("draftSavedByStaff").GetBoolean().Should().BeFalse("the student saved it last");
    }

    [Fact]
    public async Task Staff_drafts_need_staff_and_an_unsigned_form()
    {
        var admin = await Flows.AdminAsync(api);
        var (candidate, _, _, _) = await Flows.RegisterCandidateAsync(api);
        var candidateId = await CandidateIdAsync(candidate);
        (await candidate.PutAsJsonAsync($"/api/application-forms/{candidateId}/draft", new { personal = new { firstName = "X" } })).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var scan = (await (await UploadScanAsync(admin, await PaperTypeAsync(admin), candidateId)).Read<JsonElement>()).GetProperty("id").GetGuid();
        (await admin.PostAsJsonAsync($"/api/application-forms/{candidateId}/paper", Paper(scan))).StatusCode.Should().Be(HttpStatusCode.OK);
        var refused = await admin.PutAsJsonAsync($"/api/application-forms/{candidateId}/draft", new { personal = new { firstName = "X" } });
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("Reopen it first");
    }
}
