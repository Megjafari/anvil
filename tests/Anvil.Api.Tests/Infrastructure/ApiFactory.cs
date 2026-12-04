using Anvil.Api.Runner;
using Anvil.Api.Sessions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;

namespace Anvil.Api.Tests.Infrastructure;

public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();

    internal FakeRunnerClient Runner { get; } = new();

    public async ValueTask InitializeAsync() => await _postgres.StartAsync();

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Anvil", _postgres.GetConnectionString());
        builder.UseSetting("Runner:BaseUrl", "http://runner.test");
        builder.UseSetting("Runner:ApiKey", "test-runner-key-that-is-long-enough-to-pass");
        builder.ConfigureServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IRunnerClient>(Runner));
            services.RemoveAll<IHostedService>();
            services.AddHostedService<SessionLauncher>();
        });
        ConfigureAnvil(builder);
    }

    protected virtual void ConfigureAnvil(IWebHostBuilder builder)
    {
    }
}
