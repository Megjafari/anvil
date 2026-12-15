namespace Anvil.Runner.GitHub;

// The contribution calendar on the GitHub profile of the token's owner: a year of days, each with GitHub's own level, 0 to 4.
public sealed record GitHubContributions(bool HasToken, int Total, IReadOnlyList<ContributionDay> Days)
{
    public static readonly GitHubContributions WithoutToken = new(false, 0, []);
}

public sealed record ContributionDay(DateOnly Date, int Count, int Level);
