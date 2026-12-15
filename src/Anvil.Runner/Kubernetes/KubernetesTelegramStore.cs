using System.Globalization;
using Anvil.Runner.Telegram;
using k8s;
using Microsoft.Extensions.Options;

namespace Anvil.Runner.Kubernetes;

// A Secret of its own (Kubernetes:TelegramSecret), apart from the one session pods read, so no session ever gets the bot.
public sealed class KubernetesTelegramStore(IKubernetes kubernetes, IOptions<KubernetesSessionOptions> options) : ITelegramStore
{
    public const string BotTokenKey = "TELEGRAM_BOT_TOKEN";
    public const string UserIdKey = "TELEGRAM_USER_ID";

    private string? SecretName => string.IsNullOrWhiteSpace(options.Value.TelegramSecret) ? null : options.Value.TelegramSecret;

    public bool IsEditable => SecretName is not null;

    public async Task<TelegramSetup?> GetAsync(CancellationToken cancellationToken)
    {
        if (SecretName is not { } name)
        {
            return null;
        }

        var values = await KubernetesSecrets.ReadAsync(kubernetes, name, options.Value.Namespace, cancellationToken);
        return values.TryGetValue(BotTokenKey, out var token)
            && values.TryGetValue(UserIdKey, out var userId)
            && long.TryParse(userId, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                ? new TelegramSetup(token, id)
                : null;
    }

    public Task SetAsync(TelegramSetup setup, CancellationToken cancellationToken)
    {
        var name = SecretName ?? throw new InvalidOperationException("The runner has no Kubernetes:TelegramSecret to keep Telegram settings in.");
        return KubernetesSecrets.WriteAsync(
            kubernetes,
            name,
            options.Value.Namespace,
            new Dictionary<string, string>
            {
                [BotTokenKey] = setup.BotToken,
                [UserIdKey] = setup.UserId.ToString(CultureInfo.InvariantCulture),
            },
            cancellationToken);
    }
}
