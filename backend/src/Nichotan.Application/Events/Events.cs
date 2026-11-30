using FluentValidation;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Nichotan.Application.Common;
using Nichotan.Domain.Audit;
using Nichotan.Domain.Common;
using Nichotan.Domain.Events;

namespace Nichotan.Application.Events;

/// <summary>An event as staff see it, drafts included.</summary>
public record EventResult(
    Guid Id,
    string Title,
    string? Summary,
    string? Description,
    DateOnly Date,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    string Venue,
    string? Location,
    string? RegistrationUrl,
    bool IsPublished,
    string? PosterUrl,
    string? UpdatedBy,
    DateTime? UpdatedAtUtc,
    DateTime CreatedAtUtc)
{
    public static EventResult From(PublicEvent e) =>
        new(e.Id, e.Title, e.Summary, e.Description, e.Date, e.StartTime, e.EndTime, e.Venue, e.Location, e.RegistrationUrl, e.IsPublished, EventRules.PosterUrl(e), e.UpdatedByEmail, e.UpdatedAtUtc, e.CreatedAtUtc);
}

/// <summary>An event as the public website sees it: only what is meant to be shown, never who edited it or when.</summary>
public record PublicEventResult(
    Guid Id,
    string Title,
    string? Summary,
    string? Description,
    DateOnly Date,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    string Venue,
    string? Location,
    string? RegistrationUrl,
    string? PosterUrl)
{
    public static PublicEventResult From(PublicEvent e) =>
        new(e.Id, e.Title, e.Summary, e.Description, e.Date, e.StartTime, e.EndTime, e.Venue, e.Location, e.RegistrationUrl, EventRules.PosterUrl(e));
}

public static class EventRules
{
    /// <summary>
    /// Nicho Tan runs its events in Harare (UTC+2). An event stays on the website until its day is over there.
    /// </summary>
    public const int VenueUtcOffsetHours = 2;

    public static DateOnly TodayAtVenue(DateTime utcNow) => DateOnly.FromDateTime(utcNow.AddHours(VenueUtcOffsetHours));

    /// <summary>A relative address for the poster; the version changes with the image so caches never serve an old one.</summary>
    public static string? PosterUrl(PublicEvent e) =>
        e.PosterKey is null ? null : $"/api/events/{e.Id}/poster?v={e.PosterChangedAtUtc?.Ticks ?? 0}";
}

// ─────────────────────────── Public ───────────────────────────

/// <summary>Published events that have not finished yet, soonest first. Open to anyone.</summary>
public record GetPublicEventsQuery : IQuery<IReadOnlyList<PublicEventResult>>;

public class GetPublicEventsHandler(IAppDbContext db, IClock clock) : IQueryHandler<GetPublicEventsQuery, IReadOnlyList<PublicEventResult>>
{
    public async ValueTask<IReadOnlyList<PublicEventResult>> Handle(GetPublicEventsQuery query, CancellationToken cancellationToken)
    {
        var today = EventRules.TodayAtVenue(clock.UtcNow);
        var events = await db.PublicEvents.AsNoTracking()
            .Where(e => e.IsPublished && e.Date >= today)
            .OrderBy(e => e.Date).ThenBy(e => e.StartTime)
            .Take(50)
            .ToListAsync(cancellationToken);
        return events.Select(PublicEventResult.From).ToList();
    }
}

public record EventPoster(Stream Content, string ContentType, DateTime ChangedAtUtc);

/// <summary>
/// The poster image. Anyone can fetch one for a published event; a draft's poster is only given to signed-in staff,
/// so an unpublished event is not leaked by its image.
/// </summary>
public record GetEventPosterQuery(Guid Id) : IQuery<EventPoster>;

