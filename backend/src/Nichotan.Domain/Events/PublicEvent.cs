using Nichotan.Domain.Common;

namespace Nichotan.Domain.Events;

/// <summary>
/// An event Nicho Tan holds, such as an education expo, shown on the public website once it is published.
/// The date and times are the wall-clock time at the venue, kept exactly as staff typed them, so nothing shifts with a time zone.
/// A draft is only ever visible to staff.
/// </summary>
public class PublicEvent : Entity
{
    private PublicEvent() { }

    public PublicEvent(string title, string? summary, string? description, DateOnly date, TimeOnly? startTime, TimeOnly? endTime, string venue, string? location, string? registrationUrl, bool isPublished)
    {
        Apply(title, summary, description, date, startTime, endTime, venue, location, registrationUrl, isPublished);
    }

    public string Title { get; private set; } = string.Empty;

    /// <summary>One or two sentences for the event card.</summary>
    public string? Summary { get; private set; }

    /// <summary>The full write-up, plain text with line breaks.</summary>
    public string? Description { get; private set; }

    public DateOnly Date { get; private set; }
    public TimeOnly? StartTime { get; private set; }
    public TimeOnly? EndTime { get; private set; }
    public string Venue { get; private set; } = string.Empty;

    /// <summary>Town or city and country, for example "Harare, Zimbabwe".</summary>
    public string? Location { get; private set; }

    /// <summary>Where to sign up, if anywhere. Always an http(s) address.</summary>
    public string? RegistrationUrl { get; private set; }

    public bool IsPublished { get; private set; }

    /// <summary>The key of the poster image in object storage, or empty when there is none.</summary>
    public string? PosterKey { get; private set; }

    public string? PosterContentType { get; private set; }

    /// <summary>Changes whenever the poster does, so browsers and the website's cache pick up a new image.</summary>
    public DateTime? PosterChangedAtUtc { get; private set; }

    public string? UpdatedByEmail { get; private set; }

    public void Apply(string title, string? summary, string? description, DateOnly date, TimeOnly? startTime, TimeOnly? endTime, string venue, string? location, string? registrationUrl, bool isPublished)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new DomainException("Give the event a title.");
        if (string.IsNullOrWhiteSpace(venue)) throw new DomainException("Say where the event is being held.");
        if (endTime is not null && startTime is null) throw new DomainException("Add a start time, or remove the end time.");
        if (startTime is not null && endTime is not null && endTime <= startTime) throw new DomainException("The end time must be after the start time.");

        var link = string.IsNullOrWhiteSpace(registrationUrl) ? null : registrationUrl.Trim();
        if (link is not null && !(Uri.TryCreate(link, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)))
        {
            throw new DomainException("The registration link must be a full web address starting with http:// or https://.");
        }

        Title = title.Trim();
        Summary = string.IsNullOrWhiteSpace(summary) ? null : summary.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Date = date;
        StartTime = startTime;
        EndTime = endTime;
        Venue = venue.Trim();
        Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim();
        RegistrationUrl = link;
        IsPublished = isPublished;
    }

    public void Touch(string? staffEmail, DateTime nowUtc)
    {
        UpdatedByEmail = staffEmail;
        UpdatedAtUtc = nowUtc;
    }

    public void SetPoster(string key, string contentType, DateTime nowUtc)
    {
        PosterKey = key;
        PosterContentType = contentType;
        PosterChangedAtUtc = nowUtc;
    }

    public void ClearPoster(DateTime nowUtc)
    {
        PosterKey = null;
        PosterContentType = null;
        PosterChangedAtUtc = nowUtc;
    }
}
