using System.Collections.Generic;
using Godot;

namespace Nothing;

/// <summary>What Main does about the way up: the button in the cage, and the daylight at the top.</summary>
public partial class Main
{
    float _surface;
    Sky _sky;
    static readonly Color DeepAmbient = new(0.42f, 0.50f, 0.55f), DeepFog = new(0.016f, 0.020f, 0.022f);

    /// <summary>The button in the cage.</summary>
    public void PressUp()
    {
        if (_ride != null || _world.Gone) return;
        if (!_world.CarLive)
        {
            _hud.Flash("Nothing. There is no current in it.");
            return;
        }
        _world.Gone = true;
        Net.SendLast();
        BeginRide();
    }

    /// <summary>Somebody else has pressed it. Whoever is standing in the cage goes too.</summary>
    public void LastGone()
    {
        if (_ride == null && _player != null && Cage.Within(Last.CageFrame, _player.GlobalPosition)) BeginRide();
    }

    void BeginRide()
    {
        if (Game.State != GameState.Playing) PutAway();
        _ride = new Ride();
        Session.AddChild(_ride);
    }

    /// <summary>How much of the world is the one above the ground (0: none of it, 1: all of it).</summary>
    public void SetSurface(float k)
    {
        _surface = Mathf.Clamp(k, 0, 1);
        if (_env == null) return;
        if (_surface > 0)
        {
            ApplySurface();
            return;
        }
        _env.BackgroundMode = Environment.BGMode.Color;
        _env.BackgroundEnergyMultiplier = 1;
        _env.AmbientLightColor = DeepAmbient;
        _env.FogLightColor = DeepFog;
        _env.FogEnabled = _env.VolumetricFogEnabled = true;
    }

    /// <summary>Called every frame after the building has set its own darkness.</summary>
    void ApplySurface()
    {
        float k = _surface;
        _sky ??= new Sky
        {
            SkyMaterial = new ProceduralSkyMaterial
            {
                SkyTopColor = new Color(0.34f, 0.37f, 0.42f), SkyHorizonColor = new Color(0.56f, 0.57f, 0.58f), SkyCurve = 0.2f,
                GroundBottomColor = new Color(0.20f, 0.20f, 0.20f), GroundHorizonColor = new Color(0.56f, 0.57f, 0.58f), SunAngleMax = 0, SunCurve = 0.01f,
            },
        };
        _env.Sky = _sky;
        _env.BackgroundMode = Environment.BGMode.Sky;
        _env.BackgroundEnergyMultiplier = k;
        _env.AmbientLightColor = DeepAmbient.Lerp(new Color(0.62f, 0.66f, 0.72f), k);
        _env.AmbientLightEnergy = Mathf.Lerp(_env.AmbientLightEnergy, 0.50f, k);
        _env.FogLightColor = DeepFog.Lerp(new Color(0.30f, 0.33f, 0.36f), k);
        _env.FogDensity = Mathf.Lerp(_env.FogDensity, 0.012f, k);
        _env.VolumetricFogDensity = Mathf.Lerp(_env.VolumetricFogDensity, 0.012f, k);
    }

    /// <summary>The last thing that happens.</summary>
    public void TheEnd()
    {
        if (Game.State == GameState.Ending && _hud.Ended) return;
        Game.State = GameState.Ending;
        _hud.End("LITERALLY  NOTHING\nTO  BE  SCARED  OF\n\n\n\nEsc    leave");
    }

    /// <summary>The men are out of the car: there is nothing more for the player to do but watch them come.</summary>
    public void Taken()
    {
        if (Game.State == GameState.Ending) return;
        PutAway();
        Game.State = GameState.Ending;
    }
}

/// <summary>
/// The way up. Whoever is in the cage on -25 when the button is pressed is put in a cage exactly like it a long way
/// outside the building, and the shaft is run down past that: seventeen landings with a look along a hall of each
/// level, eight more that were bricked up, and then the top. The cage itself never moves, so there is nothing to
/// fall through. Local space: the cage's own (its gate is toward +Z).
/// </summary>
public partial class Ride : Node3D
{
    public static readonly Vector3 Origin = new(-300f, Map.FloorY(Last.Level), -300f);
    const float Pitch = 4f;
    const int Landings = 17, Sealed = 8, TopIndex = Landings + Sealed;
    const float Top = TopIndex * Pitch;
    const float Slow = 1.6f, Fast = 5.2f;
    const uint Under = 524288, Sun = 1048576, Above = Under | Sun;

    readonly Dictionary<int, Node3D> _built = new();
    Node3D _shaft;
    Cage _cage;
    AudioStreamPlayer _motor, _wind;
    AudioStreamPlayer3D _engine;
    DirectionalLight3D _sun;
    Node3D _car;
    readonly Node3D[] _doors = new Node3D[2];
    readonly Suit[] _men = new Suit[2];
    float _t, _travel, _speed, _since, _swing;
    int _phase;      // 0 the gate shuts, 1 going up, 2 at the top, 3 they are coming, 4 it is over
    bool _moved;

