using Anvil.Api.Reviews;
using Microsoft.Extensions.Time.Testing;

namespace Anvil.Api.Tests.Reviews;

public sealed class ReviewMessageTests
{
    private static readonly FakeTimeProvider Time = new();

    private static ReviewComment Comment(ReviewTarget target, string text) => ReviewComment.Create(Guid.NewGuid(), target, text, Time);

    [Fact]
    public void Compose_GivesEachCommentItsFileLineAndCodeAndPutsTheWholeLast()
    {
        var message = ReviewMessage.Compose(
        [
            Comment(ReviewTarget.Whole, "Simplify it overall."),
            Comment(new ReviewTarget("src/App.tsx", 42, false, "  const x = compute(a, b);  "), "This is unnecessarily complicated.\nSimplify it."),
            Comment(new ReviewTarget("src/old.ts", 12, true, "keep()"), "Why remove this?"),
            Comment(new ReviewTarget("README.md", null, false, null), "Mention the new flag."),
        ]);

        Assert.Equal(
            """
            Review of your changes:

            1. src/App.tsx, line 42: `const x = compute(a, b);`
               This is unnecessarily complicated.
               Simplify it.

            2. src/old.ts, removed line 12: `keep()`
               Why remove this?

            3. README.md
               Mention the new flag.

            Overall:
            Simplify it overall.
            """.ReplaceLineEndings("\n"),
            message);
    }

    [Fact]
    public void Compose_SendsOverallFeedbackOnItsOwnWithoutAHeading()
    {
        Assert.Equal(
            "Review of your changes:\n\nLooks good, add tests.",
            ReviewMessage.Compose([Comment(ReviewTarget.Whole, " Looks good, add tests. ")]));
    }
}
