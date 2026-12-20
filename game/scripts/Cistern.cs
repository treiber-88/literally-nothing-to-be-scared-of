using Godot;

namespace Nothing;

/// <summary>
/// The cistern: a square hall two storeys deep. You come in on the gallery that runs round it;
/// the floor of level -12 is 4 m below, under 2 m of black water. The water leaves by one of the
/// five lines on the valve wall up on -9, and only one of those can be open at a time.
/// </summary>
public static class Cistern
{
    /// <summary>The gallery's level and the floor's.</summary>
    public const int Top = 3, Bottom = 4;
    public static readonly Vector3I StairTop = new(18, 14, Top);
    public static readonly Vector3I Centre = new(20, 16, Bottom);
    public static readonly Vector3I PipeCell = new(18, 17, Bottom);
    public static readonly Vector3I GrateCell = new(19, 17, Bottom);
    public static readonly Vector3I TableCell = new(23, 16, Top);
    public static readonly Vector3I ValveCell = new(17, 16, 0);

    public const int Valves = 5, Drain = 3, Fill = 1;
    /// <summary>The band painted on each line, left to right, as one of Power.Colours.</summary>
    public static readonly int[] Colour = { 2, 4, 0, 3, 1 };
    public static readonly float[] ValveX = { -0.9f, -0.1f, 0.7f, 2.3f, 3.1f };

    /// <summary>How deep the water stands when the cistern is full, and how long it takes to go.</summary>
    public const float Flooded = 2.2f, DrainTime = 40f;
    public static float Surface(float water) => Mathf.Lerp(0.02f, Flooded, water);

    /// <summary>Is cell k part of the half of the cistern the player (on `level`) is not on, and are they close enough to see it?</summary>
    public static bool Near(Vector3I k, Vector2I player, int level, int reach)
    {
        if (!((k.Z == Top && level == Bottom) || (k.Z == Bottom && level == Top))) return false;
        if (Mathf.Max(Mathf.Abs(player.X - Centre.X), Mathf.Abs(player.Y - Centre.Y)) > reach) return false;
        return k.X >= 16 && k.X <= 24 && k.Y >= 12 && k.Y <= 20;
    }
}

/// <summary>The water itself, and what it does to anyone who goes into it.</summary>
public partial class Water : Node3D
{
    public uint Layer = 96;
    MeshInstance3D _surface;
    StandardMaterial3D _mat;
    CollisionShape3D _block;
    AudioStreamPlayer3D _rush;
    float _drown, _told;
    bool _wasWet, _blocked = true;
    static readonly Vector3 Sump = new(-3, 0.2f, 3);

    public override void _Ready()
    {
        var ripples = new NoiseTexture2D
        {
            Width = 256, Height = 256, Seamless = true, AsNormalMap = true, BumpStrength = 5f,
            Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.035f, FractalOctaves = 3 },
        };
        _mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.010f, 0.018f, 0.014f, 0.95f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.12f, Metallic = 0.25f, MetallicSpecular = 0.9f,
            NormalEnabled = true, NormalTexture = ripples, NormalScale = 0.16f, Uv1Scale = new Vector3(5, 5, 5),
        };
        _surface = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(14.78f, 14.78f), Material = _mat },
            Layers = Layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_surface);

        // on the stair, where it would be over your waist
        var barrier = new StaticBody3D { CollisionLayer = 16, CollisionMask = 0 };
        _block = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.12f, 3.4f, 2.76f) }, Position = new Vector3(-3.6f, 2.9f, -6f) };
        barrier.AddChild(_block);
        AddChild(barrier);

        _rush = new AudioStreamPlayer3D { Stream = Sfx.Loop("drain_loop"), Bus = "World", VolumeDb = -2f, UnitSize = 9f, MaxDistance = 45f, Position = Sump };
        AddChild(_rush);
        _wasWet = World.I.Water > 0;
    }

    public override void _Process(double delta)
    {
        var world = World.I;
        if (world == null) return;   // the game it belonged to is being put away
        float dt = (float)delta;
        float w = world.Water, y = Cistern.Surface(w);
        _surface.Visible = w > 0.002f;
        _surface.Position = new Vector3(0, y, 0);
        _mat.Uv1Offset += new Vector3(0.012f, 0.007f, 0) * dt * (world.WaterMoving ? 4f : 1f);

        bool block = w > 0.2f;
        if (block != _blocked)
        {
            _blocked = block;
            _block.SetDeferred(CollisionShape3D.PropertyName.Disabled, !block);
        }
        if (world.WaterMoving)
        {
            _rush.PitchScale = world.Valve == Cistern.Drain ? 1f : 1.25f;
            if (!_rush.Playing) _rush.Play();
        }
        else if (_rush.Playing) _rush.Stop();
        if (_wasWet && w <= 0) Sfx.At(ToGlobal(Sump), "drain_end", 2f, 1f, 14f);
        _wasWet = w > 0;

        var player = Player.I;
        _told -= dt;
        _drown -= dt;
        if (player == null || Game.State == GameState.Menu || w <= 0) return;
        var p = ToLocal(player.GlobalPosition);
        if (Mathf.Abs(p.X) > 7.5f || Mathf.Abs(p.Z) > 7.5f || p.Y > 3.9f) return;
        if (block && _told <= 0 && p.X > -4.6f && p.X < -3.6f && p.Z < -4.5f)
        {
            _told = 8f;
            Game.Hud.Flash("From here down the water is over your head, and it is not still.");
        }
        if (y - p.Y > 1.55f && _drown <= 0)
        {
            _drown = 1f;
            Game.Hud.Flash("You cannot breathe this.");
            Game.Main.Hurt(22, GlobalPosition);
        }
    }
}

