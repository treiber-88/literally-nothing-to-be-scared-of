using System;
using Godot;

namespace Nothing;

/// <summary>
/// Level -24. One hall of it is seven metres high, and three tripods stand in it between the door in and the door on.
/// They can be shot like any other, but nobody lives long enough in front of three of them to do it.
/// Under the ceiling of that hall hangs a grid of beams on a pair of rails. A small room with a window looks into
/// the hall from one end, a metre and a half up, and the machines in it run CRUC: one file says where the current goes, and the button that sends the
/// grid down is given too little of it; the other says how far down the grid goes before it stops. Stopped across
/// the heads of the tripods, the beams cook them, and after a few seconds they burst.
/// </summary>
public static class Tall
{
    public const int Level = 17;
    /// <summary>The hall, in cells: nine by three, and nothing of -23 over any of it.</summary>
    public const int X0 = 11, X1 = 19, Y0 = 0, Y1 = 2;
    public const float Height = 7f;
    /// <summary>One to each row of the hall, so that from its west end none of them stands in front of another.</summary>
    public static readonly Vector3I[] Tripods = { new(14, 0, Level), new(16, 2, Level), new(18, 1, Level) };
    /// <summary>Which way each of them looks when it has nothing to look at.</summary>
    public static readonly float[] Facing = { Mathf.Pi / 2, Mathf.Pi / 2, Mathf.Pi / 2 };
    public static readonly Vector3I EntryDoor = new(12, 3, Level), ExitDoor = new(20, 1, Level);
    /// <summary>The control room: the three cells across the west end of the hall, their floor a metre and a half above the hall's. And the cell its stair is in.</summary>
    public const int RoomX = 10;
    public const float Rise = 1.5f;
    public static readonly Vector3I StairCell = new(9, 1, Level);

    public static bool Inside(int x, int y, int l) => l == Level && x >= X0 && x <= X1 && y >= Y0 && y <= Y1;
    public static bool Raised(int x, int y, int l) => l == Level && x == RoomX && y >= Y0 && y <= Y1;
    /// <summary>The middle of the hall's floor.</summary>
    public static Vector3 Middle => new((X0 + X1) * 0.5f * Map.Cell, Map.FloorY(Level), (Y0 + Y1) * 0.5f * Map.Cell);
    public static int TripodOf(int turret) => turret >= 0 && turret < World.TurretCells.Length ? Array.IndexOf(Tripods, World.TurretCells[turret]) : -1;

    // ---- the current
    public const int Supply = 60, Hold = 10, ButtonNeeds = 15;
    public const int Lamps = 0, Fans = 1, Button = 2, Lines = 3;
    public static readonly string[] Names = { "hall lamps", "grid fans", "grid button" };
    public static readonly string[] Methods = { "ToLamps", "ToFans", "ToButton" };
    public static readonly int[] Rated = { 30, 30, 20 }, Found = { 25, 30, 5 };
    public const string PowerFile = "power.cs", GridFile = "grid.cs";

    // ---- the grid: all of it in centimetres above the floor of the hall
    public const int Parked = 640, Lowest = 40;
    /// <summary>Between these it lies across the heads of the tripods.</summary>
    public const int HeadLow = 322, HeadHigh = 374;
    public const float Speed = 55f;
    /// <summary>Seconds across the heads before they smoke, before they burn, and before the first of them bursts.</summary>
    public const float SmokeAfter = 1.2f, FlameAfter = 3.5f, BlowAfter = 8f, Between = 0.8f;

    public const string PowerOriginal =
@"// power.cs
// CRUC: Contemplative Recognisable Usable Code.
// Plant control, level -24. The test hall.
//
// The box under this desk takes in 60 amperes and sends
// every one of them somewhere. This file says where.
//
// A line HOLDS while it is fed 10 or more. The button on
// the wall between the windows is not a lamp: it wants 15
// before it will do anything at all.
//
// The box will not close on a file that loses current
// or invents it: what goes out must be what comes in.
// And no line will carry more than it is rated for.
//
//    line           rated
//    hall lamps       30
//    grid fans        30
//    grid button      20

class Power
{
    const int Most = 5;       // nobody moves the grid while they are in there

    int lamps = 25;
    int fans = 30;
    int button = 5;

    int ToLamps()
    {
        return lamps;
    }

    int ToFans()
    {
        return fans;
    }

    int ToButton()
    {
        if (button > Most)
        {
            return Most;
        }
        return button;
    }
}
";

