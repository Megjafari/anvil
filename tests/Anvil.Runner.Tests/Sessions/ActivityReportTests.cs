using Anvil.Runner.Sessions;

namespace Anvil.Runner.Tests.Sessions;

public sealed class ActivityReportTests
{
    [Theory]
    [InlineData("""{"activity":"Idle","changedAt":"2026-12-04T12:00:00Z"}""", SessionActivity.Idle)]
    [InlineData("""{"activity":"Working"}""", SessionActivity.Working)]
    [InlineData("""{"activity":"WaitingForInput"}""", SessionActivity.WaitingForInput)]
    public void Parse_ReadsKnownActivities(string json, SessionActivity expected)
    {
        Assert.Equal(expected, ActivityReport.Parse(json).Activity);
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
        Assert.Equal((null, null), ActivityReport.Parse(json));
    }

    [Fact]
    public void Parse_ReadsTheTitleWithoutLineBreaksAndCutsItShort()
    {
        var longTitle = new string('x', 150);

        Assert.Equal(
            (SessionActivity.Idle, "Add dark mode"),
            ActivityReport.Parse("""{"activity":"Idle","title":" Add dark\u0007 mode "}"""));
        Assert.Equal(ActivityReport.TitleMaxLength, ActivityReport.Parse($"{{\"title\":\"{longTitle}\"}}").Title?.Length);
        Assert.Equal((SessionActivity.Working, null), ActivityReport.Parse("""{"activity":"Working","title":null}"""));
    }
}