public class GetEventPosterHandler(IAppDbContext db, IObjectStorage storage, ICurrentUser current) : IQueryHandler<GetEventPosterQuery, EventPoster>
{
    public async ValueTask<EventPoster> Handle(GetEventPosterQuery query, CancellationToken cancellationToken)
    {
        var e = await db.PublicEvents.AsNoTracking().FirstOrDefaultAsync(x => x.Id == query.Id, cancellationToken) ?? throw new NotFoundException("Poster not found.");
        var isStaff = current.UserId is not null && Guard.CaseWorkers.Any(current.IsInRole);
        if (e.PosterKey is null || e.PosterContentType is null || (!e.IsPublished && !isStaff)) throw new NotFoundException("Poster not found.");
        return new EventPoster(await storage.GetAsync(e.PosterKey, cancellationToken), e.PosterContentType, e.PosterChangedAtUtc ?? e.CreatedAtUtc);
    }
}

// ─────────────────────────── Staff ───────────────────────────

public record ListEventsQuery : IQuery<IReadOnlyList<EventResult>>;

public class ListEventsHandler(IAppDbContext db, ICurrentUser current) : IQueryHandler<ListEventsQuery, IReadOnlyList<EventResult>>
{
    public async ValueTask<IReadOnlyList<EventResult>> Handle(ListEventsQuery query, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.CaseWorkers);
        var events = await db.PublicEvents.AsNoTracking().OrderByDescending(e => e.Date).ThenByDescending(e => e.StartTime).ToListAsync(cancellationToken);
        return events.Select(EventResult.From).ToList();
    }
}

/// <summary>Creates an event (no <c>Id</c>) or changes one. Publishing and unpublishing are part of the same save.</summary>
public record SaveEventCommand(
    Guid? Id,
    string Title,
    string? Summary,
    string? Description,
    DateOnly Date,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    string Venue,
    string? Location,
    string? RegistrationUrl,
    bool IsPublished) : ICommand<EventResult>;

public class SaveEventValidator : AbstractValidator<SaveEventCommand>
{
    public SaveEventValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Summary).MaximumLength(300);
        RuleFor(x => x.Description).MaximumLength(4000);
        RuleFor(x => x.Venue).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Location).MaximumLength(150);
        RuleFor(x => x.RegistrationUrl).MaximumLength(500);
    }
}

public class SaveEventHandler(IAppDbContext db, ICurrentUser current, IAuditLog audit, IClock clock) : ICommandHandler<SaveEventCommand, EventResult>
{
    public async ValueTask<EventResult> Handle(SaveEventCommand command, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.AdmissionsStaff);
        PublicEvent e;
        if (command.Id is { } id)
        {
            e = await db.PublicEvents.FirstOrDefaultAsync(x => x.Id == id, cancellationToken) ?? throw new NotFoundException("Event not found.");
            var wasPublished = e.IsPublished;
            e.Apply(command.Title, command.Summary, command.Description, command.Date, command.StartTime, command.EndTime, command.Venue, command.Location, command.RegistrationUrl, command.IsPublished);
            e.Touch(current.Email, clock.UtcNow);
            audit.Add(AuditAction.EventUpdated, entityType: nameof(PublicEvent), entityId: e.Id.ToString(), details: new { title = e.Title, wasPublished, isPublished = e.IsPublished });
        }
        else
        {
            e = new PublicEvent(command.Title, command.Summary, command.Description, command.Date, command.StartTime, command.EndTime, command.Venue, command.Location, command.RegistrationUrl, command.IsPublished);
            e.Touch(current.Email, clock.UtcNow);
            db.PublicEvents.Add(e);
            audit.Add(AuditAction.EventCreated, entityType: nameof(PublicEvent), entityId: e.Id.ToString(), details: new { title = e.Title, isPublished = e.IsPublished });
        }

        await db.SaveChangesAsync(cancellationToken);
        return EventResult.From(e);
    }
}

public record DeleteEventCommand(Guid Id) : ICommand;