    public const string GridOriginal =
@"// grid.cs
// CRUC: Contemplative Recognisable Usable Code.
// The grid over the test hall, level -24.
//
// The grid hangs under the ceiling of the hall, 640
// centimetres above its floor. The button sends it
// down. It stops where this file says. The button
// sends it back up again.
//
// Heights are in centimetres above the floor of the
// hall, and they are painted up its walls.
// The rails run from 40 to 640.
//
// The beams cut nothing. They heat what they lie
// across, and they have to lie across it for a while.

class Grid
{
    int stopAt = 640;

    int StopAt()
    {
        return stopAt;
    }
}
";

    public readonly record struct PowerVerdict(bool Ran, int[] Feeds, int Line, string Message);
    public readonly record struct GridVerdict(bool Ran, int Stop, int Line, string Message);

    public static PowerVerdict AskPower(string source)
    {
        var feeds = new int[Lines];
        int sum = 0;
        for (int i = 0; i < Lines; i++)
        {
            var a = DoorScript.AskFor(source, Methods[i], "int");
            if (!a.Ran) return new PowerVerdict(false, null, a.Line, a.Message);
            feeds[i] = (int)a.Value;
            sum += feeds[i];
        }
        for (int i = 0; i < Lines; i++)
        {
            if (feeds[i] < 0) return new PowerVerdict(false, null, 0, $"{Methods[i]}() answers {feeds[i]}. A line cannot carry less than nothing. The box stays as it was.");
            if (feeds[i] > Rated[i]) return new PowerVerdict(false, null, 0, $"{Methods[i]}() answers {feeds[i]}, and that line is rated for {Rated[i]}. The box will not close on it, and stays as it was.");
        }
        if (sum != Supply) return new PowerVerdict(false, null, 0, $"{sum} amperes go out. {Supply} come in. The box will not close on a file that {(sum < Supply ? "loses" : "invents")} {Math.Abs(Supply - sum)}, and stays as it was.");
        return new PowerVerdict(true, feeds, 0, "");
    }

    public static GridVerdict AskGrid(string source)
    {
        var a = DoorScript.AskFor(source, "StopAt", "int");
        if (!a.Ran) return new GridVerdict(false, 0, a.Line, a.Message);
        int stop = (int)a.Value;
        if (stop < Lowest || stop > Parked) return new GridVerdict(false, 0, 0, $"StopAt() answers {stop}. The rails run from {Lowest} to {Parked}. The grid goes by the last file that made sense.");
        return new GridVerdict(true, stop, 0, "");
    }
}

public partial class World
{
    /// <summary>The two files in the control room of -24, as they stand.</summary>
    public string PowerCode = Tall.PowerOriginal, GridCode = Tall.GridOriginal;
    public readonly int[] TallFeeds = (int[])Tall.Found.Clone();
    /// <summary>Where the grid has been told to stop, where it is, and whether the button has sent it down.</summary>
    public int GridStop = Tall.Parked;
    public float GridH = Tall.Parked;
    public bool GridDown;
    /// <summary>How long the beams have lain across the heads of the tripods.</summary>
    public float Heat;

    /// <summary>The beams are lit only while the fans that cool them turn.</summary>
    public bool GridLit => TallFeeds[Tall.Fans] >= Tall.Hold;
    public bool ButtonLive => TallFeeds[Tall.Button] >= Tall.ButtonNeeds;
    public bool GridMoving => Mathf.Abs(GridH - (GridDown ? GridStop : Tall.Parked)) > 0.01f;
    public int TripodsLeft
    {
        get
        {
            int n = 0;
            foreach (var cell in Tall.Tripods)
                if (!(TurretHp.TryGetValue(Array.IndexOf(TurretCells, cell), out int hp) && hp <= 0)) n++;
            return n;
        }
    }

    /// <summary>False: the box would not close on that file, and nothing has changed.</summary>
    public bool SetPower(string code)
    {
        var v = Tall.AskPower(code ?? Tall.PowerOriginal);
        if (!v.Ran) return false;
        PowerCode = code ?? Tall.PowerOriginal;
        v.Feeds.CopyTo(TallFeeds, 0);
        return true;
    }

    public bool SetGrid(string code)
    {
        var v = Tall.AskGrid(code ?? Tall.GridOriginal);
        if (!v.Ran) return false;
        GridCode = code ?? Tall.GridOriginal;
        GridStop = v.Stop;
        return true;
    }

