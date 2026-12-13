namespace Nichotan.Domain.Common;

/// <summary>
/// The Terms and Conditions and data consent people agree to before we take their details. The version is saved with
/// each agreement, so change it whenever the wording of the terms or the privacy policy changes in a way that matters.
/// </summary>
public static class Agreement
{
    public const string CurrentVersion = "2026-12-11";
}
