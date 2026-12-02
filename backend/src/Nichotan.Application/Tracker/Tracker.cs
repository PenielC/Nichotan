using FluentValidation;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Nichotan.Application.Common;
using Nichotan.Domain.Audit;
using Nichotan.Domain.Common;
using Nichotan.Domain.Tracker;

namespace Nichotan.Application.Tracker;

public record TrackerEntryResult(Guid Id, TrackerKind Kind, string FullName, string? PhoneNumber, DateOnly? DateSubmitted, string Status, string? UpdatedBy, DateTime? UpdatedAtUtc, DateTime CreatedAtUtc)
{
    public static TrackerEntryResult From(TrackerEntry e) => new(e.Id, e.Kind, e.FullName, e.PhoneNumber, e.DateSubmitted, e.Status, e.UpdatedByEmail ?? e.CreatedByEmail, e.UpdatedAtUtc ?? e.CreatedAtUtc, e.CreatedAtUtc);
}

/// <summary>Every tracked entry of one kind, newest first.</summary>
public record ListTrackerEntriesQuery(TrackerKind Kind) : IQuery<IReadOnlyList<TrackerEntryResult>>;

public class ListTrackerEntriesHandler(IAppDbContext db, ICurrentUser current) : IQueryHandler<ListTrackerEntriesQuery, IReadOnlyList<TrackerEntryResult>>
{
    public async ValueTask<IReadOnlyList<TrackerEntryResult>> Handle(ListTrackerEntriesQuery query, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.CaseWorkers);
        var rows = await db.TrackerEntries.AsNoTracking().Where(e => e.Kind == query.Kind).OrderByDescending(e => e.CreatedAtUtc).ToListAsync(cancellationToken);
        return rows.Select(TrackerEntryResult.From).ToList();
    }
}

/// <summary>Adds a line (no <c>Id</c>) or changes one's name or status. The kind of an existing line cannot change.</summary>
public record SaveTrackerEntryCommand(Guid? Id, TrackerKind Kind, string FullName, string? PhoneNumber, DateOnly? DateSubmitted, string Status) : ICommand<TrackerEntryResult>;

public class SaveTrackerEntryValidator : AbstractValidator<SaveTrackerEntryCommand>
{
    public SaveTrackerEntryValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.PhoneNumber).MaximumLength(40);
        RuleFor(x => x.Status).NotEmpty().MaximumLength(100);
    }
}

public class SaveTrackerEntryHandler(IAppDbContext db, ICurrentUser current, IAuditLog audit, IClock clock) : ICommandHandler<SaveTrackerEntryCommand, TrackerEntryResult>
{
    public async ValueTask<TrackerEntryResult> Handle(SaveTrackerEntryCommand command, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.CaseWorkers);
        TrackerEntry entry;
        if (command.Id is { } id)
        {
            entry = await db.TrackerEntries.FirstOrDefaultAsync(x => x.Id == id, cancellationToken) ?? throw new NotFoundException("That entry no longer exists.");
            var before = entry.Status;
            entry.Apply(command.FullName, command.PhoneNumber, command.DateSubmitted, command.Status);
            entry.Touch(current.Email, clock.UtcNow);
            audit.Add(AuditAction.TrackerEntryUpdated, entityType: nameof(TrackerEntry), entityId: entry.Id.ToString(), details: new { kind = entry.Kind.ToString(), from = before, to = entry.Status });
        }
        else
        {
            entry = new TrackerEntry(command.Kind, command.FullName, command.PhoneNumber, command.DateSubmitted, command.Status, current.Email);
            db.TrackerEntries.Add(entry);
            audit.Add(AuditAction.TrackerEntryCreated, entityType: nameof(TrackerEntry), entityId: entry.Id.ToString(), details: new { kind = entry.Kind.ToString(), status = entry.Status });
        }

        await db.SaveChangesAsync(cancellationToken);
        return TrackerEntryResult.From(entry);
    }
}

public record DeleteTrackerEntryCommand(Guid Id) : ICommand;

public class DeleteTrackerEntryHandler(IAppDbContext db, ICurrentUser current, IAuditLog audit) : ICommandHandler<DeleteTrackerEntryCommand>
{
    public async ValueTask<Unit> Handle(DeleteTrackerEntryCommand command, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.CaseWorkers);
        var entry = await db.TrackerEntries.FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken) ?? throw new NotFoundException("That entry no longer exists.");
        db.TrackerEntries.Remove(entry);
        audit.Add(AuditAction.TrackerEntryDeleted, entityType: nameof(TrackerEntry), entityId: entry.Id.ToString(), details: new { kind = entry.Kind.ToString(), status = entry.Status });
        await db.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
