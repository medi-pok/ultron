using System.Collections.Concurrent;
using Godot;
using Ultron.Core.AI;
using Ultron.Core.Agents;
using Ultron.Core.Execution;
using Ultron.Core.Policies;
using Ultron.Core.Services;
using Ultron.Core.Tasks;
using Ultron.Inference.LlamaCpp;
using Ultron.Infrastructure.Persistence;

namespace Ultron.Desktop;

/// <summary>
/// Native Control-based ULTRON command center. The interface reflects actual
/// TaskOrchestrator state and never invents model connectivity or task progress.
/// </summary>
public partial class Main : Control
{
    private sealed record AgentCardView(
        AgentProfile Profile,
        Label StateLabel,
        Label TaskLabel);

    private sealed record TaskListView(VBoxContainer Container, bool IsTaskBoard);

    private sealed class InferenceUnavailableHandler(AgentRole role, string reason) : IAgentTaskHandler
    {
        public AgentRole Role { get; } = role;

        public Task<TaskExecutionResult> ExecuteAsync(
            TaskExecutionContext context,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new TaskExecutionResult(
                TaskExecutionOutcome.Waiting,
                Reason: reason));
        }
    }

    private static readonly Color Background = new("#080f1b");
    private static readonly Color Surface = new("#111d2d");
    private static readonly Color SurfaceRaised = new("#17263a");
    private static readonly Color Border = new("#263b55");
    private static readonly Color TextPrimary = new("#e7eef8");
    private static readonly Color TextMuted = new("#8fa3bb");
    private static readonly Color Accent = new("#46d7e8");
    private static readonly Color Green = new("#51d6a0");
    private static readonly Color Amber = new("#f4bd62");
    private static readonly Color Red = new("#ff7185");

    private readonly TaskOrchestrator _orchestrator;
    private readonly SqliteCoreTaskMutationPersistence _taskPersistence;
    private readonly AutonomyPolicy _policy = new();
    private readonly ExecutionControl _executionControl = new();
    private readonly CancellationTokenSource _lifetimeCancellation = new();
    private readonly IInferenceProvider? _inferenceProvider;
    private readonly TaskExecutionEngine _executionEngine;
    private readonly DirectorDelegationService? _directorDelegationService;
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _taskCancellations = new();
    private readonly ConcurrentQueue<string> _pendingActivity = new();
    private readonly Queue<string> _activityFeed = new();
    private readonly List<AgentCardView> _agentCardViews = [];
    private readonly List<TaskListView> _taskListViews = [];
    private readonly List<VBoxContainer> _activityListViews = [];
    private readonly List<Label> _metricValues = [];
    private readonly List<Label> _pipelineValues = [];
    private readonly List<Label> _modelStatusLabels = [];
    private readonly Dictionary<string, Control> _pages = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Button> _navigationButtons = new(StringComparer.OrdinalIgnoreCase);
    private IsometricWorld? _isometricWorld;

    private VBoxContainer _pageHost = null!;
    private TextEdit _taskBriefInput = null!;
    private OptionButton _taskStatusFilter = null!;
    private Button _pauseButton = null!;
    private Button _emergencyStopButton = null!;
    private Label _headerStatus = null!;
    private Label _modelSummary = null!;
    private double _refreshElapsed;
    private volatile bool _inferenceReady;
    private volatile bool _inferenceFailed;
    private bool _uiReady;
    private bool _uiDirty = true;

    public Main()
    {
        var databasePath = System.IO.Path.Combine(OS.GetUserDataDir(), "ultron.db");
        _taskPersistence = new SqliteCoreTaskMutationPersistence(databasePath);
        _orchestrator = new TaskOrchestrator(
            events: null,
            persistence: _taskPersistence);
        _inferenceProvider = CreateInferenceProvider();
        _executionEngine = new TaskExecutionEngine(
            _orchestrator,
            _policy,
            CreateSpecialistHandlers(_inferenceProvider),
            _executionControl);
        var delegationCoordinator = new AgentDelegationCoordinator(
            _orchestrator,
            _executionEngine,
            _policy);

        if (_inferenceProvider is not null)
        {
            _directorDelegationService = new DirectorDelegationService(
                new InferenceDirectorTaskPlanner(_inferenceProvider),
                delegationCoordinator,
                _orchestrator,
                _policy);
        }
    }

    public override void _Ready()
    {
        GetWindow().Title = "ULTRON | Personal AI Command Center";
        GetWindow().Size = new Vector2I(1600, 1000);
        GetWindow().MinSize = new Vector2I(1120, 720);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _orchestrator.TaskChanged += OnTaskChanged;
        LoadPersistedActivity();

        RegisterAgent("director", "Director", AgentRole.Director);
        RegisterAgent("researcher", "Researcher", AgentRole.Researcher);
        RegisterAgent("engineer", "Engineer", AgentRole.Engineer);
        RegisterAgent("analyst", "Analyst", AgentRole.Analyst);
        RegisterAgent("inspector", "Inspector", AgentRole.Inspector);
        RegisterAgent("archivist", "Archivist", AgentRole.Archivist);

        BuildInterface();
        AddActivity("Command center initialized. Six registered specialist profiles are available.");
        if (_inferenceProvider is null)
        {
            AddActivity("Local inference is not configured. Task requests will remain visibly waiting.");
        }
        else if (_inferenceProvider is ManagedLlamaCppInferenceProvider managedProvider)
        {
            AddActivity("Starting the local llama.cpp server. Waiting for its loopback health check.");
            _ = StartLocalInferenceAsync(managedProvider);
        }
        else
        {
            AddActivity("A loopback llama.cpp endpoint is configured. Connectivity is verified only when a task runs.");
        }
        _uiReady = true;
        RefreshInterface();
    }

    public override void _Process(double delta)
    {
        var activityChanged = DrainActivity();
        _refreshElapsed += delta;
        if (_uiReady && (_uiDirty || activityChanged) && _refreshElapsed >= 0.15)
        {
            _refreshElapsed = 0;
            _uiDirty = false;
            RefreshInterface();
        }
    }

    public override void _ExitTree()
    {
        _lifetimeCancellation.Cancel();
        _executionControl.EmergencyStop();
        foreach (var pair in _taskCancellations.ToArray())
        {
            try { pair.Value.Cancel(); }
            catch (ObjectDisposedException) { }
        }

        _orchestrator.TaskChanged -= OnTaskChanged;
        _executionControl.Dispose();
        if (_inferenceProvider is IDisposable disposableProvider)
            disposableProvider.Dispose();
    }

    private void LoadPersistedActivity()
    {
        try
        {
            foreach (var item in _taskPersistence.ReadRecentEvents(10))
            {
                _activityFeed.Enqueue(
                    $"{item.OccurredAtUtc.ToLocalTime():HH:mm:ss}  {item.Summary}");
            }
            _uiDirty = true;
        }
        catch (Exception exception)
        {
            AddActivity($"Persisted activity history unavailable ({exception.GetType().Name}).");
        }
    }

    private static IInferenceProvider? CreateInferenceProvider()
    {
        var executablePath = System.Environment.GetEnvironmentVariable("ULTRON_LLAMACPP_SERVER");
        var modelPath = System.Environment.GetEnvironmentVariable("ULTRON_GGUF_MODEL");
        if (!string.IsNullOrWhiteSpace(executablePath)
            && !string.IsNullOrWhiteSpace(modelPath))
        {
            var portValue = System.Environment.GetEnvironmentVariable("ULTRON_LLAMACPP_PORT");
            var contextValue = System.Environment.GetEnvironmentVariable("ULTRON_LLAMACPP_CONTEXT");
            var port = int.TryParse(portValue, out var configuredPort) ? configuredPort : 8080;
            var contextSize = int.TryParse(contextValue, out var configuredContext) ? configuredContext : 4096;
            try
            {
                return new ManagedLlamaCppInferenceProvider(
                    executablePath, modelPath, port, contextSize);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        // Compatibility path for an already-running local llama.cpp server.
        var endpoint = System.Environment.GetEnvironmentVariable("ULTRON_LLAMACPP_URL");
        if (string.IsNullOrWhiteSpace(endpoint)
            || !Uri.TryCreate(endpoint, UriKind.Absolute, out var serverUri)
            || !serverUri.IsLoopback
            || !string.Equals(serverUri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || !string.IsNullOrEmpty(serverUri.UserInfo)
            || !string.IsNullOrEmpty(serverUri.Query)
            || !string.IsNullOrEmpty(serverUri.Fragment))
            return null;

        try
        {
            var modelId = System.Environment.GetEnvironmentVariable("ULTRON_LLAMACPP_MODEL");
            return new LlamaCppServerProvider(
                serverUri,
                string.IsNullOrWhiteSpace(modelId) ? "local-model" : modelId);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private async Task StartLocalInferenceAsync(ManagedLlamaCppInferenceProvider provider)
    {
        try
        {
            await provider.StartAsync(_lifetimeCancellation.Token);
            _inferenceReady = true;
            AddActivity("Local llama.cpp server is healthy on loopback. Inference is ready.");
        }
        catch (OperationCanceledException)
        {
            _inferenceReady = false;
            AddActivity("Local llama.cpp startup was cancelled.");
        }
        catch (Exception)
        {
            _inferenceReady = false;
            _inferenceFailed = true;
            AddActivity("Local llama.cpp startup failed. Check the configured executable, GGUF model and local diagnostics.");
        }

        // Activity is queued and consumed by Godot's main-thread _Process loop.
    }

    private static IReadOnlyList<IAgentTaskHandler> CreateSpecialistHandlers(IInferenceProvider? provider) =>
        AgentSpecialtyCatalog.All.Select(specialty =>
            provider is null
                ? (IAgentTaskHandler)new InferenceUnavailableHandler(
                    specialty.Role,
                    "No valid local llama.cpp server is configured. Set ULTRON_LLAMACPP_URL to a loopback address.")
                : new InferenceTaskHandler(specialty.Role, provider)).ToArray();

    private void RegisterAgent(string id, string name, AgentRole role)
    {
        var specialty = AgentSpecialtyCatalog.Get(role);
        _orchestrator.RegisterAgent(new AgentProfile(
            id, name, role, specialty.Skills,
            new HashSet<string>(StringComparer.Ordinal)));
    }

    private void BuildInterface()
    {
        var shell = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        shell.AddThemeConstantOverride("separation", 0);
        shell.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(shell);
        shell.AddChild(BuildTopBar());

        var body = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        body.AddThemeConstantOverride("separation", 0);
        shell.AddChild(body);
        body.AddChild(BuildSidebar());

        var contentSurface = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        contentSurface.AddThemeStyleboxOverride("panel", Flat(Background, Background, 0, 0));
        body.AddChild(contentSurface);

        var contentMargin = Margins(24, 22, 24, 18);
        contentSurface.AddChild(contentMargin);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        contentMargin.AddChild(scroll);

        _pageHost = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _pageHost.AddThemeConstantOverride("separation", 18);
        scroll.AddChild(_pageHost);

        BuildPages();
        ShowPage("Overview");
    }

    private Control BuildTopBar()
    {
        var bar = new PanelContainer { CustomMinimumSize = new Vector2(0, 76) };
        bar.AddThemeStyleboxOverride("panel", Flat(new Color("#0d1726"), Border, 0, 1));
        var margin = Margins(24, 12, 24, 12);
        bar.AddChild(margin);

        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 14);
        margin.AddChild(row);

        var brand = NewColumn(1);
        brand.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        brand.AddChild(Text("ULTRON", 22, TextPrimary, true));
        brand.AddChild(Text("PERSONAL INTELLIGENCE SYSTEM", 9, TextMuted, true));
        row.AddChild(brand);

        var coreChip = Text("●  CORE ONLINE", 11, Green, true);
        coreChip.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(coreChip);

        var divider = new PanelContainer { CustomMinimumSize = new Vector2(1, 32) };
        divider.AddThemeStyleboxOverride("panel", Flat(Border, Border, 0, 0));
        row.AddChild(divider);

        _headerStatus = Text(
            _inferenceProvider is null ? "LOCAL MODEL  /  NOT CONFIGURED" : "LOCAL MODEL  /  CONFIGURED",
            10,
            _inferenceProvider is null ? Amber : Accent,
            true);
        _headerStatus.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(_headerStatus);
        return bar;
    }

    private Control BuildSidebar()
    {
        var sidebar = new PanelContainer
        {
            CustomMinimumSize = new Vector2(218, 0),
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        sidebar.AddThemeStyleboxOverride("panel", Flat(new Color("#0d1726"), Border, 0, 1));
        var margin = Margins(14, 22, 14, 16);
        sidebar.AddChild(margin);

        var column = NewColumn(9);
        column.SizeFlagsVertical = SizeFlags.ExpandFill;
        margin.AddChild(column);
        column.AddChild(Text("WORKSPACE", 10, TextMuted, true));
        AddNavigation(column, "Overview");
        AddNavigation(column, "World");
        AddNavigation(column, "Agents");
        AddNavigation(column, "Tasks");
        AddNavigation(column, "Models");
        AddNavigation(column, "Activity");
        AddNavigation(column, "Settings");

        column.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        var controls = NewColumn(6);
        controls.AddChild(Text("EXECUTION CONTROL", 9, TextMuted, true));
        _pauseButton = ActionButton("PAUSE DISPATCH", false);
        _pauseButton.Pressed += ToggleDispatchPause;
        controls.AddChild(_pauseButton);
        _emergencyStopButton = ActionButton("EMERGENCY STOP", true);
        _emergencyStopButton.Pressed += TriggerEmergencyStop;
        controls.AddChild(_emergencyStopButton);
        column.AddChild(controls);
        column.AddChild(Text("ULTRON DESKTOP  /  0.2", 9, new Color("#61758e")));
        return sidebar;
    }

    private void AddNavigation(VBoxContainer parent, string name)
    {
        var button = new Button
        {
            Text = "  " + name,
            CustomMinimumSize = new Vector2(0, 42),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            FocusMode = Control.FocusModeEnum.All
        };
        button.AddThemeFontSizeOverride("font_size", 12);
        button.AddThemeStyleboxOverride("focus", Flat(new Color("#17283b"), Accent, 8, 2));
        button.Pressed += () => ShowPage(name);
        _navigationButtons[name] = button;
        parent.AddChild(button);
    }

    private void BuildPages()
    {
        _pages["Overview"] = BuildOverviewPage();
        _pages["World"] = BuildWorldPage();
        _pages["Agents"] = BuildAgentsPage();
        _pages["Tasks"] = BuildTasksPage();
        _pages["Models"] = BuildModelsPage();
        _pages["Activity"] = BuildActivityPage();
        _pages["Settings"] = BuildSettingsPage();

        foreach (var page in _pages.Values)
        {
            page.Visible = false;
            _pageHost.AddChild(page);
        }
    }

    private Control BuildWorldPage()
    {
        var page = NewColumn(14);
        page.AddChild(PageHeader(
            "Isometric Office",
            "Office preview. Persona motion is ambient; task-linked movement will follow real Core events."));

        var frame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(0, 690),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        frame.AddThemeStyleboxOverride("panel", Flat(new Color("#090b28"), Accent, 12, 1));
        var viewport = new SubViewport
        {
            Size = new Vector2I(1400, 780),
            HandleInputLocally = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        var worldScene = GD.Load<PackedScene>("res://Scenes/IsometricWorld.tscn").Instantiate();
        _isometricWorld = worldScene as IsometricWorld;
        viewport.AddChild(worldScene);
        var display = new SubViewportContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Stretch = true
        };
        display.AddChild(viewport);
        frame.AddChild(display);
        page.AddChild(frame);
        return page;
    }

    private Control BuildOverviewPage()
    {
        var page = NewColumn(18);
        page.AddChild(PageHeader(
            "Command Center",
            "Your personal AI operations workspace. Monitor agents, dispatch work and inspect every state change."));

        var composer = new PanelContainer();
        composer.AddThemeStyleboxOverride("panel", Flat(new Color("#10253a"), new Color("#1d5970"), 14, 1));
        var composerMargin = Margins(18, 16, 18, 16);
        composer.AddChild(composerMargin);
        var composerColumn = NewColumn(10);
        composerMargin.AddChild(composerColumn);
        composerColumn.AddChild(Text("WHAT SHOULD ULTRON WORK ON?", 10, Accent, true));

        _taskBriefInput = new TextEdit
        {
            CustomMinimumSize = new Vector2(0, 78),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            PlaceholderText = "Describe a research, engineering or analysis task..."
        };
        _taskBriefInput.AddThemeFontSizeOverride("font_size", 13);
        _taskBriefInput.AddThemeColorOverride("font_color", TextPrimary);
        _taskBriefInput.AddThemeStyleboxOverride("normal", Flat(new Color("#0b1726"), Border, 9, 1));
        _taskBriefInput.AddThemeStyleboxOverride("focus", Flat(new Color("#0b1726"), Accent, 9, 1));
        composerColumn.AddChild(_taskBriefInput);

        var composerActions = new HBoxContainer();
        composerActions.AddThemeConstantOverride("separation", 10);
        var planButton = ActionButton("PLAN & DELEGATE", false, true);
        planButton.Pressed += CreateResearchTask;
        composerActions.AddChild(planButton);
        var cancelButton = ActionButton("CANCEL LATEST", false);
        cancelButton.Pressed += CancelLatestTask;
        composerActions.AddChild(cancelButton);
        composerActions.AddChild(Text(
            _inferenceProvider is null
                ? "Requests wait until a local model endpoint is configured."
                : "Planning uses the configured local inference endpoint.",
            10, TextMuted));
        composerColumn.AddChild(composerActions);
        page.AddChild(composer);

        var metrics = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        metrics.AddThemeConstantOverride("h_separation", 12);
        metrics.AddThemeConstantOverride("v_separation", 12);
        AddMetric(metrics, "REGISTERED AGENTS", "6");
        AddMetric(metrics, "TOTAL TASKS", "0");
        AddMetric(metrics, "IN PROGRESS", "0");
        AddMetric(metrics, "WAITING / APPROVAL", "0");
        page.AddChild(metrics);

        var pipeline = new GridContainer { Columns = 5, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        pipeline.AddThemeConstantOverride("h_separation", 9);
        pipeline.AddThemeConstantOverride("v_separation", 9);
        AddPipelineStage(pipeline, "01  INTAKE");
        AddPipelineStage(pipeline, "02  DIRECTOR");
        AddPipelineStage(pipeline, "03  SPECIALISTS");
        AddPipelineStage(pipeline, "04  INSPECTOR");
        AddPipelineStage(pipeline, "05  COMPLETED");
        page.AddChild(SectionPanel(
            "EXECUTION PIPELINE",
            "Counts show records that reached each stage; stages can overlap as a request progresses.",
            pipeline));

        var columns = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 14);
        var left = NewColumn(14);
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        left.SizeFlagsStretchRatio = 1.65f;
        left.AddChild(SectionPanel(
            "AI WORKFORCE",
            "Six specialist profiles with live Core task state.",
            CreateAgentGrid(3)));
        var overviewTasks = NewColumn(8);
        _taskListViews.Add(new TaskListView(overviewTasks, false));
        left.AddChild(SectionPanel("RECENT TASKS", "Latest work and its current status.", overviewTasks));
        columns.AddChild(left);

        var right = NewColumn(14);
        right.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        right.SizeFlagsStretchRatio = 1f;
        var modelBox = NewColumn(8);
        _modelSummary = Text("", 12, TextPrimary, true);
        modelBox.AddChild(_modelSummary);
        modelBox.AddChild(Text(
            "Configuration is not a health check. A task run is required to verify server connectivity.",
            10, TextMuted));
        right.AddChild(SectionPanel("INTELLIGENCE CORE", "Local inference provider", modelBox));

        var overviewActivity = NewColumn(7);
        _activityListViews.Add(overviewActivity);
        right.AddChild(SectionPanel("LIVE ACTIVITY", "Chronological Core lifecycle events.", overviewActivity));
        columns.AddChild(right);
        page.AddChild(columns);
        return page;
    }

    private Control BuildAgentsPage()
    {
        var page = NewColumn(18);
        page.AddChild(PageHeader(
            "Agent Workforce",
            "Specialist roles registered in Core. Their displayed state comes from assigned tasks."));
        page.AddChild(CreateAgentGrid(2));
        page.AddChild(SectionPanel(
            "ROLE MODEL",
            "Director plans and delegates; specialist roles perform bounded tasks; Inspector reviews completed delegation.",
            Text("These are registered specialist profiles using the shared configured inference provider, not six separate model processes.", 11, TextMuted)));
        return page;
    }

    private Control BuildTasksPage()
    {
        var page = NewColumn(18);
        page.AddChild(PageHeader(
            "Task Operations",
            "Inspect queued, assigned, running, waiting, approval and completed work."));
        var filterRow = new HBoxContainer();
        filterRow.AddThemeConstantOverride("separation", 10);
        filterRow.AddChild(Text("SHOW", 9, TextMuted, true));
        _taskStatusFilter = new OptionButton
        {
            CustomMinimumSize = new Vector2(210, 36),
            FocusMode = Control.FocusModeEnum.All
        };
        _taskStatusFilter.AddItem("ALL TASKS");
        _taskStatusFilter.AddItem("ACTIVE");
        _taskStatusFilter.AddItem("WAITING / APPROVAL");
        _taskStatusFilter.AddItem("COMPLETED");
        _taskStatusFilter.AddItem("FAILED / CANCELLED");
        _taskStatusFilter.Select(0);
        _taskStatusFilter.AddThemeFontSizeOverride("font_size", 10);
        _taskStatusFilter.AddThemeStyleboxOverride("normal", Flat(SurfaceRaised, Border, 8, 1));
        _taskStatusFilter.AddThemeStyleboxOverride("hover", Flat(SurfaceRaised.Lightened(0.08f), Border, 8, 1));
        _taskStatusFilter.AddThemeStyleboxOverride("focus", Flat(SurfaceRaised, Accent, 8, 2));
        _taskStatusFilter.AddThemeColorOverride("font_color", TextPrimary);
        _taskStatusFilter.ItemSelected += _ => _uiDirty = true;
        filterRow.AddChild(_taskStatusFilter);
        page.AddChild(filterRow);

        var taskList = NewColumn(9);
        _taskListViews.Add(new TaskListView(taskList, true));
        page.AddChild(SectionPanel("TASK REGISTER", "Source: TaskOrchestrator in this application session. Up to 100 most recent matching records.", taskList));
        page.AddChild(Text(
            "WAITING means a provider or dependency is unavailable. NEEDS APPROVAL means an operator decision is required. No simulated completion is displayed.",
            10, TextMuted));
        return page;
    }

    private Control BuildModelsPage()
    {
        var page = NewColumn(18);
        page.AddChild(PageHeader(
            "Model & Inference",
            "Configure the local llama.cpp endpoint outside the application, then restart ULTRON."));
        var provider = NewColumn(12);
        var status = Text("", 14, TextPrimary, true);
        _modelStatusLabels.Add(status);
        provider.AddChild(status);
        provider.AddChild(Text(
            "Environment variable: ULTRON_LLAMACPP_URL\nExample: http://127.0.0.1:8080\nOptional label: ULTRON_LLAMACPP_MODEL",
            11, TextMuted));
        provider.AddChild(Text(
            "The provider accepts loopback endpoints only. Endpoint secrets and query strings are never displayed.",
            10, Amber));
        page.AddChild(SectionPanel("LOCAL PROVIDER", "Configuration status", provider));

        var routing = NewColumn(8);
        routing.AddChild(Text("CURRENT ROUTING", 12, TextPrimary, true));
        routing.AddChild(Text(
            "Director planning and specialist inference share the configured provider. Specialist profiles do not imply separate model instances.",
            11, TextMuted));
        routing.AddChild(Text(
            "GGUF import, model downloads, VRAM estimation and model switching are not implemented in this UI build.",
            10, Amber));
        page.AddChild(SectionPanel("MODEL ARCHITECTURE", "Implemented versus planned capabilities", routing));
        return page;
    }

    private Control BuildActivityPage()
    {
        var page = NewColumn(18);
        page.AddChild(PageHeader(
            "Activity Timeline",
            "A live event trail from task lifecycle changes and operator actions."));
        var activity = NewColumn(8);
        _activityListViews.Add(activity);
        page.AddChild(SectionPanel("EVENT STREAM", "Newest first; the in-memory feed retains the latest 10 entries.", activity));
        return page;
    }

    private Control BuildSettingsPage()
    {
        var page = NewColumn(18);
        page.AddChild(PageHeader(
            "System Settings",
            "Bounded execution controls and the current autonomy policy."));
        var policy = NewColumn(10);
        policy.AddChild(Text($"Automatic delegation: {(_policy.AllowAutomaticDelegation ? "ENABLED" : "DISABLED")}", 12, TextPrimary, true));
        policy.AddChild(Text($"Maximum active tasks: {_policy.MaxActiveTasks}", 11, TextMuted));
        policy.AddChild(Text($"Maximum delegated tasks per task: {_policy.MaxDelegatedTasksPerTask}", 11, TextMuted));
        policy.AddChild(Text($"Maximum delegation depth: {_policy.MaxDelegationDepth}", 11, TextMuted));
        page.AddChild(SectionPanel("AUTONOMY POLICY", "Values loaded from Core policy defaults.", policy));

        var safety = NewColumn(8);
        safety.AddChild(Text("PAUSE DISPATCH", 11, TextPrimary, true));
        safety.AddChild(Text(
            "Holds new work at the execution gate; it does not forcibly stop handlers already running.",
            10, TextMuted));
        safety.AddChild(Text("EMERGENCY STOP", 11, Red, true));
        safety.AddChild(Text(
            "Signals cancellation and remains latched until the application is restarted.",
            10, TextMuted));
        page.AddChild(SectionPanel("OPERATOR CONTROLS", "Execution behavior", safety));
        return page;
    }

    private GridContainer CreateAgentGrid(int columns)
    {
        var grid = new GridContainer
        {
            Columns = columns,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 12);
        foreach (var agent in _orchestrator.Agents)
            grid.AddChild(CreateAgentCard(agent));
        return grid;
    }

    private Control CreateAgentCard(AgentProfile agent)
    {
        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(0, 128),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        card.AddThemeStyleboxOverride("panel", Flat(SurfaceRaised, Border, 12, 1));
        var column = NewColumn(7);
        var margin = Margins(13, 12, 13, 12);
        card.AddChild(margin);
        margin.AddChild(column);

        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 10);
        var avatar = new PanelContainer { CustomMinimumSize = new Vector2(38, 38) };
        var avatarColor = RoleColor(agent.Role);
        avatar.AddThemeStyleboxOverride("panel", Flat(new Color(avatarColor, 0.16f), avatarColor, 10, 1));
        var initials = Text(GetInitials(agent.DisplayName), 13, avatarColor, true);
        initials.HorizontalAlignment = HorizontalAlignment.Center;
        initials.VerticalAlignment = VerticalAlignment.Center;
        avatar.AddChild(initials);
        top.AddChild(avatar);

        var names = NewColumn(2);
        names.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        names.AddChild(Text(agent.DisplayName, 13, TextPrimary, true));
        names.AddChild(Text(agent.Role.ToString().ToUpperInvariant(), 9, TextMuted));
        top.AddChild(names);

        var state = Text("IDLE", 9, TextMuted, true);
        state.HorizontalAlignment = HorizontalAlignment.Right;
        top.AddChild(state);
        column.AddChild(top);

        var currentTask = Text("No active assignment", 10, TextMuted);
        currentTask.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(currentTask);
        _agentCardViews.Add(new AgentCardView(agent, state, currentTask));
        return card;
    }

    private void AddMetric(GridContainer parent, string caption, string initialValue)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        panel.AddThemeStyleboxOverride("panel", Flat(Surface, Border, 11, 1));
        var column = NewColumn(5);
        var margin = Margins(14, 12, 14, 12);
        panel.AddChild(margin);
        margin.AddChild(column);
        column.AddChild(Text(caption, 9, TextMuted, true));
        var value = Text(initialValue, 25, TextPrimary, true);
        column.AddChild(value);
        _metricValues.Add(value);
        parent.AddChild(panel);
    }

    private void AddPipelineStage(GridContainer parent, string caption)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        panel.AddThemeStyleboxOverride("panel", Flat(new Color("#122338"), Border, 10, 1));
        var column = NewColumn(4);
        var margin = Margins(10, 9, 10, 9);
        panel.AddChild(margin);
        margin.AddChild(column);
        column.AddChild(Text(caption, 8, TextMuted, true));
        var count = Text("0", 22, TextPrimary, true);
        column.AddChild(count);
        _pipelineValues.Add(count);
        parent.AddChild(panel);
    }

    private static Control SectionPanel(string title, string subtitle, Control content)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        panel.AddThemeStyleboxOverride("panel", Flat(Surface, Border, 12, 1));
        var column = NewColumn(11);
        var margin = Margins(16, 14, 16, 14);
        panel.AddChild(margin);
        margin.AddChild(column);
        var heading = NewColumn(3);
        heading.AddChild(Text(title, 11, TextPrimary, true));
        heading.AddChild(Text(subtitle, 9, TextMuted));
        column.AddChild(heading);
        column.AddChild(content);
        return panel;
    }

    private static Control PageHeader(string title, string subtitle)
    {
        var column = NewColumn(4);
        column.AddChild(Text(title, 27, TextPrimary, true));
        column.AddChild(Text(subtitle, 11, TextMuted));
        return column;
    }

    private void ShowPage(string name)
    {
        if (!_pages.TryGetValue(name, out var selected))
            return;

        foreach (var pair in _pages)
            pair.Value.Visible = pair.Key.Equals(name, StringComparison.OrdinalIgnoreCase);

        foreach (var pair in _navigationButtons)
        {
            var active = pair.Key.Equals(name, StringComparison.OrdinalIgnoreCase);
            pair.Value.AddThemeStyleboxOverride("normal", Flat(
                active ? new Color("#17344a") : new Color("#0d1726"),
                active ? new Color("#286078") : new Color("#0d1726"), 8, 1));
            pair.Value.AddThemeStyleboxOverride("hover", Flat(new Color("#17283b"), Border, 8, 1));
            pair.Value.AddThemeStyleboxOverride("focus", Flat(new Color("#17283b"), Accent, 8, 2));
            pair.Value.AddThemeColorOverride("font_color", active ? Accent : TextMuted);
        }

        selected.QueueRedraw();
    }

    private void RefreshInterface()
    {
        var tasks = _orchestrator.Tasks.ToArray();
        if (_metricValues.Count >= 4)
        {
            _metricValues[0].Text = _orchestrator.Agents.Count.ToString();
            _metricValues[1].Text = tasks.Length.ToString();
            _metricValues[2].Text = tasks.Count(task => task.Status == WorkItemStatus.Running).ToString();
            _metricValues[3].Text = tasks.Count(task =>
                task.Status is WorkItemStatus.Waiting or WorkItemStatus.NeedsApproval).ToString();
        }

        if (_pipelineValues.Count >= 5)
        {
            _pipelineValues[0].Text = tasks.Count(task => task.ParentTaskId is null).ToString();
            _pipelineValues[1].Text = tasks.Count(task => task.AssignedAgentId == "director").ToString();
            _pipelineValues[2].Text = tasks.Count(task =>
                task.ParentTaskId is not null && task.AssignedAgentId != "inspector").ToString();
            _pipelineValues[3].Text = tasks.Count(task => task.AssignedAgentId == "inspector").ToString();
            _pipelineValues[4].Text = tasks.Count(task => task.Status == WorkItemStatus.Succeeded).ToString();
        }

        foreach (var view in _agentCardViews)
        {
            var active = FindActiveTask(view.Profile.Id);
            var latest = FindLatestAgentTask(view.Profile.Id);
            var displayedTask = active ?? latest;
            view.StateLabel.Text = GetAgentState(displayedTask);
            view.StateLabel.AddThemeColorOverride("font_color", GetAgentColor(displayedTask));
            view.TaskLabel.Text = latest is null
                ? "No task history"
                : $"{latest.Title}  ·  {latest.Status.ToString().ToUpperInvariant()}";
        }

        foreach (var list in _taskListViews)
            PopulateTaskList(list, tasks);
        foreach (var list in _activityListViews)
            PopulateActivityList(list);

        // The 3D office reflects the same live task snapshot as the command center.
        // This runs on the Godot main thread; Core task events only mark the UI dirty.
        if (_isometricWorld is not null)
        {
            foreach (var agent in _orchestrator.Agents)
            {
                var currentTask = FindActiveTask(agent.Id) ?? FindLatestAgentTask(agent.Id);
                _isometricWorld.SetAgentTaskState(
                    agent.Id,
                    GetAgentState(currentTask));
            }
        }

        var modelLabel = GetModelStatus();
        var modelColor = _inferenceProvider is null || _inferenceFailed ? Amber
            : _inferenceReady ? Green : Accent;
        if (_modelSummary is not null)
        {
            _modelSummary.Text = modelLabel;
            _modelSummary.AddThemeColorOverride("font_color", modelColor);
        }

        foreach (var label in _modelStatusLabels)
        {
            label.Text = $"STATUS  /  {modelLabel}";
            label.AddThemeColorOverride("font_color", modelColor);
        }

        _headerStatus.Text = _executionControl.IsEmergencyStopped
            ? "EXECUTION  /  STOPPED"
            : _executionControl.IsPaused ? "EXECUTION  /  PAUSED" : "CORE  /  ONLINE";
        _headerStatus.AddThemeColorOverride(
            "font_color",
            _executionControl.IsEmergencyStopped ? Red : _executionControl.IsPaused ? Amber : Green);
        _pauseButton.Text = _executionControl.IsPaused ? "RESUME DISPATCH" : "PAUSE DISPATCH";
        _pauseButton.Disabled = _executionControl.IsEmergencyStopped;
        _emergencyStopButton.Disabled = _executionControl.IsEmergencyStopped;
        if (_executionControl.IsEmergencyStopped)
            _emergencyStopButton.Text = "STOP LATCHED";
        _uiDirty = false;
    }

    private string GetModelStatus()
    {
        if (_inferenceProvider is null)
            return "NOT CONFIGURED";
        if (_inferenceProvider is ManagedLlamaCppInferenceProvider)
        {
            if (_inferenceReady)
                return "READY · LOOPBACK HEALTH CHECK PASSED";
            if (_inferenceFailed)
                return "START FAILED · CHECK LOCAL CONFIGURATION";
            if (_lifetimeCancellation.IsCancellationRequested)
                return "STOPPED";
            return "STARTING · HEALTH CHECK PENDING";
        }

        return "ENDPOINT CONFIGURED · NOT YET VERIFIED";
    }

    private void PopulateTaskList(TaskListView view, IReadOnlyCollection<WorkItem> allTasks)
    {
        var container = view.Container;
        ClearChildren(container);
        IEnumerable<WorkItem> filtered = allTasks;
        if (view.IsTaskBoard)
        {
            filtered = _taskStatusFilter.Selected switch
            {
                1 => filtered.Where(task => task.Status is WorkItemStatus.Queued or WorkItemStatus.Planned or WorkItemStatus.Assigned or WorkItemStatus.Running),
                2 => filtered.Where(task => task.Status is WorkItemStatus.Waiting or WorkItemStatus.NeedsApproval),
                3 => filtered.Where(task => task.Status == WorkItemStatus.Succeeded),
                4 => filtered.Where(task => task.Status is WorkItemStatus.Failed or WorkItemStatus.Cancelled),
                _ => filtered
            };
        }
        var tasks = filtered.OrderByDescending(task => task.CreatedAt)
            .Take(view.IsTaskBoard ? 100 : 8).ToArray();
        if (tasks.Length == 0)
        {
            container.AddChild(Text(
                view.IsTaskBoard ? "No task records match this filter." : "No tasks submitted yet.",
                10, TextMuted));
            return;
        }

        foreach (var task in tasks)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            var assignedTo = string.IsNullOrWhiteSpace(task.AssignedAgentId)
                ? "UNASSIGNED"
                : task.AssignedAgentId.ToUpperInvariant();
            var title = Text($"{task.Title}  ·  {assignedTo}", 10, TextPrimary);
            title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            row.AddChild(title);
            var status = Text(task.Status.ToString().ToUpperInvariant(), 9, StatusColor(task.Status), true);
            status.HorizontalAlignment = HorizontalAlignment.Right;
            row.AddChild(status);
            container.AddChild(row);

            var detail = !string.IsNullOrWhiteSpace(task.BlockReason)
                ? task.BlockReason
                : task.ResultSummary;
            if (!string.IsNullOrWhiteSpace(detail))
            {
                var detailLabel = Text(detail, 9, TextMuted);
                detailLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                container.AddChild(detailLabel);
            }
        }
    }

    private void PopulateActivityList(VBoxContainer container)
    {
        ClearChildren(container);
        var entries = _activityFeed.Reverse().Take(10).ToArray();
        if (entries.Length == 0)
        {
            container.AddChild(Text("Waiting for Core events...", 10, TextMuted));
            return;
        }

        foreach (var entry in entries)
        {
            var label = Text(entry, 9, TextMuted);
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            container.AddChild(label);
        }
    }

    private void CreateResearchTask()
    {
        if (_executionControl.IsEmergencyStopped)
        {
            AddActivity("Emergency stop is latched. Restart ULTRON before dispatching work.");
            return;
        }

        var brief = _taskBriefInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(brief))
        {
            AddActivity("Enter a task brief before planning.");
            return;
        }

        var title = brief.Length > 64 ? brief[..61] + "..." : brief;
        var task = _orchestrator.Submit(title, brief, "operator");
        _orchestrator.Assign(task.Id, "director");

        var cancellation = new CancellationTokenSource();
        _taskCancellations[task.Id] = cancellation;
        _taskBriefInput.Text = string.Empty;
        AddActivity($"Execution requested: {task.Title}");
        _ = Task.Run(() => ExecuteDirectorTaskSafelyAsync(task.Id, cancellation.Token));
    }

    private async Task ExecuteDirectorTaskSafelyAsync(Guid taskId, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_directorDelegationService is null)
            {
                _orchestrator.Transition(
                    taskId,
                    WorkItemStatus.Waiting,
                    "No valid local llama.cpp server is configured. Director planning has not run.");
                _pendingActivity.Enqueue("Director waiting: local inference endpoint is not configured.");
                return;
            }

            var result = await _directorDelegationService.ExecuteAsync(taskId, cancellationToken)
                .ConfigureAwait(false);
            _pendingActivity.Enqueue($"Director result: {result.Summary}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            var current = _orchestrator.GetTask(taskId);
            if (current.Status is WorkItemStatus.Assigned or WorkItemStatus.Running)
            {
                if (_executionControl.IsEmergencyStopped)
                {
                    _orchestrator.Transition(
                        taskId,
                        WorkItemStatus.Waiting,
                        "Interrupted by emergency stop. Operator review is required before resuming.");
                    _pendingActivity.Enqueue("Director task returned to operator review after emergency stop.");
                }
                else
                {
                    _orchestrator.Transition(taskId, WorkItemStatus.Cancelled);
                    _pendingActivity.Enqueue("Director task cancellation completed.");
                }
            }
        }
        catch (Exception exception)
        {
            _pendingActivity.Enqueue($"Director execution failed: {exception.Message}");
        }
        finally
        {
            if (_taskCancellations.TryRemove(taskId, out var cancellation))
                cancellation.Dispose();
        }
    }

    private void ToggleDispatchPause()
    {
        if (_executionControl.IsEmergencyStopped)
            return;

        if (_executionControl.IsPaused)
        {
            _executionControl.Resume();
            AddActivity("Operator resumed task dispatch.");
        }
        else
        {
            _executionControl.Pause();
            AddActivity("Operator paused task dispatch.");
        }

        RefreshInterface();
    }

    private void TriggerEmergencyStop()
    {
        if (_executionControl.IsEmergencyStopped)
            return;

        _executionControl.EmergencyStop();
        foreach (var pair in _taskCancellations.ToArray())
        {
            try { pair.Value.Cancel(); }
            catch (ObjectDisposedException) { }
        }

        foreach (var task in _orchestrator.Tasks.Where(item => IsUnresolved(item.Status)))
        {
            if (task.Status == WorkItemStatus.Waiting)
                continue;

            try
            {
                _orchestrator.Transition(
                    task.Id,
                    WorkItemStatus.Waiting,
                    "Paused by emergency stop. Operator review is required before resuming.");
            }
            catch (InvalidOperationException)
            {
                // A concurrent completion may have made this task terminal.
            }
        }

        AddActivity("EMERGENCY STOP activated by operator.");
        RefreshInterface();
    }

    private void CancelLatestTask()
    {
        // Cancel the newest top-level request, not an individual delegated child.
        // The root CancellationTokenSource is linked to Director and specialist work.
        var task = _orchestrator.Tasks
            .Where(item => item.ParentTaskId is null && IsUnresolved(item.Status))
            .OrderByDescending(item => item.CreatedAt)
            .FirstOrDefault();

        if (task is null)
        {
            AddActivity("Cancel requested, but there is no unresolved task.");
            return;
        }

        if ((task.Status is WorkItemStatus.Assigned or WorkItemStatus.Running)
            && _taskCancellations.TryGetValue(task.Id, out var cancellation))
        {
            try
            {
                cancellation.Cancel();
                AddActivity($"Cancellation requested for {task.Title}.");
                return;
            }
            catch (ObjectDisposedException) { }
        }

        try
        {
            _orchestrator.Transition(task.Id, WorkItemStatus.Cancelled);
            AddActivity($"Task cancelled: {task.Title}");
        }
        catch (InvalidOperationException exception)
        {
            AddActivity($"Cancellation not applied: {exception.Message}");
        }
        RefreshInterface();
    }

    private void OnTaskChanged(WorkItem task) =>
        _pendingActivity.Enqueue($"{task.Title}  →  {task.Status.ToString().ToUpperInvariant()}");

    private void AddActivity(string message) => _pendingActivity.Enqueue(message);

    private bool DrainActivity()
    {
        var changed = false;
        while (_pendingActivity.TryDequeue(out var message))
        {
            changed = true;
            _activityFeed.Enqueue($"{DateTime.Now:HH:mm:ss}  {message}");
            while (_activityFeed.Count > 10)
                _activityFeed.Dequeue();
        }
        if (changed)
            _uiDirty = true;
        return changed;
    }

    private WorkItem? FindActiveTask(string agentId) =>
        _orchestrator.Tasks
            .Where(task => task.AssignedAgentId == agentId && IsAgentActive(task.Status))
            .OrderByDescending(task => task.CreatedAt)
            .FirstOrDefault();

    private WorkItem? FindLatestAgentTask(string agentId) =>
        _orchestrator.Tasks
            .Where(task => task.AssignedAgentId == agentId)
            .OrderByDescending(task => task.CreatedAt)
            .FirstOrDefault();

    private static bool IsAgentActive(WorkItemStatus status) =>
        status is WorkItemStatus.Assigned or WorkItemStatus.Running
            or WorkItemStatus.Waiting or WorkItemStatus.NeedsApproval;

    private static bool IsUnresolved(WorkItemStatus status) =>
        status is WorkItemStatus.Queued or WorkItemStatus.Planned
            or WorkItemStatus.Assigned or WorkItemStatus.Running
            or WorkItemStatus.Waiting or WorkItemStatus.NeedsApproval;

    private static string GetAgentState(WorkItem? task) => task?.Status switch
    {
        WorkItemStatus.Assigned => "ASSIGNED",
        WorkItemStatus.Running => "WORKING",
        WorkItemStatus.Waiting => "WAITING",
        WorkItemStatus.NeedsApproval => "APPROVAL",
        WorkItemStatus.Succeeded => "SUCCEEDED",
        WorkItemStatus.Failed => "FAILED",
        WorkItemStatus.Cancelled => "CANCELLED",
        _ => "IDLE"
    };

    private static Color GetAgentColor(WorkItem? task) => task?.Status switch
    {
        WorkItemStatus.Assigned => Accent,
        WorkItemStatus.Running => Green,
        WorkItemStatus.Waiting => Amber,
        WorkItemStatus.NeedsApproval => new Color("#ff9d69"),
        WorkItemStatus.Failed => Red,
        WorkItemStatus.Succeeded => Green,
        _ => TextMuted
    };

    private static Color StatusColor(WorkItemStatus status) => status switch
    {
        WorkItemStatus.Running => Green,
        WorkItemStatus.Assigned => Accent,
        WorkItemStatus.Waiting or WorkItemStatus.NeedsApproval => Amber,
        WorkItemStatus.Failed => Red,
        WorkItemStatus.Succeeded => Green,
        _ => TextMuted
    };

    private static Color RoleColor(AgentRole role) => role switch
    {
        AgentRole.Director => new Color("#69d9e8"),
        AgentRole.Researcher => new Color("#66b8ff"),
        AgentRole.Engineer => new Color("#a88cff"),
        AgentRole.Analyst => new Color("#7bd8b4"),
        AgentRole.Inspector => new Color("#ffb36b"),
        AgentRole.Archivist => new Color("#78c8c3"),
        _ => Accent
    };

    private static string GetInitials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 1
            ? string.Concat(parts.Take(2).Select(part => part[0]))
            : name[..Math.Min(2, name.Length)].ToUpperInvariant();
    }

    private static void ClearChildren(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            node.RemoveChild(child);
            child.QueueFree();
        }
    }

    private static VBoxContainer NewColumn(int separation = 8)
    {
        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", separation);
        return box;
    }

    private static Label Text(string value, int size, Color color, bool bold = false)
    {
        var label = new Label
        {
            Text = value,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        if (bold)
            label.AddThemeColorOverride("font_shadow_color", Background);
        return label;
    }

    private static Button ActionButton(string caption, bool danger, bool primary = false)
    {
        var button = new Button
        {
            Text = caption,
            CustomMinimumSize = new Vector2(0, 38),
            SizeFlagsHorizontal = primary ? SizeFlags.ShrinkBegin : SizeFlags.ExpandFill,
            FocusMode = Control.FocusModeEnum.All
        };
        button.AddThemeFontSizeOverride("font_size", 10);
        var fill = danger ? new Color("#3a1d2a") : primary ? new Color("#123d51") : new Color("#17263a");
        var edge = danger ? Red : primary ? Accent : Border;
        button.AddThemeStyleboxOverride("normal", Flat(fill, edge, 8, 1));
        button.AddThemeStyleboxOverride("hover", Flat(fill.Lightened(0.12f), edge, 8, 2));
        button.AddThemeStyleboxOverride("pressed", Flat(new Color("#0b1726"), edge, 8, 1));
        button.AddThemeStyleboxOverride("disabled", Flat(new Color("#1a2431"), Border, 8, 1));
        button.AddThemeStyleboxOverride("focus", Flat(fill, Accent, 8, 2));
        button.AddThemeColorOverride("font_color", danger ? Red : primary ? Accent : TextPrimary);
        button.AddThemeColorOverride("font_hover_color", TextPrimary);
        button.AddThemeColorOverride("font_disabled_color", TextMuted);
        return button;
    }

    private static MarginContainer Margins(int left, int top, int right, int bottom)
    {
        var margin = new MarginContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        margin.AddThemeConstantOverride("margin_left", left);
        margin.AddThemeConstantOverride("margin_top", top);
        margin.AddThemeConstantOverride("margin_right", right);
        margin.AddThemeConstantOverride("margin_bottom", bottom);
        return margin;
    }

    private static StyleBoxFlat Flat(Color fill, Color edge, int radius, int borderWidth)
    {
        return new StyleBoxFlat
        {
            BgColor = fill,
            BorderColor = edge,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            ContentMarginLeft = 10,
            ContentMarginTop = 7,
            ContentMarginRight = 10,
            ContentMarginBottom = 7
        };
    }
}
