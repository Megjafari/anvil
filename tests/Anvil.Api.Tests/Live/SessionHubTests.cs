using System.Text.Json.Serialization;
using System.Threading.Channels;
using Anvil.Api.Live;
using Anvil.Api.Sessions;
using Anvil.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace Anvil.Api.Tests.Live;

public sealed class SessionHubTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());
    private readonly Channel<SessionResponse> _changes = Channel.CreateUnbounded<SessionResponse>();
    private readonly Channel<Guid> _deletions = Channel.CreateUnbounded<Guid>();
    private HubConnection _connection = null!;

    public async ValueTask InitializeAsync()
    {
        _connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, SessionHub.Path), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
            })
            .AddJsonProtocol(options => options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .Build();
        _connection.On<SessionResponse>(nameof(ISessionClient.SessionChanged), session => _changes.Writer.TryWrite(session));
        _connection.On<Guid>(nameof(ISessionClient.SessionDeleted), id => _deletions.Writer.TryWrite(id));
        await _connection.StartAsync(Cancellation);
    }

    public async ValueTask DisposeAsync() => await _connection.DisposeAsync();

    [Fact]
    public async Task Start_PublishesStartingThenRunning()
    {
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);

        Assert.Equal(SessionState.Starting, (await NextChangeOfAsync(session.Id)).State);
        Assert.Equal(SessionState.Running, (await NextChangeOfAsync(session.Id)).State);
    }

    [Fact]
    public async Task FailedStart_PublishesTheReason()
    {
        var repository = await _api.RegisterRepositoryAsync();
        factory.Runner.CheckoutFailure = "Could not fetch the repository.";
        SessionResponse session;
        try
        {
            session = await _api.StartSessionAsync(repository.Id);
        }
        finally
        {
            factory.Runner.CheckoutFailure = null;
        }

        await NextChangeOfAsync(session.Id);
        var failed = await NextChangeOfAsync(session.Id);

        Assert.Equal(SessionState.Failed, failed.State);
        Assert.Equal("Could not fetch the repository.", failed.FailureReason);
    }

    [Fact]
    public async Task Sync_PublishesNewActivity()
    {
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);
        await NextChangeOfAsync(session.Id);
        await NextChangeOfAsync(session.Id);
        factory.Runner.ReportActivity(session.Id, "WaitingForInput");

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SessionStatusSync>().SyncAsync(Cancellation);
        }

        Assert.Equal(SessionActivity.WaitingForInput, (await NextChangeOfAsync(session.Id)).Activity);
    }

    [Fact]
    public async Task Delete_PublishesTheRemovedSession()
    {
        var session = await _api.StartSessionAsync((await _api.RegisterRepositoryAsync()).Id);

        await _api.Http.DeleteAsync($"/api/sessions/{session.Id}", Cancellation);

        Assert.Equal(session.Id, await _deletions.Reader.ReadAsync(Cancellation).AsTask().WaitAsync(TimeSpan.FromSeconds(10), Cancellation));
    }

    private async Task<SessionResponse> NextChangeOfAsync(Guid id)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        await foreach (var change in _changes.Reader.ReadAllAsync(timeout.Token))
        {
            if (change.Id == id)
            {
                return change;
            }
        }

        throw new InvalidOperationException("The hub stopped sending changes.");
    }
}
