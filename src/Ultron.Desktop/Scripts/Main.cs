using Godot;
using Ultron.Core.Agents;
using Ultron.Core.Services;
using Ultron.Core.Tasks;

namespace Ultron.Desktop;

/// <summary>
/// A live visualization of Core agent/task state. This scene intentionally does not
/// fabricate inference or task completion: assigned agents move to their work areas,
/// while execution remains unavailable until real role handlers are registered.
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

    private readonly TaskOrchestrator _orchestrator = new();
    private readonly List<AgentVisual> _visuals = [];
    private readonly Dictionary<string, AgentVisual> _visualById = new(StringComparer.Ordinal);
    private readonly Rect2 _createTaskButton = new(48, 112, 220, 44);
    private readonly Vector2 _worldSize = new(1440, 900);
    private int _taskNumber;
    private string _notice = "SYSTEM READY  /  No tasks submitted";

    public override void _Ready()
    {
        GetWindow().Title = "ULTRON — Agent Operations";
        GetWindow().Size = new Vector2I(1440, 900);

        RegisterAgent("director", "Director", AgentRole.Director, new Vector2(190, 420), new Vector2(190, 270));
        RegisterAgent("researcher", "Researcher", AgentRole.Researcher, new Vector2(470, 420), new Vector2(190, 270));
        RegisterAgent("engineer", "Engineer", AgentRole.Engineer, new Vector2(750, 420), new Vector2(510, 270));
        RegisterAgent("analyst", "Analyst", AgentRole.Analyst, new Vector2(1030, 420), new Vector2(830, 270));
        RegisterAgent("inspector", "Inspector", AgentRole.Inspector, new Vector2(470, 700), new Vector2(1150, 270));
        RegisterAgent("archivist", "Archivist", AgentRole.Archivist, new Vector2(750, 700), new Vector2(510, 590));

        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        foreach (var visual in _visuals)
        {
            var assigned = _orchestrator.Tasks.FirstOrDefault(task =>
                task.AssignedAgentId == visual.Profile.Id
                && task.Status is WorkItemStatus.Assigned or WorkItemStatus.Running);

            var destination = assigned is null ? visual.Home : visual.Workstation;
            visual.Position = visual.Position.MoveToward(destination, (float)(150 * delta));
        }

        QueueRedraw();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton
            { ButtonIndex: MouseButton.Left, Pressed: true } click
            && _createTaskButton.HasPoint(click.Position))
        {
            CreateResearchTask();
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, _worldSize), new Color("#09111f"));
        DrawGrid();

        DrawString(ThemeDB.FallbackFont, new Vector2(48, 54),
            "ULTRON  /  AGENT OPERATIONS", HorizontalAlignment.Left, -1, 25,
            new Color("#e2e8f0"));
        DrawString(ThemeDB.FallbackFont, new Vector2(48, 82),
            "LIVE CORE STATE  •  LOCAL SIMULATION  •  NO FABRICATED AI ACTIVITY",
            HorizontalAlignment.Left, -1, 12, new Color("#94a3b8"));

        DrawRect(_createTaskButton, new Color("#075985"));
        DrawRect(_createTaskButton, new Color("#38bdf8"), false, 2);
        DrawString(ThemeDB.FallbackFont, _createTaskButton.Position + new Vector2(18, 28),
            "＋  CREATE RESEARCH TASK", HorizontalAlignment.Left, -1, 14,
            new Color("#f0f9ff"));

        DrawString(ThemeDB.FallbackFont, new Vector2(300, 140),
            _notice, HorizontalAlignment.Left, 900, 13, new Color("#7dd3fc"));

        DrawBuilding(new Rect2(80, 190, 220, 145), "RESEARCH LAB", "#0e7490");
        DrawBuilding(new Rect2(400, 190, 220, 145), "ENGINEERING", "#2563eb");
        DrawBuilding(new Rect2(720, 190, 220, 145), "ANALYSIS", "#7c3aed");
        DrawBuilding(new Rect2(1040, 190, 220, 145), "INSPECTION", "#b45309");
        DrawBuilding(new Rect2(400, 510, 220, 145), "ARCHIVE", "#0f766e");

        foreach (var visual in _visuals)
            DrawAgent(visual);

        DrawTaskPanel();
        DrawString(ThemeDB.FallbackFont, new Vector2(48, 862),
            "STATUS: ASSIGNED = real Core task state  |  WORKING = requires a registered executor  |  IDLE = no active assignment",
            HorizontalAlignment.Left, 1320, 11, new Color("#64748b"));
    }

    private void RegisterAgent(
        string id, string name, AgentRole role, Vector2 home, Vector2 workstation)
    {
        var profile = new AgentProfile(
            id, name, role, [role.ToString().ToLowerInvariant()], new HashSet<string>());
        _orchestrator.RegisterAgent(profile);
        var visual = new AgentVisual(profile, home, workstation);
        _visuals.Add(visual);
        _visualById.Add(id, visual);
    }

    private void CreateResearchTask()
    {
        if (_orchestrator.Tasks.Any(task =>
            task.Status is WorkItemStatus.Queued or WorkItemStatus.Assigned or WorkItemStatus.Running))
        {
            _notice = "TASK NOT CREATED  /  Complete or resolve the active task first";
            return;
        }

        _taskNumber++;
        var task = _orchestrator.Submit(
            $"Research task {_taskNumber}",
            "Prepare a concise inventory of the local ULTRON project structure. " +
            "No external network, shell, or file changes are authorized by this simulation.",
            "operator");
        _orchestrator.Assign(task.Id, "researcher");
        _notice = $"TASK {task.Id.ToString()[..8].ToUpperInvariant()} ASSIGNED  /  Researcher navigating to Research Lab";
    }

    private void DrawGrid()
    {
        for (var x = 0; x <= (int)_worldSize.X; x += 40)
            DrawLine(new Vector2(x, 160), new Vector2(x, 820), new Color("#142235"), 1);
        for (var y = 160; y <= 820; y += 40)
            DrawLine(new Vector2(40, y), new Vector2(1380, y), new Color("#142235"), 1);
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
        var activeTask = _orchestrator.Tasks.FirstOrDefault(task =>
            task.AssignedAgentId == visual.Profile.Id
            && task.Status is WorkItemStatus.Assigned or WorkItemStatus.Running);
        var isAssigned = activeTask is not null;
        var body = isAssigned ? new Color("#22d3ee") : new Color("#64748b");
        var position = visual.Position;

        if (isAssigned)
            DrawLine(position, visual.Workstation, new Color("#164e63"), 2);

        // Small, deliberately robotic marker rather than a human-like avatar.
        DrawRect(new Rect2(position + new Vector2(-10, -10), new Vector2(20, 20)),
            new Color("#0f2438"));
        DrawRect(new Rect2(position + new Vector2(-7, -7), new Vector2(14, 14)), body);
        DrawRect(new Rect2(position + new Vector2(-4, -3), new Vector2(3, 3)),
            new Color("#e0f2fe"));
        DrawRect(new Rect2(position + new Vector2(2, -3), new Vector2(3, 3)),
            new Color("#e0f2fe"));

        DrawString(ThemeDB.FallbackFont, position + new Vector2(-48, 28),
            visual.Profile.DisplayName, HorizontalAlignment.Center, 96, 12,
            new Color("#e2e8f0"));
        DrawString(ThemeDB.FallbackFont, position + new Vector2(-48, 44),
            isAssigned ? "ASSIGNED" : "IDLE", HorizontalAlignment.Center, 96, 10,
            isAssigned ? new Color("#67e8f9") : new Color("#94a3b8"));
    }

    private void DrawTaskPanel()
    {
        var panel = new Rect2(48, 745, 1320, 92);
        DrawRect(panel, new Color("#101d2e"));
        DrawRect(panel, new Color("#29445f"), false, 1);
        DrawString(ThemeDB.FallbackFont, panel.Position + new Vector2(16, 25),
            "TASK QUEUE", HorizontalAlignment.Left, -1, 13, new Color("#cbd5e1"));

        var tasks = _orchestrator.Tasks.OrderByDescending(task => task.CreatedAt).Take(3).ToArray();
        if (tasks.Length == 0)
        {
            DrawString(ThemeDB.FallbackFont, panel.Position + new Vector2(16, 57),
                "No tasks yet. Create a research task to see an agent receive and navigate to an assignment.",
                HorizontalAlignment.Left, 1250, 12, new Color("#64748b"));
            return;
        }

        var task = tasks[0];
        DrawString(ThemeDB.FallbackFont, panel.Position + new Vector2(16, 55),
            $"{task.Title}   •   {task.Status.ToString().ToUpperInvariant()}   •   AGENT: {task.AssignedAgentId}",
            HorizontalAlignment.Left, 1250, 13, new Color("#67e8f9"));
        DrawString(ThemeDB.FallbackFont, panel.Position + new Vector2(16, 76),
            "Execution is deliberately not simulated: no Researcher handler is registered yet.",
            HorizontalAlignment.Left, 1250, 11, new Color("#fbbf24"));
    }
}
