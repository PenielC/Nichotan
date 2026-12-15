namespace Nichotan.Domain.Common;

/// <summary>
/// The Terms and Conditions and data consent people agree to before we take their details. The version is saved with
/// each agreement, so change it whenever the wording of the terms or the privacy policy changes in a way that matters.
/// Changing it asks every student to agree again the next time they open the portal.
/// </summary>
public static class Agreement
{
    /// <summary>2026-12-15: Nicho Tan counsels students, who submit their own applications and visa applications; it recruits
    /// for partner institutions and may be named as the student's agent or adviser. Paper copies are destroyed at completion.</summary>
    public const string CurrentVersion = "2026-12-15";
}
