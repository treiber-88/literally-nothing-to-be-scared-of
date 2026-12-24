using System;
using Godot;

namespace Nothing;

/// <summary>
/// The two halls with beams that travel. On -18 and again on -20 the way down is a door at the east end of a
/// long hall, and across the hall in front of that door stand five beams on a carriage. From the computer room
/// of -17 the carriage can be sent: it runs the length of the hall on its rails, turns, and comes back to where
/// it was. The only time the door can be reached is while it is away.
/// </summary>
public static class Sweep
{
    public const int Count = 2;
    /// <summary>For each hall: its level, its row, the cell the beams wait in, the cell they go to, and the column of the hall that joins it part of the way along.</summary>
    public static readonly (int level, int row, int home, int far, int junction)[] Halls = { (10, 6, 23, 5, 15), (13, 22, 24, 4, 16) };
    public static readonly string[] Floors = { "18", "20" };
    /// <summary>How each carriage is geared to the speed the file gives. The one on -18 runs a little under it: at 110 cm/s its trip out and back takes about five seconds longer (105 s, not 100).</summary>
    public static readonly float[] Gear = { 0.952f, 1f };

    /// <summary>Where the beams wait (just short of the doorway), and where they turn round. Metres along the hall.</summary>
    public static float HomeX(int i) => Halls[i].home * Map.Cell + 0.9f;
    public static float FarX(int i) => Halls[i].far * Map.Cell;
    public static float Length(int i) => HomeX(i) - FarX(i);

    /// <summary>Where the beams are when they have travelled this far (anything below nought: at home).</summary>
    public static float X(int i, float travelled)
    {
        if (travelled < 0) return HomeX(i);
        float l = Length(i);
        return HomeX(i) - (travelled <= l ? travelled : Mathf.Max(0, 2 * l - travelled));
    }

    /// <summary>Which hall this cell is part of, or -1.</summary>
    public static int HallOf(int x, int y, int l)
    {
        for (int i = 0; i < Count; i++)
            if (Halls[i].level == l && Halls[i].row == y && x >= Halls[i].far && x <= Halls[i].home) return i;
        return -1;
    }

    public static Vector3 At(int i, float travelled) => new(X(i, travelled), Map.FloorY(Halls[i].level), Halls[i].row * Map.Cell);
}

/// <summary>Level -20: where its two tripods stand, what there is to hide behind, and the table the book is on.</summary>
public static class Twenty
{
    public const int Level = 13;
    public static readonly Vector3I[] Tripods = { new(25, 6, Level), new(19, 13, Level) };
    public static readonly Vector3I[] Columns = { new(22, 6, Level), new(23, 7, Level), new(22, 14, Level), new(23, 13, Level) };
    public static readonly Vector3I BookCell = new(26, 8, Level);

    /// <summary>Is this place in the long room of tripod number `which` (0 or 1), or in one of its doorways?</summary>
    public static bool InRoom(Vector3 pos, int which)
    {
        if (Map.LevelOf(pos.Y) != Level) return false;
        var c = Map.CellOf(pos);
        int top = which == 0 ? 4 : 11;
        return c.X >= 18 && c.X <= 26 && c.Y >= top && c.Y <= top + 5;
    }
}

/// <summary>The carriage itself: two posts hung from the rails, five beams between them, and what they do to anybody they touch.</summary>
public partial class LaserRun : Node3D
{
    public int Index;
    static readonly LaserRun[] Runs = new LaserRun[Sweep.Count];

    AnimatableBody3D _carriage;
    AudioStreamPlayer3D _hum, _motor;
    readonly OmniLight3D[] _glow = new OmniLight3D[2];
    float _burn, _age, _lastX;

    /// <summary>Somebody has sent the beams of hall i: the horn goes on that level.</summary>
    public static void Sent(int i)
    {
        var run = Runs[i];
        var player = Player.I;
        if (run == null || !IsInstanceValid(run) || player == null) return;
        if (Map.LevelOf(player.GlobalPosition.Y) == Sweep.Halls[i].level) Sfx.At(run._carriage.GlobalPosition + Vector3.Up * 2f, "klaxon", 4f, 1f, 40f, 7000f);
    }