    /// <summary>How far up it has got, in metres (for the tests).</summary>
    public float Travel => _travel;
    public int Phase => _phase;
    /// <summary>For the tests: go the rest of the way now.</summary>
    public void Hurry(float to) => _travel = Mathf.Max(_travel, Mathf.Min(to, Top - 0.5f));

    public override void _Ready()
    {
        Transform = new Transform3D(Last.CageFrame.Basis, Origin);
        _shaft = new Node3D();
        AddChild(_shaft);
        _cage = new Cage { Layer = Above, Riding = true, GateWant = 0 };
        AddChild(_cage);
        _motor = new AudioStreamPlayer { Stream = Sfx.Loop("cage_loop"), VolumeDb = -60f, Bus = "World" };
        AddChild(_motor);
        Window();
    }

    // ------------------------------------------------------------------ what goes past
    static MeshInstance3D Put(Node3D parent, string piece, Vector3 at, float yaw = 0, uint layers = Under, bool shadows = true)
    {
        var m = Kit.Make(piece, shadows);
        m.Layers = layers;
        m.Position = at;
        m.Rotation = new Vector3(0, yaw, 0);
        parent.AddChild(m);
        return m;
    }

    static Label3D Paint(Node3D parent, string text, Vector3 at, float yaw, float pixel, Color colour, uint layers = Under)
    {
        var label = new Label3D { Text = text, FontSize = 96, PixelSize = pixel, Modulate = colour, OutlineSize = 0, Shaded = true, Layers = layers, Font = Hud.Serif, Position = at, Rotation = new Vector3(0, yaw, 0) };
        parent.AddChild(label);
        return label;
    }

    static readonly Color Chalk = new(0.78f, 0.76f, 0.70f), Amber = new(0.66f, 0.56f, 0.16f);
    const float Wall = 1.62f;

    /// <summary>Four metres of shaft: three walls (and a fourth, where there is no landing), and the slab above.</summary>
    static void Shaft(Node3D node, int k, bool open, uint layers = Under)
    {
        string wall = "wall_" + "bacbc"[k % 5];
        Put(node, wall, new Vector3(0, 0, -Wall), 0, layers);
        Put(node, wall, new Vector3(-Wall, 0, 0), Mathf.Pi / 2, layers);
        Put(node, wall, new Vector3(Wall, 0, 0), Mathf.Pi / 2, layers);
        if (!open) Put(node, wall, new Vector3(0, 0, Wall), 0, layers);
        Put(node, "wall_low", new Vector3(0, 3, -Wall), 0, layers);
        Put(node, "wall_low", new Vector3(-Wall, 3, 0), Mathf.Pi / 2, layers);
        Put(node, "wall_low", new Vector3(Wall, 3, 0), Mathf.Pi / 2, layers);
        Put(node, "wall_low", new Vector3(0, 3, Wall), 0, layers);
    }

    static OmniLight3D Lamp(Node3D node, Vector3 at, Color colour, float energy, float range = 8f, bool tube = true)
    {
        // a look of two seconds through a gate needs more light than a hall that is walked down
        if (tube) Put(node, "lamp", new Vector3(at.X, 3, at.Z), 0, Under, false);
        if (tube && at.Z > 5.5f && at.Z < 6.5f)
        {
            Put(node, "lamp", new Vector3(at.X, 3, 3.6f), 0, Under, false);
            node.AddChild(new OmniLight3D { Position = new Vector3(at.X, 2.68f, 3.6f), LightColor = colour, LightEnergy = energy * 1.6f, OmniRange = 7f, OmniAttenuation = 1.2f, LightCullMask = Under | World.HandLayer });
        }
        energy *= tube ? 2.0f : 1.5f;
        var light = new OmniLight3D { Position = new Vector3(at.X, tube ? 2.68f : at.Y, at.Z), LightColor = colour, LightEnergy = energy, OmniRange = range, OmniAttenuation = 1.2f, LightCullMask = Under | World.HandLayer, ShadowEnabled = true };
        node.AddChild(light);
        return light;
    }

    /// <summary>A hall three cells long running away from the gate, shut at the far end.</summary>
    static void Hall(Node3D node, string side, string end, int cells = 3, int wide = 1, float from = 3f)
    {
        int half = wide / 2;
        for (int c = 0; c < cells; c++)
        {
            float z = from + 3 * c;
            for (int x = -half; x <= half; x++)
            {
                Put(node, "floor", new Vector3(3 * x, 0, z));
                Put(node, "ceiling", new Vector3(3 * x, 0, z), 0, Under, false);
            }
            Put(node, side, new Vector3(-(1.5f + 3 * half) - 0.12f, 0, z), Mathf.Pi / 2);
            Put(node, side, new Vector3(1.5f + 3 * half + 0.12f, 0, z), Mathf.Pi / 2);
        }
        for (int x = -half; x <= half; x++) Put(node, end, new Vector3(3 * x, 0, from + 3 * cells - 1.5f + 0.12f));
    }

    static readonly Color Tube = new(0.80f, 0.96f, 0.82f), Warm = new(1.0f, 0.82f, 0.56f), Red = new(1f, 0.10f, 0.05f), Blue = new(0.45f, 0.62f, 1f), Green = new(0.45f, 0.95f, 0.60f);

