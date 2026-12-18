using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Ultron.Core.AI;
using Ultron.Core.Agents;
using Ultron.Core.Execution;
using Ultron.Core.Policies;
using Ultron.Core.Services;
using Ultron.Inference.LlamaCpp;

namespace Ultron.Desktop.Bootstrap;

/// <summary>
/// The desktop composition root. Godot owns presentation; the .NET host owns
/// application services, configuration, logging and their lifetimes.
/// </summary>
public static class UltronHostFactory
{
    public static IHost Build()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            ContentRootPath = AppContext.BaseDirectory,
            EnvironmentName = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? Environments.Production
        });

        builder.Configuration
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
            .AddEnvironmentVariables(prefix: "ULTRON_");

        builder.Logging.ClearProviders();
        builder.Logging.AddJsonConsole(options =>
        {
            options.IncludeScopes = true;
            options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffK ";
        });
        builder.Logging.AddProvider(new JsonLinesFileLoggerProvider(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ULTRON", "logs")));

        var policy = ReadPolicy(builder.Configuration);
        builder.Services.AddSingleton(policy);
        builder.Services.AddSingleton<TaskOrchestrator>();
        builder.Services.AddSingleton<ExecutionControl>();

        var inferenceProvider = CreateInferenceProvider(builder.Configuration);
        if (inferenceProvider is not null)
            builder.Services.AddSingleton<IInferenceProvider>(_ => inferenceProvider);

        builder.Services.AddSingleton(sp =>
        {
            var orchestrator = sp.GetRequiredService<TaskOrchestrator>();
            var autonomy = sp.GetRequiredService<AutonomyPolicy>();
            var executionControl = sp.GetRequiredService<ExecutionControl>();
            var provider = sp.GetService<IInferenceProvider>();
            var handlers = AgentSpecialtyCatalog.All.Select(specialty =>
                provider is null
                    ? (IAgentTaskHandler)new UnavailableAgentTaskHandler(
                        specialty.Role,
                        "Local inference is not configured. Configure a loopback llama.cpp endpoint.")
                    : new InferenceTaskHandler(specialty.Role, provider)).ToArray();

            return new TaskExecutionEngine(orchestrator, autonomy, handlers, executionControl);
        });

        builder.Services.AddSingleton(sp => new AgentDelegationCoordinator(
            sp.GetRequiredService<TaskOrchestrator>(),
            sp.GetRequiredService<TaskExecutionEngine>(),
            sp.GetRequiredService<AutonomyPolicy>()));

        if (inferenceProvider is not null)
        {
            builder.Services.AddSingleton(sp => new DirectorDelegationService(
                new InferenceDirectorTaskPlanner(sp.GetRequiredService<IInferenceProvider>()),
                sp.GetRequiredService<AgentDelegationCoordinator>(),
                sp.GetRequiredService<TaskOrchestrator>(),
                sp.GetRequiredService<AutonomyPolicy>()));
        }

        return builder.Build();
    }

    private static IInferenceProvider? CreateInferenceProvider(IConfiguration configuration)
    {
        var endpoint = configuration["Inference:LlamaCpp:BaseUrl"]
            ?? Environment.GetEnvironmentVariable("ULTRON_LLAMACPP_URL");
        if (string.IsNullOrWhiteSpace(endpoint)
            || !Uri.TryCreate(endpoint, UriKind.Absolute, out var serverUri)
            || !serverUri.IsLoopback
            || !string.Equals(serverUri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || !string.IsNullOrEmpty(serverUri.UserInfo)
            || !string.IsNullOrEmpty(serverUri.Query)
            || !string.IsNullOrEmpty(serverUri.Fragment))
            return null;

        var modelId = configuration["Inference:LlamaCpp:ModelId"]
            ?? Environment.GetEnvironmentVariable("ULTRON_LLAMACPP_MODEL");
        try
        {
            return new LlamaCppServerProvider(
                serverUri,
                string.IsNullOrWhiteSpace(modelId) ? "local-model" : modelId);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static AutonomyPolicy ReadPolicy(IConfiguration configuration)
    {
        var defaults = new AutonomyPolicy();
        return defaults with
        {
            AllowAutomaticPlanning = ReadBoolean(configuration, "Safety:AllowAutomaticPlanning", defaults.AllowAutomaticPlanning),
            AllowAutomaticDelegation = ReadBoolean(configuration, "Safety:AllowAutomaticDelegation", defaults.AllowAutomaticDelegation),
            AllowApprovedWorkspaceWrites = ReadBoolean(configuration, "Safety:AllowApprovedWorkspaceWrites", defaults.AllowApprovedWorkspaceWrites),
            RequireApprovalForExternalNetwork = ReadBoolean(configuration, "Safety:RequireApprovalForExternalNetwork", defaults.RequireApprovalForExternalNetwork),
            RequireApprovalForSoftwareInstallation = ReadBoolean(configuration, "Safety:RequireApprovalForSoftwareInstallation", defaults.RequireApprovalForSoftwareInstallation),
            RequireApprovalForDestructiveFileOperations = ReadBoolean(configuration, "Safety:RequireApprovalForDestructiveFileOperations", defaults.RequireApprovalForDestructiveFileOperations),
            AllowUnrestrictedShell = ReadBoolean(configuration, "Safety:AllowUnrestrictedShell", defaults.AllowUnrestrictedShell),
            MaxRetriesPerTask = ReadInteger(configuration, "Safety:MaxRetriesPerTask", defaults.MaxRetriesPerTask, 0, 10),
            MaxDelegationDepth = ReadInteger(configuration, "Safety:MaxDelegationDepth", defaults.MaxDelegationDepth, 1, 8),
            MaxDelegatedTasksPerTask = ReadInteger(configuration, "Safety:MaxDelegatedTasksPerTask", defaults.MaxDelegatedTasksPerTask, 1, 20),
            MaxActiveTasks = ReadInteger(configuration, "Safety:MaxActiveTasks", defaults.MaxActiveTasks, 1, 16)
        };
    }

    private static bool ReadBoolean(IConfiguration configuration, string key, bool fallback) =>
        bool.TryParse(configuration[key], out var value) ? value : fallback;

    private static int ReadInteger(
        IConfiguration configuration, string key, int fallback, int minimum, int maximum) =>
        int.TryParse(configuration[key], out var value) && value >= minimum && value <= maximum
            ? value
            : fallback;

    private sealed class UnavailableAgentTaskHandler(AgentRole role, string reason) : IAgentTaskHandler
    {
        public AgentRole Role { get; } = role;

        public Task<TaskExecutionResult> ExecuteAsync(
            TaskExecutionContext context,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new TaskExecutionResult(TaskExecutionOutcome.Waiting, Reason: reason));
        }
    }
}
