using Anvil.Api.Telegram;
using Microsoft.Extensions.Configuration;

namespace Anvil.Api.Tests.Telegram;

public sealed class TelegramOptionsTests
{
    private static TelegramOptions Bind(string botToken, string userId, string webUrl = "") =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Telegram:BotToken"] = botToken,
                ["Telegram:UserId"] = userId,
                ["Telegram:WebUrl"] = webUrl,
            })
            .Build()
            .GetSection(TelegramOptions.SectionName)
            .Get<TelegramOptions>() ?? new TelegramOptions();

    [Fact]
    public void EmptySettings_TurnTheBotOff()
    {
        var options = Bind("", "");

        Assert.False(options.IsEnabled);
        Assert.True(options.IsComplete);
        Assert.True(options.HasValidWebUrl);
        Assert.Equal(TimeSpan.FromMinutes(5), options.NoticeDelay);
    }

    [Fact]
    public void TokenAndUser_TurnTheBotOn()
    {
        var options = Bind("123456:token", "4242", "https://anvil.example");

        Assert.True(options.IsEnabled);
        Assert.Equal(4242, options.UserId);
        Assert.True(options.HasValidWebUrl);
    }

    [Fact]
    public void TokenWithoutUser_IsIncomplete()
    {
        Assert.False(Bind("123456:token", "").IsComplete);
    }

    [Theory]
    [InlineData("anvil.example")]
    [InlineData("ftp://anvil.example")]
    public void WebUrl_MustBeHttp(string webUrl)
    {
        Assert.False(Bind("", "", webUrl).HasValidWebUrl);
    }
}