    /// <summary>They are back in front of the door.</summary>
    public static void Home(int i)
    {
        var run = Runs[i];
        var player = Player.I;
        if (run == null || !IsInstanceValid(run) || player == null) return;
        if (Map.LevelOf(player.GlobalPosition.Y) == Sweep.Halls[i].level) Sfx.At(run._carriage.GlobalPosition + Vector3.Up * 2f, "latch", 4f, 0.6f, 20f, 5000f);
    }

    public override void _Ready()
    {
        Runs[Index] = this;
        uint layer = World.LayerOf(Sweep.Halls[Index].level);
        _carriage = new AnimatableBody3D { CollisionLayer = 16, CollisionMask = 0, SyncToPhysics = false, Position = Sweep.At(Index, -1) };
        AddChild(_carriage);
        // nobody walks through: the same sort of wall as the lasers upstairs, but this one comes to you
        _carriage.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.14f, 2.6f, 2.76f) }, Position = new Vector3(0, 1.3f, 0) });

        var steel = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.05f, 0.055f), Metallic = 0.8f, Roughness = 0.45f };
        foreach (float side in new[] { -1f, 1f })
        {
            var post = Kit.Make("laser_post");
            post.Layers = layer;
            post.Position = new Vector3(0, 0, side * 1.33f);
            post.Rotation = new Vector3(0, side < 0 ? Mathf.Pi : 0, 0);
            _carriage.AddChild(post);
            // the truck it hangs from, on the rail
            _carriage.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.42f, 0.16f, 0.16f), Material = steel }, Layers = layer, Position = new Vector3(0, 2.86f, side * 1.36f),
            });
            foreach (float wheel in new[] { -0.15f, 0.15f })
                _carriage.AddChild(new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 0.05f, RadialSegments = 12, Rings = 1, Material = steel }, Layers = layer,
                    Position = new Vector3(wheel, 2.93f, side * 1.36f), Rotation = new Vector3(Mathf.Pi / 2, 0, 0),
                });
        }
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1, 0.10f, 0.06f),
            EmissionEnabled = true, Emission = new Color(1, 0.08f, 0.04f), EmissionEnergyMultiplier = 6f, DisableFog = true,
        };
        var beam = new CylinderMesh { TopRadius = 0.006f, BottomRadius = 0.006f, Height = 2.50f, RadialSegments = 6, Rings = 1, Material = mat };
        foreach (float h in Power.LaserHeights)
            _carriage.AddChild(new MeshInstance3D
            {
                Mesh = beam, Position = new Vector3(0, h, 0), Rotation = new Vector3(Mathf.Pi / 2, 0, 0), Layers = layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        for (int k = 0; k < 2; k++)
        {
            _glow[k] = new OmniLight3D
            {
                Position = new Vector3(0, k == 0 ? 1.25f : 1.0f, k == 0 ? -0.4f : 0.4f), LightColor = new Color(1, 0.08f, 0.04f), LightEnergy = 0.9f,
                OmniRange = 6f, LightCullMask = layer | World.HandLayer, LightVolumetricFogEnergy = 2.5f,
            };
            _carriage.AddChild(_glow[k]);
        }
        _hum = new AudioStreamPlayer3D { Stream = Sfx.Loop("laser_loop"), Bus = "World", VolumeDb = -8f, UnitSize = 5f, MaxDistance = 30f, Position = new Vector3(0, 1.2f, 0) };
        _carriage.AddChild(_hum);
        _motor = new AudioStreamPlayer3D { Stream = Sfx.Loop("carriage_loop"), Bus = "World", VolumeDb = -4f, UnitSize = 7f, MaxDistance = 45f, Position = new Vector3(0, 2.8f, 0) };
        _carriage.AddChild(_motor);
        _lastX = _carriage.Position.X;
    }

    public override void _ExitTree()
    {
        if (Runs[Index] == this) Runs[Index] = null;
    }

    public override void _PhysicsProcess(double delta)
    {
        var world = World.I;
        var player = Player.I;
        if (world == null || player == null) return;
        float dt = (float)delta;
        _age += dt;
        var at = Sweep.At(Index, world.Sweeps[Index]);
        _carriage.GlobalPosition = at;
        bool here = Mathf.Abs(player.GlobalPosition.Y - at.Y) < 5.5f;
        Visible = here;
        bool moving = world.Sweeps[Index] >= 0 && !world.Stopped(Index) && !(Game.State == GameState.Paused && Game.Main.Net.PeerCount == 0);
        if (here && !_hum.Playing) _hum.Play();
        else if (!here && _hum.Playing) _hum.Stop();
        if (here && moving && !_motor.Playing) _motor.Play();
        else if ((!here || !moving) && _motor.Playing) _motor.Stop();
        if (moving) _motor.PitchScale = Mathf.Clamp(0.55f + world.LaserSpeed / 240f, 0.6f, 1.9f);
        _lastX = at.X;
        if (!here) return;

        float flicker = 0.85f + 0.15f * Mathf.Sin(_age * 37f) * Mathf.Sin(_age * 5.3f);
        _glow[0].LightEnergy = 0.9f * flicker;
        _glow[1].LightEnergy = 0.9f * (1.7f - flicker);
        _burn -= dt;
        if (_burn > 0 || Game.State == GameState.Menu) return;
        var p = player.GlobalPosition - at;
        if (Mathf.Abs(p.X) < 0.62f && Mathf.Abs(p.Z) < 1.5f && p.Y > -0.5f && p.Y < 2.6f)
        {
            _burn = 0.4f;
            Sfx.At(at + Vector3.Up * 1.2f, Sfx.Pick("zap", 2), 0f, (float)GD.RandRange(0.92, 1.08), 8f);
            Game.Main.Hurt(15, at);
        }
    }
}