/// <summary>Removes an event and its poster for good. To take an event off the website but keep it, unpublish it instead.</summary>
public class DeleteEventHandler(IAppDbContext db, IObjectStorage storage, ICurrentUser current, IAuditLog audit) : ICommandHandler<DeleteEventCommand>
{
    public async ValueTask<Unit> Handle(DeleteEventCommand command, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.AdmissionsStaff);
        var e = await db.PublicEvents.FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken) ?? throw new NotFoundException("Event not found.");
        var posterKey = e.PosterKey;
        db.PublicEvents.Remove(e);
        audit.Add(AuditAction.EventDeleted, entityType: nameof(PublicEvent), entityId: e.Id.ToString(), details: new { title = e.Title });
        await db.SaveChangesAsync(cancellationToken);
        if (posterKey is not null) await storage.DeleteAsync(posterKey, cancellationToken);
        return Unit.Value;
    }
}

/// <summary>Posters are checked by what they contain, not by the name or type the browser claims.</summary>
public static class PosterRules
{
    public const long MaxBytes = 4 * 1024 * 1024;

    public static string Check(string fileName, ReadOnlySpan<byte> content)
    {
        if (content.Length == 0) throw new DomainException("The image is empty.");
        if (content.Length > MaxBytes) throw new DomainException("The image is too large. The limit is 4 MB.");
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if ((extension is ".jpg" or ".jpeg") && content.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF })) return "image/jpeg";
        if (extension == ".png" && content.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return "image/png";
        if (extension == ".webp" && content.Length > 12 && content[..4].SequenceEqual("RIFF"u8) && content.Slice(8, 4).SequenceEqual("WEBP"u8)) return "image/webp";
        throw new DomainException("Upload a JPG, PNG or WebP image.");
    }
}

public record UploadEventPosterCommand(Guid Id, string FileName, Stream Content) : ICommand<EventResult>;

public class UploadEventPosterHandler(IAppDbContext db, IObjectStorage storage, ICurrentUser current, IAuditLog audit, IClock clock) : ICommandHandler<UploadEventPosterCommand, EventResult>
{
    public async ValueTask<EventResult> Handle(UploadEventPosterCommand command, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.AdmissionsStaff);
        var e = await db.PublicEvents.FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken) ?? throw new NotFoundException("Event not found.");

        // Read at most one byte past the limit, so an oversized upload is refused without being held in memory in full.
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await command.Content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > PosterRules.MaxBytes) break;
        }

        var contentType = PosterRules.Check(command.FileName, buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
        var oldKey = e.PosterKey;
        var key = $"events/{e.Id}/poster-{Guid.NewGuid():N}";
        buffer.Position = 0;
        await storage.PutAsync(key, buffer, contentType, cancellationToken);

        e.SetPoster(key, contentType, clock.UtcNow);
        e.Touch(current.Email, clock.UtcNow);
        audit.Add(AuditAction.EventUpdated, entityType: nameof(PublicEvent), entityId: e.Id.ToString(), details: new { title = e.Title, poster = "uploaded" });
        await db.SaveChangesAsync(cancellationToken);
        if (oldKey is not null) await storage.DeleteAsync(oldKey, cancellationToken);
        return EventResult.From(e);
    }
}

public record RemoveEventPosterCommand(Guid Id) : ICommand<EventResult>;

public class RemoveEventPosterHandler(IAppDbContext db, IObjectStorage storage, ICurrentUser current, IAuditLog audit, IClock clock) : ICommandHandler<RemoveEventPosterCommand, EventResult>
{
    public async ValueTask<EventResult> Handle(RemoveEventPosterCommand command, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.AdmissionsStaff);
        var e = await db.PublicEvents.FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken) ?? throw new NotFoundException("Event not found.");
        var oldKey = e.PosterKey;
        e.ClearPoster(clock.UtcNow);
        e.Touch(current.Email, clock.UtcNow);
        audit.Add(AuditAction.EventUpdated, entityType: nameof(PublicEvent), entityId: e.Id.ToString(), details: new { title = e.Title, poster = "removed" });
        await db.SaveChangesAsync(cancellationToken);
        if (oldKey is not null) await storage.DeleteAsync(oldKey, cancellationToken);
        return EventResult.From(e);
    }
}