    void RunTall(float dt)
    {
        if (Game.State == GameState.Paused && Game.Main.Net.PeerCount == 0) return;
        GridH = Mathf.MoveToward(GridH, GridDown ? GridStop : Tall.Parked, Tall.Speed * dt);
        int left = TripodsLeft;
        bool across = GridLit && left > 0 && GridH >= Tall.HeadLow && GridH <= Tall.HeadHigh;
        Heat = across ? Heat + dt : Mathf.MoveToward(Heat, 0, dt * 1.5f);
        if (Heat < Tall.BlowAfter) return;
        for (int i = 0; i < Tall.Tripods.Length; i++)
        {
            int id = Array.IndexOf(TurretCells, Tall.Tripods[i]);
            if (Heat < Tall.BlowAfter + i * Tall.Between || (TurretHp.TryGetValue(id, out int hp) && hp <= 0)) continue;
            TurretHp[id] = 0;
            if (Turrets.TryGetValue(id, out var t) && IsInstanceValid(t)) t.Blow();
            if (TripodsLeft == 0)
            {
                Heat = 0;
                Achievements.Unlock(Achievements.Grid);
            }
        }
    }

    /// <summary>The wall between the control room and the hall: concrete to the waist, and glass that stops whatever is fired at it from either side.</summary>
    void BuildWindow(Node3D node, StaticBody3D body, Vector3 pos, float yaw)
    {
        Place(node, "window_wall", pos, yaw);
        AddBox(body, new Vector3(3, 0.95f, 0.24f), pos + Vector3.Up * 0.475f, yaw);
        AddBox(body, new Vector3(3, 0.75f, 0.24f), pos + Vector3.Up * 2.625f, yaw);
        AddBox(body, new Vector3(3, 1.30f, 0.10f), pos + Vector3.Up * 1.60f, yaw);
        _glass ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(0.50f, 0.66f, 0.60f, 0.13f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.04f, Metallic = 0.35f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        node.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(2.2f, 1.2f, 0.03f), Material = _glass }, Layers = _layer, Position = pos + Vector3.Up * 1.60f,
            Rotation = new Vector3(0, yaw, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    static StandardMaterial3D _glass;

    /// <summary>What the hall and the control room have: the walls above three metres, the ceiling, the masts, the lamps, the desks and the button.</summary>
    void FurnishTall(Node3D node, StaticBody3D body, Vector3I key, uint layer)
    {
        if (key.Z != Tall.Level) return;
        var amber = new Color(0.66f, 0.56f, 0.16f);
        Label3D Paint(string text, Vector3 at, float yaw, float pixel, Color colour)
        {
            var label = new Label3D { Text = text, FontSize = 64, PixelSize = pixel, LineSpacing = -4, Modulate = colour, OutlineSize = 0, Layers = layer, Font = Hud.Serif, Position = at, Rotation = new Vector3(0, yaw, 0) };
            node.AddChild(label);
            return label;
        }

        if (Tall.Inside(key.X, key.Y, key.Z))
        {
            Place(node, "tall_ceiling", Vector3.Zero, 0, false);
            AddBox(body, new Vector3(3, 0.5f, 3), new Vector3(0, Tall.Height + 0.25f, 0));
            for (int d = 0; d < 4; d++)
            {
                int nx = key.X + Map.Dirs[d].X, ny = key.Y + Map.Dirs[d].Y;
                if (Tall.Inside(nx, ny, key.Z) || Tall.Raised(nx, ny, key.Z)) continue;   // (the control room builds its own front)
                var at = new Vector3(Map.Dirs[d].X, 0, Map.Dirs[d].Y) * Half;
                float yaw = d % 2 == 0 ? 0 : Mathf.Pi / 2;
                Place(node, "tall_wall", at, yaw);
                AddBox(body, new Vector3(3, Tall.Height - 3, 0.24f), at + Vector3.Up * (3 + (Tall.Height - 3) / 2), yaw);
                if (d % 2 == 0) Place(node, "grid_mast", at, d == 0 ? 0 : Mathf.Pi);
            }
            if (key.Y == 1 && key.X % 3 == 0) node.AddChild(new TallLamp { Layer = layer, Position = new Vector3(0, Tall.Height, 0), Reach = 16f });
            // the heights, painted up the long walls where they can be read from the control room
            bool north = key.Y == Tall.Y0 && (key.X == 12 || key.X == 15 || key.X == 17 || key.X == 19), south = key.Y == Tall.Y1 && (key.X == 13 || key.X == 15 || key.X == 18);
            if (north || south)
            {
                _scale ??= new StandardMaterial3D { AlbedoTexture = GD.Load<Texture2D>("res://assets/ui/grid_scale.png"), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.9f };
                node.AddChild(new MeshInstance3D
                {
                    Mesh = new QuadMesh { Size = new Vector2(1.5f, 7f), Material = _scale }, Layers = layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    Position = new Vector3(0.75f, 3.5f, north ? -Half + 0.20f : Half - 0.20f), Rotation = new Vector3(0, north ? 0 : Mathf.Pi, 0),
                });
            }
            return;
        }

        float R = Tall.Rise;
        if (Tall.Raised(key.X, key.Y, key.Z))
        {
            // a floor a metre and a half up, a ceiling three metres over that, and walls of its own
            Place(node, "floor", new Vector3(0, R, 0), 0, false);
            AddBox(body, new Vector3(3, 0.5f, 3), new Vector3(0, R - 0.25f, 0));
            Place(node, "ceiling", new Vector3(0, R, 0), 0, false);
            AddBox(body, new Vector3(3, 0.5f, 3), new Vector3(0, R + 3.25f, 0));
            for (int d = 0; d < 4; d++)
            {
                int nx = key.X + Map.Dirs[d].X, ny = key.Y + Map.Dirs[d].Y;
                if (Tall.Raised(nx, ny, key.Z)) continue;
                var at = new Vector3(Map.Dirs[d].X, 0, Map.Dirs[d].Y) * Half;
                float yaw = d % 2 == 0 ? 0 : Mathf.Pi / 2;
                var basis = new Basis(Vector3.Up, yaw);
                if (Tall.Inside(nx, ny, key.Z))
                {
                    // what it stands on, the window, and the wall of the hall over the window
                    Place(node, "wall_half", at, yaw);
                    AddBox(body, new Vector3(3, R, 0.24f), at + Vector3.Up * (R / 2), yaw);
                    BuildWindow(node, body, at + Vector3.Up * R, yaw);
                    Place(node, "tall_top", at, yaw);
                    AddBox(body, new Vector3(3, Tall.Height - R - 3, 0.24f), at + Vector3.Up * ((Tall.Height + R + 3) / 2), yaw);
                }
                else if (new Vector3I(nx, ny, key.Z) == Tall.StairCell)
                {
                    Place(node, "doorwall", at + Vector3.Up * R, yaw);
                    foreach (float sx in new[] { -1f, 1f })
                        AddBox(body, new Vector3(0.95f, 3, 0.24f), at + basis * new Vector3(sx * 1.025f, R + 1.5f, 0), yaw);
                    AddBox(body, new Vector3(1.12f, 0.86f, 0.24f), at + Vector3.Up * (R + 2.57f), yaw);
                    // what is under the doorway stops at the top of the stair: any of it over the ramp is a step nobody can climb
                    AddBox(body, new Vector3(3, R, 0.12f), at + Vector3.Up * (R / 2) - new Vector3(Map.Dirs[d].X, 0, Map.Dirs[d].Y) * 0.06f, yaw);
                }
                else
                {
                    Place(node, "wall_a", at + Vector3.Up * R, yaw);
                    AddBox(body, new Vector3(3, 3, 0.24f), at + Vector3.Up * (R + 1.5f), yaw);
                }
            }
            if (key.Y == 0)
            {
                node.AddChild(new TallDesk { Which = 0, Layer = layer, Position = new Vector3(0.35f, R, -Half + 0.12f) });
                node.AddChild(new TallDesk { Which = 2, Layer = layer, Position = new Vector3(-Half + 0.12f, R, 0.45f), Rotation = new Vector3(0, Mathf.Pi / 2, 0) });
                Paint("POWER", new Vector3(0.35f, R + 1.95f, -Half + 0.125f), 0, 0.0016f, amber);
                Paint("STATE", new Vector3(-Half + 0.125f, R + 1.95f, 0.45f), Mathf.Pi / 2, 0.0016f, amber);
            }
            if (key.Y == 1)
            {
                node.AddChild(new TallLamp { Layer = layer, Position = new Vector3(0, R + 3, 0), Reach = 8f, Dim = 0.55f });
                node.AddChild(new GridButton { Layer = layer, Position = new Vector3(Half - 0.125f, R + 1.35f, Half), Rotation = new Vector3(0, -Mathf.Pi / 2, 0) });
            }
            if (key.Y == 2)
            {
                node.AddChild(new TallDesk { Which = 1, Layer = layer, Position = new Vector3(0.35f, R, Half - 0.12f), Rotation = new Vector3(0, Mathf.Pi, 0) });
                Paint("GRID", new Vector3(0.35f, R + 1.95f, Half - 0.125f), Mathf.Pi, 0.0016f, amber);
            }
            return;
        }

        if (key == Tall.StairCell)
        {
            Place(node, "ctrl_stair", Vector3.Zero);
            float slope = Mathf.Atan2(R, Map.Cell), length = Mathf.Sqrt(R * R + Map.Cell * Map.Cell);
            var normal = new Vector3(-Mathf.Sin(slope), Mathf.Cos(slope), 0);
            body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(length, 0.3f, 2.76f) }, Position = new Vector3(0, R / 2, 0) - normal * 0.15f, Rotation = new Vector3(0, 0, slope) });
            Place(node, "ceiling", new Vector3(0, R, 0), 0, false);
            AddBox(body, new Vector3(3, 0.5f, 3), new Vector3(0, R + 3.25f, 0));
            foreach (var (at, yaw) in new[] { (new Vector3(0, 3, -Half), 0f), (new Vector3(0, 3, Half), 0f), (new Vector3(-Half, 3, 0), Mathf.Pi / 2) })
            {
                Place(node, "wall_half", at, yaw);
                AddBox(body, new Vector3(3, R, 0.24f), at + Vector3.Up * (R / 2), yaw);
            }
        }
        if (key == Tall.StairCell + new Vector3I(-1, 0, 0)) Paint("CONTROL  ROOM  \u2192\nTEST  HALL", new Vector3(0, 1.8f, -Half + 0.125f), 0, 0.0017f, amber);
        if (key == Tall.EntryDoor + new Vector3I(0, 1, 0)) Paint("TEST  HALL\nGUNS  LIVE\nDO  NOT  ENTER", new Vector3(-Half + 0.125f, 1.75f, 0), Mathf.Pi / 2, 0.0017f, amber);
        if (key == Tall.ExitDoor + new Vector3I(1, 0, 0)) Paint("STAIR  TO  \u221225  \u2192", new Vector3(0, 1.8f, -Half + 0.125f), 0, 0.0017f, amber);
    }

    static StandardMaterial3D _scale;
}