    static void Beam(Node3D node, float z, float height)
    {
        var mat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1f, 0.12f, 0.06f), EmissionEnabled = true, Emission = new Color(1f, 0.08f, 0.04f), EmissionEnergyMultiplier = 4f };
        node.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.006f, BottomRadius = 0.006f, Height = 2.66f, RadialSegments = 6, Rings = 1, Material = mat }, Layers = Under, Position = new Vector3(0, height, z), Rotation = new Vector3(0, 0, Mathf.Pi / 2), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    /// <summary>One level, as much of it as can be seen from a cage that does not stop.</summary>
    Node3D Landing(int k)
    {
        int level = 25 - k;
        var node = new Node3D { Position = new Vector3(0, k * Pitch, 0) };
        Shaft(node, k, true);
        // the number of the level that is coming, on the edge of its floor
        if (k + 1 < Landings) Paint(node, $"\u2212{level - 1}", new Vector3(0, 3.5f, 1.494f), Mathf.Pi, 0.0052f, Amber);
        switch (level)
        {
            case 25:
            {
                // the room it left from: the doorway, the room beyond it, and the machine that sent it
                Hall(node, "wall_a", "wall_a", 1);
                node.GetChild(node.GetChildCount() - 1).QueueFree();        // no wall across the end of the doorway cell
                Put(node, "doorwall", new Vector3(0, 0, 3f));
                Hall(node, "wall_b", "wall_a", 4, 3, 6f);
                Put(node, "wall_a", new Vector3(-3, 0, 4.5f - 0.12f));
                Put(node, "wall_a", new Vector3(3, 0, 4.5f - 0.12f));
                Put(node, "pc_desk", new Vector3(4.38f, 0, 12.2f), -Mathf.Pi / 2);
                Lamp(node, new Vector3(0, 0, 9), Tube, 1.5f, 10f);
                Lamp(node, new Vector3(0, 0, 15), Tube, 1.2f, 10f);
                Lamp(node, new Vector3(3.6f, 1.25f, 12.2f), Green, 0.45f, 3.4f, false);
                Paint(node, "ELEVATOR\nTO  THE  SURFACE", new Vector3(-4.494f, 2.35f, 6f), Mathf.Pi / 2, 0.0016f, Amber);
                break;
            }
            case 24:
                Hall(node, "wall_b", "wall_a");
                Put(node, "tripod_legs", new Vector3(0.3f, 0, 7.4f), 0.4f);
                Put(node, "tripod_head", new Vector3(0.3f, 0, 7.4f), 0.4f + Mathf.Pi);
                Put(node, "grid_mast", new Vector3(-1.1f, 0, 5.0f));
                Lamp(node, new Vector3(0, 0, 6), Tube, 1.1f);
                break;
            case 23:
                Hall(node, "wall_a", "wall_c");
                Put(node, "robot_dock", new Vector3(-1.38f, 0, 6.5f), Mathf.Pi / 2);
                Put(node, "cruc_box", new Vector3(1.38f, 0, 5.2f), -Mathf.Pi / 2);
                Lamp(node, new Vector3(0, 0, 6), Tube, 0.9f);
                Lamp(node, new Vector3(-0.9f, 1.4f, 6.5f), Blue, 0.6f, 3f, false);
                break;
            case 22:
                Hall(node, "wall_b", "wall_b");
                Put(node, "doorwall", new Vector3(0, 0, 9f));
                Put(node, "door", new Vector3(-0.5f, 0, 9f));
                Paint(node, "EMPLOYEES  ONLY", new Vector3(0, 2.45f, 8.874f), Mathf.Pi, 0.0022f, Amber);
                Put(node, "server_rack", new Vector3(-1.05f, 0, 5.4f), Mathf.Pi / 2);
                Lamp(node, new Vector3(0, 0, 6), Tube, 1.0f);
                break;
            case 21:
                Hall(node, "wall_c", "wall_a");
                Put(node, "cruc_box", new Vector3(-1.38f, 0, 4.6f), Mathf.Pi / 2);
                foreach (float z in new[] { 6.2f, 8.4f })
                {
                    foreach (float side in new[] { -1f, 1f }) Put(node, "laser_post", new Vector3(side * 1.33f, 0, z), side < 0 ? Mathf.Pi / 2 : -Mathf.Pi / 2);
                    Beam(node, z, z < 7 ? 0.80f : 1.70f);
                }
                Lamp(node, new Vector3(0, 0, 9), Tube, 0.5f);
                Lamp(node, new Vector3(0, 1.2f, 7.3f), Red, 0.5f, 4f, false);
                break;
            case 20:
                Hall(node, "wall_b", "wall_b");
                Put(node, "cistern_pipe", new Vector3(0.9f, 0, 7.5f));
                Put(node, "rail", new Vector3(0, 0, 9.3f));
                Put(node, "drain_grate", new Vector3(0, 0.005f, 5.2f));
                Lamp(node, new Vector3(0, 0, 6), new Color(0.62f, 0.90f, 0.95f), 0.9f);
                break;
            case 19:
                Hall(node, "wall_a", "wall_b");
                foreach (float z in new[] { 5.0f, 6.6f, 8.2f })
                {
                    foreach (float side in new[] { -1f, 1f }) Put(node, "laser_post", new Vector3(side * 1.33f, 0, z), side < 0 ? Mathf.Pi / 2 : -Mathf.Pi / 2);
                    Beam(node, z, z < 6 ? 0.35f : z < 8 ? 1.25f : 2.15f);
                }
                Lamp(node, new Vector3(0, 0, 9), Tube, 0.4f);
                Lamp(node, new Vector3(0, 1.2f, 6.6f), Red, 0.6f, 5f, false);
                break;
            case 18:
                Hall(node, "wall_b", "wall_a");
                Put(node, "terminal", new Vector3(-0.9f, 0, 10.3f), Mathf.Pi);
                Put(node, "wall_screens", new Vector3(0.6f, 0, 10.38f), Mathf.Pi);
                Lamp(node, new Vector3(0, 0, 6), Tube, 0.9f);
                Lamp(node, new Vector3(0, 1.4f, 9.4f), Green, 0.6f, 4f, false);
                break;
            case 17:
                Hall(node, "wall_a", "wall_a");
                Put(node, "pc_desk", new Vector3(-1.38f, 0, 5.4f), Mathf.Pi / 2);
                Put(node, "office_chair", new Vector3(-0.2f, 0, 5.6f), -Mathf.Pi / 2 + 0.5f);
                Put(node, "pc_desk", new Vector3(1.38f, 0, 8.0f), -Mathf.Pi / 2);
                Put(node, "big_screen", new Vector3(0, 0, 10.38f), Mathf.Pi);
                Lamp(node, new Vector3(0, 0, 6), Tube, 1.3f);
                Lamp(node, new Vector3(0, 1.6f, 9.4f), Blue, 0.7f, 5f, false);
                break;
            case 16:
                Hall(node, "wall_c", "wall_d");
                Put(node, "casings", new Vector3(0.4f, 0, 5.0f), 0.7f);
                Put(node, "casings", new Vector3(-0.6f, 0, 7.6f), 2.1f);
                Put(node, "rubble", new Vector3(0.8f, 0, 8.6f), 1.2f);
                Lamp(node, new Vector3(0, 0, 6), Tube, 0.8f);
                break;
            case 15:
                Hall(node, "wall_a", "wall_a");
                Put(node, "doorwall", new Vector3(0, 0, 9f));
                Put(node, "door", new Vector3(-0.5f, 0, 9f));
                Paint(node, "DO  NOT  ENTER", new Vector3(0, 2.45f, 8.874f), Mathf.Pi, 0.0024f, new Color(0.62f, 0.10f, 0.07f));
                Put(node, "chair", new Vector3(0.9f, 0, 6.2f), 2.4f);
                Lamp(node, new Vector3(0, 0, 6), Tube, 0.9f);
                break;
            case 14:
                Hall(node, "wall_c", "wall_c");
                Put(node, "barrel", new Vector3(-0.9f, 0, 6.4f));
                Put(node, "rubble", new Vector3(0.5f, 0, 8.2f), 0.3f);
                Put(node, "sprinkler", new Vector3(0, 3, 6f));
                Lamp(node, new Vector3(0.6f, 0.5f, 8.6f), new Color(1f, 0.45f, 0.12f), 1.6f, 7f, false);
                break;
            case 13:
                Hall(node, "wall_b", "wall_a");
                Put(node, "gurney", new Vector3(-0.5f, 0, 6.6f), 0.25f);
                Put(node, "table", new Vector3(0.95f, 0, 9.4f), Mathf.Pi / 2);
                Put(node, "papers", new Vector3(0.3f, 0, 5.0f), 1.0f);
                Lamp(node, new Vector3(0, 0, 6), new Color(0.86f, 0.96f, 1f), 1.2f);
                break;
            case 12:
                Hall(node, "wall_b", "wall_b");
                Put(node, "rail", new Vector3(0, 0, 6.0f));
                Put(node, "pipes", new Vector3(0, 0, 10.3f), Mathf.Pi);
                Put(node, "valve_pipe", new Vector3(1.0f, 0, 10.2f), Mathf.Pi);
                Lamp(node, new Vector3(0, 0, 9), new Color(0.55f, 0.85f, 0.95f), 0.8f);
                break;
            case 11:
                Hall(node, "wall_a", "wall_c");
                Put(node, "desk", new Vector3(0.85f, 0, 7.4f), -Mathf.Pi / 2);
                Put(node, "chair", new Vector3(0.0f, 0, 7.2f), Mathf.Pi / 2 + 0.3f);
                Put(node, "papers", new Vector3(-0.5f, 0, 5.4f), 0.4f);
                Lamp(node, new Vector3(0, 0, 6), Warm, 0.8f);
                break;
            case 10:
                Hall(node, "wall_c", "wall_e");
                Put(node, "barrel", new Vector3(1.0f, 0, 9.6f));
                Put(node, "conduit", new Vector3(-1.38f, 0, 6f), Mathf.Pi / 2);
                Put(node, "casings", new Vector3(-0.3f, 0, 6.8f), 0.2f);
                Lamp(node, new Vector3(0, 0, 6), Tube, 0.9f);
                break;
            default:
                // -9: where it began. A row of cells, one of them open.
                Hall(node, "wall_a", "wall_d");
                foreach (float z in new[] { 4.5f, 7.5f })
                {
                    Put(node, "bars", new Vector3(-0.9f, 0, z), Mathf.Pi / 2);
                }
                Put(node, "bunk", new Vector3(-1.2f, 0, 6f), Mathf.Pi / 2);
                Lamp(node, new Vector3(0, 0, 6), Tube, 1.0f);
                break;
        }
        return node;
    }

    /// <summary>A level somebody bricked up, with its number on the bricks.</summary>
    Node3D Blind(int k)
    {
        var node = new Node3D { Position = new Vector3(0, k * Pitch, 0) };
        bool top = k == TopIndex - 1;
        Shaft(node, k, false, top ? Above : Under);
        Paint(node, $"\u2212{25 - k}", new Vector3(0, 1.55f, 1.494f), Mathf.Pi, 0.0075f, Chalk);
        return node;
    }

    // ------------------------------------------------------------------ the top
    Node3D Surface()
    {
        var node = new Node3D { Position = new Vector3(0, Top, 0) };
        // the house over the shaft: three walls, a lintel and a roof
        Put(node, "wall_b", new Vector3(0, 0, -Wall), 0, Above);
        Put(node, "wall_a", new Vector3(-Wall, 0, 0), Mathf.Pi / 2, Above);
        Put(node, "wall_c", new Vector3(Wall, 0, 0), Mathf.Pi / 2, Above);
        var concrete = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.36f, 0.34f), Roughness = 0.95f };
        void Block(Vector3 size, Vector3 at, Material mat = null) =>
            node.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size, Material = mat ?? concrete }, Position = at, Layers = Above });
        Block(new Vector3(3.9f, 0.22f, 3.9f), new Vector3(0, 3.11f, 0));
        Block(new Vector3(3.48f, 0.5f, 0.24f), new Vector3(0, 2.75f, Wall));
        foreach (float side in new[] { -1f, 1f }) Block(new Vector3(0.36f, 2.5f, 0.24f), new Vector3(side * 1.56f, 1.25f, Wall));
        Block(new Vector3(2.76f, 0.02f, 0.5f), new Vector3(0, -0.012f, 1.5f), new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.16f, 0.17f), Metallic = 0.9f, Roughness = 0.5f });
        Paint(node, "\u2212 25", new Vector3(0, 2.75f, Wall + 0.125f), 0, 0.004f, new Color(0.10f, 0.10f, 0.10f), Above);

        // the ground: gravel as far as the trees, with a hole in it where the shaft is
        var gravel = new StandardMaterial3D
        {
            AlbedoTexture = GD.Load<Texture2D>("res://assets/ui/ground_col.jpg"), NormalEnabled = true, NormalTexture = GD.Load<Texture2D>("res://assets/ui/ground_nrm.jpg"),
            NormalScale = 0.45f, Roughness = 0.97f, Uv1Triplanar = true, Uv1WorldTriplanar = true, Uv1Scale = Vector3.One * 0.28f, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };
        var ground = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        node.AddChild(ground);
        const float Far = 75f, Hole = 1.5f;
        void Lot(float x0, float x1, float z0, float z1)
        {
            var size = new Vector2(x1 - x0, z1 - z0);
            var at = new Vector3((x0 + x1) / 2, 0, (z0 + z1) / 2);
            node.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = size, Material = gravel }, Position = at, Layers = Above });
            // what is trodden on comes a little nearer the cage than what is seen, so that there is no gap to catch a foot in
            float nx0 = x0 == Hole ? 1.30f : x0, nx1 = x1 == -Hole ? -1.30f : x1, nz0 = z0 == Hole ? 1.30f : z0, nz1 = z1 == -Hole ? -1.30f : z1;
            ground.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(nx1 - nx0, 0.4f, nz1 - nz0) }, Position = new Vector3((nx0 + nx1) / 2, -0.2f, (nz0 + nz1) / 2) });
        }
        Lot(-Far, Far, Hole, Far);
        Lot(-Far, Far, -Far, -Hole);
        Lot(-Far, -Hole, -Hole, Hole);
        Lot(Hole, Far, -Hole, Hole);
        // nobody walks to the trees
        foreach (var (size, at) in new[] { (new Vector3(80, 6, 1), new Vector3(0, 3, 34)), (new Vector3(80, 6, 1), new Vector3(0, 3, -34)), (new Vector3(1, 6, 80), new Vector3(34, 3, 0)), (new Vector3(1, 6, 80), new Vector3(-34, 3, 0)) })
            ground.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = at });

        var trees = new StandardMaterial3D
        {
            AlbedoTexture = GD.Load<Texture2D>("res://assets/ui/treeline.png"), Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor, AlphaScissorThreshold = 0.5f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Uv1Scale = new Vector3(2, 1, 1), AlbedoColor = new Color(0.9f, 0.95f, 0.95f),
        };
        node.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 50f, BottomRadius = 50f, Height = 22f, RadialSegments = 48, Rings = 1, CapTop = false, CapBottom = false, Material = trees }, Position = new Vector3(0, 10.6f, 0), Layers = Above, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        _sun = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-38, 205, 0), LightColor = new Color(0.86f, 0.90f, 1.0f), LightEnergy = 0, LightCullMask = Sun | World.HandLayer, ShadowEnabled = true,
            DirectionalShadowMaxDistance = 60f, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits, ShadowBlur = 2.5f, LightVolumetricFogEnergy = 0.5f, Visible = false,
        };
        node.AddChild(_sun);

        // the car, drawn up across the lot with its lamps on the door of the lift house
        var where = new Vector3(4.6f, 0, 14.5f);
        var toDoor = new Vector3(0, 0, 3f) - where;
        _car = new Node3D { Position = where, Rotation = new Vector3(0, Mathf.Atan2(toDoor.X, toDoor.Z), 0) };
        node.AddChild(_car);
        var body = Kit.Make("car");
        body.Layers = Above;
        _car.AddChild(body);
        var solid = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.9f, 1.4f, 4.8f) }, Position = new Vector3(0, 0.75f, 0) });
        _car.AddChild(solid);
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1 : -1;
            // Blender's -Y (the nose) is +Z here: the hinge is 0.8 m ahead of the middle
            _doors[i] = new Node3D { Position = new Vector3(side * 0.925f, 0, 0.80f) };
            _car.AddChild(_doors[i]);
            var leaf = Kit.Make(i == 0 ? "car_door_r" : "car_door_l");
            leaf.Layers = Above;
            _doors[i].AddChild(leaf);
            _car.AddChild(new SpotLight3D
            {
                Position = new Vector3(side * 0.56f, 0.62f, 2.44f), Rotation = new Vector3(-0.03f, Mathf.Pi, 0), LightColor = new Color(1f, 0.95f, 0.84f), LightEnergy = 9f, SpotRange = 34f, SpotAngle = 26f,
                SpotAttenuation = 0.8f, ShadowEnabled = i == 0, LightVolumetricFogEnergy = 1.4f, LightCullMask = Above | World.HandLayer,
            });
        }
        _engine = new AudioStreamPlayer3D { Stream = Sfx.Loop("car_idle"), VolumeDb = -4f, UnitSize = 7f, MaxDistance = 60f, Bus = "Master", Position = new Vector3(0, 0.7f, 1.6f), Autoplay = true };
        _car.AddChild(_engine);

        for (int i = 0; i < 2; i++)
        {
            _men[i] = new Suit { Visible = false };
            node.AddChild(_men[i]);
        }
        return node;
    }

    /// <summary>Builds what is about to come into sight, and lets go of what has gone.</summary>
    void Window()
    {
        int at = Mathf.FloorToInt(_travel / Pitch);
        for (int k = Mathf.Max(0, at - 1); k <= Mathf.Min(TopIndex, at + 2); k++)
        {
            if (_built.ContainsKey(k)) continue;
            var node = k < Landings ? Landing(k) : k < TopIndex ? Blind(k) : Surface();
            _built[k] = node;
            _shaft.AddChild(node);
            return;     // one a frame is plenty
        }
        foreach (int k in new List<int>(_built.Keys))
            if (k < at - 1)
            {
                _built[k].QueueFree();
                _built.Remove(k);
            }
    }

    // ------------------------------------------------------------------ going up
    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var player = Player.I;
        if (player == null) return;
        _t += dt;
        Window();
        switch (_phase)
        {
            case 0:
                // the gate of the cage it is really in has to shut first
                if (_t < 1.5f) break;
                if (!_moved)
                {
                    _moved = true;
                    player.GlobalPosition += Origin - Last.CageFrame.Origin;
                    player.Velocity = Vector3.Zero;
                    Sfx.Flat("motor_up", -2f, 0.8f);
                    player.Shake(0.35f);
                    _motor.Play();
                }
                if (_t > 2.1f) _phase = 1;
                break;
            case 1:
            {
                float left = Top - _travel;
                float want = _travel < (Landings - 1) * Pitch + 2f ? Slow : Fast;
                want = Mathf.Min(want, Mathf.Sqrt(2 * 0.9f * left) + 0.04f);
                _speed = Mathf.MoveToward(_speed, want, (want > _speed ? 0.7f : 3f) * dt);
                _travel = Mathf.Min(Top, _travel + _speed * dt);
                _motor.VolumeDb = Mathf.Lerp(-30f, -7f, Mathf.Clamp(_speed / Slow, 0, 1));
                _motor.PitchScale = 0.85f + 0.12f * _speed / Slow;
                if (GD.Randf() < dt * 0.6f) player.Shake(0.05f + 0.02f * _speed);
                Game.Main.SetSurface(Mathf.Clamp((_travel - (Top - 9f)) / 8f, 0, 1));
                if (_sun != null)
                {
                    _sun.Visible = _travel > Top - 12f;
                    _sun.LightEnergy = 0.55f * Mathf.Clamp((_travel - (Top - 9f)) / 8f, 0, 1);
                }
                if (_wind == null && _travel > Top - 30f)
                {
                    _wind = new AudioStreamPlayer { Stream = Sfx.Loop("wind_loop"), VolumeDb = -50f };
                    AddChild(_wind);
                    _wind.Play();
                }
                if (_wind != null) _wind.VolumeDb = Mathf.Lerp(-40f, -9f, Mathf.Clamp((_travel - (Top - 30f)) / 30f, 0, 1));
                if (_travel >= Top)
                {
                    _phase = 2;
                    _since = 0;
                    _speed = 0;
                    _motor.Stop();
                    player.Shake(0.4f);
                    Sfx.Flat("lift_ding", -6f);
                    Sfx.Flat("powerdown", -10f, 0.9f);
                    _cage.GateWant = 1;
                }
                break;
            }
            case 2:
            {
                // out in the open. They wait until whoever it is has come out of the door, though not for ever.
                _since += dt;
                var p = ToLocal(player.GlobalPosition);
                if ((p.Z > 3.4f && _since > 2.5f) || _since > 22f) GetOut();
                break;
            }
            case 3:
                Come(dt, player);
                break;
        }
        _shaft.Position = new Vector3(0, -_travel, 0);
    }

    Vector3 DoorSide(int i) => _car.Position + _car.Basis * new Vector3((i == 0 ? 1 : -1) * 1.75f, 0, 0.15f);

    void GetOut()
    {
        _phase = 3;
        _since = 0;
        Game.Main.Taken();
        for (int i = 0; i < 2; i++)
        {
            _men[i].Position = DoorSide(i);
            Sfx.At(_car.GlobalPosition + Vector3.Up, "latch", 2f, 0.7f, 12f);
        }
    }

    /// <summary>Two doors open, two men get out, and they walk over. Neither of them says anything.</summary>
    void Come(float dt, Player player)
    {
        _since += dt;
        float open = Mathf.Clamp(_since / 0.7f, 0, 1);
        open = open * open * (3 - 2 * open);
        for (int i = 0; i < 2; i++) _doors[i].Rotation = new Vector3(0, (i == 0 ? -1 : 1) * 1.15f * open, 0);

        // the one whose car this is does not get to walk away, and is turned to look at what is coming
        var me = ToLocal(player.GlobalPosition) + Vector3.Up * Top;      // in the surface's own space
        var first = _men[0].Position;
        var look = GlobalBasis * (first - me);
        float yaw = Mathf.RadToDeg(Mathf.Atan2(-look.X, -look.Z));
        float now = player.RotationDegrees.Y;
        float turned = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(now), Mathf.DegToRad(yaw), 1 - Mathf.Exp(-dt * 2.2f)));
        player.Teleport(player.GlobalPosition, turned, Mathf.Lerp(Mathf.RadToDeg(player.Pitch), 0, 1 - Mathf.Exp(-dt * 2.2f)));

        bool struck = false;
        for (int i = 0; i < 2; i++)
        {
            var man = _men[i];
            float up = Mathf.Clamp((_since - 0.55f - 0.25f * i) / 0.7f, 0, 1);
            man.Visible = up > 0;
            if (up < 1)
            {
                // getting out: he comes up from the height of the seat
                man.Position = DoorSide(i) + Vector3.Down * 0.42f * (1 - up) * (1 - up);
                man.Face(me - man.Position);
                man.Speed = 0;
                if (up > 0 && !man.Out)
                {
                    man.Out = true;
                    Sfx.At(man.GlobalPosition + Vector3.Up, "car_door", 0f, i == 0 ? 1f : 0.93f, 14f);
                }
                continue;
            }
            // the first comes straight; the second comes round to the other shoulder
            var side = (me - man.Position).Cross(Vector3.Up).Normalized();
            var to = i == 0 ? me : me + side * 0.9f - (me - _car.Position).Normalized() * 0.3f;
            var d = to - man.Position;
            d.Y = 0;
            float stop = i == 0 ? 0.95f : 0.5f;
            float far = d.Length();
            man.Speed = far > stop ? 2.5f : 0;
            if (far > stop) man.Position += d / far * Mathf.Min(man.Speed * dt, far - stop);
            man.Position = new Vector3(man.Position.X, 0, man.Position.Z);
            man.Face(me - man.Position);
            if (i == 0 && far <= stop + 0.05f)
            {
                _swing += dt;
                man.Raise = Mathf.Clamp(_swing / 0.45f, 0, 1);
                if (_swing > 0.62f) man.Raise = Mathf.Clamp(1 - (_swing - 0.62f) / 0.09f, -0.4f, 1);
                struck = _swing > 0.70f;
            }
        }
        if (struck || _since > 30f)
        {
            _phase = 4;
            Sfx.Flat("knockout", 2f);
            if (_wind != null) _wind.VolumeDb = -24f;
            _engine.VolumeDb = -22f;
            Game.Main.TheEnd();
        }
    }
}

