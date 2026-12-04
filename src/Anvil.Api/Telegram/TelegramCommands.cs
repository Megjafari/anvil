using Anvil.Api.Repositories;
using Anvil.Api.Sessions;

namespace Anvil.Api.Telegram;

public sealed class TelegramCommands(SessionService sessions, RepositoryService repositories, TelegramMessages messages)
{
    public async Task<string> AnswerAsync(string text, CancellationToken cancellationToken)
    {
        var words = text.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var command = words.Length > 0 ? words[0].Split('@')[0].ToLowerInvariant() : string.Empty;
        var argument = words.Length > 1 ? words[1] : string.Empty;

        return command switch
        {
            "/sessions" => await ListActiveAsync(cancellationToken),
            "/status" => await DescribeAsync(argument, cancellationToken),
            _ => TelegramMessages.Help,
        };
    }

    public async Task<string> RepositoryNameAsync(Guid repositoryId, CancellationToken cancellationToken) =>
        (await RepositoryNamesAsync(cancellationToken)).GetValueOrDefault(repositoryId, "A session");

    private async Task<string> ListActiveAsync(CancellationToken cancellationToken)
    {
        var active = (await sessions.ListAsync(cancellationToken))
            .Where(session => session.State is SessionState.Starting or SessionState.Running)
            .Select(SessionResponse.From)
            .OrderByDescending(session => session.Activity == SessionActivity.WaitingForInput)
            .ThenByDescending(session => session.CreatedAt)
            .ToList();
        return messages.SessionList(active, await RepositoryNamesAsync(cancellationToken));
    }

    private async Task<string> DescribeAsync(string givenId, CancellationToken cancellationToken)
    {
        var id = givenId.Replace("-", "", StringComparison.Ordinal).ToLowerInvariant();
        if (id.Length < TelegramMessages.ShortIdLength)
        {
            return "Add the session id that /sessions shows, for example /status 764fd1e3.";
        }

        var matches = (await sessions.ListAsync(cancellationToken))
            .Where(session => session.Id.ToString("N").EndsWith(id, StringComparison.Ordinal))
            .Take(2)
            .ToList();
        return matches switch
        {
            [var session] => messages.SessionDetails(
                SessionResponse.From(session),
                await RepositoryNameAsync(session.RepositoryId, cancellationToken)),
            [] => $"No session has the id {givenId}.",
            _ => $"More than one session ends with {givenId}. Add more of the id.",
        };
    }

    private async Task<IReadOnlyDictionary<Guid, string>> RepositoryNamesAsync(CancellationToken cancellationToken) =>
        (await repositories.ListAsync(cancellationToken)).ToDictionary(repository => repository.Id, repository => repository.Name);
}
