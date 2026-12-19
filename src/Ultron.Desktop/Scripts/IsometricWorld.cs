using Godot;
using System.Collections.Generic;

namespace Ultron.Desktop;

/// <summary>
/// Procedural, low-cost isometric office blockout for ULTRON.
/// Persona motion is deliberately ambient until real Core task events are wired in.
/// </summary>
public partial class IsometricWorld : Node3D
{
    [Export] public Color FloorColor { get; set; } = new("#d9d3c8");
    [Export] public Color WallColor { get; set; } = new("#f1eee7");
    [Export] public Color WoodColor { get; set; } = new("#b8875d");
    [Export] public Color AccentColor { get; set; } = new("#4c8c9b");

    private sealed record PersonaVisual(
        Node3D Root,
        float BaseY,
        float Phase,
        StandardMaterial3D BadgeMaterial,
        StandardMaterial3D IndicatorMaterial,
        MeshInstance3D Indicator,
        Label3D StatusLabel);

    private readonly Dictionary<string, PersonaVisual> _personas = new(StringComparer.OrdinalIgnoreCase);
    private double _elapsed;

    private StandardMaterial3D _floorMaterial = null!;
    private StandardMaterial3D _wallMaterial = null!;
    private StandardMaterial3D _woodMaterial = null!;
    private StandardMaterial3D _whiteMaterial = null!;
    private StandardMaterial3D _glassMaterial = null!;
    private StandardMaterial3D _darkMaterial = null!;
    private StandardMaterial3D _plantMaterial = null!;
    private StandardMaterial3D _screenMaterial = null!;

    public override void _Ready()
    {
        CreateMaterials();
        BuildFloorAndWalls();
        BuildReception();
        BuildOpenOffice();
        BuildMeetingRoom();
        BuildDirectorNook();
        BuildArchiveAndLounge();
        BuildLightingAndCamera();
        BuildPersonas();
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        foreach (var persona in _personas.Values)
        {
            var bob = Mathf.Sin((float)_elapsed * 1.35f + persona.Phase) * 0.018f;
            persona.Root.Position = new Vector3(persona.Root.Position.X, persona.BaseY + bob, persona.Root.Position.Z);
            persona.Root.Rotation = new Vector3(0, Mathf.Sin((float)_elapsed * 0.28f + persona.Phase) * 0.035f, 0);
        }
    }

