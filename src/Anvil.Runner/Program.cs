using Anvil.Runner.Api;
using Anvil.Runner.Docker;
using Anvil.Runner.Sessions;
using Docker.DotNet;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<RunnerApiOptions>()
    .BindConfiguration(RunnerApiOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<SessionContainerOptions>()
    .BindConfiguration(SessionContainerOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton<IDockerClient>(_ => new DockerClientBuilder().Build());
builder.Services.AddSingleton<SessionContainerSpecification>();
builder.Services.AddSingleton<AgentNetwork>();
builder.Services.AddSingleton<ISessionRuntime, DockerSessionRuntime>();

var app = builder.Build();

app.MapGet("/healthz", () => TypedResults.Ok());
app.MapSessionEndpoints();

app.Run();

public partial class Program;
