using Anvil.Api.Telegram;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Anvil.Api.Tests.Infrastructure;

public sealed class TelegramApiFactory : ApiFactory
{
    public const long UserId = 4242;

    internal FakeTelegramClient Telegram { get; } = new();

    protected override void ConfigureAnvil(IWebHostBuilder builder)
    {
        builder.UseSetting("Telegram:BotToken", "123456:test-token");
        builder.UseSetting("Telegram:UserId", UserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("Telegram:WebUrl", "https://anvil.example");
        builder.UseSetting("Telegram:NoticeDelayMinutes", "0");
        builder.ConfigureServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<ITelegramClient>(Telegram));
            services.AddHostedService<TelegramBot>();
        });
    }
}
