using System.Text.RegularExpressions;
using Nichotan.Domain.Common;

namespace Nichotan.Domain.Tracker;

public enum TrackerKind
{
    Visa,
    Admission,
}

/// <summary>
/// Reads the free-text status. An admission counts as done when its status says "done"; a visa counts as submitted when its
/// status says "submitted". A "not" just before the word (as in "Not done") does not count. The web app mirrors this rule
/// in lib/tracker.ts to colour the status, so change both together.
/// </summary>
public static class TrackerRules
{
    public static string MilestoneWord(TrackerKind kind) => kind == TrackerKind.Visa ? "submitted" : "done";

    public static bool ReachedMilestone(TrackerKind kind, string? status) =>
        status is not null && Regex.IsMatch(status, $@"(?<!\bnot\s+)\b{MilestoneWord(kind)}\b", RegexOptions.IgnoreCase);
}

/// <summary>
/// A line on the manual tracker of visa and admission applications: who it is for and how far it has got.
/// This is a hand-kept list. It is not linked to candidate records, and nothing here is checked against the university or immigration authority.
/// </summary>
public class TrackerEntry : Entity
{
    private TrackerEntry() { }

    public TrackerEntry(TrackerKind kind, string fullName, string? phoneNumber, DateOnly? dateSubmitted, string status, string? createdByEmail)
    {
        Kind = kind;
        CreatedByEmail = createdByEmail;
        Apply(fullName, phoneNumber, dateSubmitted, status);
    }

    public TrackerKind Kind { get; private set; }
    public string FullName { get; private set; } = string.Empty;
    public string? PhoneNumber { get; private set; }

    /// <summary>The day the application was submitted, if it has been.</summary>
    public DateOnly? DateSubmitted { get; private set; }

    /// <summary>Whatever staff type to describe where it has got to, for example "In progress" or "Biometrics done".</summary>
    public string Status { get; private set; } = string.Empty;
    public string? CreatedByEmail { get; private set; }
    public string? UpdatedByEmail { get; private set; }

    public void Apply(string fullName, string? phoneNumber, DateOnly? dateSubmitted, string status)
    {
        if (string.IsNullOrWhiteSpace(fullName)) throw new DomainException("Enter the person's full name.");
        if (string.IsNullOrWhiteSpace(status)) throw new DomainException("Enter a status.");

        FullName = Tidy(fullName)!;
        PhoneNumber = Tidy(phoneNumber);
        DateSubmitted = dateSubmitted;
        Status = Tidy(status)!;
    }

    private static string? Tidy(string? text) => string.IsNullOrWhiteSpace(text) ? null : string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public void Touch(string? staffEmail, DateTime nowUtc)
    {
        UpdatedByEmail = staffEmail;
        UpdatedAtUtc = nowUtc;
    }
}