/// <summary>The button on the stair side of each of those doors: nobody was meant to be shut in below.</summary>
public partial class SweepButton : Node3D, IInteractable
{
    public int Index;
    public uint Layer = 2048;

    public string Prompt => "Press the release";

    public override void _Ready()
    {
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.18f, 0.26f, 0.07f), Material = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.47f, 0.08f), Roughness = 0.6f } },
            Layers = Layer, Position = new Vector3(0, 0, 0.035f),
        });
        AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.045f, BottomRadius = 0.045f, Height = 0.03f, RadialSegments = 16, Rings = 1, Material = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.03f, 0.02f), Roughness = 0.35f, EmissionEnabled = true, Emission = new Color(1f, 0.1f, 0.05f), EmissionEnergyMultiplier = 0.6f } },
            Layers = Layer, Position = new Vector3(0, 0.02f, 0.08f), Rotation = new Vector3(Mathf.Pi / 2, 0, 0),
        });
        AddChild(new Label3D
        {
            Text = "BARRIER\nRELEASE", FontSize = 36, PixelSize = 0.0011f, Modulate = new Color(0.62f, 0.58f, 0.46f), OutlineSize = 0, Layers = Layer, Font = Hud.Serif,
            Position = new Vector3(0, 0.26f, 0.01f),
        });
        var body = new InteractBody { CollisionLayer = 2, CollisionMask = 0, Target = this };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.24f, 0.32f, 0.14f) }, Position = new Vector3(0, 0, 0.06f) });
        AddChild(body);
    }

    public void Interact(Player player) => Game.Main.SendBeams(Index, false);
}

