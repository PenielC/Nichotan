using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;

namespace Nichotan.Tests.Integration;

[Collection(ApiCollection.Name)]
public class EventTests(ApiFactory api)
{
    private static string Unique(string label) => $"{label} {Guid.NewGuid():N}"[..Math.Min(40, label.Length + 1 + 32)];

    /// <summary>A date well clear of "today" in either direction, as the form's yyyy-MM-dd text.</summary>
    private static string InDays(int days) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(days).ToString("yyyy-MM-dd");

    private static object Event(string title, string? date = null, bool published = true, string? start = "09:00", string? end = "15:00", string venue = "St John's College", string? registrationUrl = null) => new
    {
        title,
        summary = "Meet universities face to face.",
        description = "Line one.\nLine two.",
        date = date ?? InDays(30),
        startTime = start,
        endTime = end,
        venue,
        location = "Harare, Zimbabwe",
        registrationUrl,
        isPublished = published,
    };

    private static async Task<JsonElement> PublicListAsync(ApiFactory api) => await (await api.NewClient().GetAsync("/api/events")).Read<JsonElement>();

    private static bool Lists(JsonElement list, string title) => list.EnumerateArray().Any(e => e.GetProperty("title").GetString() == title);

    // A real PNG signature followed by filler: enough for the content check, which looks at the first bytes.
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4, 5, 6, 7, 8];

    private static Task<HttpResponseMessage> UploadPosterAsync(HttpClient client, Guid id, byte[] bytes, string fileName = "poster.png")
    {
        var form = new MultipartFormDataContent { { new ByteArrayContent(bytes), "File", fileName } };
        return client.PostAsync($"/api/events/{id}/poster", form);
    }

    private async Task<(HttpClient Admin, Guid Id)> CreateAsync(string title, string? date = null, bool published = true)
    {
        var admin = await Flows.AdminAsync(api);
        var response = await admin.PostAsJsonAsync("/api/events", Event(title, date, published));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (admin, (await response.Read<JsonElement>()).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task The_public_list_shows_published_upcoming_events_soonest_first_and_nothing_else()
    {
        var admin = await Flows.AdminAsync(api);
        var later = Unique("Later expo");
        var sooner = Unique("Sooner expo");
        var draft = Unique("Draft expo");
        var past = Unique("Past expo");
        await admin.PostAsJsonAsync("/api/events", Event(later, InDays(60)));
        await admin.PostAsJsonAsync("/api/events", Event(sooner, InDays(20)));
        await admin.PostAsJsonAsync("/api/events", Event(draft, InDays(25), published: false));
        await admin.PostAsJsonAsync("/api/events", Event(past, InDays(-10)));

        var list = await PublicListAsync(api);

        Lists(list, later).Should().BeTrue();
        Lists(list, sooner).Should().BeTrue();
        Lists(list, draft).Should().BeFalse("a draft is only for staff");
        Lists(list, past).Should().BeFalse("an event that has finished is not advertised");
        var titles = list.EnumerateArray().Select(e => e.GetProperty("title").GetString()).ToList();
        titles.IndexOf(sooner).Should().BeLessThan(titles.IndexOf(later));
    }

    [Fact]
    public async Task The_public_list_needs_no_sign_in_and_shows_nothing_about_who_edited_it()
    {
        var title = Unique("Public expo");
        await CreateAsync(title);

        var response = await api.NewClient().GetAsync("/api/events");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var item = (await response.Read<JsonElement>()).EnumerateArray().Single(e => e.GetProperty("title").GetString() == title);
        item.GetProperty("venue").GetString().Should().Be("St John's College");
        item.GetProperty("date").GetString().Should().Be(InDays(30));
        item.GetProperty("startTime").GetString().Should().StartWith("09:00");
        item.TryGetProperty("updatedBy", out _).Should().BeFalse();
        item.TryGetProperty("isPublished", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Staff_see_drafts_and_past_events_and_can_publish_and_unpublish()
    {
        var title = Unique("Toggle expo");
        var (admin, id) = await CreateAsync(title, published: false);

        var all = await (await admin.GetAsync("/api/events/all")).Read<JsonElement>();
        all.EnumerateArray().Single(e => e.GetProperty("id").GetGuid() == id).GetProperty("isPublished").GetBoolean().Should().BeFalse();
        Lists(await PublicListAsync(api), title).Should().BeFalse();

        (await admin.PutAsJsonAsync($"/api/events/{id}", Event(title, published: true))).StatusCode.Should().Be(HttpStatusCode.OK);
        Lists(await PublicListAsync(api), title).Should().BeTrue();

        (await admin.PutAsJsonAsync($"/api/events/{id}", Event(title, published: false))).StatusCode.Should().Be(HttpStatusCode.OK);
        Lists(await PublicListAsync(api), title).Should().BeFalse();
    }

    [Fact]
    public async Task Editing_an_event_changes_what_the_public_sees()
    {
        var title = Unique("Edit expo");
        var (admin, id) = await CreateAsync(title);

        (await admin.PutAsJsonAsync($"/api/events/{id}", Event(title, venue: "Meikles Hotel", registrationUrl: "https://example.test/register"))).StatusCode.Should().Be(HttpStatusCode.OK);

        var item = (await PublicListAsync(api)).EnumerateArray().Single(e => e.GetProperty("id").GetGuid() == id);
        item.GetProperty("venue").GetString().Should().Be("Meikles Hotel");
        item.GetProperty("registrationUrl").GetString().Should().Be("https://example.test/register");
    }

    [Fact]
    public async Task Only_staff_can_add_change_or_delete_events()
    {
        var anon = api.NewClient();
        (await anon.PostAsJsonAsync("/api/events", Event(Unique("Nope")))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anon.GetAsync("/api/events/all")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var (_, id) = await CreateAsync(Unique("Guarded expo"));
        (await anon.PutAsJsonAsync($"/api/events/{id}", Event(Unique("Hijack")))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anon.DeleteAsync($"/api/events/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await UploadPosterAsync(anon, id, Png)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task An_event_needs_a_title_a_venue_sensible_times_and_a_web_address_for_registration()
    {
        var admin = await Flows.AdminAsync(api);
        (await admin.PostAsJsonAsync("/api/events", Event(""))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync("/api/events", Event(Unique("No venue"), venue: " "))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync("/api/events", Event(Unique("Backwards"), start: "15:00", end: "09:00"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync("/api/events", Event(Unique("End only"), start: null, end: "15:00"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        // A link that isn't http(s) could run script on the website, so it is refused.
        (await admin.PostAsJsonAsync("/api/events", Event(Unique("Script link"), registrationUrl: "javascript:alert(1)"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync("/api/events", Event(Unique("Not a link"), registrationUrl: "register here"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        // Times are optional.
        (await admin.PostAsJsonAsync("/api/events", Event(Unique("All day"), start: null, end: null))).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_poster_can_be_added_replaced_and_removed_and_a_published_events_poster_is_public()
    {
        var (admin, id) = await CreateAsync(Unique("Poster expo"));

        var uploaded = await UploadPosterAsync(admin, id, Png);
        uploaded.StatusCode.Should().Be(HttpStatusCode.OK);
        var posterUrl = (await uploaded.Read<JsonElement>()).GetProperty("posterUrl").GetString()!;
        posterUrl.Should().StartWith($"/api/events/{id}/poster?v=");

        var fetched = await api.NewClient().GetAsync(posterUrl);
        fetched.StatusCode.Should().Be(HttpStatusCode.OK);
        fetched.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await fetched.Content.ReadAsByteArrayAsync()).Should().Equal(Png);

        // A new image gives a new address, so caches never show the old one.
        var replaced = await (await UploadPosterAsync(admin, id, [.. Png, 9, 9])).Read<JsonElement>();
        replaced.GetProperty("posterUrl").GetString().Should().NotBe(posterUrl);

        var removed = await (await admin.DeleteAsync($"/api/events/{id}/poster")).Read<JsonElement>();
        removed.GetProperty("posterUrl").ValueKind.Should().Be(JsonValueKind.Null);
        (await api.NewClient().GetAsync($"/api/events/{id}/poster")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_drafts_poster_is_only_given_to_staff()
    {
        var (admin, id) = await CreateAsync(Unique("Secret expo"), published: false);
        await UploadPosterAsync(admin, id, Png);

        (await api.NewClient().GetAsync($"/api/events/{id}/poster")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.GetAsync($"/api/events/{id}/poster")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_poster_is_checked_by_what_it_contains_and_by_size()
    {
        var (admin, id) = await CreateAsync(Unique("Fake poster expo"));

        // Named .png, but it is text.
        (await UploadPosterAsync(admin, id, "<script>alert(1)</script>"u8.ToArray())).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        // A real image signature, but the wrong kind of file.
        (await UploadPosterAsync(admin, id, Png, "poster.pdf")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await UploadPosterAsync(admin, id, [])).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var tooBig = new byte[4 * 1024 * 1024 + 1];
        Png.CopyTo(tooBig, 0);
        (await UploadPosterAsync(admin, id, tooBig)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        // WebP is accepted.
        byte[] webp = [.. "RIFF"u8.ToArray(), 4, 0, 0, 0, .. "WEBP"u8.ToArray(), 1, 2, 3, 4];
        (await UploadPosterAsync(admin, id, webp, "poster.webp")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Deleting_an_event_removes_it_and_its_poster()
    {
        var title = Unique("Delete expo");
        var (admin, id) = await CreateAsync(title);
        await UploadPosterAsync(admin, id, Png);

        (await admin.DeleteAsync($"/api/events/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        Lists(await PublicListAsync(api), title).Should().BeFalse();
        (await admin.GetAsync($"/api/events/{id}/poster")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.DeleteAsync($"/api/events/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
