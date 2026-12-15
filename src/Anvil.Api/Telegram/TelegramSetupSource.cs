using Anvil.Api.Runner;
using Microsoft.Extensions.Options;

namespace Anvil.Api.Telegram;

public sealed record TelegramSetup(string BotToken, long UserId);

// Where the bot gets its token and user id: what was set in the app and kept by the runner, else the API's environment.
public sealed class TelegramSetupSource(IRunnerClient runner, IOptions<TelegramOptions> options)
{
    private readonly Lock _gate = new();
    private TelegramSetup? _current;
    private CancellationTokenSource _changed = new();

    public TelegramSetup? Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public bool IsEditable { get; private set; }

    // Cancelled the next time the setup changes, so the bot can start again with it.
    public CancellationToken Changed
    {
        get
        {
            lock (_gate)
            {
                return _changed.Token;
            }
        }
    }

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var stored = await runner.GetTelegramAsync(cancellationToken);
        IsEditable = stored.IsEditable;
        Use(stored is { BotToken: { } token, UserId: { } userId } ? new TelegramSetup(token, userId) : FromEnvironment());
    }

    public async Task SaveAsync(TelegramSetup setup, CancellationToken cancellationToken)
    {
        await runner.SetTelegramAsync(setup.BotToken, setup.UserId, cancellationToken);
        Use(setup);
    }

    private TelegramSetup? FromEnvironment() =>
        options.Value is { IsEnabled: true, BotToken: { } token, UserId: { } userId } ? new TelegramSetup(token, userId) : null;

    private void Use(TelegramSetup? setup)
    {
        CancellationTokenSource previous;
        lock (_gate)
        {
            if (setup == _current)
            {
                return;
            }

            _current = setup;
            previous = _changed;
            _changed = new CancellationTokenSource();
        }

        previous.Cancel();
        previous.Dispose();
    }
}