/// <summary>A lamp that is on the hall's own line: it goes out when CRUC gives that line too little.</summary>
public partial class TallLamp : Node3D
{
    public uint Layer;
    public float Reach = 14f, Dim = 1f;
    MeshInstance3D _mesh;
    OmniLight3D _light;
    int _surface;
    bool _on = true;

    public override void _Ready()
    {
        _mesh = Kit.Make("lamp", false);
        _mesh.Layers = Layer;
        AddChild(_mesh);
        _surface = Kit.SurfaceOf("lamp", "tube");
        _light = new OmniLight3D
        {
            Position = new Vector3(0, -0.4f, 0), LightColor = new Color(0.80f, 0.96f, 0.82f), LightEnergy = 3.4f * Dim, LightCullMask = Layer | World.HandLayer,
            OmniRange = Reach, OmniAttenuation = 1.1f, ShadowEnabled = true, ShadowBias = 0.06f, LightVolumetricFogEnergy = 1.0f,
        };
        AddChild(_light);
    }

    public override void _Process(double delta)
    {
        var world = World.I;
        if (world == null) return;
        bool on = world.TallFeeds[Tall.Lamps] >= Tall.Hold;
        if (on == _on) return;
        _on = on;
        _light.Visible = on;
        _mesh.SetSurfaceOverrideMaterial(_surface, on ? null : Kit.TubeOff);
    }
}

