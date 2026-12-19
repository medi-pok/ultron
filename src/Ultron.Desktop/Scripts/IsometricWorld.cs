using Godot;
using System.Collections.Generic;

namespace Ultron.Desktop;

/// <summary>
/// Isometric 3D environment prototype for the ULTRON living-workspace direction.
/// Agent motion here is ambient idle animation only; task-linked movement will be
/// driven by real Core lifecycle events in the integration pass.
/// </summary>
public partial class IsometricWorld : Node3D
{
    [Export] public Color FloorColor { get; set; } = new("#e52caa");
    [Export] public Color AccentColor { get; set; } = new("#38e8e0");
    [Export] public Color WallColor { get; set; } = new("#151b52");

    private readonly List<(Node3D Root, float Phase)> _agents = [];
    private double _elapsed;

    public override void _Ready()
    {
        BuildEnvironment();
        BuildWorkstations();
        BuildAgents();
        BuildLighting();
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        foreach (var (root, phase) in _agents)
        {
            var bob = Mathf.Sin((float)_elapsed * 1.7f + phase) * 0.035f;
            root.Position = new Vector3(root.Position.X, 0.76f + bob, root.Position.Z);
            root.Rotation = new Vector3(0, Mathf.Sin((float)_elapsed * 0.35f + phase) * 0.07f, 0);
        }
    }

    private void BuildEnvironment()
    {
        var floor = Box("Platform", new Vector3(14.5f, 0.45f, 9.5f),
            new Vector3(0, -0.25f, 0), Material(FloorColor, 0.22f, 0.72f));
        AddChild(floor);

        var top = Box("WorkspaceFloor", new Vector3(13.9f, 0.08f, 8.9f),
            new Vector3(0, 0.02f, 0), Material(new Color("#25205d"), 0.15f, 0.28f));
        AddChild(top);

        AddChild(Box("BackWall", new Vector3(13.9f, 3.2f, 0.18f),
            new Vector3(0, 1.62f, -4.42f), Material(WallColor, 0.18f, 0.45f)));
        AddChild(Box("LeftWall", new Vector3(0.18f, 3.2f, 8.8f),
            new Vector3(-6.92f, 1.62f, 0), Material(WallColor, 0.18f, 0.45f)));

        AddChild(Box("FrontNeonEdge", new Vector3(14.2f, 0.09f, 0.10f),
            new Vector3(0, 0.12f, 4.55f), Material(AccentColor, 0.35f, 1.8f)));
        AddChild(Box("RightNeonEdge", new Vector3(0.10f, 0.09f, 9.0f),
            new Vector3(7.05f, 0.12f, 0), Material(AccentColor, 0.35f, 1.8f)));

        var camera = new Camera3D
        {
            Name = "IsometricCamera",
            Projection = Camera3D.ProjectionType.Orthogonal,
            Size = 16.8f,
            Position = new Vector3(10.5f, 11.5f, 13.5f),
            Current = true
        };
        camera.LookAt(new Vector3(0, 0.45f, 0), Vector3.Up);
        AddChild(camera);
    }

    private void BuildWorkstations()
    {
        var stations = new[]
        {
            ("RESEARCH", new Vector3(-4.5f, 0, -2.2f), new Color("#42d8ed")),
            ("ENGINEERING", new Vector3(-1.3f, 0, -2.6f), new Color("#b28cff")),
            ("ANALYSIS", new Vector3(2.2f, 0, -2.4f), new Color("#6ce0b5")),
            ("INSPECTION", new Vector3(4.5f, 0, 0.8f), new Color("#ffb36b")),
            ("ARCHIVE", new Vector3(-3.8f, 0, 2.2f), new Color("#7ad1cb")),
            ("COMMAND", new Vector3(0.2f, 0, 2.2f), new Color("#f16cc8"))
        };

        foreach (var (label, position, color) in stations)
        {
            AddChild(Box($"{label}_Desk", new Vector3(1.75f, 0.18f, 1.1f),
                position + new Vector3(0, 0.72f, 0), Material(new Color("#283a73"), 0.2f, 0.4f)));
            AddChild(Box($"{label}_Console", new Vector3(0.95f, 0.08f, 0.48f),
                position + new Vector3(0, 0.86f, -0.12f), Material(color, 0.3f, 1.25f)));
            AddChild(Box($"{label}_Screen", new Vector3(0.72f, 0.58f, 0.07f),
                position + new Vector3(0, 1.18f, -0.42f), Material(color.Darkened(0.18f), 0.25f, 1.1f)));
            AddLabel(label, position + new Vector3(0, 1.65f, 0), color);
        }
    }

