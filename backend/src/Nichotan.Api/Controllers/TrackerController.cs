using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nichotan.Api.Security;
using Nichotan.Application.Candidates;
using Nichotan.Application.Tracker;
using Nichotan.Domain.Tracker;

namespace Nichotan.Api.Controllers;

public record SaveTrackerEntryRequest(TrackerKind Kind, string FullName, string? PhoneNumber, DateOnly? DateSubmitted, string Status);

/// <summary>The manual tracker of visa and admission applications. Staff only; administrators and counsellors can add, change and remove lines.</summary>
[ApiController]
[Authorize(Policy = Policies.CaseWorker)]
[Route("api/tracker")]
public class TrackerController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<PagedResult<TrackerEntryResult>> List([FromQuery] TrackerKind kind, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default) =>
        await sender.Send(new ListTrackerEntriesQuery(kind, search, page, pageSize), cancellationToken);

    /// <summary>Counts for the chart: admissions done against not done, visas submitted against not submitted.</summary>
    [HttpGet("summary")]
    public async Task<TrackerSummaryResult> Summary([FromQuery] TrackerKind kind, CancellationToken cancellationToken) =>
        await sender.Send(new GetTrackerSummaryQuery(kind), cancellationToken);

    [HttpPost]
    public async Task<TrackerEntryResult> Create(SaveTrackerEntryRequest r, CancellationToken cancellationToken) =>
        await sender.Send(new SaveTrackerEntryCommand(null, r.Kind, r.FullName, r.PhoneNumber, r.DateSubmitted, r.Status), cancellationToken);

    [HttpPut("{id:guid}")]
    public async Task<TrackerEntryResult> Update(Guid id, SaveTrackerEntryRequest r, CancellationToken cancellationToken) =>
        await sender.Send(new SaveTrackerEntryCommand(id, r.Kind, r.FullName, r.PhoneNumber, r.DateSubmitted, r.Status), cancellationToken);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteTrackerEntryCommand(id), cancellationToken);
        return NoContent();
    }
}
