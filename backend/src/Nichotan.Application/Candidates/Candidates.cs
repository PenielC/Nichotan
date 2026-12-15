using FluentValidation;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Nichotan.Application.Identity;
using Nichotan.Application.Common;
using Nichotan.Domain.Audit;
using Nichotan.Domain.Candidates;
using Nichotan.Domain.Common;
using Nichotan.Domain.Identity;

namespace Nichotan.Application.Candidates;

public record CandidateProfileResult(Guid Id, Guid UserId, string FirstName, string LastName, string Email, string? Phone, DateTime CreatedAtUtc, DateTime? AgreedAtUtc, bool AgreementIsCurrent)
{
    public static CandidateProfileResult From(CandidateProfile p) => new(p.Id, p.UserId, p.FirstName, p.LastName, p.Email, p.Phone, p.CreatedAtUtc, p.AgreedAtUtc, p.HasAgreedToCurrentTerms);
}

// ─────────────────────────── The candidate's own profile ───────────────────────────

public record GetMyCandidateProfileQuery : IQuery<CandidateProfileResult>;

public class GetMyCandidateProfileHandler(IAppDbContext db, ICurrentUser current) : IQueryHandler<GetMyCandidateProfileQuery, CandidateProfileResult>
{
    public async ValueTask<CandidateProfileResult> Handle(GetMyCandidateProfileQuery query, CancellationToken cancellationToken)
    {
        var userId = current.RequireAny(Roles.Candidate);
        // Always looked up by the signed-in user, never by an id from the request.
        var profile = await db.CandidateProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("Candidate profile not found.");
        return CandidateProfileResult.From(profile);
    }
}

public record UpdateMyCandidateProfileCommand(string FirstName, string LastName, string? Phone) : ICommand<CandidateProfileResult>;

public class UpdateMyCandidateProfileValidator : AbstractValidator<UpdateMyCandidateProfileCommand>
{
    public UpdateMyCandidateProfileValidator()
    {
        RuleFor(x => x.FirstName).PersonName();
        RuleFor(x => x.LastName).PersonName();
        RuleFor(x => x.Phone).MaximumLength(30).MustBeInternationalNumber();
    }
}

public class UpdateMyCandidateProfileHandler(IAppDbContext db, IIdentityService identity, IAuditLog audit, ICurrentUser current) : ICommandHandler<UpdateMyCandidateProfileCommand, CandidateProfileResult>
{
    public async ValueTask<CandidateProfileResult> Handle(UpdateMyCandidateProfileCommand command, CancellationToken cancellationToken)
    {
        var userId = current.RequireAny(Roles.Candidate);
        var profile = await db.CandidateProfiles.FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("Candidate profile not found.");
        profile.Update(command.FirstName, command.LastName, PhoneNumbers.Normalise(command.Phone));
        audit.Add(AuditAction.CandidateProfileUpdated, entityType: nameof(CandidateProfile), entityId: profile.Id.ToString());

        // The account carries the name too (sign-in greetings, emails): keep both in step.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await identity.SetNameAsync(userId, profile.FirstName, profile.LastName, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return CandidateProfileResult.From(profile);
    }
}

/// <summary>For students who haven't agreed to the current version yet: those whose account staff created, and everyone after the wording changes. The portal asks before anything else.</summary>
public record AcceptMyAgreementCommand(bool AcceptTerms, bool AcceptDataConsent) : ICommand<CandidateProfileResult>;

public class AcceptMyAgreementValidator : AbstractValidator<AcceptMyAgreementCommand>
{
    public AcceptMyAgreementValidator()
    {
        RuleFor(x => x.AcceptTerms).MustBeAcceptedTerms();
        RuleFor(x => x.AcceptDataConsent).MustBeGivenConsent();
    }
}

public class AcceptMyAgreementHandler(IAppDbContext db, IAuditLog audit, ICurrentUser current, IClock clock) : ICommandHandler<AcceptMyAgreementCommand, CandidateProfileResult>
{
    public async ValueTask<CandidateProfileResult> Handle(AcceptMyAgreementCommand command, CancellationToken cancellationToken)
    {
        var userId = current.RequireAny(Roles.Candidate);
        var profile = await db.CandidateProfiles.FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("Candidate profile not found.");
        profile.Agree(clock.UtcNow);
        audit.Add(AuditAction.CandidateAgreedToTerms, entityType: nameof(CandidateProfile), entityId: profile.Id.ToString(), details: new { version = profile.AgreedVersion });
        await db.SaveChangesAsync(cancellationToken);
        return CandidateProfileResult.From(profile);
    }
}

// ─────────────────────────── Staff access ───────────────────────────

public record CandidateSummary(Guid Id, string FirstName, string LastName, string Email, string? Phone, DateTime CreatedAtUtc);

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public record ListCandidatesQuery(string? Search, int Page = 1, int PageSize = 25) : IQuery<PagedResult<CandidateSummary>>;