/// <summary>A man in a dark suit, black gloves and a knitted mask. He is built on the same frame as the other prisoner; he faces -Z.</summary>
public partial class Suit : Node3D
{
    const float Hip = 0.935f;
    const uint Layer = 524288 | 1048576;
    public float Speed, Raise;
    public bool Out;
    Node3D _torso, _head, _hipL, _hipR, _kneeL, _kneeR, _armL, _armR, _elbowL, _elbowR;
    float _phase;
    static StandardMaterial3D _cloth, _mask;

    static StandardMaterial3D Cloth()
    {
        if (_cloth != null) return _cloth;
        _cloth = new StandardMaterial3D { AlbedoColor = new Color(0.030f, 0.032f, 0.040f), Roughness = 0.78f };
        int s = Kit.SurfaceOf("mate_torso", "jumpsuit");
        if (s >= 0 && Kit.Mesh("mate_torso").SurfaceGetMaterial(s) is BaseMaterial3D m && m.NormalTexture != null)
        {
            _cloth.NormalEnabled = true;
            _cloth.NormalTexture = m.NormalTexture;
            _cloth.NormalScale = 0.5f;
            _cloth.Uv1Scale = Vector3.One * 2f;
        }
        return _cloth;
    }

    static Node3D Joint(Node3D parent, string piece, Vector3 at)
    {
        var pivot = new Node3D { Position = at };
        parent.AddChild(pivot);
        var m = Kit.Make(piece);
        m.Layers = Layer;
        foreach (string cloth in new[] { "jumpsuit", "suit" })
        {
            int s = Kit.SurfaceOf(piece, cloth);
            if (s >= 0) m.SetSurfaceOverrideMaterial(s, Cloth());
        }
        int wool = Kit.SurfaceOf(piece, "knit");
        if (wool >= 0 && m.Mesh.SurfaceGetMaterial(wool) is BaseMaterial3D knit)
        {
            _mask ??= new StandardMaterial3D { AlbedoColor = new Color(0.012f, 0.012f, 0.014f), Roughness = 0.95f, NormalEnabled = knit.NormalTexture != null, NormalTexture = knit.NormalTexture, NormalScale = 1.2f };
            m.SetSurfaceOverrideMaterial(wool, _mask);
        }
        pivot.AddChild(m);
        return pivot;
    }

