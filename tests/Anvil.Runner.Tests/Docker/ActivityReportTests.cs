using Anvil.Runner.Docker;
using Anvil.Runner.Sessions;

namespace Anvil.Runner.Tests.Docker;

public sealed class ActivityReportTests
{
    [Theory]
    [InlineData("""{"activity":"Idle","changedAt":"2026-12-04T12:00:00Z"}""", SessionActivity.Idle)]
    [InlineData("""{"activity":"Working"}""", SessionActivity.Working)]
    [InlineData("""{"activity":"WaitingForInput"}""", SessionActivity.WaitingForInput)]
    public void Parse_ReadsKnownActivities(string json, SessionActivity expected)
    {
        Assert.Equal(expected, ActivityReport.Parse(json));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"state":"Working"}""")]
    [InlineData("""{"activity":1}""")]
    [InlineData("""{"activity":"1"}""")]
    [InlineData("""{"activity":"working"}""")]
    [InlineData("""{"activity":"Sleeping"}""")]
    public void Parse_IgnoresAnythingElse(string json)
    {
        Assert.Null(ActivityReport.Parse(json));
    }
}