public class ListCandidatesValidator : AbstractValidator<ListCandidatesQuery>
{
    public ListCandidatesValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(100);
    }
}

public class ListCandidatesHandler(IAppDbContext db, ICurrentUser current) : IQueryHandler<ListCandidatesQuery, PagedResult<CandidateSummary>>
{
    public async ValueTask<PagedResult<CandidateSummary>> Handle(ListCandidatesQuery query, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.CaseWorkers);
        var candidates = db.CandidateProfiles.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            candidates = candidates.Where(p => (p.FirstName + " " + p.LastName).ToLower().Contains(term) || p.Email.Contains(term));
        }

        var total = await candidates.CountAsync(cancellationToken);
        var items = await candidates.OrderByDescending(p => p.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(p => new CandidateSummary(p.Id, p.FirstName, p.LastName, p.Email, p.Phone, p.CreatedAtUtc))
            .ToListAsync(cancellationToken);
        return new PagedResult<CandidateSummary>(items, query.Page, query.PageSize, total);
    }
}

public record GetCandidateQuery(Guid CandidateId) : IQuery<CandidateProfileResult>;

/// <summary>Opening a candidate's record is logged: it holds personal data.</summary>
public class GetCandidateHandler(IAppDbContext db, IAuditLog audit, ICurrentUser current) : IQueryHandler<GetCandidateQuery, CandidateProfileResult>
{
    public async ValueTask<CandidateProfileResult> Handle(GetCandidateQuery query, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.CaseWorkers);
        var profile = await db.CandidateProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.Id == query.CandidateId, cancellationToken)
            ?? throw new NotFoundException("Candidate not found.");
        audit.Add(AuditAction.CandidateProfileViewed, entityType: nameof(CandidateProfile), entityId: profile.Id.ToString());
        await db.SaveChangesAsync(cancellationToken);
        return CandidateProfileResult.From(profile);
    }
}

// ─────────────────────────── Walk-ins: staff create the student ───────────────────────────

/// <summary>
/// A student who came in with a paper form and has no account yet. Staff create it and the student is emailed a link to
/// choose their password (BR-3.9). The account works like a self-registered one from then on.
/// </summary>
/// <param name="Password">Optional: a password staff set for the student and give them in person.</param>
/// <param name="SendInvitation">Email a link that signs the student straight in. Without it, staff can send one later from the student's record.</param>
public record CreateCandidateCommand(string FirstName, string LastName, string Email, string? Phone, bool SendInvitation = true, string? Password = null) : ICommand<CandidateProfileResult>;

public class CreateCandidateValidator : AbstractValidator<CreateCandidateCommand>
{
    public CreateCandidateValidator()
    {
        RuleFor(x => x.FirstName).PersonName();
        RuleFor(x => x.LastName).PersonName();
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Phone).MaximumLength(30).MustBeInternationalNumber();
        When(x => !string.IsNullOrEmpty(x.Password), () => RuleFor(x => x.Password!).Password());
    }
}

public class CreateCandidateHandler(
    IIdentityService identity,
    IAppDbContext db,
    IAuditLog audit,
    ICurrentUser current,
    SessionIssuer sessions,
    IEmailSender email,
    IAppUrls urls,
    ILogger<CreateCandidateHandler> logger) : ICommandHandler<CreateCandidateCommand, CandidateProfileResult>
{
    public async ValueTask<CandidateProfileResult> Handle(CreateCandidateCommand command, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.CaseWorkers);
        if (await identity.FindByEmailAsync(command.Email.Trim(), cancellationToken) is not null)
        {
            throw new ConflictException("Someone already has an account with that email. Search for the student instead.");
        }

        // Identity saves on its own, so a transaction keeps the account, profile and audit entry all-or-nothing.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var password = string.IsNullOrEmpty(command.Password) ? null : command.Password;
        var userId = await identity.CreateAsync(command.Email.Trim(), password, command.FirstName.Trim(), command.LastName.Trim(), [Roles.Candidate], emailConfirmed: false, cancellationToken);
        var user = (await identity.FindByIdAsync(userId, cancellationToken))!;
        var profile = new CandidateProfile(userId, user.FirstName, user.LastName, user.Email, PhoneNumbers.Normalise(command.Phone));
        db.CandidateProfiles.Add(profile);
        var token = command.SendInvitation ? await sessions.IssueLinkTokenAsync(userId, AuthTokenPurpose.StudentInvitation, LinkLifetimes.StudentInvitation, cancellationToken) : null;
        audit.Add(AuditAction.CandidateCreatedByStaff, entityType: nameof(CandidateProfile), entityId: profile.Id.ToString(), details: new { invited = command.SendInvitation, passwordSetByStaff = password is not null });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        if (token is not null)
        {
            await RegisterCandidateHandler.SendSafely(email, EmailTemplates.StudentInvitation(user.Email, user.FirstName, $"{urls.WebBaseUrl}/welcome?token={token}"), logger, cancellationToken);
        }
        return CandidateProfileResult.From(profile);
    }
}

