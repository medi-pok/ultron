using System.Collections.Concurrent;
using Godot;
using Ultron.Core.AI;
using Ultron.Core.Agents;
using Ultron.Core.Execution;
using Ultron.Core.Policies;
using Ultron.Core.Services;
using Ultron.Core.Tasks;
using Ultron.Inference.LlamaCpp;

namespace Ultron.Desktop;

/// <summary>
/// Live visualization of Core agent/task state. Agent movement, labels and the
/// activity feed are driven by TaskOrchestrator lifecycle events.
/// </summary>
public partial class Main : Node2D
{
    private sealed class AgentVisual(AgentProfile profile, Vector2 home, Vector2 workstation)
    {
        public AgentProfile Profile { get; } = profile;
        public Vector2 Position { get; set; } = home;
        public Vector2 Home { get; } = home;
        public Vector2 Workstation { get; } = workstation;
    }

    /// <summary>
    /// Explicitly keeps research work waiting until a real local inference provider
    /// is configured. It never fabricates a result or claims that research occurred.
    /// </summary>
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

    private static IInferenceProvider? CreateInferenceProvider()
    {
        var endpoint = System.Environment.GetEnvironmentVariable("ULTRON_LLAMACPP_URL");
        if (string.IsNullOrWhiteSpace(endpoint)
            || !Uri.TryCreate(endpoint, UriKind.Absolute, out var serverUri))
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

    private static IReadOnlyList<IAgentTaskHandler> CreateSpecialistHandlers(IInferenceProvider? provider)
    {
        return AgentSpecialtyCatalog.All.Select(specialty =>
            provider is null
                ? (IAgentTaskHandler)new InferenceUnavailableHandler(
                    specialty.Role,
                    "No valid local llama.cpp server is configured. Set ULTRON_LLAMACPP_URL to a loopback address.")
                : new InferenceTaskHandler(specialty.Role, provider)).ToArray();
    }

    private readonly TaskOrchestrator _orchestrator = new();
    private readonly ExecutionControl _executionControl = new();
    private readonly TaskExecutionEngine _executionEngine;
    private readonly AgentDelegationCoordinator _delegationCoordinator;
    private readonly DirectorDelegationService? _directorDelegationService;
    private readonly List<AgentVisual> _visuals = [];
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _taskCancellations = new();
    private readonly ConcurrentQueue<string> _pendingActivity = new();
    private readonly Queue<string> _activityFeed = new();
    private readonly Rect2 _createTaskButton = new(48, 112, 220, 44);
    private readonly Rect2 _cancelTaskButton = new(284, 112, 180, 44);
    private readonly Rect2 _dispatchButton = new(480, 112, 180, 44);
    private readonly Rect2 _emergencyStopButton = new(676, 112, 180, 44);
    private readonly Vector2 _worldSize = new(1440, 900);
    private string _selectedAgentId = "researcher";
    private string _notice = "SYSTEM READY  /  No tasks submitted";
    private int _taskNumber;

    public Main()
    {
        var policy = new AutonomyPolicy();
        var inferenceProvider = CreateInferenceProvider();
        _executionEngine = new TaskExecutionEngine(
            _orchestrator,
            policy,
            CreateSpecialistHandlers(inferenceProvider),
            _executionControl);
        _delegationCoordinator = new AgentDelegationCoordinator(
            _orchestrator, _executionEngine, policy);
        if (inferenceProvider is not null)
        {
            _directorDelegationService = new DirectorDelegationService(
                new InferenceDirectorTaskPlanner(inferenceProvider),
                _delegationCoordinator,
                _orchestrator,
                policy);
        }
    }

    public override void _Ready()
    {
        GetWindow().Title = "ULTRON — Agent Operations";
        GetWindow().Size = new Vector2I(1440, 900);
        _orchestrator.TaskChanged += OnTaskChanged;

        RegisterAgent("director", "Director", AgentRole.Director, new Vector2(190, 420), new Vector2(190, 270));
        RegisterAgent("researcher", "Researcher", AgentRole.Researcher, new Vector2(470, 420), new Vector2(190, 270));
        RegisterAgent("engineer", "Engineer", AgentRole.Engineer, new Vector2(750, 420), new Vector2(510, 270));
        RegisterAgent("analyst", "Analyst", AgentRole.Analyst, new Vector2(1030, 420), new Vector2(830, 270));
        RegisterAgent("inspector", "Inspector", AgentRole.Inspector, new Vector2(1300, 420), new Vector2(1150, 270));
        RegisterAgent("archivist", "Archivist", AgentRole.Archivist, new Vector2(750, 370), new Vector2(510, 590));

        AddActivity("Control room initialized. Six Core-backed agents are online.");
        AddActivity(string.IsNullOrWhiteSpace(System.Environment.GetEnvironmentVariable("ULTRON_LLAMACPP_URL"))
            ? "Director and specialists are waiting: configure a local llama.cpp server to enable offline planning."
            : "Local llama.cpp endpoint configured. The first task will verify that the server is reachable.");
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        DrainActivity();

        foreach (var visual in _visuals)
        {
            var task = FindActiveTask(visual.Profile.Id);
            var destination = task is null ? visual.Home : visual.Workstation;
            var speed = task?.Status == WorkItemStatus.Running ? 190f : 145f;
            visual.Position = visual.Position.MoveToward(destination, (float)(speed * delta));
        }

        var latest = _orchestrator.Tasks.OrderByDescending(task => task.CreatedAt).FirstOrDefault();
        if (_executionControl.IsEmergencyStopped)
            _notice = "EMERGENCY STOP  /  Cancellation signalled; restart required";
        else if (_executionControl.IsPaused)
            _notice = "DISPATCH PAUSED  /  Existing handlers continue; new work is held";
        else if (latest is not null
            && (_notice == "SYSTEM READY  /  No tasks submitted"
                || _notice.StartsWith("LATEST TASK", StringComparison.Ordinal)))
            _notice = $"LATEST TASK  /  {latest.Status.ToString().ToUpperInvariant()}  /  {latest.Title}";

        QueueRedraw();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton
            { ButtonIndex: MouseButton.Left, Pressed: true } click)
            return;

        if (_createTaskButton.HasPoint(click.Position))
        {
            CreateResearchTask();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_cancelTaskButton.HasPoint(click.Position))
        {
            CancelLatestTask();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_dispatchButton.HasPoint(click.Position))
        {
            ToggleDispatchPause();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_emergencyStopButton.HasPoint(click.Position))
        {
            TriggerEmergencyStop();
            GetViewport().SetInputAsHandled();
            return;
        }

        foreach (var visual in _visuals)
        {
            if (visual.Position.DistanceTo(click.Position) > 24)
                continue;

            _selectedAgentId = visual.Profile.Id;
            AddActivity($"Operator selected {visual.Profile.DisplayName}.");
            GetViewport().SetInputAsHandled();
            return;        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, _worldSize), new Color("#09111f"));
        DrawGrid();

