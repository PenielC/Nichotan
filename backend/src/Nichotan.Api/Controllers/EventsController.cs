using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nichotan.Api.Security;
using Nichotan.Application.Events;

namespace Nichotan.Api.Controllers;

/// <summary>Create or change an event. Dates are "yyyy-MM-dd" and times "HH:mm", as the venue's own clock shows them.</summary>
public record SaveEventRequest(
    string Title,
    string? Summary,
    string? Description,
    DateOnly Date,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    string Venue,
    string? Location,
    string? RegistrationUrl,
    bool IsPublished);

public class UploadPosterForm
{
    public IFormFile? File { get; set; }
}

/// <summary>
/// Events shown on the public website. Anyone can read published, upcoming events and their posters; only staff can add or change them.
/// </summary>
[ApiController]
[Route("api/events")]
public class EventsController(ISender sender) : ControllerBase
{
    private const long PosterRequestLimit = 5 * 1024 * 1024;

    /// <summary>Published events that have not finished, soonest first. For the website, so it is cached briefly.</summary>
    [AllowAnonymous]
    [HttpGet]
    public async Task<IReadOnlyList<PublicEventResult>> Upcoming(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "public, max-age=60";
        return await sender.Send(new GetPublicEventsQuery(), cancellationToken);
    }

    /// <summary>The poster image. Published events only, unless the caller is signed-in staff (so a draft can be previewed).</summary>
    [AllowAnonymous]
    [HttpGet("{id:guid}/poster")]
    public async Task<IActionResult> Poster(Guid id, CancellationToken cancellationToken)
    {
        var poster = await sender.Send(new GetEventPosterQuery(id), cancellationToken);
        // The address carries a version that changes with the image, so a long cache is safe.
        Response.Headers.CacheControl = "public, max-age=86400";
        return File(poster.Content, poster.ContentType);
    }

    /// <summary>Every event, drafts and past ones included.</summary>
    [Authorize(Policy = Policies.CaseWorker)]
    [HttpGet("all")]
    public async Task<IReadOnlyList<EventResult>> All(CancellationToken cancellationToken) => await sender.Send(new ListEventsQuery(), cancellationToken);

    [Authorize(Policy = Policies.AdmissionsStaff)]
    [HttpPost]
    public async Task<EventResult> Create(SaveEventRequest r, CancellationToken cancellationToken) =>
        await sender.Send(new SaveEventCommand(null, r.Title, r.Summary, r.Description, r.Date, r.StartTime, r.EndTime, r.Venue, r.Location, r.RegistrationUrl, r.IsPublished), cancellationToken);

    [Authorize(Policy = Policies.AdmissionsStaff)]
    [HttpPut("{id:guid}")]
    public async Task<EventResult> Update(Guid id, SaveEventRequest r, CancellationToken cancellationToken) =>
        await sender.Send(new SaveEventCommand(id, r.Title, r.Summary, r.Description, r.Date, r.StartTime, r.EndTime, r.Venue, r.Location, r.RegistrationUrl, r.IsPublished), cancellationToken);

    [Authorize(Policy = Policies.AdmissionsStaff)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteEventCommand(id), cancellationToken);
        return NoContent();
    }

    /// <summary>Sets or replaces the poster. JPG, PNG or WebP, up to 4 MB.</summary>
    [Authorize(Policy = Policies.AdmissionsStaff)]
    [HttpPost("{id:guid}/poster")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PosterRequestLimit)]
    public async Task<EventResult> UploadPoster(Guid id, [FromForm] UploadPosterForm form, CancellationToken cancellationToken)
    {
        if (form.File is null || form.File.Length == 0) throw new Nichotan.Domain.Common.DomainException("Choose an image to upload.");
        await using var content = form.File.OpenReadStream();
        return await sender.Send(new UploadEventPosterCommand(id, form.File.FileName, content), cancellationToken);
    }

    [Authorize(Policy = Policies.AdmissionsStaff)]
    [HttpDelete("{id:guid}/poster")]
    public async Task<EventResult> RemovePoster(Guid id, CancellationToken cancellationToken) => await sender.Send(new RemoveEventPosterCommand(id), cancellationToken);
}