/// <summary>
/// A walk-in student opens the emailed sign-in link and is signed straight in (BR-3.9). The link works once and only for a student
/// account; using it also confirms the email. Staff accounts never sign in this way.
/// </summary>
public record SignInWithLinkCommand(string Token) : ICommand<LinkSignInResult>;

/// <param name="HasPassword">False when the student has no password yet, so the page can offer to choose one.</param>
public record LinkSignInResult(AuthSession Session, bool HasPassword);

public class SignInWithLinkValidator : AbstractValidator<SignInWithLinkCommand>
{
    public SignInWithLinkValidator() => RuleFor(x => x.Token).NotEmpty().MaximumLength(200);
}

public class SignInWithLinkHandler(IIdentityService identity, IAppDbContext db, IAuditLog audit, SessionIssuer sessions) : ICommandHandler<SignInWithLinkCommand, LinkSignInResult>
{
    public async ValueTask<LinkSignInResult> Handle(SignInWithLinkCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var token = await sessions.RedeemLinkTokenAsync(command.Token, AuthTokenPurpose.StudentInvitation, cancellationToken);
        var user = await identity.FindByIdAsync(token.UserId, cancellationToken);
        // Only a plain student account: never staff, and not one protected by an authenticator code.
        if (user is null || user.IsDisabled || user.IsStaff || user.TwoFactorEnabled || !user.Roles.Contains(Roles.Candidate))
        {
            throw new DomainException("This link can't sign you in. Sign in with your password, or ask your counsellor for a new link.");
        }

        if (!user.EmailConfirmed) await identity.ConfirmEmailAsync(user.Id, cancellationToken);
        await identity.RecordSignInAsync(user.Id, cancellationToken);
        audit.Add(AuditAction.LoginSucceeded, entityType: "User", entityId: user.Id.ToString(), actorUserId: user.Id, actorEmail: user.Email, details: new { method = "emailed link" });
        var session = sessions.Issue(user, mfaSatisfied: false);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new LinkSignInResult(session, user.HasPassword);
    }
}

/// <summary>A student who signed in with a link chooses a password, so they can also sign in without one. Only while they have none.</summary>
public record ChooseFirstPasswordCommand(string Password) : ICommand;

public class ChooseFirstPasswordValidator : AbstractValidator<ChooseFirstPasswordCommand>
{
    public ChooseFirstPasswordValidator() => RuleFor(x => x.Password).Password();
}

public class ChooseFirstPasswordHandler(IIdentityService identity, IAppDbContext db, IAuditLog audit, ICurrentUser current) : ICommandHandler<ChooseFirstPasswordCommand>
{
    public async ValueTask<Unit> Handle(ChooseFirstPasswordCommand command, CancellationToken cancellationToken)
    {
        var userId = current.RequireAny(Roles.Candidate);
        var user = await identity.FindByIdAsync(userId, cancellationToken) ?? throw new NotFoundException("Account not found.");
        if (user.HasPassword) throw new DomainException("You already have a password. Use “Forgot password” on the sign-in page to change it.");
        await identity.SetPasswordAsync(user.Id, command.Password, cancellationToken);
        audit.Add(AuditAction.PasswordChosenAfterLinkSignIn, entityType: "User", entityId: user.Id.ToString(), actorUserId: user.Id, actorEmail: user.Email);
        await db.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>Emails a student a fresh link that signs them straight in (BR-3.9).</summary>
public record ResendStudentInvitationCommand(Guid CandidateId) : ICommand;

public class ResendStudentInvitationHandler(
    IIdentityService identity,
    IAppDbContext db,
    ICurrentUser current,
    SessionIssuer sessions,
    IEmailSender email,
    IAppUrls urls,
    ILogger<ResendStudentInvitationHandler> logger) : ICommandHandler<ResendStudentInvitationCommand>
{
    public async ValueTask<Unit> Handle(ResendStudentInvitationCommand command, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.CaseWorkers);
        var profile = await db.CandidateProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.Id == command.CandidateId, cancellationToken) ?? throw new NotFoundException("Candidate not found.");
        var user = await identity.FindByIdAsync(profile.UserId, cancellationToken) ?? throw new NotFoundException("Candidate not found.");
        if (user.IsDisabled || user.IsStaff || user.TwoFactorEnabled) throw new DomainException("A sign-in link can't be sent to this account.");

        var token = await sessions.IssueLinkTokenAsync(user.Id, AuthTokenPurpose.StudentInvitation, LinkLifetimes.StudentInvitation, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await RegisterCandidateHandler.SendSafely(email, EmailTemplates.StudentInvitation(user.Email, user.FirstName, $"{urls.WebBaseUrl}/welcome?token={token}"), logger, cancellationToken);
        return Unit.Value;
    }
}
