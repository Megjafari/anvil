namespace Anvil.Api.Runner;

// The Telegram settings the runner keeps. BotToken is null when none is set there.
public sealed record RunnerTelegram(bool IsEditable, string? BotToken, long? UserId);
