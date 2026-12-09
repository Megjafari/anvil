using Anvil.Api.Repositories;
using Anvil.Api.Runner;
using Anvil.Api.Sessions;

namespace Anvil.Api.Telegram;

public sealed class TelegramCommands(
    SessionService sessions,
    RepositoryService repositories,
    IRunnerClient runner,
    TelegramMessages messages,
    ILogger<TelegramCommands> logger)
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
            "/send" => await SendAsync(argument, cancellationToken),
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
        var (session, problem) = await FindByShortIdAsync(givenId, "/status", cancellationToken);
        return session is null
            ? problem!
            : messages.SessionDetails(SessionResponse.From(session), await RepositoryNameAsync(session.RepositoryId, cancellationToken));
    }

    private async Task<string> SendAsync(string argument, CancellationToken cancellationToken)
    {
        var parts = argument.Split([' ', '\n'], 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            return "Add the session id and what to send, for example /send 764fd1e3 yes, go ahead.";
        }

        var (session, problem) = await FindByShortIdAsync(parts[0], "/send", cancellationToken);
        if (session is null)
        {
            return problem!;
        }

        var name = await RepositoryNameAsync(session.RepositoryId, cancellationToken);
        try
        {
            return session.IsRunning && await runner.SendInputAsync(session.Id, parts[1], cancellationToken)
                ? $"Sent to {name}."
                : $"{name} is not running.";
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Could not send Telegram input to session {SessionId}", session.Id);
            return $"Could not reach {name}. Try again, or open it in Anvil.";
        }
    }

    private async Task<(Session? Session, string? Problem)> FindByShortIdAsync(
        string givenId,
        string command,
        CancellationToken cancellationToken)
    {
        var id = givenId.Replace("-", "", StringComparison.Ordinal).ToLowerInvariant();
        if (id.Length < TelegramMessages.ShortIdLength)
        {
            return (null, $"Add the session id that /sessions shows, for example {command} 764fd1e3.");
        }

        var matches = (await sessions.ListAsync(cancellationToken))
            .Where(session => session.Id.ToString("N").EndsWith(id, StringComparison.Ordinal))
            .Take(2)
            .ToList();
        return matches switch
        {
            [var session] => (session, null),
            [] => (null, $"No session has the id {givenId}."),
            _ => (null, $"More than one session ends with {givenId}. Add more of the id."),
        };
    }

    private async Task<IReadOnlyDictionary<Guid, string>> RepositoryNamesAsync(CancellationToken cancellationToken) =>
        (await repositories.ListAsync(cancellationToken)).ToDictionary(repository => repository.Id, repository => repository.Name);
}