        DrawString(ThemeDB.FallbackFont, new Vector2(48, 54),
            "ULTRON  /  AGENT OPERATIONS", HorizontalAlignment.Left, -1, 25,
            new Color("#e2e8f0"));
        DrawString(ThemeDB.FallbackFont, new Vector2(48, 82),
            "LIVE CORE STATE  •  TASK EVENTS  •  BOUNDED EXECUTION",
            HorizontalAlignment.Left, -1, 12, new Color("#94a3b8"));

        DrawButton(_createTaskButton, "#075985", "#38bdf8", "＋  DIRECTOR: PLAN TASK");
        DrawButton(_cancelTaskButton, "#7f1d1d", "#f87171", "CANCEL LATEST TASK");
        DrawButton(_dispatchButton, "#334155", "#94a3b8",
            _executionControl.IsPaused ? "RESUME DISPATCH" : "PAUSE DISPATCH");
        DrawButton(_emergencyStopButton, "#7f1d1d", "#ef4444", "EMERGENCY STOP");
        DrawString(ThemeDB.FallbackFont, new Vector2(880, 180),
            _notice, HorizontalAlignment.Left, 490, 11, new Color("#7dd3fc"));

        DrawAgentInspector();
        DrawBuilding(new Rect2(80, 190, 220, 145), "RESEARCH LAB", "#0e7490");
        DrawBuilding(new Rect2(400, 190, 220, 145), "ENGINEERING", "#2563eb");
        DrawBuilding(new Rect2(720, 190, 220, 145), "ANALYSIS", "#7c3aed");
        DrawBuilding(new Rect2(1040, 190, 220, 145), "INSPECTION", "#b45309");
        DrawBuilding(new Rect2(400, 510, 220, 145), "ARCHIVE", "#0f766e");

