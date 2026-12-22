using Godot;

namespace Nothing;

/// <summary>
/// Level -16: a hall crossed in the middle by another, where somebody is shooting at somebody else as you
/// arrive; guns on most of the ceilings; a long room with a second tripod in it; two walls of small lights,
/// nineteen across and fifteen down, which are the number of the door at the far end; and behind that door,
/// the slide (see Slide).
/// </summary>
public static class Sixteen
{
    public const int Level = 8;
    /// <summary>Where the two halls cross.</summary>
    public static readonly Vector3I Cross = new(14, 10, Level);
    /// <summary>The cross hall runs between these two rows.</summary>
    public const int North = 2, South = 18;
    public static readonly Vector3I TripodCell = new(28, 6, Level);
    /// <summary>The walls of lights: the cell, and which of its sides (N E S W).</summary>
    public static readonly (Vector3I cell, int dir) Across = (new(20, 4, Level), 0), Down = (new(16, 14, Level), 3);
    public const int AcrossCount = 19, DownCount = 15;
    /// <summary>The columns in the long room: the only cover in it.</summary>
    public static readonly Vector3I[] Columns = { new(26, 8, Level), new(29, 8, Level), new(26, 12, Level), new(29, 12, Level) };
    public const int Holes = 16;

    /// <summary>Nothing is stood in front of the lights.</summary>
    public static bool KeptClear(int x, int y, int l) => l == Level && ((x == Across.cell.X && y == Across.cell.Y) || (x == Down.cell.X && y == Down.cell.Y));

    /// <summary>Is this place in the long room, or in its doorway?</summary>
    public static bool InLongRoom(Vector3 pos)
    {
        if (Map.LevelOf(pos.Y) != Level || pos.Y < Map.FloorY(Level) - 1f) return false;
        var c = Map.CellOf(pos);
        return c.X >= 24 && c.X <= 30 && c.Y >= 5 && c.Y <= 14;
    }

    /// <summary>Where the i-th round went into the ceiling over the crossing, from the middle of that cell.</summary>
    public static Vector3 Hole(int i)
    {
        return new Vector3((Map.Rand(i, 3, Level, 90) - 0.5f) * 2.3f, 2.995f, (Map.Rand(i, 5, Level, 91) - 0.5f) * 2.5f);
    }

    /// <summary>The holes that are there afterwards, for anyone who comes back and looks up.</summary>
    public static void BuildHoles(Node3D node, uint layer)
    {
        for (int i = 0; i < Holes; i++) AddHole(node, layer, i, Hole(i));
    }

    /// <summary>One of them: bigger than a pistol makes, so that it is seen from the floor. at: measured from the node.</summary>
    public static void AddHole(Node3D node, uint layer, int i, Vector3 at)
    {
        float s = 0.22f + 0.12f * Map.Rand(i, 7, Level, 92);
        node.AddChild(new Decal
        {
            Size = new Vector3(s, 0.16f, s), TextureAlbedo = GD.Load<Texture2D>("res://assets/ui/bullet_hole.png"), CullMask = layer, NormalFade = 0.4f,
            DistanceFadeEnabled = true, DistanceFadeBegin = 30f, DistanceFadeLength = 8f,
            Transform = new Transform3D(new Basis(Vector3.Right, Vector3.Down, Vector3.Forward).Rotated(Vector3.Down, Map.Rand(i, 9, Level, 93) * Mathf.Tau), at),
        });
    }
}

/// <summary>A round in the air: a streak of light that goes from one place to another very fast and is gone.</summary>
public partial class Tracer : MeshInstance3D
{
    public Vector3 From, To;
    public float Speed = 150f, Long = 2.2f, Thick = 0.018f;
    float _t, _length;
    static StandardMaterial3D _mat;

    public override void _Ready()
    {
        _mat ??= new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(2.6f, 1.9f, 1.0f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, DisableFog = true,
        };
        Mesh = new BoxMesh { Size = new Vector3(Thick, Thick, Long), Material = _mat };
        Layers = World.BothLayers;
        CastShadow = ShadowCastingSetting.Off;
        _length = From.DistanceTo(To);
        Place();
    }

    void Place()
    {
        var dir = (To - From).Normalized();
        var at = From + dir * Mathf.Clamp(_t, Long / 2, Mathf.Max(Long / 2, _length - Long / 2));
        var up = Mathf.Abs(dir.Y) > 0.95f ? Vector3.Right : Vector3.Up;
        GlobalTransform = new Transform3D(Basis.LookingAt(dir, up), at);
    }

    public override void _Process(double delta)
    {
        _t += Speed * (float)delta;
        if (_t >= _length) { QueueFree(); return; }
        Place();
    }

    /// <summary>Fires one, with the flash of whatever fired it.</summary>
    public static void Fire(Vector3 from, Vector3 to, float flash = 4f, float speed = 150f, float length = 2.2f, float thick = 0.018f)
    {
        Sfx.Holder.AddChild(new Tracer { From = from, To = to, Speed = speed, Long = length, Thick = thick });
        if (flash <= 0) return;
        var light = new OmniLight3D { LightColor = new Color(1, 0.8f, 0.5f), LightEnergy = flash, OmniRange = 9f, LightCullMask = World.BothLayers | World.HandLayer };
        Sfx.Holder.AddChild(light);
        light.GlobalPosition = from;
        var fade = light.CreateTween();
        fade.TweenProperty(light, "light_energy", 0f, 0.07f);
        fade.TweenCallback(Callable.From(light.QueueFree));
    }
}