public partial class World
{
    /// <summary>What the two long halls have that other halls do not: rails under the ceiling, a notice, and the button beyond the door.</summary>
    void FurnishLasers(Node3D node, StaticBody3D body, Vector3I key, uint layer)
    {
        int hall = Sweep.HallOf(key.X, key.Y, key.Z);
        if (hall >= 0)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                Power.Wire(node, Power.Count, new Vector3(-Half, 2.97f, side * 1.36f), new Vector3(Half, 2.97f, side * 1.36f), layer, 0.022f);
                Power.Wire(node, Power.Count, new Vector3(0, 2.97f, side * 1.36f), new Vector3(0, 3.0f, side * 1.36f), layer, 0.035f);
            }
        }
        for (int i = 0; i < Sweep.Count; i++)
        {
            var (level, row, home, far, junction) = Sweep.Halls[i];
            if (key.Z != level) continue;
            // the notice: on the wall where the side hall comes in, and again by the door
            bool atDoor = key.X == home - 1 && key.Y == row;
            bool atJunction = key.X == junction && key.Y == row;
            if (atDoor || atJunction)
            {
                bool south = Map.EdgeBetween(key.X, key.Y, key.Z, 0) != Map.Edge.Wall;   // the north side is open here: use the south wall
                node.AddChild(new Label3D
                {
                    Text = "TRAVELLING  BARRIER\nKEEP  CLEAR  OF  THE  RAILS\n\nSENT  FROM  THE  COMPUTER  ROOM,  LEVEL  \u221217", FontSize = 44, PixelSize = 0.0019f, LineSpacing = -4,
                    Modulate = new Color(0.60f, 0.52f, 0.20f), OutlineSize = 0, Layers = layer, Font = Hud.Serif,
                    Position = new Vector3(0, 1.75f, south ? Half - 0.125f : -Half + 0.125f), Rotation = new Vector3(0, south ? Mathf.Pi : 0, 0),
                });
            }
            if (key.X == home + 2 && key.Y == row)
                node.AddChild(new SweepButton { Index = i, Layer = layer, Position = new Vector3(-0.6f, 1.25f, -Half + 0.12f) });
        }
    }
}

/// <summary>
/// The file on the laser backend, in CRUC. The carriages ask it two things: StopsAtEnd(), whether to stand at the
/// far end of the hall or turn and come back, and Speed(), in centimetres a second. It is read by the same machine as the file that holds the door on -15.
/// </summary>
public static class LaserScript
{
    public const string FileName = "lasers.cruc";
    public const int Default = 110, Slowest = 5, Fastest = 400;

    public const string Original =
@"// lasers.cruc
// CRUC: Contemplative Recognisable Usable Code.
// Travelling barriers, levels -18 and -20.     Plant control
//
// Both carriages go by this file. A barrier that is sent
// runs the length of its hall. What it does when it gets
// to the far end is StopAtEnd: false, and it turns and
// comes straight back to its door. True, and it stops
// there and stands until it is told otherwise.
//
// LEAVE IT FALSE. As they are, nobody can start them here
// and be at the door on -20 before they are home again.
// That is what they are for.

class Lasers
{
    bool StopAtEnd=false;

    bool StopsAtEnd()
    {
        return StopAtEnd;
    }

    const int Fastest = 400;     // the rails will not take more
    int slowest = 100;           // and they are not to crawl. See above.
    int speed = 110;             // centimetres a second, both levels

    int Speed()
    {
        if (speed > Fastest)
        {
            return Fastest;
        }
        if (speed < slowest)
        {
            return slowest;
        }
        return speed;
    }
}
";

    /// <summary>Ran: the file made sense and Speed() gave a number the motors can use. Answer is what it said; Speed is what they will do.</summary>
    public readonly record struct Verdict(bool Ran, int Speed, int Answer, int Line, string Message, bool Stops = false);

    public static Verdict Ask(string source)
    {
        var a = DoorScript.AskFor(source, "Speed", "int");
        if (!a.Ran) return new Verdict(false, Default, 0, a.Line, a.Message);
        int n = (int)a.Value;
        if (n <= 0) return new Verdict(false, Default, n, 0, $"Speed() answers {n}. A carriage cannot be sent at nothing, or backwards. The service will not start.");
        var s = DoorScript.AskFor(source, "StopsAtEnd", "bool");
        if (!s.Ran) return new Verdict(false, Default, 0, s.Line, s.Message);
        return new Verdict(true, Mathf.Clamp(n, Slowest, Fastest), n, 0, "", (bool)s.Value);
    }
}

