using Anvil.Api.Runner;
using Anvil.Api.Telegram;
using Anvil.Api.Tests.Infrastructure;
using Microsoft.Extensions.Options;

namespace Anvil.Api.Tests.Telegram;

public sealed class TelegramSetupSourceTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly FakeRunnerClient _runner = new();

    private TelegramSetupSource Source(string? botToken = null, long? userId = null) =>
        new(_runner, Options.Create(new TelegramOptions { BotToken = botToken, UserId = userId }));

    [Fact]
    public async Task WhatTheRunnerKeeps_WinsOverTheEnvironment()
    {
        _runner.Telegram = new RunnerTelegram(true, "1:app", 7);
        var source = Source("2:env", 8);

        await source.LoadAsync(Cancellation);

        Assert.Equal(new TelegramSetup("1:app", 7), source.Current);
    }

    [Fact]
    public async Task WithNothingKept_TheEnvironmentIsUsed()
    {
        var source = Source("2:env", 8);

        await source.LoadAsync(Cancellation);

        Assert.Equal(new TelegramSetup("2:env", 8), source.Current);
    }

    [Fact]
    public async Task Saving_TellsTheBotToStartAgainOnlyWhenSomethingChanged()
    {
        var source = Source();
        await source.LoadAsync(Cancellation);
        var before = source.Changed;

        await source.SaveAsync(new TelegramSetup("1:app", 7), Cancellation);
        var after = source.Changed;
        await source.LoadAsync(Cancellation);

        Assert.True(before.IsCancellationRequested);
        Assert.False(after.IsCancellationRequested);
        Assert.Equal(new TelegramSetup("1:app", 7), source.Current);
    }
}