/// <summary>One of the three machines in the control room: 0 has power.cs on it, 1 has grid.cs, and 2 only says how things stand.</summary>
public partial class TallDesk : Node3D, IInteractable
{
    public int Which;
    public uint Layer;
    Label3D _state;
    float _tick;

    public string Prompt => Which == 2 ? "Read the screen" : "Use the computer";

    public override void _Ready()
    {
        var desk = Kit.Make("pc_desk");
        desk.Layers = Layer;
        AddChild(desk);
        var solid = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.6f, 0.76f, 0.75f) }, Position = new Vector3(0, 0.38f, 0.375f) });
        AddChild(solid);
        var use = new InteractBody { CollisionLayer = 2, CollisionMask = 0, Target = this };
        use.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.25f, 0.44f, 0.14f) }, Position = new Vector3(0, 1.10f, 0.26f) });
        AddChild(use);
        string[] left = { "C R U C\n\nplant control\nlevel \u221224\ntest hall", "C R U C\n\nthe grid\nlevel \u221224\ntest hall", "TEST  HALL\n\nstate of\nthe grid" };
        string[] right = { "> power.cs\n> box closed\n> 60 A in\n> 60 A out\n> _", "> grid.cs\n> StopAt()\n> cm above\n> the floor\n> _", "" };
        foreach (float side in new[] { -1f, 1f })
        {
            var label = new Label3D
            {
                Text = side < 0 ? left[Which] : right[Which], Font = Terminal.Mono, FontSize = 40, PixelSize = 0.00075f, OutlineSize = 0, Shaded = false,
                Modulate = Which == 2 ? new Color(0.95f, 0.70f, 0.30f) : new Color(0.45f, 0.95f, 0.60f), Layers = Layer, HorizontalAlignment = HorizontalAlignment.Left,
                Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(-12 * side)), new Vector3(0.31f * side, 1.085f, 0.26f)).TranslatedLocal(new Vector3(0, 0, 0.017f)),
            };
            AddChild(label);
            if (Which == 2 && side > 0) _state = label;
        }
        AddChild(new OmniLight3D
        {
            Position = new Vector3(0, 1.25f, 0.8f), LightColor = Which == 2 ? new Color(0.95f, 0.70f, 0.30f) : new Color(0.45f, 0.95f, 0.6f), LightEnergy = 0.45f, OmniRange = 3.4f, OmniAttenuation = 1.4f,
            LightCullMask = Layer | World.HandLayer,
        });
        var chair = Kit.Make("office_chair");
        chair.Layers = Layer;
        chair.Position = new Vector3(Which == 1 ? 0.25f : -0.2f, 0, 1.25f);
        chair.Rotation = new Vector3(0, Mathf.Pi + (Which - 1) * 0.5f, 0);
        AddChild(chair);
    }

    public static string State()
    {
        var w = World.I;
        return $"> grid  {Mathf.RoundToInt(w.GridH)} cm\n> stop  {w.GridStop} cm\n> btn   {w.TallFeeds[Tall.Button]} A\n> beams {(w.GridLit ? "LIT" : "OUT")}\n> guns  {w.TripodsLeft}";
    }

    public override void _Process(double delta)
    {
        if (_state == null || World.I == null || (_tick -= (float)delta) > 0) return;
        _tick = 0.2f;
        _state.Text = State();
    }

    public void Interact(Player player)
    {
        if (Which == 2) Game.Main.ReadGrid();
        else Game.Main.OpenTall(Which);
    }
}