/// <summary>
/// The seventeen workstations of the computer room on -17. Every one asks for a password. One has been left
/// signed in, and that is the one the carriages are sent from. The rest are in the book on -20.
/// </summary>
public static class Stations
{
    public const int Count = 17, Control = 2, Cameras = 3, Turrets = 6, Pumps = 10, Backend = 12, LiftLog = 14;

    /// <summary>Each desk: its cell, and which wall it is against (N E S W), or 4 and 5 for the two halves of an island. The number of a desk is its place here, counted from one.</summary>
    static readonly (int x, int y, int slot)[] Desks =
    {
        (11, 17, 0), (12, 17, 0), (15, 17, 0), (16, 17, 0), (16, 18, 1), (16, 19, 1), (16, 20, 2), (15, 20, 2), (13, 20, 2), (12, 20, 2), (11, 20, 2),
        (11, 19, 3), (11, 18, 3), (12, 19, 4), (12, 19, 5), (15, 19, 4), (15, 19, 5),
    };

    public static int Number(int x, int y, int slot) => Array.IndexOf(Desks, (x, y, slot)) + 1;

    public static string Name(int n) => n switch
    {
        Control => "LASER CONTROL", Cameras => "CAMERAS", Turrets => "DEFENCE STATUS", Pumps => "PUMPS AND DRAINS", Backend => "LASER BACKEND", LiftLog => "LIFT", _ => "",
    };

    /// <summary>What it wants typed. None: nobody left a note of it, and nothing will do.</summary>
    public static string Password(int n) => n switch
    {
        Cameras => "watching", Turrets => "ceiling", Pumps => "wetfeet", Backend => "ramesh", LiftLog => "updown", _ => null,
    };

    public static bool SignedIn(int n) => n == Control || (World.I != null && (World.I.Signed & (1 << n)) != 0);

    /// <summary>What a station shows once it lets you in. They are still connected to the building.</summary>
    public static string Page(int n)
    {
        var world = World.I;
        var player = Player.I;
        if (world == null || player == null) return "";
        switch (n)
        {
            case Cameras:
                return "FEEDS  25      LIVE  6      NO SIGNAL  19\n\n" +
                       "\u22121 to \u22128        no signal since the stair was sealed\n" +
                       "\u22129 to \u221214       entrances live. No movement.\n" +
                       "\u221215 to \u221225      no signal\n\n" +
                       "MOTION, LAST HOUR:\n" +
                       "  \u221217  computer room      1 person, seated, station " + StationView.Current.ToString("00") + "\n\n" +
                       "The camera is over the door. It is looking at the back of your head.";
            case Turrets:
            {
                string Line(string floor, int level)
                {
                    int all = 0, up = 0;
                    for (int i = 0; i < World.TurretCells.Length; i++)
                    {
                        if (World.TurretCells[i].Z != level) continue;
                        all++;
                        if (!(world.TurretHp.TryGetValue(i, out int hp) && hp <= 0)) up++;
                    }
                    return $"  \u2212{floor}   fixed units    {up,2} of {all,2} answering\n";
                }
                string Walk(string floor, int from, int to)
                {
                    int up = 0;
                    for (int i = from; i <= to; i++)
                        if (!(world.TurretHp.TryGetValue(Walker.IdBase + i, out int hp) && hp <= 0)) up++;
                    return $"  \u2212{floor}   mobile units   {up,2} of {to - from + 1,2} answering\n";
                }
                return "DEFENCE STATUS\n\n" + Line("16", 8) + Line("17", 9) + Line("18", 10) + Walk("19", 0, 3) + Line("20", Twenty.Level) + Walk("20", 4, 7) +
                       "\nMobile units go to what they hear. They do not open doors:\nnobody ever gave them hands.";
            }
            case Pumps:
            {
                string Level(float w) => w <= 0 ? "EMPTY" : w >= 1 ? "FULL" : $"{Mathf.RoundToInt(w * 100)} %";
                return "PUMPS AND DRAINS\n\n" +
                       $"  cistern, \u221212      {Level(world.Water)}\n" +
                       $"  cistern, \u221219      {Level(world.Water2)}\n" +
                       $"  drain, \u221219        {(world.Drain2 ? "OPEN" : "SHUT")}   (hand wheel, plant room, \u221219. No remote.)\n" +
                       "  fill line, \u221219    none fitted\n\n" +
                       "There is a unit standing in the \u221219 cistern. It was put there before the water was.";
            }
            case LiftLog:
                return "LIFT\n\n" +
                       $"  supply          {(Wiring.Powered ? "IN SERVICE" : "NO POWER")}\n" +
                       $"  car             at \u2212{Lift.Floors[Lift.Cab]}\n" +
                       "  stops           \u22129 to \u221218\n" +
                       "  below \u221218       stairs only. The shaft was never sunk further.\n\n" +
                       $"  journeys today  {Lift.Rides}";
        }
        return "";
    }
}