    private void BuildAgents()
    {
        var agents = new[]
        {
            ("DIRECTOR", new Vector3(0.1f, 0, 1.7f), new Color("#59dfea")),
            ("RESEARCHER", new Vector3(-4.5f, 0, -1.25f), new Color("#63baff")),
            ("ENGINEER", new Vector3(-1.3f, 0, -1.55f), new Color("#b28cff")),
            ("ANALYST", new Vector3(2.2f, 0, -1.35f), new Color("#6ce0b5")),
            ("INSPECTOR", new Vector3(4.5f, 0, 1.65f), new Color("#ffb36b")),
            ("ARCHIVIST", new Vector3(-3.8f, 0, 3.05f), new Color("#7ad1cb"))
        };

        var index = 0;
        foreach (var (name, position, color) in agents)
        {
            var root = new Node3D { Name = $"{name}_Persona", Position = new Vector3(position.X, 0.76f, position.Z) };
            AddChild(root);
            root.AddChild(Mesh("Body", new CapsuleMesh { Radius = 0.25f, Height = 0.72f },
                new Vector3(0, 0.05f, 0), Material(new Color("#182b55"), 0.25f, 0.55f)));
            root.AddChild(Mesh("Head", new SphereMesh { Radius = 0.25f, Height = 0.42f },
                new Vector3(0, 0.52f, 0), Material(new Color("#253c70"), 0.25f, 0.65f)));
            root.AddChild(Mesh("Visor", new BoxMesh { Size = new Vector3(0.32f, 0.075f, 0.08f) },
                new Vector3(0, 0.55f, -0.205f), Material(color, 0.35f, 1.5f)));
            root.AddChild(Mesh("ShoulderGlow", new SphereMesh { Radius = 0.07f, Height = 0.14f },
                new Vector3(-0.23f, 0.2f, 0), Material(color, 0.3f, 1.2f)));
            AddLabel(name, position + new Vector3(0, 1.55f, 0), color);
            _agents.Add((root, index * 0.9f));
            index++;
        }
    }

    private void BuildLighting()
    {
        var world = new WorldEnvironment();
        var environment = new Environment
        {
            BackgroundMode = Environment.BGMode.Color,
            BackgroundColor = new Color("#090b28"),
            AmbientLightSource = Environment.AmbientSource.Color,
            AmbientLightColor = new Color("#8b8acb"),
            AmbientLightEnergy = 0.8f
        };
        world.Environment = environment;
        AddChild(world);

        var key = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-48, -32, 0),
            LightColor = new Color("#a9caff"),
            LightEnergy = 1.25f,
            ShadowEnabled = true
        };
        AddChild(key);

        AddGlow(new Vector3(-4.8f, 2.4f, -2.2f), new Color("#ed48ce"), 2.0f);
        AddGlow(new Vector3(4.8f, 2.3f, 1.4f), new Color("#32e9e0"), 2.2f);
        AddGlow(new Vector3(0, 2.5f, 0), new Color("#8068ff"), 1.2f);
    }

    private void AddGlow(Vector3 position, Color color, float energy)
    {
        var light = new OmniLight3D
        {
            Position = position,
            LightColor = color,
            LightEnergy = energy,
            OmniRange = 6.0f
        };
        AddChild(light);
    }

    private void AddLabel(string value, Vector3 position, Color color)
    {
        var label = new Label3D
        {
            Text = value,
            Position = position,
            FontSize = 28,
            PixelSize = 0.0045f,
            Billboard = BaseMaterial3D.BillboardMode.Enabled,
            Modulate = color,
            OutlineSize = 5,
            OutlineModulate = new Color("#10122f")
        };
        AddChild(label);
    }

    private static MeshInstance3D Box(string name, Vector3 size, Vector3 position, Material material)
    {
        return Mesh(name, new BoxMesh { Size = size }, position, material);
    }

    private static MeshInstance3D Mesh(string name, Mesh mesh, Vector3 position, Material material)
    {
        return new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            Position = position,
            MaterialOverride = material
        };
    }

    private static StandardMaterial3D Material(Color color, float metallic, float emission)
    {
        return new StandardMaterial3D
        {
            AlbedoColor = color,
            Metallic = metallic,
            Roughness = 0.38f,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = emission
        };
    }
}