    private void CreateMaterials()
    {
        _floorMaterial = Material(FloorColor, 0.92f);
        _wallMaterial = Material(WallColor, 0.88f);
        _woodMaterial = Material(WoodColor, 0.78f);
        _whiteMaterial = Material(new Color("#f8f7f2"), 0.82f);
        _glassMaterial = Material(new Color("#a9cbd0", 0.42f), 0.24f);
        _darkMaterial = Material(new Color("#39434a"), 0.55f);
        _plantMaterial = Material(new Color("#568565"), 0.9f);
        _screenMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color("#344b55"),
            Roughness = 0.28f,
            Metallic = 0.08f,
            EmissionEnabled = true,
            Emission = new Color("#527b83"),
            EmissionEnergyMultiplier = 0.18f
        };
    }

    private void BuildFloorAndWalls()
    {
        AddChild(Box("OfficeBase", new Vector3(18.2f, 0.42f, 12.2f),
            new Vector3(0, -0.23f, 0), Material(new Color("#8e9694"), 0.9f)));
        AddChild(Box("MainFloor", new Vector3(17.7f, 0.12f, 11.7f),
            new Vector3(0, 0.035f, 0), _floorMaterial));

        // Perimeter walls leave the front and right sides open for the isometric cutaway.
        AddChild(Box("RearWall", new Vector3(17.7f, 3.0f, 0.16f),
            new Vector3(0, 1.55f, -5.85f), _wallMaterial));
        AddChild(Box("LeftWall", new Vector3(0.16f, 3.0f, 11.55f),
            new Vector3(-8.82f, 1.55f, -0.05f), _wallMaterial));

        AddPartition(new Vector3(-1.0f, 1.15f, -3.85f), new Vector3(0.10f, 2.25f, 3.8f));

        // The meeting room and director nook must remain reachable from the main workspace.
        // Split the partitions to create human-scale door openings instead of sealed rooms.
        AddPartition(new Vector3(4.75f, 1.15f, -4.75f), new Vector3(0.10f, 2.25f, 1.95f));
        AddPartition(new Vector3(4.75f, 1.15f, -1.20f), new Vector3(0.10f, 2.25f, 2.50f));
        AddPartition(new Vector3(4.55f, 1.15f, 0.05f), new Vector3(1.80f, 2.25f, 0.10f));
        AddPartition(new Vector3(7.75f, 1.15f, 0.05f), new Vector3(2.00f, 2.25f, 0.10f));
        AddChild(Box("ReceptionFeatureWall", new Vector3(4.0f, 2.0f, 0.12f),
            new Vector3(-5.9f, 1.08f, -5.65f), Material(new Color("#d7ddd7"), 0.9f)));
        AddLabel("ULTRON  /  OFFICE", new Vector3(-5.9f, 2.1f, -5.48f), new Color("#547984"));
    }

    private void BuildReception()
    {
        AddChild(Box("ReceptionDesk", new Vector3(2.5f, 0.9f, 0.85f),
            new Vector3(-6.0f, 0.52f, -3.75f), _woodMaterial));
        AddChild(Box("ReceptionCounterTop", new Vector3(2.65f, 0.12f, 0.95f),
            new Vector3(-6.0f, 1.02f, -3.75f), _whiteMaterial));
        AddChild(Box("ReceptionDisplay", new Vector3(0.72f, 0.48f, 0.08f),
            new Vector3(-6.0f, 1.34f, -4.0f), _screenMaterial));
        AddPlant(new Vector3(-7.7f, 0.1f, -2.9f), 0.9f);
        AddPlant(new Vector3(-4.2f, 0.1f, -4.5f), 0.75f);
        AddLabel("RECEPTION", new Vector3(-6.0f, 1.9f, -3.5f), new Color("#547984"));
    }

    private void BuildOpenOffice()
    {
        var desks = new[]
        {
            ("RESEARCH", new Vector3(-5.5f, 0, -0.4f), new Color("#6b9db0")),
            ("ENGINEERING", new Vector3(-2.8f, 0, -0.4f), new Color("#8b83b4")),
            ("ANALYSIS", new Vector3(1.0f, 0, -0.35f), new Color("#729b84")),
            ("INSPECTION", new Vector3(2.7f, 0, 2.0f), new Color("#c18d61")),
            ("ARCHIVE", new Vector3(-5.3f, 0, 2.65f), new Color("#6f9b96"))
        };

        foreach (var (name, position, accent) in desks)
        {
            AddDesk(name, position, accent);
        }

        AddPlant(new Vector3(-7.9f, 0.1f, 1.6f), 0.95f);
        AddPlant(new Vector3(3.7f, 0.1f, -0.8f), 0.85f);
        AddLabel("OPEN WORKSPACE", new Vector3(-2.5f, 2.15f, -5.35f), new Color("#547984"));
    }

    private void AddDesk(string name, Vector3 position, Color accent)
    {
        AddChild(Box($"{name}_DeskTop", new Vector3(1.85f, 0.14f, 0.95f),
            position + new Vector3(0, 0.82f, 0), _woodMaterial));
        AddChild(Box($"{name}_DeskLegA", new Vector3(0.10f, 0.78f, 0.10f),
            position + new Vector3(-0.78f, 0.39f, -0.34f), _darkMaterial));
        AddChild(Box($"{name}_DeskLegB", new Vector3(0.10f, 0.78f, 0.10f),
            position + new Vector3(0.78f, 0.39f, -0.34f), _darkMaterial));
        AddChild(Box($"{name}_DeskLegC", new Vector3(0.10f, 0.78f, 0.10f),
            position + new Vector3(-0.78f, 0.39f, 0.34f), _darkMaterial));
        AddChild(Box($"{name}_DeskLegD", new Vector3(0.10f, 0.78f, 0.10f),
            position + new Vector3(0.78f, 0.39f, 0.34f), _darkMaterial));

        AddChild(Box($"{name}_Monitor", new Vector3(0.72f, 0.48f, 0.075f),
            position + new Vector3(0, 1.18f, -0.29f), _screenMaterial));
        AddChild(Box($"{name}_MonitorStand", new Vector3(0.08f, 0.18f, 0.08f),
            position + new Vector3(0, 1.0f, -0.29f), _darkMaterial));
        AddChild(Box($"{name}_Keyboard", new Vector3(0.62f, 0.035f, 0.20f),
            position + new Vector3(0, 0.92f, 0.18f), _whiteMaterial));
        AddChild(Box($"{name}_Mouse", new Vector3(0.12f, 0.05f, 0.16f),
            position + new Vector3(0.43f, 0.94f, 0.16f), _whiteMaterial));

        AddChild(Box($"{name}_ChairSeat", new Vector3(0.58f, 0.16f, 0.56f),
            position + new Vector3(0, 0.48f, 0.92f), _darkMaterial));
        AddChild(Box($"{name}_ChairBack", new Vector3(0.58f, 0.65f, 0.13f),
            position + new Vector3(0, 0.84f, 1.16f), _darkMaterial));
        AddLabel(name, position + new Vector3(0, 1.78f, -0.2f), accent);
    }

    private void BuildMeetingRoom()
    {
        // Glass walls are intentionally low and translucent to keep the miniature readable.
        AddChild(Box("MeetingGlassRear", new Vector3(4.8f, 1.95f, 0.07f),
            new Vector3(6.25f, 1.0f, -5.0f), _glassMaterial));
        AddChild(Box("MeetingGlassSide", new Vector3(0.07f, 1.95f, 2.6f),
            new Vector3(3.85f, 1.0f, -3.7f), _glassMaterial));
        AddChild(Box("MeetingTable", new Vector3(2.65f, 0.16f, 1.35f),
            new Vector3(6.0f, 0.86f, -3.65f), _woodMaterial));

        for (var i = 0; i < 4; i++)
        {
            var x = 5.05f + (i % 2) * 1.9f;
            var z = -4.55f + (i / 2) * 1.8f;
            AddChild(Box($"MeetingChair_{i}", new Vector3(0.48f, 0.55f, 0.48f),
                new Vector3(x, 0.34f, z), _darkMaterial));
        }

        AddChild(Box("MeetingWhiteboard", new Vector3(1.6f, 1.0f, 0.07f),
            new Vector3(7.8f, 1.35f, -5.68f), _whiteMaterial));
        AddLabel("MEETING ROOM", new Vector3(6.0f, 2.2f, -3.0f), new Color("#547984"));
    }

    private void BuildDirectorNook()
    {
        AddChild(Box("DirectorDesk", new Vector3(2.2f, 0.14f, 1.0f),
            new Vector3(6.8f, 0.82f, 1.25f), _woodMaterial));
        AddChild(Box("DirectorMonitor", new Vector3(0.82f, 0.52f, 0.07f),
            new Vector3(6.8f, 1.18f, 0.92f), _screenMaterial));
        AddChild(Box("DirectorChair", new Vector3(0.62f, 0.78f, 0.62f),
            new Vector3(6.8f, 0.48f, 2.25f), _darkMaterial));
        AddLabel("DIRECTOR", new Vector3(6.8f, 1.95f, 1.45f), new Color("#547984"));
    }

    private void BuildArchiveAndLounge()
    {
        AddChild(Box("ArchiveShelf", new Vector3(2.4f, 1.75f, 0.42f),
            new Vector3(-7.55f, 0.92f, 4.95f), _woodMaterial));
        for (var row = 0; row < 2; row++)
        for (var column = 0; column < 5; column++)
        {
            var bookColor = new Color[] { new("#829ba0"), new("#c6a27d"), new("#879c83"), new("#b9b6aa") }[(row + column) % 4];
            AddChild(Box($"ArchiveBook_{row}_{column}", new Vector3(0.25f, 0.48f, 0.28f),
                new Vector3(-8.35f + column * 0.38f, 0.48f + row * 0.78f, 4.72f),
                Material(bookColor, 0.9f)));
        }

        AddChild(Box("LoungeSofa", new Vector3(2.35f, 0.55f, 0.85f),
            new Vector3(1.0f, 0.42f, 4.45f), Material(new Color("#879a96"), 0.95f)));
        AddChild(Box("LoungeSofaBack", new Vector3(2.35f, 0.62f, 0.18f),
            new Vector3(1.0f, 0.88f, 4.82f), Material(new Color("#879a96"), 0.95f)));
        AddChild(Box("CoffeeTable", new Vector3(1.3f, 0.12f, 0.72f),
            new Vector3(3.0f, 0.48f, 4.45f), _woodMaterial));
        AddPlant(new Vector3(4.2f, 0.1f, 4.9f), 0.9f);
        AddLabel("ARCHIVE  /  LOUNGE", new Vector3(-3.5f, 2.05f, 5.35f), new Color("#547984"));
    }

    /// <summary>Updates the office representation from the orchestrator's current task snapshot.</summary>
    public void SetAgentTaskState(string agentId, string state)
    {
        if (!_personas.TryGetValue(agentId, out var persona))
            return;

        var normalized = string.IsNullOrWhiteSpace(state) ? "IDLE" : state.Trim().ToUpperInvariant();
        var color = normalized switch
        {
            "WORKING" => new Color("#51d6a0"),
            "WAITING" => new Color("#e2b45c"),
            "APPROVAL" => new Color("#e6a16b"),
            "FAILED" => new Color("#e27d82"),
            "SUCCEEDED" => new Color("#79cda5"),
            "CANCELLED" => new Color("#8995a0"),
            "ASSIGNED" => new Color("#5ba9c2"),
            _ => new Color("#aab4b8")
        };

        persona.BadgeMaterial.AlbedoColor = color;
        persona.IndicatorMaterial.AlbedoColor = color;
        persona.Indicator.Visible = normalized != "IDLE";
        persona.StatusLabel.Text = normalized;
        persona.StatusLabel.Modulate = color;
    }

    private void BuildPersonas()
    {
        var personas = new[]
        {
            ("DIRECTOR", new Vector3(6.8f, 0, 2.8f), new Color("#5c9aa5")),
            ("RESEARCHER", new Vector3(-5.5f, 0, 0.55f), new Color("#6d9fb3")),
            ("ENGINEER", new Vector3(-2.8f, 0, 0.55f), new Color("#9189b6")),
            ("ANALYST", new Vector3(1.0f, 0, 0.55f), new Color("#7d9f87")),
            ("INSPECTOR", new Vector3(2.7f, 0, 2.95f), new Color("#bd916c")),
            ("ARCHIVIST", new Vector3(-5.3f, 0, 3.65f), new Color("#719a95"))
        };

        var index = 0;
        foreach (var (name, position, accent) in personas)
        {
            var root = new Node3D
            {
                Name = $"{name}_Persona",
                Position = new Vector3(position.X, 0.0f, position.Z)
            };
            AddChild(root);

            root.AddChild(Mesh("Body", new CapsuleMesh { Radius = 0.23f, Height = 0.68f },
                new Vector3(0, 0.42f, 0), _whiteMaterial));
            root.AddChild(Mesh("Head", new SphereMesh { Radius = 0.25f, Height = 0.42f },
                new Vector3(0, 0.91f, 0), Material(new Color("#e5e2d9"), 0.7f)));
            root.AddChild(Mesh("FacePanel", new BoxMesh { Size = new Vector3(0.27f, 0.11f, 0.055f) },
                new Vector3(0, 0.93f, -0.215f), Material(new Color("#344a50"), 0.35f)));
            var badgeMaterial = Material(accent, 0.35f);
            root.AddChild(Mesh("RoleBadge", new SphereMesh { Radius = 0.075f, Height = 0.15f },
                new Vector3(-0.2f, 0.55f, -0.04f), badgeMaterial));

            var indicatorMaterial = Material(new Color("#aab4b8"), 0.3f);
            var indicator = Mesh("TaskStateIndicator", new SphereMesh { Radius = 0.09f, Height = 0.18f },
                new Vector3(0, 1.24f, 0), indicatorMaterial);
            indicator.Visible = false;
            root.AddChild(indicator);

            var statusLabel = new Label3D
            {
                Name = "TaskStatusLabel",
                Text = "IDLE",
                Position = new Vector3(0, 1.58f, 0),
                FontSize = 16,
                PixelSize = 0.0042f,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                Modulate = new Color("#aab4b8"),
                OutlineSize = 3,
                OutlineModulate = new Color("#f4f1e9")
            };
            root.AddChild(statusLabel);
            AddLabel(name, position + new Vector3(0, 1.42f, 0), accent);
            _personas[name.ToLowerInvariant()] = new PersonaVisual(
                root, 0.0f, index * 0.85f, badgeMaterial, indicatorMaterial, indicator, statusLabel);
            index++;
        }
    }

    private void AddPartition(Vector3 position, Vector3 size)
    {
        AddChild(Box("OfficePartition", size, position, Material(new Color("#d7dedb"), 0.92f)));
        AddChild(Box("PartitionCap", new Vector3(size.X + 0.05f, 0.08f, size.Z + 0.05f),
            position + new Vector3(0, size.Y / 2f, 0), _whiteMaterial));
    }

    private void AddPlant(Vector3 position, float scale)
    {
        var pot = Mesh("PlantPot", new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.17f, Height = 0.32f },
            position + new Vector3(0, 0.16f * scale, 0), Material(new Color("#b78d70"), 0.9f));
        pot.Scale = new Vector3(scale, scale, scale);
        AddChild(pot);

        for (var i = 0; i < 5; i++)
        {
            var angle = Mathf.Tau * i / 5f;
            var leaf = Mesh("PlantLeaf", new SphereMesh { Radius = 0.15f, Height = 0.42f },
                position + new Vector3(Mathf.Cos(angle) * 0.16f, 0.48f * scale, Mathf.Sin(angle) * 0.16f),
                _plantMaterial);
            leaf.Scale = new Vector3(0.8f, 1.45f, 0.8f) * scale;
            AddChild(leaf);
        }
    }

    private void BuildLightingAndCamera()
    {
        var world = new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color("#dce5e4"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color("#fff1dc"),
                AmbientLightEnergy = 0.72f,
                TonemapMode = Godot.Environment.ToneMapper.Filmic
            }
        };
        AddChild(world);

        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-48, -32, 0),
            LightColor = new Color("#fff0d8"),
            LightEnergy = 1.35f,
            ShadowEnabled = true
        });

        var camera = new Camera3D
        {
            Name = "IsometricCamera",
            Projection = Camera3D.ProjectionType.Orthogonal,
            Size = 18.8f,
            Position = new Vector3(15.5f, 16.5f, 18.5f),
            Current = true
        };
        camera.LookAt(new Vector3(0, 0.55f, 0), Vector3.Up);
        AddChild(camera);
    }

    private void AddLabel(string value, Vector3 position, Color color)
    {
        AddChild(new Label3D
        {
            Text = value,
            Position = position,
            FontSize = 24,
            PixelSize = 0.0045f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            Modulate = color,
            OutlineSize = 4,
            OutlineModulate = new Color("#f4f1e9")
        });
    }

    private static MeshInstance3D Box(string name, Vector3 size, Vector3 position, Material material) =>
        Mesh(name, new BoxMesh { Size = size }, position, material);

    private static MeshInstance3D Mesh(string name, Mesh mesh, Vector3 position, Material material) =>
        new()
        {
            Name = name,
            Mesh = mesh,
            Position = position,
            MaterialOverride = material
        };

    private static StandardMaterial3D Material(Color color, float roughness) =>
        new()
        {
            AlbedoColor = color,
            Roughness = roughness,
            Metallic = 0,
            EmissionEnabled = false
        };
}