/// <summary>A desk in the computer room, to whoever walks up to it.</summary>
public class Station : IInteractable
{
    public int Number;
    public string Prompt => $"Use workstation {Number:00}";
    public void Interact(Player player) => Game.Main.OpenStation(Number);
}

/// <summary>The screen of one of those workstations, close to: the sign-in, and whatever is behind it.</summary>
public partial class StationView : Control
{
    /// <summary>The station somebody is sitting at (0: none).</summary>
    public static int Current;

    static readonly Color Pale = new(0.78f, 0.86f, 0.92f), Dim = new(0.38f, 0.48f, 0.56f), Blue = new(0.35f, 0.65f, 1.0f), Red = new(1.0f, 0.40f, 0.30f), Amber = new(1.0f, 0.72f, 0.25f);
    readonly Font _mono = Terminal.Mono;
    LineEdit _entry;
    string _said = "";
    Color _saidColour = Dim;
    float _refresh;

    public bool SigningIn => Visible && !Stations.SignedIn(Current);

    public override void _Ready()
    {
        _entry = new LineEdit { MaxLength = 24, PlaceholderText = "", ContextMenuEnabled = false, CaretBlink = true, Alignment = HorizontalAlignment.Left };
        _entry.AnchorLeft = 0.40f;
        _entry.AnchorRight = 0.66f;
        _entry.AnchorTop = 0.455f;
        _entry.AnchorBottom = 0.505f;
        _entry.OffsetLeft = _entry.OffsetTop = _entry.OffsetRight = _entry.OffsetBottom = 0;
        _entry.AddThemeFontOverride("font", _mono);
        _entry.AddThemeFontSizeOverride("font_size", 20);
        _entry.AddThemeColorOverride("font_color", Pale);
        _entry.AddThemeColorOverride("caret_color", Pale);
        var box = new StyleBoxFlat { BgColor = new Color(0.02f, 0.04f, 0.07f), BorderColor = Dim, BorderWidthBottom = 1, BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, ContentMarginLeft = 10 };
        _entry.AddThemeStyleboxOverride("normal", box);
        _entry.AddThemeStyleboxOverride("focus", box);
        _entry.TextSubmitted += Try;
        AddChild(_entry);
    }

    public void Open(int n)
    {
        Current = n;
        _said = "";
        _entry.Text = "";
        Visible = true;
        Refresh();
    }

    public void Close()
    {
        Visible = false;
        _entry.ReleaseFocus();
        Current = 0;
    }

    void Refresh()
    {
        bool login = !Stations.SignedIn(Current);
        _entry.Visible = login;
        if (login) _entry.GrabFocus();
        else _entry.ReleaseFocus();
    }

    /// <summary>Enter, with something typed.</summary>
    void Try(string typed)
    {
        string want = Stations.Password(Current);
        _entry.Text = "";
        if (want == null || !string.Equals(typed.Trim(), want, StringComparison.OrdinalIgnoreCase))
        {
            _said = typed.Trim().Length == 0 ? "" : "NOT RECOGNISED";
            _saidColour = Red;
            if (typed.Trim().Length > 0) Sfx.Flat("key_wrong", -8f);
            return;
        }
        Sfx.Flat("key_beep", -8f, 1.4f);
        Game.Main.SignIn(Current);
        _said = "";
        Refresh();
    }