/// <summary>The valve wall on -9: a header, five lines down from it, and a handwheel on each.</summary>
public partial class ValveWall : Node3D
{
    public uint Layer = 1;
    AudioStreamPlayer3D _flow;

    public override void _Ready()
    {
        var header = Kit.Make("valve_header");
        header.Layers = Layer;
        header.Position = new Vector3(1.5f, 0, 0);
        AddChild(header);
        for (int i = 0; i < Cistern.Valves; i++)
        {
            float x = Cistern.ValveX[i];
            var pipe = Kit.Make("valve_pipe");
            pipe.Layers = Layer;
            pipe.Position = new Vector3(x, 0, 0);
            AddChild(pipe);
            // the band of paint that says which line it is
            Power.Wire(this, Cistern.Colour[i], new Vector3(x, 1.84f, 0.18f), new Vector3(x, 1.98f, 0.18f), Layer, 0.074f);
            AddChild(new ValveWheel { Index = i, Layer = Layer, Position = new Vector3(x, 1.15f, 0.585f) });
        }
        _flow = new AudioStreamPlayer3D { Stream = Sfx.Loop("drain_loop"), Bus = "World", VolumeDb = -14f, PitchScale = 1.6f, UnitSize = 3f, MaxDistance = 18f, Position = new Vector3(1.5f, 1.2f, 0.2f) };
        AddChild(_flow);
    }

    public override void _Process(double delta)
    {
        var world = World.I;
        if (world == null) return;
        if (world.WaterMoving && !_flow.Playing) _flow.Play();
        else if (!world.WaterMoving && _flow.Playing) _flow.Stop();
    }
}

public partial class ValveWheel : Node3D, IInteractable
{
    public int Index;
    public uint Layer = 1;
    MeshInstance3D _wheel;
    float _turn;

    public string Prompt => World.I != null && World.I.Valve == Index ? "Close the valve" : "Open the valve";

    public override void _Ready()
    {
        _wheel = Kit.Make("valve_hand");
        _wheel.Layers = Layer;
        AddChild(_wheel);
        var body = new InteractBody { CollisionLayer = 2, CollisionMask = 0, Target = this };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.44f, 0.44f, 0.5f) }, Position = new Vector3(0, 0, -0.15f) });
        AddChild(body);
        _turn = World.I.Valve == Index ? 1 : 0;
        _wheel.Rotation = new Vector3(0, 0, _turn * 9f);
    }

    public override void _Process(double delta)
    {
        if (World.I == null) return;
        float to = World.I.Valve == Index ? 1 : 0;
        if (_turn == to) return;
        _turn = Mathf.MoveToward(_turn, to, (float)delta / 1.3f);
        _wheel.Rotation = new Vector3(0, 0, _turn * 9f);
    }

    public void Interact(Player player) => Game.Main.TurnValve(Index);
}