/// <summary>The button on the wall between two of the panes. It does nothing until its line is given 15 amperes.</summary>
public partial class GridButton : Node3D, IInteractable
{
    public uint Layer;
    MeshInstance3D _lamp;
    StandardMaterial3D _green, _dark;
    int _shown = -1;

    public string Prompt => "Press the button";

    public override void _Ready()
    {
        var box = Kit.Make("grid_button");
        box.Layers = Layer;
        AddChild(box);
        _green = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.4f, 0.1f), EmissionEnabled = true, Emission = new Color(0.2f, 1f, 0.35f), EmissionEnergyMultiplier = 3f };
        _dark = new StandardMaterial3D { AlbedoColor = new Color(0.03f, 0.06f, 0.03f), Roughness = 0.3f };
        _lamp = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.02f, Height = 0.04f, RadialSegments = 10, Rings = 5 }, Layers = Layer, Position = new Vector3(0, 0.115f, 0.112f) };
        AddChild(_lamp);
        AddChild(new Label3D
        {
            Text = "GRID", FontSize = 36, PixelSize = 0.0008f, Modulate = new Color(0.10f, 0.09f, 0.07f), OutlineSize = 0, Layers = Layer, Font = Hud.Serif,
            Position = new Vector3(0, -0.135f, 0.100f),
        });
        var body = new InteractBody { CollisionLayer = 2, CollisionMask = 0, Target = this };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.26f, 0.40f, 0.16f) }, Position = new Vector3(0, 0, 0.08f) });
        AddChild(body);
    }

    public override void _Process(double delta)
    {
        var world = World.I;
        if (world == null) return;
        int now = world.ButtonLive ? 1 : 0;
        if (now == _shown) return;
        _shown = now;
        _lamp.MaterialOverride = now == 1 ? _green : _dark;
    }

    public void Interact(Player player) => Game.Main.PressGrid();
}

/// <summary>The grid itself: a rail down each long wall of the hall, the beams between them, and what they do to anybody they reach.</summary>
public partial class Grid : Node3D
{
    Node3D _frame;
    readonly System.Collections.Generic.List<MeshInstance3D> _beams = new();
    readonly OmniLight3D[] _glow = new OmniLight3D[4];
    AudioStreamPlayer3D _hum, _motor;
    float _age, _burn;
    bool _lit = true, _was;

