using Anvil.Api.Runner;
using Anvil.Api.Sessions;

namespace Anvil.Api.Tests.Runner;

public sealed class RunnerSessionTests
{
    [Fact]
    public void SessionId_ReadsTheRunnersCompactFormat()
    {
        var session = new RunnerSession("01a24152097d702e922c898b11260185", "Running", null);

        Assert.Equal(Guid.Parse("01a24152-097d-702e-922c-898b11260185"), session.SessionId);
    }

    [Theory]
    [InlineData("Working", SessionActivity.Working)]
    [InlineData("WaitingForInput", SessionActivity.WaitingForInput)]
    [InlineData("Idle", SessionActivity.Idle)]
    public void ParsedActivity_ReadsKnownNames(string activity, SessionActivity expected)
    {
        Assert.Equal(expected, new RunnerSession("id", "Running", activity).ParsedActivity);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("working")]
    [InlineData("1")]
    [InlineData("Sleeping")]
    public void ParsedActivity_IgnoresAnythingElse(string? activity)
    {
        Assert.Null(new RunnerSession("id", "Running", activity).ParsedActivity);
    }
}
