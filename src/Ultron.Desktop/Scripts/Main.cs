using Godot;
using Ultron.Core.Agents;

namespace Ultron.Desktop;

public partial class Main : Node2D
{
    private readonly AgentProfile[] _agents =
    [
        new("director", "Director", AgentRole.Director, ["planning"], new HashSet<string>()),
        new("researcher", "Researcher", AgentRole.Researcher, ["research"], new HashSet<string>()),
        new("engineer", "Engineer", AgentRole.Engineer, ["coding"], new HashSet<string>()),
        new("analyst", "Analyst", AgentRole.Analyst, ["analysis"], new HashSet<string>()),
        new("inspector", "Inspector", AgentRole.Inspector, ["quality"], new HashSet<string>()),
        new("archivist", "Archivist", AgentRole.Archivist, ["memory"], new HashSet<string>())
    ];

    private double _elapsed;

    public override void _Ready()
    {
        GetWindow().Title = "ULTRON — Living AI Organization";
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, GetViewportRect().Size), new Color("#0b1220"));
        DrawString(ThemeDB.FallbackFont, new Vector2(48, 54),
            "ULTRON / SIMULATION FOUNDATION", HorizontalAlignment.Left, -1, 22,
            new Color("#dbeafe"));
        DrawString(ThemeDB.FallbackFont, new Vector2(48, 82),
            "Visual prototype only — AI task execution is not connected yet",
            HorizontalAlignment.Left, -1, 13, new Color("#94a3b8"));

        DrawBuilding(new Rect2(100, 170, 250, 150), "RESEARCH LAB");
        DrawBuilding(new Rect2(420, 170, 250, 150), "ENGINEERING");
        DrawBuilding(new Rect2(740, 170, 250, 150), "ANALYSIS");
        DrawBuilding(new Rect2(1060, 170, 250, 150), "AI CORE");
        DrawBuilding(new Rect2(420, 470, 250, 150), "ARCHIVE");

        for (var i = 0; i < _agents.Length; i++)
        {
            var target = AgentHome(i);
            var phase = _elapsed * (0.45 + i * 0.035) + i * 1.7;
            var offset = new Vector2(Mathf.Cos((float)phase) * 24, Mathf.Sin((float)phase * 0.7f) * 12);
            var position = target + offset;
            DrawCircle(position, 13, new Color("#38bdf8"));
            DrawCircle(position, 5, new Color("#e0f2fe"));
            DrawString(ThemeDB.FallbackFont, position + new Vector2(-36, 34),
                _agents[i].DisplayName, HorizontalAlignment.Center, 74, 12,
                new Color("#cbd5e1"));
        }
    }

    private void DrawBuilding(Rect2 rect, string label)
    {
        DrawRect(rect, new Color("#142338"));
        DrawRect(new Rect2(rect.Position, new Vector2(rect.Size.X, 5)), new Color("#38bdf8"));
        DrawRect(rect, new Color("#29445f"), false, 2);
        DrawString(ThemeDB.FallbackFont, rect.Position + new Vector2(18, 34),
            label, HorizontalAlignment.Left, -1, 15, new Color("#e2e8f0"));
    }

    private static Vector2 AgentHome(int index) => index switch
    {
        0 => new Vector2(225, 390),
        1 => new Vector2(225, 360),
        2 => new Vector2(545, 390),
        3 => new Vector2(865, 390),
        4 => new Vector2(545, 680),
        _ => new Vector2(1185, 390)
    };
}