    public override void _Ready()
    {
        uint layer = World.LayerOf(Tall.Level);
        Position = Tall.Middle;
        _frame = new Node3D();
        AddChild(_frame);
        float halfLong = (Tall.X1 - Tall.X0 + 1) * Map.Cell / 2, halfWide = (Tall.Y1 - Tall.Y0 + 1) * Map.Cell / 2;
        for (int x = Tall.X0; x <= Tall.X1; x++)
            foreach (float side in new[] { -1f, 1f })
            {
                var rail = Kit.Make("grid_rail");
                rail.Layers = layer;
                rail.Position = new Vector3(x * Map.Cell - Position.X, 0, side * halfWide);
                rail.Rotation = new Vector3(0, side < 0 ? 0 : Mathf.Pi, 0);
                _frame.AddChild(rail);
            }
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1, 0.10f, 0.06f),
            EmissionEnabled = true, Emission = new Color(1, 0.08f, 0.04f), EmissionEnergyMultiplier = 6f, DisableFog = true,
        };
        var beam = new CylinderMesh { TopRadius = 0.007f, BottomRadius = 0.007f, Height = 2 * (halfWide - 0.50f), RadialSegments = 6, Rings = 1, Material = mat };
        for (float x = -halfLong + 0.75f; x < halfLong - 0.1f; x += 0.75f)
        {
            var b = new MeshInstance3D { Mesh = beam, Position = new Vector3(x, 0, 0), Rotation = new Vector3(Mathf.Pi / 2, 0, 0), Layers = layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            _frame.AddChild(b);
            _beams.Add(b);
        }
        for (int k = 0; k < _glow.Length; k++)
        {
            _glow[k] = new OmniLight3D
            {
                Position = new Vector3((k - 1.5f) * halfLong / 2, -0.3f, 0), LightColor = new Color(1, 0.08f, 0.04f), LightEnergy = 1.3f, OmniRange = 11f,
                LightCullMask = layer | World.HandLayer, LightVolumetricFogEnergy = 2.2f,
            };
            _frame.AddChild(_glow[k]);
        }
        _hum = new AudioStreamPlayer3D { Stream = Sfx.Loop("laser_loop"), Bus = "World", VolumeDb = -5f, UnitSize = 9f, MaxDistance = 45f };
        _frame.AddChild(_hum);
        _motor = new AudioStreamPlayer3D { Stream = Sfx.Loop("carriage_loop"), Bus = "World", VolumeDb = -2f, UnitSize = 10f, MaxDistance = 55f, PitchScale = 0.8f };
        _frame.AddChild(_motor);
    }

    public override void _PhysicsProcess(double delta)
    {
        var world = World.I;
        var player = Player.I;
        if (world == null || player == null) return;
        float dt = (float)delta;
        _age += dt;
        float h = world.GridH * 0.01f;
        _frame.Position = new Vector3(0, h, 0);
        bool here = Map.LevelOf(player.GlobalPosition.Y) == Tall.Level && Game.State != GameState.Menu;
        Visible = here;
        bool lit = world.GridLit, moving = world.GridMoving;
        if (lit != _lit)
        {
            _lit = lit;
            foreach (var b in _beams) b.Visible = lit;
            foreach (var g in _glow) g.Visible = lit;
        }
        if (here && lit && !_hum.Playing) _hum.Play();
        else if ((!here || !lit) && _hum.Playing) _hum.Stop();
        if (here && moving && !_motor.Playing) _motor.Play();
        else if ((!here || !moving) && _motor.Playing) _motor.Stop();
        if (here && _was && !moving) Sfx.At(_frame.GlobalPosition, "latch", 6f, 0.55f, 30f, 5000f);
        _was = moving;
        if (!here || !lit) return;

        float flicker = 0.85f + 0.15f * Mathf.Sin(_age * 37f) * Mathf.Sin(_age * 5.3f);
        float hot = 1 + Mathf.Min(world.Heat, Tall.BlowAfter) * 0.25f;
        for (int k = 0; k < _glow.Length; k++) _glow[k].LightEnergy = 1.3f * hot * (k % 2 == 0 ? flicker : 1.7f - flicker);
        _burn -= dt;
        if (_burn > 0) return;
        // whoever is standing in the hall when the beams come down to them
        var p = player.GlobalPosition - GlobalPosition;
        float halfLong = (Tall.X1 - Tall.X0 + 1) * Map.Cell / 2, halfWide = (Tall.Y1 - Tall.Y0 + 1) * Map.Cell / 2;
        if (Mathf.Abs(p.X) < halfLong && Mathf.Abs(p.Z) < halfWide - 0.3f && h > p.Y - 0.05f && h < p.Y + 1.85f)
        {
            _burn = 0.4f;
            Sfx.At(player.GlobalPosition + Vector3.Up * 1.2f, Sfx.Pick("zap", 2), 0f, (float)GD.RandRange(0.92, 1.08), 8f);
            Game.Main.Hurt(15, player.GlobalPosition + Vector3.Up * 2f);
        }
    }
}

public partial class Turret
{
    CpuParticles3D _fire, _smoke;
    OmniLight3D _ember;
    AudioStreamPlayer3D _sizzle;
    float _smoulder;
    bool _steamed;

