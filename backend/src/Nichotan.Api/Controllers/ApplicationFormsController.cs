using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nichotan.Api.Security;
using Nichotan.Application.Applications;
using Nichotan.Application.Candidates;
using Nichotan.Domain.Applications;

namespace Nichotan.Api.Controllers;

public record SubmitApplicationRequest(string SignerName, string? SignatureImage, bool AcceptDeclaration, string DeclarationVersion, bool AcceptDataConsent);
public record ReopenFormRequest(string Reason);
public record PaperFormRequest(ApplicationFormData Data, string SignerName, DateOnly SignedOn, Guid ScanDocumentId, bool SignatureConfirmed, string DeclarationVersion, bool ConsentConfirmed);

/// <summary>The signed-in candidate's own Nichotan application form. No endpoint here takes a candidate id.</summary>
[ApiController]
[Route("api/application-form")]
[Authorize(Policy = Policies.Candidate)]
public class MyApplicationFormController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ApplicationFormResult> Get(CancellationToken cancellationToken) => await sender.Send(new GetMyApplicationFormQuery(), cancellationToken);

    /// <summary>Saves the draft. Works only while the form is a draft or has been reopened.</summary>
    [HttpPut]
    public async Task<ApplicationFormResult> Save(ApplicationFormData data, CancellationToken cancellationToken) =>
        await sender.Send(new SaveMyApplicationDraftCommand(data), cancellationToken);

    /// <summary>Signs and submits the saved draft; the form is locked afterwards.</summary>
    [HttpPost("submit")]
    public async Task<ApplicationFormResult> Submit(SubmitApplicationRequest request, CancellationToken cancellationToken) =>
        await sender.Send(new SubmitMyApplicationCommand(request.SignerName, request.SignatureImage, request.AcceptDeclaration, request.DeclarationVersion, request.AcceptDataConsent), cancellationToken);

    [HttpGet("versions/{versionNumber:int}")]
    public async Task<FormVersionResult> Version(int versionNumber, CancellationToken cancellationToken) =>
        await sender.Send(new GetMyFormVersionQuery(versionNumber), cancellationToken);

    /// <summary>The signed form as a printable PDF.</summary>
    [HttpGet("versions/{versionNumber:int}/pdf")]
    public async Task<IActionResult> Pdf(int versionNumber, CancellationToken cancellationToken)
    {
        var pdf = await sender.Send(new GetMyFormPdfQuery(versionNumber), cancellationToken);
        return File(pdf.Content, "application/pdf", pdf.FileName);
    }
}

/// <summary>Staff access to candidates' forms.</summary>
[ApiController]
[Route("api/application-forms")]
[Authorize(Policy = Policies.CaseWorker)]
public class ApplicationFormsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<PagedResult<ApplicationFormSummary>> List([FromQuery] FormStatus? status, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default) =>
        await sender.Send(new ListApplicationFormsQuery(status, search, page, pageSize), cancellationToken);

    [HttpGet("{candidateId:guid}")]
    public async Task<ApplicationFormResult> Get(Guid candidateId, CancellationToken cancellationToken) => await sender.Send(new GetApplicationFormQuery(candidateId), cancellationToken);

    [HttpGet("{candidateId:guid}/versions/{versionNumber:int}")]
    public async Task<FormVersionResult> Version(Guid candidateId, int versionNumber, CancellationToken cancellationToken) =>
        await sender.Send(new GetApplicationFormVersionQuery(candidateId, versionNumber), cancellationToken);

    [HttpGet("{candidateId:guid}/versions/{versionNumber:int}/pdf")]
    public async Task<IActionResult> Pdf(Guid candidateId, int versionNumber, CancellationToken cancellationToken)
    {
        var pdf = await sender.Send(new GetApplicationFormPdfQuery(candidateId, versionNumber), cancellationToken);
        return File(pdf.Content, "application/pdf", pdf.FileName);
    }

    /// <summary>The form as staff start entering a paper copy: the student's saved answers, or an empty form if they haven't started.</summary>
    [HttpGet("{candidateId:guid}/for-entry")]
    public async Task<ApplicationFormResult> ForEntry(Guid candidateId, CancellationToken cancellationToken) =>
        await sender.Send(new GetApplicationFormForEntryQuery(candidateId), cancellationToken);

    /// <summary>Records a form the student signed on paper, with the scan as the signed original. The form is locked afterwards.</summary>
    [HttpPost("{candidateId:guid}/paper")]
    public async Task<ApplicationFormResult> Paper(Guid candidateId, PaperFormRequest request, CancellationToken cancellationToken) =>
        await sender.Send(new SubmitPaperApplicationFormCommand(candidateId, request.Data, request.SignerName, request.SignedOn, request.ScanDocumentId, request.SignatureConfirmed, request.DeclarationVersion, request.ConsentConfirmed), cancellationToken);

    /// <summary>Staff save the form for the student without a signature (BR-4.23). It stays a draft the student can sign.</summary>
    [HttpPut("{candidateId:guid}/draft")]
    public async Task<ApplicationFormResult> SaveDraft(Guid candidateId, ApplicationFormData data, CancellationToken cancellationToken) =>
        await sender.Send(new SaveApplicationFormDraftCommand(candidateId, data), cancellationToken);

    /// <summary>Whether scans of paper forms can be read automatically (BR-4.22).</summary>
    [HttpGet("scan-reading")]
    public async Task<FormScanReadingResult> ScanReading(CancellationToken cancellationToken) => await sender.Send(new GetFormScanReadingQuery(), cancellationToken);

    /// <summary>Reads an uploaded scan of a paper form and suggests answers, for staff to check. Saves nothing.</summary>
    [HttpPost("scans/{documentId:guid}/read")]
    public async Task<FormScanResult> ReadScan(Guid documentId, CancellationToken cancellationToken) => await sender.Send(new ReadPaperFormScanCommand(documentId), cancellationToken);

    /// <summary>Sends a submitted form back to the candidate for corrections.</summary>
    [HttpPost("{candidateId:guid}/reopen")]
    public async Task<ApplicationFormResult> Reopen(Guid candidateId, ReopenFormRequest request, CancellationToken cancellationToken) =>
        await sender.Send(new ReopenApplicationFormCommand(candidateId, request.Reason), cancellationToken);
}
