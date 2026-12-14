using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nichotan.Api.Security;
using Nichotan.Application.Candidates;
using Nichotan.Domain.Candidates;

namespace Nichotan.Api.Controllers;

public record RecordPaperCopyDestructionRequest(DateOnly DestroyedOn, PaperDestructionReason Reason, PaperDestructionMethod Method, string Description);

/// <summary>
/// The log of paper copies destroyed (BR-12.7). Staff record and read a student's entries on their record; administrators read the
/// whole register. Entries are never changed or deleted, so there is no PUT or DELETE.
/// </summary>
[ApiController]
public class PaperCopiesController(ISender sender) : ControllerBase
{
    [Authorize(Policy = Policies.CaseWorker)]
    [HttpGet("api/candidates/{candidateId:guid}/paper-copies")]
    public async Task<IReadOnlyList<PaperCopyDestructionResult>> ForCandidate(Guid candidateId, CancellationToken cancellationToken) =>
        await sender.Send(new ListCandidatePaperCopyDestructionsQuery(candidateId), cancellationToken);

    [Authorize(Policy = Policies.CaseWorker)]
    [HttpPost("api/candidates/{candidateId:guid}/paper-copies")]
    public async Task<PaperCopyDestructionResult> Record(Guid candidateId, RecordPaperCopyDestructionRequest request, CancellationToken cancellationToken) =>
        await sender.Send(new RecordPaperCopyDestructionCommand(candidateId, request.DestroyedOn, request.Reason, request.Method, request.Description), cancellationToken);

    [Authorize(Policy = Policies.Administrator)]
    [HttpGet("api/paper-copies")]
    public async Task<PagedResult<PaperCopyDestructionResult>> Register([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default) =>
        await sender.Send(new ListPaperCopyDestructionsQuery(from, to, page, pageSize), cancellationToken);
}
