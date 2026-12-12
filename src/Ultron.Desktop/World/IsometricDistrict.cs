using Godot;

namespace Ultron.Desktop.World;

/// <summary>Procedural first-district prototype. Geometry is temporary until sprite assets are approved.</summary>
public partial class IsometricDistrict : Node2D
{
    private readonly (string Name, string Role, Vector2 Ground, Color Outfit)[] _people =
    [
        ("Mira", "RESEARCH", new(-160, 96), new("#C97855")),
        ("Theo", "ENGINEERING", new(176, 128), new("#65B7B0")),
        ("Ari", "COORDINATION", new(0, 256), new("#E8B85C"))
    ];
    private Camera2D _camera = null!;
    private int _selected = -1;
    private bool _dragging;
    private Vector2 _lastMouse;

    public override void _Ready()
    {
        _camera = new Camera2D { Position = new(0, 170), Zoom = new(1.05f, 1.05f) };
        AddChild(_camera);
        _camera.MakeCurrent();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton m)
        {
            if (m.ButtonIndex == MouseButton.Middle) { _dragging = m.Pressed; _lastMouse = m.Position; }
            if (m.Pressed && m.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                var factor = m.ButtonIndex == MouseButton.WheelUp ? 1.12f : 1f / 1.12f;
                _camera.Zoom = Vector2.One * Mathf.Clamp(_camera.Zoom.X * factor, 0.65f, 1.65f);
            }
            if (m.Pressed && m.ButtonIndex == MouseButton.Left)
            {
                var world = GetGlobalMousePosition();
                for (var i = 0; i < _people.Length; i++)
                    if (world.DistanceTo(_people[i].Ground + new Vector2(0, -22)) < 30 / _camera.Zoom.X)
                    { Focus(i); break; }
            }
        }
        else if (e is InputEventMouseMotion motion && _dragging)
        {
            _camera.Position -= (motion.Position - _lastMouse) / _camera.Zoom;
            _lastMouse = motion.Position;
        }
        else if (e is InputEventKey { Pressed: true, Echo: false } k)
        {
            if (k.Keycode is Key.Key1 or Key.Key2 or Key.Key3) Focus((int)k.Keycode - (int)Key.Key1);
            if (k.Keycode == Key.Key0) { _selected = -1; _camera.Position = new(0, 170); _camera.Zoom = new(1.05f, 1.05f); }
        }
    }

    private void Focus(int index) { _selected = index; _camera.Position = _people[index].Ground + new Vector2(0, 90); }

    public override void _Draw()
    {
        DrawRect(new Rect2(-2400, -1600, 4800, 3200), new("#DCE7C9"));
        for (var y = -8; y <= 8; y++)
        for (var x = -10; x <= 10; x++)
        {
            var cell = new Vector2I(x, y);
            DrawPolygon(IsometricGrid.GetDiamondCorners(cell),
                [((x + y) & 1) == 0 ? new Color("#A9BE91") : new Color("#79A96B")]);
        }

        DrawPolyline([new(-560, 340), new(-340, 120), new(-90, 20), new(0, -80), new(180, 10), new(410, 230), new(570, 360)], new("#E8DCC3"), 36, true);
        DrawBuilding(new(0, -260), 190, 390, "ULTRON TOWER", true);
        DrawBuilding(new(-340, 50), 145, 150, "RESEARCH", false);
        DrawBuilding(new(340, 70), 145, 150, "ENGINEERING", false);
        DrawPlaza(new(0, 150));
        foreach (var p in new[] { new Vector2(-540,-20), new(520,-40), new(-500,400), new(510,420), new(-80,440), new(90,-480) }) DrawTree(p);
        for (var i = 0; i < _people.Length; i++) DrawPerson(i);
        DrawHud();
    }

    private void DrawBuilding(Vector2 p, float w, float h, string name, bool tower)
    {
        var d = w * 0.58f;
        var top = p + new Vector2(0, -h);
        DrawPolygon([p, p + new Vector2(-w,-d), top + new Vector2(-w,-d), top], [new("#CBB997")]);
        DrawPolygon([p, p + new Vector2(w,-d), top + new Vector2(w,-d), top], [new("#B8A27F")]);
        DrawPolygon([top + new Vector2(-w,-d), top + new Vector2(0,-d*2), top + new Vector2(w,-d), top], [new("#F2E8D2")]);
        DrawRect(new Rect2(top + new Vector2(-w*.55f, 18), new(w*1.1f, 12)), new("#65B7B0"));
        for (var i=-1;i<=1;i++) DrawRect(new Rect2(top + new Vector2(i*44, 68), new(20, tower?46:34)), new("#E8B85C"));
        if (tower) { DrawCircle(top + new Vector2(0,-35), 37, new("#65B7B0")); DrawCircle(top + new Vector2(0,-35), 24, new("#D8F0D9")); }
        DrawString(ThemeDB.FallbackFont, p + new Vector2(-w, 24), name, HorizontalAlignment.Center, w*2, 15, new("#263B3A"));
    }

    private void DrawPlaza(Vector2 p)
    {
        DrawPolygon([p+new Vector2(0,-110),p+new Vector2(190,0),p+new Vector2(0,110),p+new Vector2(-190,0)], [new("#D8C7A6")]);
        DrawCircle(p, 27, new("#65B7B0")); DrawCircle(p, 15, new("#D8F0D9"));
    }

    private void DrawTree(Vector2 p)
    {
        DrawLine(p, p+new Vector2(0,-34), new("#805C3E"), 9);
        DrawCircle(p+new Vector2(0,-55),30,new("#356B50"));
        DrawCircle(p+new Vector2(-17,-67),19,new("#79A96B"));
        DrawCircle(p+new Vector2(16,-69),18,new("#A9BE91"));
    }

    private void DrawPerson(int i)
    {
        var person = _people[i]; var p = person.Ground;
        DrawCircle(p+new Vector2(0,3),12,new("#52664D"));
        DrawRect(new Rect2(p+new Vector2(-8,-30),new(16,23)),person.Outfit);
        DrawCircle(p+new Vector2(0,-39),10,new("#E7B995"));
        DrawArc(p+new Vector2(0,-41),10,Mathf.Pi,Mathf.Tau,16,new("#594336"),5);
        DrawCircle(p+new Vector2(-3,-39),1.5f,new("#263B3A")); DrawCircle(p+new Vector2(3,-39),1.5f,new("#263B3A"));
        if (_selected==i) DrawArc(p+new Vector2(0,-19),23,0,Mathf.Tau,32,new("#F2E8D2"),3);
        DrawString(ThemeDB.FallbackFont,p+new Vector2(-55,25),person.Name,HorizontalAlignment.Center,110,13,new("#263B3A"));
        DrawString(ThemeDB.FallbackFont,p+new Vector2(-55,41),person.Role,HorizontalAlignment.Center,110,9,new("#356B50"));
    }

    private void DrawHud()
    {
        DrawRect(new Rect2(-680,-510,440,84),new Color("#F2E8D2",.94f));
        DrawString(ThemeDB.FallbackFont,new(-654,-477),"ULTRON / THE LIVING CITY",HorizontalAlignment.Left,-1,20,new("#263B3A"));
        DrawString(ThemeDB.FallbackFont,new(-654,-450),"DISTRICT VIEW • FIRST WORLD PROTOTYPE",HorizontalAlignment.Left,-1,11,new("#356B50"));
        DrawRect(new Rect2(280,-510,400,84),new Color("#F2E8D2",.94f));
        DrawString(ThemeDB.FallbackFont,new(300,-477),"1–3 FOCUS PEOPLE • 0 RESET",HorizontalAlignment.Left,-1,12,new("#263B3A"));
        DrawString(ThemeDB.FallbackFont,new(300,-450),"MIDDLE-DRAG PAN • WHEEL ZOOM",HorizontalAlignment.Left,-1,11,new("#356B50"));
    }
}