/// <summary>
/// The first time you come along the hall toward the crossing, people at both ends of the other hall are
/// firing at each other across it. By the time you get there, there is nobody at either end. Some of it
/// went into the ceiling.
/// </summary>
public partial class Crossfire : Node
{
    float _t = -1, _next;
    int _shots, _holes;
    const int Rounds = 34;

    public override void _Process(double delta)
    {
        var world = World.I;
        var player = Player.I;
        if (world == null || player == null) return;
        if (_t < 0)
        {
            if (world.Crossfire || Game.State != GameState.Playing || Map.LevelOf(player.GlobalPosition.Y) != Sixteen.Level) return;
            var cell = Map.CellOf(player.GlobalPosition);
            if (cell.Y != Sixteen.Cross.Y || cell.X < Sixteen.Cross.X - 3 || cell.X > Sixteen.Cross.X) return;
            world.Crossfire = true;
            _t = 0;
            Ambience.I?.Startle();
        }
        if (Game.State == GameState.Paused && Game.Main.Net.PeerCount == 0) return;
        _t += (float)delta;
        while (_shots < Rounds && _t >= _next)
        {
            Shot(player);
            _shots++;
            // in bursts: a few close together, and then a breath
            _next += _shots % 5 == 0 ? (float)GD.RandRange(0.28, 0.5) : (float)GD.RandRange(0.05, 0.13);
        }
        if (_shots < Rounds || _t < _next + 1.4f) return;
        Game.Hud?.Flash("Both ends of the hall are empty. None of that was meant for you.");
        QueueFree();
    }

    void Shot(Player player)
    {
        var mid = Map.Center(Sixteen.Cross.X, Sixteen.Cross.Y, Sixteen.Level);
        bool south = _shots % 5 < 3 ? _shots / 5 % 2 == 0 : _shots / 5 % 2 != 0;   // one side, then mostly the other
        float zFrom = (south ? Sixteen.North : Sixteen.South) * Map.Cell + (south ? 0.3f : -0.3f);
        float zTo = (south ? Sixteen.South : Sixteen.North) * Map.Cell + (south ? 1.3f : -1.3f);
        var from = new Vector3(mid.X + (float)GD.RandRange(-0.9, 0.9), mid.Y + (float)GD.RandRange(1.1, 1.6), zFrom);
        var to = new Vector3(mid.X + (float)GD.RandRange(-1.1, 1.1), mid.Y + (float)GD.RandRange(0.9, 2.2), zTo);
        bool high = _holes < Sixteen.Holes && _shots % 2 == 1;
        if (high) to = mid + Sixteen.Hole(_holes++);
        Tracer.Fire(from, to, 5f, 85f, 5f, 0.03f);
        // heard from where the hall would let it be heard: a little way up it, not from the far end
        var heard = new Vector3(mid.X, mid.Y + 1.4f, mid.Z + (south ? -9f : 9f));
        bool rifle = _shots / 5 % 2 == 1;
        Sfx.At(heard, rifle ? Sfx.Pick("rifle", 2) : Sfx.Pick("shot", 3), rifle ? 5f : 6f, (float)GD.RandRange(0.94, 1.06), 26f, 9000f);
        if (high)
        {
            player.Gun.Strike(to, Vector3.Down, null);   // the sound of it; the hole is ours, and stays
            Sixteen.AddHole(World.I, World.LayerOf(Sixteen.Level), _holes - 1, to - World.I.GlobalPosition);
        }
        else if (_shots % 3 == 0) Sfx.Flat(Sfx.Pick("whizz", 2), -7f, (float)GD.RandRange(0.9, 1.15), "World");
        if (_shots % 4 == 0) player.Shake(0.12f);
    }
}

/// <summary>A row or a column of small lights on a wall, and the one word somebody wrote by them. Origin on the floor at the wall face.</summary>
public partial class LightWall : Node3D
{
    public bool Down;
    public uint Layer = 1024;

    public override void _Ready()
    {
        var m = Kit.Make(Down ? "lights_down" : "lights_across", false);
        m.Layers = Layer;
        AddChild(m);
        AddChild(new OmniLight3D
        {
            Position = new Vector3(0, Down ? 1.64f : 1.55f, 0.35f), LightColor = new Color(1.0f, 0.58f, 0.18f), LightEnergy = 0.55f, OmniRange = 4.2f,
            OmniAttenuation = 1.4f, LightCullMask = Layer | World.HandLayer,
        });
        float size = Down ? 0.9f : 1.15f;
        AddChild(new Decal
        {
            Size = new Vector3(size, 0.3f, size), TextureAlbedo = GD.Load<Texture2D>($"res://assets/ui/drawing_{(Down ? "down" : "across")}.png"),
            CullMask = Layer, NormalFade = 0.3f, DistanceFadeEnabled = true, DistanceFadeBegin = 18f, DistanceFadeLength = 6f,
            Transform = new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), Down ? new Vector3(-0.72f, 1.75f, 0) : new Vector3(-0.25f, 2.28f, 0)),
        });
    }
}