    public override void _Ready()
    {
        _torso = Joint(this, "suit_torso", new Vector3(0, Hip, 0));
        _head = Joint(_torso, "mate_head", new Vector3(0, 0.548f, 0.004f));
        _head.Scale = Vector3.One * 1.08f;
        _armR = Joint(_torso, "mate_upperarm", new Vector3(0.196f, 0.412f, 0));
        _armL = Joint(_torso, "mate_upperarm", new Vector3(-0.196f, 0.412f, 0));
        _elbowR = Joint(_armR, "mate_forearm", new Vector3(0, -0.300f, 0));
        _elbowL = Joint(_armL, "mate_forearm_l", new Vector3(0, -0.300f, 0));
        _hipR = Joint(this, "mate_thigh", new Vector3(0.092f, Hip - 0.02f, 0));
        _hipL = Joint(this, "mate_thigh", new Vector3(-0.092f, Hip - 0.02f, 0));
        _kneeR = Joint(_hipR, "mate_shin", new Vector3(0, -0.440f, 0));
        _kneeL = Joint(_hipL, "mate_shin", new Vector3(0, -0.440f, 0));
        Scale = Vector3.One * 1.06f;      // they are both bigger than you
    }

    public void Face(Vector3 way)
    {
        if (way.X * way.X + way.Z * way.Z < 1e-4f) return;
        Rotation = new Vector3(0, Mathf.Atan2(-way.X, -way.Z), 0);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        float stride = Mathf.Clamp(Speed / 2.4f, 0, 1.3f);
        float before = _phase;
        _phase += dt * Speed * 3.9f;
        if (stride > 0.2f && Mathf.FloorToInt(before / Mathf.Pi) != Mathf.FloorToInt(_phase / Mathf.Pi))
            Sfx.At(GlobalPosition + Vector3.Up * 0.1f, Sfx.Pick("step", 6), -3f, (float)GD.RandRange(0.8f, 0.9f), 6f);
        float s = Mathf.Sin(_phase) * stride, c = Mathf.Cos(_phase);
        float go = Mathf.Min(stride, 1);
        _hipL.Rotation = new Vector3(0.52f * s, 0, 0);
        _hipR.Rotation = new Vector3(-0.52f * s, 0, 0);
        _kneeL.Rotation = new Vector3(-(0.05f + 0.75f * Mathf.Max(0, -c) * go), 0, 0);
        _kneeR.Rotation = new Vector3(-(0.05f + 0.75f * Mathf.Max(0, c) * go), 0, 0);
        _torso.Position = new Vector3(0, Hip - 0.012f * go * Mathf.Abs(c), 0);
        _torso.Rotation = new Vector3(-0.04f * go, 0.06f * s, 0);
        _head.Rotation = new Vector3(0, -0.06f * s, 0);
        _armL.Rotation = new Vector3(-0.36f * s, 0, -0.08f);
        _elbowL.Rotation = new Vector3(0.14f + 0.2f * go * Mathf.Max(0, -s), 0, 0);
        // the right arm, when it has something to do, goes up over the shoulder and comes down
        float r = Mathf.Max(Raise, 0);
        _armR.Rotation = new Vector3(Mathf.Lerp(0.36f * s, 2.75f, r) + Mathf.Min(Raise, 0) * 3.4f, 0, 0.08f + 0.25f * r);
        _elbowR.Rotation = new Vector3(Mathf.Lerp(0.14f + 0.2f * go * Mathf.Max(0, s), 1.25f, r), 0, 0);
    }
}