    /// <summary>The keys of the station the carriages are sent from. True if the key was one of its own.</summary>
    public bool Key(Key key)
    {
        if (Current != Stations.Control) return false;
        if (key == Godot.Key.Key1 || key == Godot.Key.Kp1) Send(0);
        else if (key == Godot.Key.Key2 || key == Godot.Key.Kp2) Send(1);
        else return false;
        return true;
    }

    void Send(int i)
    {
        bool went = Game.Main.SendBeams(i, true);
        _said = went ? $"SENT: BARRIER \u2212{Sweep.Floors[i]}" : World.I.Stopped(i) ? $"BARRIER \u2212{Sweep.Floors[i]} IS STANDING AT THE FAR END OF ITS HALL. THE BACKEND IS HOLDING IT THERE." : $"BARRIER \u2212{Sweep.Floors[i]} IS ALREADY OUT. IT CANNOT BE SENT AGAIN UNTIL IT IS HOME.";
        _saidColour = went ? Amber : Red;
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        QueueRedraw();
        // a station that was signed in to from somewhere else while you sat at it
        if ((_refresh -= (float)delta) < 0)
        {
            _refresh = 0.5f;
            if (_entry.Visible == Stations.SignedIn(Current)) Refresh();
        }
    }

    public override void _Draw()
    {
        var world = World.I;
        if (world == null || Current <= 0) return;
        var size = Size;
        DrawRect(new Rect2(Vector2.Zero, size), new Color(0, 0, 0, 0.88f));
        // a flat monitor: thin black edge, and the glass
        var frame = new Rect2(size.X * 0.14f, size.Y * 0.07f, size.X * 0.72f, size.Y * 0.80f);
        DrawRect(frame, new Color(0.012f, 0.012f, 0.014f));
        var glass = frame.Grow(-size.Y * 0.014f);
        DrawRect(glass, new Color(0.016f, 0.030f, 0.052f));
        DrawRect(new Rect2(glass.Position, new Vector2(glass.Size.X, size.Y * 0.045f)), new Color(0.03f, 0.065f, 0.11f));
        float left = glass.Position.X + size.X * 0.022f, top = glass.Position.Y;
        int px = Mathf.Max(14, (int)(size.Y * 0.024f)), big = (int)(px * 1.5f);
        bool signed = Stations.SignedIn(Current);
        string title = $"WORKSTATION {Current:00}" + (signed && Stations.Name(Current).Length > 0 ? "   \u00b7   " + Stations.Name(Current) : "");
        DrawString(_mono, new Vector2(left, top + size.Y * 0.032f), title, HorizontalAlignment.Left, -1, px, Pale);
        DrawString(_mono, new Vector2(glass.Position.X, top + size.Y * 0.032f), "LEVEL \u221217  ", HorizontalAlignment.Right, glass.Size.X, px, Dim);

        string keys = "Esc   step back";
        if (!signed)
        {
            DrawString(_mono, new Vector2(glass.Position.X, size.Y * 0.40f), "SIGN IN", HorizontalAlignment.Center, glass.Size.X, big, Pale);
            DrawString(_mono, new Vector2(size.X * 0.27f, size.Y * 0.49f), "password", HorizontalAlignment.Left, -1, px, Dim);
            DrawString(_mono, new Vector2(glass.Position.X, size.Y * 0.57f), _said, HorizontalAlignment.Center, glass.Size.X, px, _saidColour);
            keys = "type the password, then Enter      \u00b7      Esc   step back";
        }
        else if (Current == Stations.Control)
        {
            DrawString(_mono, new Vector2(left, top + size.Y * 0.11f), "TRAVELLING BARRIERS", HorizontalAlignment.Left, -1, big, Pale);
            DrawString(_mono, new Vector2(left, top + size.Y * 0.155f), $"speed {world.LaserSpeed} cm/s   (set on the backend, not here)", HorizontalAlignment.Left, -1, px, Dim);
            for (int i = 0; i < Sweep.Count; i++)
            {
                float y = top + size.Y * (0.27f + 0.20f * i);
                float s = world.Sweeps[i], length = Sweep.Length(i);
                bool away = s >= 0, back = away && s > length;
                float gone = !away ? 0 : back ? 2 * length - s : s;
                DrawString(_mono, new Vector2(left, y), $"[{i + 1}]  BARRIER, LEVEL \u2212{Sweep.Floors[i]}", HorizontalAlignment.Left, -1, px, Pale);
                string state = !away ? "HOME, across the door" : world.Stopped(i) ? $"STOPPED at the far end   {gone:0} m from the door" : back ? $"COMING BACK   {gone:0} m from the door" : $"GOING OUT   {gone:0} m from the door";
                DrawString(_mono, new Vector2(left + size.X * 0.30f, y), state, HorizontalAlignment.Left, -1, px, away ? Amber : Blue);
                // the hall, end to end: the door is on the right
                var track = new Rect2(left, y + size.Y * 0.03f, glass.Size.X - size.X * 0.044f, size.Y * 0.03f);
                DrawRect(track, new Color(0.03f, 0.06f, 0.10f));
                DrawRect(track, Dim, false, 1f);
                float jx = track.End.X - track.Size.X * ((Sweep.HomeX(i) - Sweep.Halls[i].junction * Map.Cell) / length);
                DrawRect(new Rect2(jx - track.Size.Y * 0.5f, track.End.Y, track.Size.Y, track.Size.Y * 0.8f), new Color(0.03f, 0.06f, 0.10f));
                DrawRect(new Rect2(jx - track.Size.Y * 0.5f, track.End.Y, track.Size.Y, track.Size.Y * 0.8f), Dim, false, 1f);
                DrawRect(new Rect2(track.End.X, track.Position.Y - 3, 4, track.Size.Y + 6), Pale);
                float bx = track.End.X - track.Size.X * (gone / length);
                DrawRect(new Rect2(bx - 3, track.Position.Y - 5, 6, track.Size.Y + 10), new Color(1f, 0.16f, 0.10f));
                DrawString(_mono, new Vector2(track.Position.X, track.End.Y + px * 1.9f), "far end", HorizontalAlignment.Left, -1, (int)(px * 0.8f), Dim);
                DrawString(_mono, new Vector2(track.Position.X, track.End.Y + px * 1.9f), "door", HorizontalAlignment.Right, track.Size.X, (int)(px * 0.8f), Dim);
            }
            DrawString(_mono, new Vector2(left, top + size.Y * 0.70f), _said, HorizontalAlignment.Left, -1, px, _saidColour);
            DrawString(_mono, new Vector2(left, top + size.Y * 0.745f), world.LaserStops ? "A barrier that is sent goes to the far end of its hall and stops there. The backend says so." : "A barrier that is sent goes to the far end of its hall and comes back. It does not wait.", HorizontalAlignment.Left, -1, (int)(px * 0.85f), Dim);
            keys = "1   send the barrier on \u221218      \u00b7      2   send the barrier on \u221220      \u00b7      Esc   step back";
        }
        else if (Current == Stations.Backend)
        {
            DrawString(_mono, new Vector2(left, top + size.Y * 0.11f), LaserScript.FileName + " is open in the editor.", HorizontalAlignment.Left, -1, px, Pale);
        }
        else
        {
            DrawMultilineString(_mono, new Vector2(left, top + size.Y * 0.11f), Stations.Page(Current), HorizontalAlignment.Left, glass.Size.X - size.X * 0.044f, px, -1, Pale);
        }
        DrawString(Hud.Serif, new Vector2(0, size.Y * 0.955f), keys, HorizontalAlignment.Center, size.X, 16, new Color(0.55f, 0.57f, 0.52f));
    }
}
