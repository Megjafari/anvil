using System.Text.Json.Serialization;
using Anvil.Api.Access;
using Anvil.Api.Credentials;
using Anvil.Api.Live;
using Anvil.Api.Persistence;
using Anvil.Api.Preview;
using Anvil.Api.Repositories;
using Anvil.Api.Reviews;
using Anvil.Api.Runner;
using Anvil.Api.Server;
using Anvil.Api.Sessions;
using Anvil.Api.Settings;
using Anvil.Api.Telegram;
using Anvil.Api.Terminal;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Anvil")
    ?? throw new InvalidOperationException("The connection string 'Anvil' is not configured.");

builder.Services.AddDbContext<AnvilDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddOptions<RunnerOptions>()
    .BindConfiguration(RunnerOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddHttpClient<IRunnerClient, RunnerClient>((services, http) =>
{
    var runner = services.GetRequiredService<IOptions<RunnerOptions>>().Value;
    http.BaseAddress = new Uri(runner.BaseUrl);
    http.Timeout = RunnerClient.Timeout;
    http.DefaultRequestHeaders.Add(RunnerClient.ApiKeyHeader, runner.ApiKey);
});

builder.Services.AddScoped<RepositoryService>();
builder.Services.AddScoped<GitHubRepositoryCatalog>();
builder.Services.AddScoped<SessionService>();
builder.Services.AddScoped<SessionStatusSync>();
builder.Services.AddSingleton<OrphanedContainerReport>();
builder.Services.AddSingleton<SessionLaunchQueue>();
builder.Services.AddSingleton<SessionEvents>();
builder.Services.AddSingleton<ISessionObserver, SignalRSessionObserver>();
builder.Services.AddHostedService<SessionLauncher>();
builder.Services.AddHostedService<SessionStatusMonitor>();
builder.Services.AddSingleton<NotificationSettingsStore>();
builder.Services.AddOptions<TelegramOptions>()
    .BindConfiguration(TelegramOptions.SectionName)
    .Validate(options => options.IsComplete, "Set both the Telegram bot token and the Telegram user id, or neither.")
    .Validate(options => options.HasValidWebUrl, "The web URL for Telegram links must be an http or https URL.")
    .Validate(options => options.NoticeDelayMinutes >= 0, "The Telegram notice delay cannot be negative.")
    .ValidateOnStart();

var telegram = builder.Configuration.GetSection(TelegramOptions.SectionName).Get<TelegramOptions>();
if (telegram is { IsEnabled: true, BotToken: { } botToken })
{
    builder.Services.AddHttpClient<ITelegramClient, TelegramBotApiClient>(http =>
        {
            http.BaseAddress = TelegramBotApiClient.BaseAddress(botToken);
            http.Timeout = TelegramBotApiClient.Timeout;
        })
        .RemoveAllLoggers();
    builder.Services.AddSingleton<TelegramNotifications>();
    builder.Services.AddSingleton<ISessionObserver>(services => services.GetRequiredService<TelegramNotifications>());
    builder.Services.AddSingleton<TelegramMessages>();
    builder.Services.AddScoped<TelegramCommands>();
    builder.Services.AddHostedService<TelegramBot>();
}

var access = builder.Configuration.GetSection(AccessOptions.SectionName).Get<AccessOptions>() ?? new AccessOptions();
builder.Services.AddTailscaleAccess(access);

builder.Services.AddSignalR()
    .AddJsonProtocol(options => options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton<WebSocketRelay>();
builder.Services.AddOptions<PreviewOptions>()
    .BindConfiguration(PreviewOptions.SectionName)
    .Validate(options => options.HasValidUrl, "The preview URL must be an http or https URL.")
    .ValidateOnStart();
builder.Services.AddSingleton<SessionPreview>();
builder.Services.AddHttpForwarder();
var preview = builder.Configuration.GetSection(PreviewOptions.SectionName).Get<PreviewOptions>() ?? new PreviewOptions();
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AnvilDbContext>();
    await db.Database.MigrateAsync();
    await app.Services.GetRequiredService<NotificationSettingsStore>().LoadAsync(db, CancellationToken.None);
}

app.UseExceptionHandler();
app.UseSessionPreview(preview.Port);
app.RefuseOtherSites();
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30) });
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

if (!access.IsRestricted)
{
    app.Logger.LogWarning("Access:AllowedUsers is empty, so anyone who reaches the web app can use Anvil");
}

app.MapGet("/healthz", () => TypedResults.Ok()).AllowAnonymous();
app.MapGroup("/api")
    .MapAccessEndpoints()
    .MapRepositoryEndpoints()
    .MapSessionEndpoints()
    .MapRunEndpoints()
    .MapCheckpointEndpoints()
    .MapReviewEndpoints()
    .MapTerminalEndpoints()
    .MapPreviewEndpoints()
    .MapServerEndpoints()
    .MapCredentialEndpoints()
    .MapSettingsEndpoints();
app.MapHub<SessionHub>(SessionHub.Path);

await app.RunAsync();

public partial class Program;
