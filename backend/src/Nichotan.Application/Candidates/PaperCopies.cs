using FluentValidation;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Nichotan.Application.Common;
using Nichotan.Domain.Audit;
using Nichotan.Domain.Candidates;
using Nichotan.Domain.Common;
using Nichotan.Domain.Identity;

namespace Nichotan.Application.Candidates;

// The log of paper copies destroyed (BR-12.7). Staff record each destruction on the student's record; entries are never changed or
// deleted. Administrators read the whole register as evidence for the data protection compliance pack.

public record PaperCopyDestructionResult(
    Guid Id,
    Guid CandidateId,
    string CandidateName,
    DateOnly DestroyedOn,
    PaperDestructionReason Reason,
    PaperDestructionMethod Method,
    string Description,
    string? DestroyedBy,
    DateTime RecordedAtUtc);

internal static class PaperCopyResults
{
    public static PaperCopyDestructionResult Of(PaperCopyDestruction d, string candidateName) =>
        new(d.Id, d.CandidateId, candidateName, d.DestroyedOn, d.Reason, d.Method, d.Description, d.DestroyedByEmail, d.CreatedAtUtc);
}

public record RecordPaperCopyDestructionCommand(Guid CandidateId, DateOnly DestroyedOn, PaperDestructionReason Reason, PaperDestructionMethod Method, string Description)
    : ICommand<PaperCopyDestructionResult>;

public class RecordPaperCopyDestructionValidator : AbstractValidator<RecordPaperCopyDestructionCommand>
{
    public RecordPaperCopyDestructionValidator()
    {
        RuleFor(x => x.DestroyedOn).NotEmpty().WithMessage("Enter the day the copies were destroyed.");
        RuleFor(x => x.Reason).IsInEnum();
        RuleFor(x => x.Method).IsInEnum();
        RuleFor(x => x.Description).NotEmpty().WithMessage("Say what was destroyed.").MaximumLength(PaperCopyDestruction.MaxDescriptionLength);
    }
}

public class RecordPaperCopyDestructionHandler(IAppDbContext db, ICurrentUser current, IAuditLog audit, IClock clock)
    : ICommandHandler<RecordPaperCopyDestructionCommand, PaperCopyDestructionResult>
{
    public async ValueTask<PaperCopyDestructionResult> Handle(RecordPaperCopyDestructionCommand command, CancellationToken cancellationToken)
    {
        var userId = current.RequireAny(Guard.CaseWorkers);
        var candidate = await db.CandidateProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.Id == command.CandidateId, cancellationToken)
            ?? throw new NotFoundException("Student not found.");
        var entry = new PaperCopyDestruction(candidate.Id, command.DestroyedOn, command.Reason, command.Method, command.Description, userId, current.Email, DateOnly.FromDateTime(clock.UtcNow));
        db.PaperCopyDestructions.Add(entry);
        // The description is left out of the audit entry: staff type it, so it could hold personal details.
        audit.Add(AuditAction.PaperCopiesDestroyed, entityType: nameof(CandidateProfile), entityId: candidate.Id.ToString(),
            details: new { destructionId = entry.Id, destroyedOn = entry.DestroyedOn.ToString("yyyy-MM-dd"), reason = entry.Reason.ToString(), method = entry.Method.ToString() });
        await db.SaveChangesAsync(cancellationToken);
        return PaperCopyResults.Of(entry, $"{candidate.FirstName} {candidate.LastName}");
    }
}

/// <summary>One student's destructions, newest first.</summary>
public record ListCandidatePaperCopyDestructionsQuery(Guid CandidateId) : IQuery<IReadOnlyList<PaperCopyDestructionResult>>;

public class ListCandidatePaperCopyDestructionsHandler(IAppDbContext db, ICurrentUser current)
    : IQueryHandler<ListCandidatePaperCopyDestructionsQuery, IReadOnlyList<PaperCopyDestructionResult>>
{
    public async ValueTask<IReadOnlyList<PaperCopyDestructionResult>> Handle(ListCandidatePaperCopyDestructionsQuery query, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.CaseWorkers);
        var candidate = await db.CandidateProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.Id == query.CandidateId, cancellationToken)
            ?? throw new NotFoundException("Student not found.");
        var entries = await db.PaperCopyDestructions.AsNoTracking().Where(d => d.CandidateId == candidate.Id)
            .OrderByDescending(d => d.DestroyedOn).ThenByDescending(d => d.CreatedAtUtc).ToListAsync(cancellationToken);
        return entries.Select(d => PaperCopyResults.Of(d, $"{candidate.FirstName} {candidate.LastName}")).ToList();
    }
}

/// <summary>The whole register, newest destruction first. Administrators only. <c>From</c> and <c>To</c> filter on the day destroyed, inclusive.</summary>
public record ListPaperCopyDestructionsQuery(DateOnly? From, DateOnly? To, int Page = 1, int PageSize = 50) : IQuery<PagedResult<PaperCopyDestructionResult>>;

public class ListPaperCopyDestructionsValidator : AbstractValidator<ListPaperCopyDestructionsQuery>
{
    public ListPaperCopyDestructionsValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
        RuleFor(x => x).Must(x => x.From is null || x.To is null || x.From <= x.To).WithMessage("The start date must be on or before the end date.");
    }
}

public class ListPaperCopyDestructionsHandler(IAppDbContext db, ICurrentUser current)
    : IQueryHandler<ListPaperCopyDestructionsQuery, PagedResult<PaperCopyDestructionResult>>
{
    public async ValueTask<PagedResult<PaperCopyDestructionResult>> Handle(ListPaperCopyDestructionsQuery query, CancellationToken cancellationToken)
    {
        current.RequireAny(Roles.Administrator);
        var rows = from d in db.PaperCopyDestructions.AsNoTracking()
                   join c in db.CandidateProfiles.AsNoTracking() on d.CandidateId equals c.Id
                   select new { Entry = d, Name = c.FirstName + " " + c.LastName };
        if (query.From is { } from) rows = rows.Where(r => r.Entry.DestroyedOn >= from);
        if (query.To is { } to) rows = rows.Where(r => r.Entry.DestroyedOn <= to);

        var total = await rows.CountAsync(cancellationToken);
        var page = await rows.OrderByDescending(r => r.Entry.DestroyedOn).ThenByDescending(r => r.Entry.CreatedAtUtc).ThenBy(r => r.Entry.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<PaperCopyDestructionResult>(page.Select(r => PaperCopyResults.Of(r.Entry, r.Name)).ToList(), query.Page, query.PageSize, total);
    }
}