        foreach (var visual in _visuals)
            DrawAgent(visual);

        DrawTaskPanel();
        DrawActivityPanel();
        DrawString(ThemeDB.FallbackFont, new Vector2(48, 862),
            "WALKING = assigned  |  WORKING = handler active  |  WAITING = provider/dependency unavailable  |  APPROVAL = operator action required",
            HorizontalAlignment.Left, 1320, 10, new Color("#64748b"));
    }

    private void RegisterAgent(
        string id, string name, AgentRole role, Vector2 home, Vector2 workstation)
    {
        var specialty = AgentSpecialtyCatalog.Get(role);
        var profile = new AgentProfile(
            id, name, role, specialty.Skills, new HashSet<string>(StringComparer.Ordinal));
        _orchestrator.RegisterAgent(profile);
        _visuals.Add(new AgentVisual(profile, home, workstation));
    }

    private void CreateResearchTask()
    {
        if (_executionControl.IsEmergencyStopped)
        {
            _notice = "EMERGENCY STOP  /  Restart ULTRON to resume";
            return;
        }

        _taskNumber++;
        var task = _orchestrator.Submit(
            $"ULTRON project task {_taskNumber}",
            "Create a concise, evidence-bounded plan to improve the current ULTRON project. " +
            "Use only the context supplied in this task and the specialist role descriptions. " +
            "Do not claim repository/file access, browsing, shell use, tests or code changes. " +
            "Break the goal into independent research, engineering and/or analysis tasks as appropriate.",
            "operator");
        _orchestrator.Assign(task.Id, "director");

        var cancellation = new CancellationTokenSource();
        _taskCancellations[task.Id] = cancellation;
        AddActivity($"Execution requested for {task.Title}.");
        _ = Task.Run(() => ExecuteDirectorTaskSafelyAsync(task.Id, cancellation.Token));
    }

    private async Task ExecuteDirectorTaskSafelyAsync(Guid taskId, CancellationToken cancellationToken)
    {
        try
        {
            if (_directorDelegationService is null)
            {
                _orchestrator.Transition(
                    taskId,
                    WorkItemStatus.Waiting,
                    "No valid local llama.cpp server is configured. Director planning has not run.");
                _pendingActivity.Enqueue("Director waiting: configure a local inference server before delegation.");
                return;
            }

            var result = await _directorDelegationService.ExecuteAsync(taskId, cancellationToken)
                .ConfigureAwait(false);
            _pendingActivity.Enqueue($"Director result: {result.Summary}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _pendingActivity.Enqueue("Director task cancelled by operator.");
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

    private async Task ExecuteTaskSafelyAsync(Guid taskId, CancellationToken cancellationToken)
    {
        try
        {
            await _executionEngine.ExecuteAsync(taskId, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _pendingActivity.Enqueue("Task execution cancelled by operator.");
        }
        catch (Exception exception)
        {
            _pendingActivity.Enqueue($"Task execution failed: {exception.Message}");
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
            _notice = "DISPATCH RESUMED  /  New assigned tasks may execute";
            AddActivity("Operator resumed task dispatch.");
        }
        else
        {
            _executionControl.Pause();
            _notice = "DISPATCH PAUSED  /  Running handlers continue; new work is held";
            AddActivity("Operator paused task dispatch.");
        }
    }

    private void TriggerEmergencyStop()
    {
        if (_executionControl.IsEmergencyStopped)
            return;

        _executionControl.EmergencyStop();
        foreach (var pair in _taskCancellations.ToArray())
        {
            try
            {
                pair.Value.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // The task completed while the stop command was being applied.
            }
        }

        foreach (var task in _orchestrator.Tasks.Where(item => IsUnresolved(item.Status)))
        {
            if (task.Status is WorkItemStatus.Assigned or WorkItemStatus.Running)
                continue;

            try
            {
                _orchestrator.Transition(task.Id, WorkItemStatus.Cancelled);
            }
            catch (InvalidOperationException)
            {
                // A concurrent completion already moved this task to a terminal state.
            }
        }

        _notice = "EMERGENCY STOP  /  All active execution cancelled; restart required";
        AddActivity("EMERGENCY STOP activated. Cancellation was signalled; the stop remains latched until restart.");
    }

    public override void _ExitTree()
    {
        _executionControl.EmergencyStop();
        _orchestrator.TaskChanged -= OnTaskChanged;
        _executionControl.Dispose();
    }

    private void CancelLatestTask()
    {
        var task = _orchestrator.Tasks
            .Where(item => IsUnresolved(item.Status))
            .OrderByDescending(item => item.CreatedAt)
            .FirstOrDefault();

        if (task is null)
        {
            _notice = "NO ACTIVE TASK  /  Nothing to cancel";
            return;
        }

        if (task.Status is WorkItemStatus.Assigned or WorkItemStatus.Running
            && _taskCancellations.TryGetValue(task.Id, out var cancellation))
        {
            try            {
                cancellation.Cancel();
                _notice = $"CANCELLATION REQUESTED  /  {task.Title}";
                AddActivity($"Cancellation requested for {task.Title}.");
                return;
            }
            catch (ObjectDisposedException)
            {
                // The execution completed while the operator action was being handled.
            }
        }

        try
        {
            _orchestrator.Transition(task.Id, WorkItemStatus.Cancelled);
            _notice = $"TASK CANCELLED  /  {task.Title}";
        }
        catch (InvalidOperationException exception)
        {
            _notice = $"CANCEL NOT APPLIED  /  {exception.Message}";
        }
    }

    private void OnTaskChanged(WorkItem task)
    {
        _pendingActivity.Enqueue($"{task.Title}  →  {task.Status.ToString().ToUpperInvariant()}");
    }

    private void AddActivity(string message) => _pendingActivity.Enqueue(message);

    private void DrainActivity()
    {
        while (_pendingActivity.TryDequeue(out var message))
        {
            _activityFeed.Enqueue($"{DateTime.Now:HH:mm:ss}  {message}");
            while (_activityFeed.Count > 6)
                _activityFeed.Dequeue();
        }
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
        WorkItemStatus.Assigned => "WALKING",
        WorkItemStatus.Running => "WORKING",
        WorkItemStatus.Waiting => "WAITING",
        WorkItemStatus.NeedsApproval => "APPROVAL",
        _ => "IDLE"
    };

    private static Color GetAgentColor(WorkItem? task) => task?.Status switch
    {
        WorkItemStatus.Assigned => new Color("#22d3ee"),
        WorkItemStatus.Running => new Color("#4ade80"),
        WorkItemStatus.Waiting => new Color("#fbbf24"),
        WorkItemStatus.NeedsApproval => new Color("#fb923c"),
        _ => new Color("#64748b")
    };

    private void DrawGrid()
    {
        for (var x = 0; x <= (int)_worldSize.X; x += 40)
            DrawLine(new Vector2(x, 160), new Vector2(x, 670), new Color("#142235"), 1);
        for (var y = 160; y <= 670; y += 40)
            DrawLine(new Vector2(40, y), new Vector2(1380, y), new Color("#142235"), 1);
    }

    private void DrawButton(Rect2 rect, string fill, string accent, string label)
    {
        DrawRect(rect, new Color(fill));
        DrawRect(rect, new Color(accent), false, 2);
        DrawString(ThemeDB.FallbackFont, rect.Position + new Vector2(14, 28),
            label, HorizontalAlignment.Left, -1, 12, new Color("#f0f9ff"));
    }

    private void DrawBuilding(Rect2 rect, string label, string accent)
    {
        DrawRect(rect, new Color("#111f32"));
        DrawRect(new Rect2(rect.Position, new Vector2(rect.Size.X, 5)), new Color(accent));
        DrawRect(rect, new Color("#29445f"), false, 2);
        DrawString(ThemeDB.FallbackFont, rect.Position + new Vector2(16, 32),
            label, HorizontalAlignment.Left, -1, 14, new Color("#e2e8f0"));
    }

    private void DrawAgent(AgentVisual visual)
    {
        var task = FindActiveTask(visual.Profile.Id);
        var state = GetAgentState(task);
        var position = visual.Position;

        if (task is not null)
            DrawLine(position, visual.Workstation, new Color("#164e63"), 2);

        if (visual.Profile.Id == _selectedAgentId)
            DrawRect(new Rect2(position + new Vector2(-15, -15), new Vector2(30, 30)),
                new Color("#f8fafc"), false, 2);

        DrawRect(new Rect2(position + new Vector2(-10, -10), new Vector2(20, 20)),
            new Color("#0f2438"));
        DrawRect(new Rect2(position + new Vector2(-7, -7), new Vector2(14, 14)),
            GetAgentColor(task));
        DrawRect(new Rect2(position + new Vector2(-4, -3), new Vector2(3, 3)),
            new Color("#e0f2fe"));
        DrawRect(new Rect2(position + new Vector2(2, -3), new Vector2(3, 3)),
            new Color("#e0f2fe"));

        DrawString(ThemeDB.FallbackFont, position + new Vector2(-48, 28),
            visual.Profile.DisplayName, HorizontalAlignment.Center, 96, 12,
            new Color("#e2e8f0"));
        DrawString(ThemeDB.FallbackFont, position + new Vector2(-48, 44),
            state, HorizontalAlignment.Center, 96, 10, GetAgentColor(task));
    }

    private void DrawAgentInspector()
    {
        var panel = new Rect2(980, 88, 388, 82);
        DrawRect(panel, new Color("#101d2e"));
        DrawRect(panel, new Color("#29445f"), false, 1);

        var visual = _visuals.FirstOrDefault(item => item.Profile.Id == _selectedAgentId);
        if (visual is null)
            return;

        var task = FindLatestAgentTask(visual.Profile.Id);
        var activeTask = FindActiveTask(visual.Profile.Id);
        DrawString(ThemeDB.FallbackFont, panel.Position + new Vector2(12, 22),
            $"SELECTED  /  {visual.Profile.DisplayName.ToUpperInvariant()}  /  {visual.Profile.Role.ToString().ToUpperInvariant()}",
            HorizontalAlignment.Left, 360, 11, new Color("#e2e8f0"));
        DrawString(ThemeDB.FallbackFont, panel.Position + new Vector2(12, 43),
            $"STATE: {GetAgentState(activeTask)}",
            HorizontalAlignment.Left, 360, 11, GetAgentColor(activeTask));
        DrawString(ThemeDB.FallbackFont, panel.Position + new Vector2(12, 64),
            task is null ? "No task history" : $"{task.Title}  /  {task.Status.ToString().ToUpperInvariant()}",
            HorizontalAlignment.Left, 360, 10, new Color("#94a3b8"));
    }

    private void DrawTaskPanel()
    {
        var panel = new Rect2(48, 690, 770, 150);
        DrawRect(panel, new Color("#101d2e"));
        DrawRect(panel, new Color("#29445f"), false, 1);
        DrawString(ThemeDB.FallbackFont, panel.Position + new Vector2(14, 22),
            "TASK BOARD  /  LATEST 4", HorizontalAlignment.Left, -1, 12,
            new Color("#cbd5e1"));

        var tasks = _orchestrator.Tasks
            .OrderByDescending(task => task.CreatedAt)
            .Take(4)
            .ToArray();

        if (tasks.Length == 0)
        {
            DrawString(ThemeDB.FallbackFont, panel.Position + new Vector2(14, 54),
                "No tasks submitted. Create a research task to exercise the Core lifecycle.",
                HorizontalAlignment.Left, 730, 11, new Color("#64748b"));
            return;
        }

        for (var index = 0; index < tasks.Length; index++)
        {
            var task = tasks[index];
            var agent = string.IsNullOrWhiteSpace(task.AssignedAgentId)
                ? "UNASSIGNED"
                : task.AssignedAgentId.ToUpperInvariant();
            DrawString(ThemeDB.FallbackFont, panel.Position + new Vector2(14, 47 + index * 24),
                $"{task.Title}   /   {task.Status.ToString().ToUpperInvariant()}   /   {agent}",
                HorizontalAlignment.Left, 730, 11, new Color("#7dd3fc"));
        }
    }

    private void DrawActivityPanel()
    {
        var panel = new Rect2(838, 690, 530, 150);
        DrawRect(panel, new Color("#101d2e"));
        DrawRect(panel, new Color("#29445f"), false, 1);
        DrawString(ThemeDB.FallbackFont, panel.Position + new Vector2(14, 22),
            "LIVE ACTIVITY  /  CORE EVENTS", HorizontalAlignment.Left, -1, 12,
            new Color("#cbd5e1"));

        var entries = _activityFeed.Reverse().Take(6).ToArray();
        for (var index = 0; index < entries.Length; index++)
        {
            DrawString(ThemeDB.FallbackFont, panel.Position + new Vector2(14, 45 + index * 17),
                entries[index], HorizontalAlignment.Left, 500, 9,
                new Color("#94a3b8"));
        }
    }
}