    /// <summary>One of the three in the hall on -24, with the beams lying across its head: it smokes, then it burns.</summary>
    void Cook(float dt)
    {
        var world = World.I;
        float heat = Hp > 0 ? world.Heat : 0;
        if (Hp <= 0) _smoulder -= dt;
        bool smoking = heat > Tall.SmokeAfter || (Hp <= 0 && _smoulder > 0), burning = heat > Tall.FlameAfter || (Hp <= 0 && _smoulder > 50f);
        if ((smoking || burning) && _smoke == null) MakeFire();
        if (_smoke == null) return;
        _smoke.Emitting = smoking;
        _fire.Emitting = burning;
        _ember.Visible = burning;
        if (burning) _ember.LightEnergy = 2.2f + 1.2f * Mathf.Sin(_age * 31f) * Mathf.Sin(_age * 7f);
        if (burning && !_sizzle.Playing) _sizzle.Play();
        else if (!burning && _sizzle.Playing) _sizzle.Stop();
        if (smoking && !_steamed)
        {
            _steamed = true;
            Sfx.At(Eye, "steam", 0f, 1.3f, 14f);
        }
        if (!smoking) _steamed = false;
        // and it no longer knows where it is looking
        if (burning && Hp > 0) _yaw.Rotation += new Vector3(0, dt * 5f * Mathf.Sin(_age * 9f), 0);
    }

    void MakeFire()
    {
        var flame = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add, AlbedoTexture = GD.Load<Texture2D>("res://assets/ui/flame.png"),
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, VertexColorUseAsAlbedo = true, DisableFog = true,
        };
        var heat = new Gradient();
        heat.SetColor(0, new Color(1.5f, 1.2f, 0.6f, 0));
        heat.SetColor(1, new Color(0.5f, 0.08f, 0.02f, 0));
        heat.AddPoint(0.12f, new Color(1.6f, 1.15f, 0.45f, 1));
        heat.AddPoint(0.6f, new Color(1.25f, 0.45f, 0.10f, 0.85f));
        _fire = new CpuParticles3D
        {
            Mesh = new QuadMesh { Size = new Vector2(0.55f, 0.85f), Material = flame }, Amount = 46, Lifetime = 0.8f, LifetimeRandomness = 0.4f, Randomness = 1f,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.30f, 0.12f, 0.45f),
            Direction = Vector3.Up, Spread = 14f, InitialVelocityMin = 0.5f, InitialVelocityMax = 1.5f, Gravity = new Vector3(0, 2.4f, 0),
            ScaleAmountMin = 0.7f, ScaleAmountMax = 1.4f, ColorRamp = heat, Position = new Vector3(0, 0.25f, -0.1f), Layers = Layer,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Emitting = false,
        };
        _pitch.AddChild(_fire);
        var soot = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoTexture = GD.Load<Texture2D>("res://assets/ui/puff.png"), BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, VertexColorUseAsAlbedo = true,
        };
        var fade = new Gradient();
        fade.SetColor(0, new Color(0.05f, 0.045f, 0.04f, 0));
        fade.SetColor(1, new Color(0.03f, 0.03f, 0.03f, 0));
        fade.AddPoint(0.25f, new Color(0.05f, 0.045f, 0.04f, 0.5f));
        _smoke = new CpuParticles3D
        {
            Mesh = new QuadMesh { Size = Vector2.One, Material = soot }, Amount = 26, Lifetime = 2.6f, Randomness = 1f,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.28f, 0.1f, 0.4f),
            Direction = Vector3.Up, Spread = 20f, InitialVelocityMin = 0.5f, InitialVelocityMax = 1.1f, Gravity = new Vector3(0, 0.25f, 0),
            ScaleAmountMin = 0.8f, ScaleAmountMax = 1.8f, ColorRamp = fade, Position = new Vector3(0, 0.45f, 0), Layers = Layer,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Emitting = false,
        };
        _pitch.AddChild(_smoke);
        _ember = new OmniLight3D { Position = new Vector3(0, 0.5f, 0), LightColor = new Color(1.0f, 0.50f, 0.16f), LightEnergy = 2.2f, OmniRange = 9f, LightCullMask = Layer | World.HandLayer, Visible = false };
        _pitch.AddChild(_ember);
        _sizzle = new AudioStreamPlayer3D { Stream = Sfx.Loop("fire_loop"), Bus = "World", VolumeDb = -2f, UnitSize = 8f, MaxDistance = 40f };
        _pitch.AddChild(_sizzle);
    }

    /// <summary>What was in its head has got hot enough to go off.</summary>
    public void Blow()
    {
        if (Hp <= 0) return;
        _smoulder = 60f;
        Boom.At(Eye, false);
        SetHp(0);
    }
}
