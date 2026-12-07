using AwesomeAssertions;
using Nichotan.Domain.Tracker;

namespace Nichotan.Tests.Unit;

public class TrackerRulesTests
{
    [Theory]
    [InlineData("Done", true)]
    [InlineData("done", true)]
    [InlineData("Trent (Done - 17/11/2026), VIU (Awaiting Documents), Manitoba (Still to be done)", true)]
    [InlineData("Not done", false)]
    [InlineData("not  done yet", false)]
    [InlineData("Awaiting Documents and Payment", false)]
    [InlineData("Abandoned", false)]
    [InlineData("Submitted", false)]
    [InlineData("", false)]
    public void An_admission_is_done_when_its_status_says_done(string status, bool expected) =>
        TrackerRules.ReachedMilestone(TrackerKind.Admission, status).Should().Be(expected);

    [Theory]
    [InlineData("Submitted", true)]
    [InlineData("Submitted to Border Pass", true)]
    [InlineData("submitted on 3 Dec", true)]
    [InlineData("Not submitted", false)]
    [InlineData("Unsubmitted", false)]
    [InlineData("Biometrics done", false)]
    [InlineData("In progress", false)]
    public void A_visa_is_submitted_when_its_status_says_submitted(string status, bool expected) =>
        TrackerRules.ReachedMilestone(TrackerKind.Visa, status).Should().Be(expected);
}
