using FluentValidation;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Nichotan.Application.Candidates;
using Nichotan.Application.Common;
using Nichotan.Domain.Audit;
using Nichotan.Domain.Common;
using Nichotan.Domain.Tracker;

namespace Nichotan.Application.Tracker;

public record TrackerEntryResult(Guid Id, TrackerKind Kind, string FullName, string? PhoneNumber, DateOnly? DateSubmitted, string Status, string? UpdatedBy, DateTime? UpdatedAtUtc, DateTime CreatedAtUtc)
{
    public static TrackerEntryResult From(TrackerEntry e) => new(e.Id, e.Kind, e.FullName, e.PhoneNumber, e.DateSubmitted, e.Status, e.UpdatedByEmail ?? e.CreatedByEmail, e.UpdatedAtUtc ?? e.CreatedAtUtc, e.CreatedAtUtc);
}

/// <summary>One page of the entries of one kind, newest first. The search matches the name, phone number or status, ignoring case.</summary>
public record ListTrackerEntriesQuery(TrackerKind Kind, string? Search, int Page = 1, int PageSize = 25) : IQuery<PagedResult<TrackerEntryResult>>;

public class ListTrackerEntriesValidator : AbstractValidator<ListTrackerEntriesQuery>
{
    public ListTrackerEntriesValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(100);
    }
}

public class ListTrackerEntriesHandler(IAppDbContext db, ICurrentUser current) : IQueryHandler<ListTrackerEntriesQuery, PagedResult<TrackerEntryResult>>
{
    public async ValueTask<PagedResult<TrackerEntryResult>> Handle(ListTrackerEntriesQuery query, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.CaseWorkers);
        var rows = db.TrackerEntries.AsNoTracking().Where(e => e.Kind == query.Kind);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            var digits = new string(term.Where(char.IsDigit).ToArray());
            rows = rows.Where(e => e.FullName.ToLower().Contains(term)
                || e.Status.ToLower().Contains(term)
                || (e.PhoneNumber != null && (e.PhoneNumber.Contains(term) || (digits.Length >= 3 && e.PhoneNumber.Replace(" ", "").Contains(digits)))));
        }

        var total = await rows.CountAsync(cancellationToken);
        var page = await rows.OrderByDescending(e => e.CreatedAtUtc).ThenBy(e => e.Id).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<TrackerEntryResult>(page.Select(TrackerEntryResult.From).ToList(), query.Page, query.PageSize, total);
    }
}

/// <summary>How many lines of one kind have reached their milestone (admissions: done; visas: submitted) and how many have not.</summary>
public record TrackerSummaryResult(TrackerKind Kind, string Milestone, int Total, int Reached, int NotReached);

public record GetTrackerSummaryQuery(TrackerKind Kind) : IQuery<TrackerSummaryResult>;

public class GetTrackerSummaryHandler(IAppDbContext db, ICurrentUser current) : IQueryHandler<GetTrackerSummaryQuery, TrackerSummaryResult>
{
    public async ValueTask<TrackerSummaryResult> Handle(GetTrackerSummaryQuery query, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.CaseWorkers);
        // The rule reads free text, so it runs here rather than in SQL. The tracker is a short hand-kept list.
        var statuses = await db.TrackerEntries.AsNoTracking().Where(e => e.Kind == query.Kind).Select(e => e.Status).ToListAsync(cancellationToken);
        var reached = statuses.Count(s => TrackerRules.ReachedMilestone(query.Kind, s));
        return new TrackerSummaryResult(query.Kind, TrackerRules.MilestoneWord(query.Kind), statuses.Count, reached, statuses.Count - reached);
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
