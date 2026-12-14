using Nichotan.Domain.Common;

namespace Nichotan.Domain.Candidates;

/// <summary>Why a student's paper copies were destroyed: their application process is complete (BR-12.7). Stored as text: never rename.</summary>
public enum PaperDestructionReason
{
    /// <summary>The student withdrew.</summary>
    Withdrawn,

    /// <summary>The student arrived at their institution.</summary>
    Arrived,

    /// <summary>The case was closed, for example after a rejected application or a refused visa.</summary>
    CaseClosed,
}

/// <summary>How paper copies are destroyed. Nichotan burns them; other methods can be added later. Stored as text: never rename.</summary>
public enum PaperDestructionMethod
{
    Burned,
}

/// <summary>
/// One entry in the log of paper copies destroyed (BR-12.7). Nichotan keeps paper copies of a student's forms and documents only until
/// their application process is complete, then burns them. Each destruction is logged here by the staff member who did it. An entry is
/// evidence for the data protection compliance pack, so it is never changed or deleted.
/// </summary>
public class PaperCopyDestruction : Entity
{
    public const int MaxDescriptionLength = 500;

    private PaperCopyDestruction() { }

    public PaperCopyDestruction(Guid candidateId, DateOnly destroyedOn, PaperDestructionReason reason, PaperDestructionMethod method, string description, Guid destroyedByUserId, string? destroyedByEmail, DateOnly today)
    {
        if (destroyedOn > today) throw new DomainException("The day the copies were destroyed can't be in the future.");
        if (string.IsNullOrWhiteSpace(description)) throw new DomainException("Say what was destroyed, for example \"signed paper form and passport photocopy\".");
        CandidateId = candidateId;
        DestroyedOn = destroyedOn;
        Reason = reason;
        Method = method;
        Description = description.Trim();
        DestroyedByUserId = destroyedByUserId;
        DestroyedByEmail = destroyedByEmail;
    }

    public Guid CandidateId { get; private set; }

    /// <summary>The day the copies were destroyed. When it was recorded is <see cref="Entity.CreatedAtUtc"/>.</summary>
    public DateOnly DestroyedOn { get; private set; }

    public PaperDestructionReason Reason { get; private set; }
    public PaperDestructionMethod Method { get; private set; }

    /// <summary>What was destroyed, in a few words. Never the contents of the documents.</summary>
    public string Description { get; private set; } = string.Empty;

    /// <summary>The staff member who destroyed the copies and recorded it.</summary>
    public Guid DestroyedByUserId { get; private set; }

    /// <summary>A snapshot, so the entry still reads well if the account is later changed.</summary>
    public string? DestroyedByEmail { get; private set; }
}
