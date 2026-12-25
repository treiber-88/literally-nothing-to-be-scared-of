using System;
using System.Collections.Generic;
using Godot;

namespace Nothing;

/// <summary>Levels -21 to -23: where their tripods stand and what there is to hide behind.</summary>
public static class Under
{
    public const int First = 14, Second = 15, Third = 16;
    public static readonly Vector3I[] Tripods = { new(15, 8, First), new(15, 6, Second), new(26, 8, Third) };
    public static readonly Vector3I[] Columns = { new(12, 7, First), new(13, 9, First), new(11, 6, Second), new(12, 7, Second), new(22, 7, Third), new(23, 9, Third),
        // and four in the room the assistant is kept in
        new(9, 15, Third), new(12, 16, Third), new(8, 19, Third), new(11, 19, Third) };

    /// <summary>Which of the three tripods has this place in its room (or in one of that room's doorways), or -1.</summary>
    public static int RoomOf(Vector3 pos)
    {
        int l = Map.LevelOf(pos.Y);
        var c = Map.CellOf(pos);
        if (l == First && c.X >= 8 && c.X <= 16 && c.Y >= 4 && c.Y <= 11) return 0;
        if (l == Second && c.X >= 6 && c.X <= 16 && c.Y >= 4 && c.Y <= 9) return 1;
        if (l == Third && c.X >= 18 && c.X <= 27 && c.Y >= 4 && c.Y <= 11) return 2;
        return -1;
    }
}

/// <summary>
/// CRUC, on -21: Contemplative Recognisable Usable Code. One supply comes into the box on the wall of the control
/// room, and a file on the machine beside it says where every ampere of it goes. Whatever is fed enough holds:
/// the lock on the stair door, the beams across the way to the armoury, the locks on two stores. To let the
/// stair door go, its current has to be sent somewhere else, and there is only so much anything else will carry.
/// </summary>
public static class Cruc
{
    public const int Level = Under.First, Supply = 60, Hold = 10;
    public const string FileName = "cruc.cs";
    public const int Stair = 0, Beams = 1, StoreA = 2, StoreB = 3, Lines = 4;
    public static readonly string[] Names = { "STAIR DOOR", "LASERS", "STORE A", "STORE B" };
    public static readonly string[] Methods = { "ToStairDoor", "ToLasers", "ToStoreA", "ToStoreB" };
    public static readonly int[] Rated = { 25, 30, 15, 15 }, Found = { 20, 20, 10, 10 };
    public static readonly Vector3I StairDoor = new(9, 17, Level), DoorA = new(10, 21, Level), DoorB = new(15, 21, Level);
    public static readonly Vector3I BeamCell = new(24, 14, Level), DeskCell = new(24, 5, Level);

    public const string Original =
@"// cruc.cs
// CRUC: Contemplative Recognisable Usable Code.
// Plant control, level -21.
//
// The box on the wall beside this machine takes in 60
// amperes and sends every one of them somewhere. This
// file says where.
//
// A lock or a beam HOLDS while it is fed 10 or more.
// Feed it less and it lets go.
//
// The box will not close on a file that loses current
// or invents it: what goes out must be what comes in.
// And no line will carry more than it is rated for.
//
//    line           rated
//    stair door       25
//    lasers           30
//    store A          15
//    store B          15

class Cruc
{
    const int Least = 10;     // the stair door is never to be let go

    int stairDoor = 20;
    int lasers = 20;
    int storeA = 10;
    int storeB = 10;

    int ToStairDoor()
    {
        if (stairDoor < Least)
        {
            return Least;
        }
        return stairDoor;
    }

    int ToLasers()
    {
        return lasers;
    }

    int ToStoreA()
    {
        return storeA;
    }

    int ToStoreB()
    {
        return storeB;
    }
}
";

    /// <summary>Ran: the file made sense and the box will close on it. Feeds: what each line is given.</summary>
    public readonly record struct Verdict(bool Ran, int[] Feeds, int Line, string Message);

    public static Verdict Ask(string source)
    {
        var feeds = new int[Lines];
        int sum = 0;
        for (int i = 0; i < Lines; i++)
        {
            var a = DoorScript.AskFor(source, Methods[i], "int");
            if (!a.Ran) return new Verdict(false, null, a.Line, a.Message);
            feeds[i] = (int)a.Value;
            sum += feeds[i];
        }
        for (int i = 0; i < Lines; i++)
        {
            if (feeds[i] < 0) return new Verdict(false, null, 0, $"{Methods[i]}() answers {feeds[i]}. A line cannot carry less than nothing. The box stays as it was.");
            if (feeds[i] > Rated[i]) return new Verdict(false, null, 0, $"{Methods[i]}() answers {feeds[i]}, and that line is rated for {Rated[i]}. The box will not close on it, and stays as it was.");
        }
        if (sum != Supply) return new Verdict(false, null, 0, $"{sum} amperes go out. {Supply} come in. The box will not close on a file that {(sum < Supply ? "loses" : "invents")} {Math.Abs(Supply - sum)}, and stays as it was.");
        return new Verdict(true, feeds, 0, "");
    }
}

/// <summary>
/// The three doors on -22 that are for employees only, and the laptop that tells each of them whether to check.
/// A door that is told not to check swings open for anyone, and for anything, and stays open.
/// And a fourth, on -23, with a skull on it: the same door, told one thing more.
/// </summary>
public static class Staff
{
    /// <summary>Wing: the three on -22, which are put back as they were found when whoever opened them dies. Skull: the fourth.</summary>
    public const int Level = Under.Second, Count = 4, Wing = 3, Skull = 3;
    /// <summary>Added to a door's number in World.LaptopAt when the laptop is on the ledge on the far side of it.</summary>
    public const int FarLedge = 8;
    public const float Minute = 60f;
    /// <summary>How long the twelve are out, with the horns still going, before they are called back for good.</summary>
    public const float Stay = 60f;
    public static readonly Vector3I[] Doors = { new(29, 10, Level), new(29, 14, Level), new(29, 18, Level), new(15, 17, Under.Third) };
    /// <summary>Where the laptop goes to talk to the fourth: a ledge in the hall beside it.</summary>
    public static readonly Vector3I SkullLedge = new(16, 16, Under.Third);
    /// <summary>Where the twelve come from, and where they stand if the first door is shut when they get to it.</summary>
    public static readonly Vector2I[] From =
    {
        new(13, 17), new(14, 17), new(15, 17), new(16, 17), new(17, 17), new(18, 17), new(18, 14), new(18, 15), new(18, 16), new(18, 18), new(18, 19), new(18, 20),
    };
    public static readonly Vector2I[] Outside =
    {
        new(29, 9), new(29, 8), new(29, 7), new(29, 6), new(29, 5), new(29, 4), new(28, 4), new(27, 4), new(26, 4), new(25, 4), new(24, 4), new(23, 4),
    };

    public static string FileName(int door) => $"EmployeesOnly_{door + 1}.cs";

    const string SkullFile =
@"// EmployeesOnly_4.cs
// Door 4.                  EMPLOYEES ONLY
//
// The assistant is kept behind this door. It was
// built to fetch and carry for the laboratory, and
// it was given a gun on the day the halls stopped
// being safe to fetch and carry in.
//
// It is not an employee. It does not know that.
// So this door has been told one thing more than
// the other three were, and it opens for nobody.

class Door
{
    bool MustBeEmployee=true;
    bool AssistantInside=true;

    bool OpensForAnyone()
    {
        if (AssistantInside)
        {
            return false;       // not for anyone. Not for employees.
        }
        return MustBeEmployee == false;
    }
}
";

    public static string Original(int door) => door == Skull ? SkullFile :
$@"// {FileName(door)}
// Door {door + 1} of 3.     EMPLOYEES ONLY (NO EXCEPTIONS)
//
// The door reads this file. While it must check, it
// stays shut to everybody, because nobody left down
// here is an employee.
//
// Tell it that it need not check and it swings open
// for anyone. And for anything. Push it shut by hand
// and it opens again for the next thing to walk up.
//
// MustBeEmployee=true=safe

class Door
{{
    bool MustBeEmployee=true;

    bool OpensForAnyone()
    {{
        return MustBeEmployee == false;
    }}
}}
";

    public readonly record struct Verdict(bool Ran, bool Open, int Line, string Message);

    public static Verdict Ask(string source)
    {
        var a = DoorScript.AskFor(source, "OpensForAnyone", "bool");
        return a.Ran ? new Verdict(true, (bool)a.Value, 0, "") : new Verdict(false, false, a.Line, a.Message);
    }
}

/// <summary>The doors that something other than a hand opens: three on -21 held by current, three on -22 that ask a file.</summary>
public static class Gates
{
    public static readonly Vector3I[] Cells = { Cruc.StairDoor, Cruc.DoorA, Cruc.DoorB, Staff.Doors[0], Staff.Doors[1], Staff.Doors[2], Staff.Doors[3], Robot.ExitDoor };
    /// <summary>Exit: the way out of the assistant's room on -23, which is held for as long as the assistant is working.</summary>
    public const int FirstStaff = 3, Exit = 7;
    static readonly int[] Line = { Cruc.Stair, Cruc.StoreA, Cruc.StoreB };

    public static int IndexOf(Vector3I key) => Array.IndexOf(Cells, key);
    public static int LineOf(int gate) => Line[gate];
}

/// <summary>One of those doors. Nobody opens it by pushing.</summary>
public partial class PowerDoor : Node3D, IInteractable
{
    public int Index;
    public uint Layer = 32768;
    Node3D _pivot;
    float _angle;
    bool _wasOpen;
    readonly List<(MeshInstance3D lamp, OmniLight3D light)> _lamps = new();
    StandardMaterial3D _red, _dark;

    bool StaffDoor => Index >= Gates.FirstStaff && Index < Gates.Exit;
    bool Skull => Index == Gates.FirstStaff + Staff.Skull;
    bool Open => World.I.GateOpen(Index);
    /// <summary>Is the lock holding it? (A door on -22 that is not checking can be shut, but it is not locked.)</summary>
    bool Held => StaffDoor ? !World.I.Unchecked(Index - Gates.FirstStaff) : !Open;
    bool _wasHeld;

    public string Prompt => World.I == null ? "" : Held ? "Try the door" : !StaffDoor ? "" : Open ? "Shut the door" : "Open the door";

    public override void _Ready()
    {
        _pivot = new Node3D { Position = new Vector3(-0.5f, 0, 0) };
        AddChild(_pivot);
        var leaf = Kit.Make("door");
        leaf.Layers = Layer;
        _pivot.AddChild(leaf);
        _red = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.03f, 0.02f), EmissionEnabled = true, Emission = new Color(1, 0.08f, 0.04f), EmissionEnergyMultiplier = 3f };
        _dark = new StandardMaterial3D { AlbedoColor = new Color(0.06f, 0.02f, 0.02f), Roughness = 0.3f };
        string words = Skull ? "" : StaffDoor ? "EMPLOYEES  ONLY\n(NO  EXCEPTIONS)" : Index == Gates.Exit ? "STAIR\n\nTO  \u221224" : Index == 0 ? "STAIR\n\nHELD  BY  CURRENT" : Index == 1 ? "STORE  A" : "STORE  B";
        // the fourth has no words on it that the others have not: it has a face
        var face = !Skull ? null : new StandardMaterial3D { AlbedoTexture = GD.Load<Texture2D>("res://assets/ui/door_skull.png"), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.9f };
        foreach (float side in new[] { -1f, 1f })
        {
            _pivot.AddChild(new Label3D
            {
                Text = words, FontSize = 56, PixelSize = StaffDoor ? 0.0019f : 0.0015f, LineSpacing = -6, Modulate = StaffDoor ? new Color(1.0f, 0.82f, 0.18f) : new Color(0.80f, 0.76f, 0.60f),
                OutlineSize = 0, Layers = Layer, Font = Hud.Serif, Position = new Vector3(0.5f, 1.55f, side * 0.046f), Rotation = new Vector3(0, side > 0 ? 0 : Mathf.Pi, 0),
            });
            if (Skull)
                _pivot.AddChild(new MeshInstance3D
                {
                    Mesh = new QuadMesh { Size = new Vector2(0.78f, 1.56f) }, MaterialOverride = face, Layers = Layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    Position = new Vector3(0.5f, 1.20f, side * 0.043f), Rotation = new Vector3(0, side > 0 ? 0 : Mathf.Pi, 0),
                });
            // the lock: a steel block where a handle would be, and a lamp on it that is lit while it holds
            _pivot.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.14f, 0.22f, 0.05f), Material = new StandardMaterial3D { AlbedoColor = new Color(0.07f, 0.07f, 0.075f), Metallic = 0.8f, Roughness = 0.4f } },
                Layers = Layer, Position = new Vector3(0.90f, 1.08f, side * 0.06f),
            });
            var lamp = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.016f, Height = 0.032f, RadialSegments = 10, Rings = 5 }, Layers = Layer, Position = new Vector3(0.90f, 1.15f, side * 0.088f) };
            _pivot.AddChild(lamp);
            var light = new OmniLight3D { Position = new Vector3(0.90f, 1.15f, side * 0.16f), LightColor = new Color(1, 0.10f, 0.05f), LightEnergy = 0.12f, OmniRange = 1.4f, LightCullMask = Layer | World.HandLayer };
            _pivot.AddChild(light);
            _lamps.Add((lamp, light));
        }
        var body = new InteractBody { Target = this, CollisionLayer = 3 };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.0f, 2.1f, 0.09f) }, Position = new Vector3(0.5f, 1.05f, 0) });
        _pivot.AddChild(body);
        _wasOpen = Open;
        _wasHeld = Held;
        _angle = _wasOpen ? 1.7f : 0;
        _pivot.Rotation = new Vector3(0, _angle, 0);
        Show(_wasHeld);
    }

    void Show(bool held)
    {
        foreach (var (lamp, light) in _lamps)
        {
            lamp.MaterialOverride = held ? _red : _dark;
            light.Visible = held;
        }
    }

    public override void _Process(double delta)
    {
        if (World.I == null) return;
        bool open = Open;
        if (open != _wasOpen)
        {
            _wasOpen = open;
            Sfx.At(GlobalPosition + Vector3.Up * 1.2f, open ? "key_open" : "latch", open ? 2f : 4f, open ? 1f : 0.7f, 12f);
        }
        if (Held != _wasHeld) Show(_wasHeld = !_wasHeld);
        float to = open ? 1.7f : 0;
        if (_angle == to) return;
        _angle = Mathf.MoveToward(_angle, to, (float)delta * (open ? 1.1f : 2.6f));
        _pivot.Rotation = new Vector3(0, _angle, 0);
        if (_angle == 0) Sfx.At(GlobalPosition + Vector3.Up * 1.2f, Sfx.Pick("slam_near", 3), 0f, 1.05f, 12f, 9000f);
    }

    public void Interact(Player player)
    {
        if (!Held)
        {
            // not locked: it can be pushed shut, and pulled open again. It will not stay shut for anything that walks up to it.
            if (StaffDoor) Game.Main.PushStaff(Index - Gates.FirstStaff, Open);
            return;
        }
        Sfx.At(GlobalPosition + Vector3.Up * 1.1f, "latch", -6f, 0.8f);
        Game.Hud.Flash(Skull ? "It does not move. EMPLOYEES ONLY. Something behind it is humming." : StaffDoor ? "It does not move. EMPLOYEES ONLY (NO EXCEPTIONS)."
            : Index == Gates.Exit ? "It does not move. The lock is held by something in this room, and it is still working." : "It does not move. The lock hums: something is feeding it.");
    }
}

/// <summary>Five beams across the way to the armoury of -21, for as long as CRUC feeds them.</summary>
public partial class BarLasers : Node3D
{
    public uint Layer = 32768;
    readonly List<Node3D> _lit = new();
    CollisionShape3D _wall;
    AudioStreamPlayer3D _hum;
    bool _on = true;
    float _burn;

    public override void _Ready()
    {
        foreach (float side in new[] { -1f, 1f })
        {
            var post = Kit.Make("laser_post");
            post.Layers = Layer;
            post.Position = new Vector3(0, 0, side * 1.33f);
            post.Rotation = new Vector3(0, side < 0 ? Mathf.Pi : 0, 0);
            AddChild(post);
        }
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1, 0.10f, 0.06f),
            EmissionEnabled = true, Emission = new Color(1, 0.08f, 0.04f), EmissionEnergyMultiplier = 6f, DisableFog = true,
        };
        var beam = new CylinderMesh { TopRadius = 0.006f, BottomRadius = 0.006f, Height = 2.50f, RadialSegments = 6, Rings = 1, Material = mat };
        foreach (float h in Power.LaserHeights)
        {
            var b = new MeshInstance3D { Mesh = beam, Position = new Vector3(0, h, 0), Rotation = new Vector3(Mathf.Pi / 2, 0, 0), Layers = Layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(b);
            _lit.Add(b);
        }
        var glow = new OmniLight3D { Position = new Vector3(0, 1.2f, 0), LightColor = new Color(1, 0.08f, 0.04f), LightEnergy = 1.2f, OmniRange = 6f, LightCullMask = Layer | World.HandLayer, LightVolumetricFogEnergy = 2.5f };
        AddChild(glow);
        _lit.Add(glow);
        var body = new StaticBody3D { CollisionLayer = 16, CollisionMask = 0 };
        _wall = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.14f, 2.6f, 2.76f) }, Position = new Vector3(0, 1.3f, 0) };
        body.AddChild(_wall);
        AddChild(body);
        _hum = new AudioStreamPlayer3D { Stream = Sfx.Loop("laser_loop"), Bus = "World", VolumeDb = -8f, UnitSize = 5f, MaxDistance = 30f, Position = new Vector3(0, 1.2f, 0), Autoplay = true };
        AddChild(_hum);
        Set(World.I.Feeds[Cruc.Beams] >= Cruc.Hold, false);
    }

    void Set(bool on, bool loudly)
    {
        _on = on;
        foreach (var n in _lit) n.Visible = on;
        _wall.Disabled = !on;
        _hum.StreamPaused = !on;
        if (loudly) Sfx.At(GlobalPosition + Vector3.Up * 1.2f, on ? "zap_1" : "powerdown", 0f, 1f, 10f);
    }

    public override void _PhysicsProcess(double delta)
    {
        var world = World.I;
        var player = Player.I;
        if (world == null || player == null) return;
        bool on = world.Feeds[Cruc.Beams] >= Cruc.Hold;
        if (on != _on) Set(on, true);
        _burn -= (float)delta;
        if (!on || _burn > 0 || Game.State == GameState.Menu) return;
        var p = ToLocal(player.GlobalPosition);
        if (Mathf.Abs(p.X) < 0.62f && Mathf.Abs(p.Z) < 1.5f && p.Y > -0.5f && p.Y < 2.6f)
        {
            _burn = 0.4f;
            Sfx.At(GlobalPosition + Vector3.Up * 1.2f, Sfx.Pick("zap", 2), 0f, (float)GD.RandRange(0.92, 1.08), 8f);
            Game.Main.Hurt(15, GlobalPosition);
        }
    }
}

/// <summary>The machine CRUC runs on, and the box on the wall beside it with a lamp for every line.</summary>
public partial class CrucDesk : Node3D, IInteractable
{
    public uint Layer = 32768;
    readonly MeshInstance3D[] _lamps = new MeshInstance3D[Cruc.Lines];
    StandardMaterial3D _green, _dark;
    int _shown = -1;

    public string Prompt => "Use the computer";

    public override void _Ready()
    {
        var desk = Kit.Make("pc_desk");
        desk.Layers = Layer;
        AddChild(desk);
        var solid = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.6f, 0.76f, 0.75f) }, Position = new Vector3(0, 0.38f, 0.375f) });
        solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.80f, 1.25f, 0.26f) }, Position = new Vector3(1.75f, 1.45f, 0.13f) });
        AddChild(solid);
        var use = new InteractBody { CollisionLayer = 2, CollisionMask = 0, Target = this };
        use.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.25f, 0.44f, 0.14f) }, Position = new Vector3(0, 1.10f, 0.26f) });
        AddChild(use);
        foreach (float side in new[] { -1f, 1f })
            AddChild(new Label3D
            {
                Text = side < 0 ? "C R U C\n\ncontemplative\nrecognisable\nusable\ncode" : "> cruc.cs\n> box closed\n> 60 A in\n> 60 A out\n> _", Font = Terminal.Mono, FontSize = 40, PixelSize = 0.00075f, OutlineSize = 0, Shaded = false,
                Modulate = new Color(0.45f, 0.95f, 0.60f), Layers = Layer, HorizontalAlignment = HorizontalAlignment.Left,
                Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(-12 * side)), new Vector3(0.31f * side, 1.085f, 0.26f)).TranslatedLocal(new Vector3(0, 0, 0.017f)),
            });
        AddChild(new OmniLight3D { Position = new Vector3(0, 1.25f, 0.8f), LightColor = new Color(0.45f, 0.95f, 0.6f), LightEnergy = 0.45f, OmniRange = 3.4f, OmniAttenuation = 1.4f, LightCullMask = Layer | World.HandLayer });

        // the box: one fat conduit in at the top, four out, and the cable down to the machine
        var box = Kit.Make("cruc_box");
        box.Layers = Layer;
        box.Position = new Vector3(1.75f, 0, 0);
        AddChild(box);
        AddChild(new Label3D
        {
            Text = "60 A  SUPPLY\nDO  NOT  OPEN\nSEE  CRUC", FontSize = 40, PixelSize = 0.0011f, LineSpacing = -4, Modulate = new Color(0.66f, 0.56f, 0.16f), OutlineSize = 0, Layers = Layer, Font = Hud.Serif,
            Position = new Vector3(1.75f, 1.80f, 0.262f),
        });
        _green = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.4f, 0.1f), EmissionEnabled = true, Emission = new Color(0.2f, 1f, 0.35f), EmissionEnergyMultiplier = 3f };
        _dark = new StandardMaterial3D { AlbedoColor = new Color(0.03f, 0.06f, 0.03f), Roughness = 0.3f };
        for (int i = 0; i < Cruc.Lines; i++)
        {
            float x = 1.75f - 0.255f + i * 0.17f;
            _lamps[i] = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.018f, Height = 0.036f, RadialSegments = 10, Rings = 5 }, Layers = Layer, Position = new Vector3(x, 1.30f, 0.262f) };
            AddChild(_lamps[i]);
            AddChild(new Label3D
            {
                Text = Cruc.Names[i].Replace(" ", "\n"), FontSize = 28, PixelSize = 0.0009f, LineSpacing = -4, Modulate = new Color(0.62f, 0.58f, 0.46f), OutlineSize = 0, Layers = Layer, Font = Hud.Serif,
                Position = new Vector3(x, 1.21f, 0.262f),
            });
        }
        Power.Wire(this, Power.Count, new Vector3(1.45f, 1.0f, 0.10f), new Vector3(0.6f, 0.70f, 0.08f), Layer, 0.012f);
    }

    public override void _Process(double delta)
    {
        var world = World.I;
        if (world == null) return;
        int mask = 0;
        for (int i = 0; i < Cruc.Lines; i++)
            if (world.Feeds[i] >= Cruc.Hold) mask |= 1 << i;
        if (mask == _shown) return;
        _shown = mask;
        for (int i = 0; i < Cruc.Lines; i++) _lamps[i].MaterialOverride = (mask & (1 << i)) != 0 ? _green : _dark;
    }

    public void Interact(Player player) => Game.Main.OpenCruc();
}

/// <summary>The shelf beside each of the three doors on -22, where the laptop goes to talk to that door.</summary>
public partial class Ledge : Node3D, IInteractable
{
    public int Index;
    /// <summary>There is one each side of a door on -22, and both talk to that door. This is the one past it.</summary>
    public bool FarSide;
    /// <summary>What World.LaptopAt says while the laptop is on this one.</summary>
    public int Slot => Index + (FarSide ? Staff.FarLedge : 0);
    public uint Layer = 65536;
    MeshInstance3D _laptop;
    OmniLight3D _glow;

    bool Here => World.I != null && World.I.LaptopAt == Slot;
    static bool Carried => Game.Counts.ContainsKey("laptop");

    public string Prompt => Here ? "Use the computer" : Carried ? "Put the computer on the ledge" : "";

    public override void _Ready()
    {
        var steel = new StandardMaterial3D { AlbedoColor = new Color(0.10f, 0.10f, 0.105f), Metallic = 0.7f, Roughness = 0.5f };
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.62f, 0.035f, 0.40f), Material = steel }, Layers = Layer, Position = new Vector3(0, 1.02f, 0.20f) });
        foreach (float side in new[] { -1f, 1f })
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.03f, 0.26f, 0.03f), Material = steel }, Layers = Layer, Position = new Vector3(side * 0.26f, 0.90f, 0.12f), Rotation = new Vector3(-0.75f, 0, 0) });
        // the socket in the wall, and the lead that goes into the door frame
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.09f, 0.09f, 0.03f), Material = steel }, Layers = Layer, Position = new Vector3(0.20f, 1.14f, 0.015f) });
        AddChild(new Label3D
        {
            Text = "PUT  THE  COMPUTER  HERE\n\u2193", FontSize = 52, PixelSize = 0.0016f, LineSpacing = -2, Modulate = new Color(0.72f, 0.60f, 0.14f), OutlineSize = 0, Layers = Layer, Font = Hud.Serif,
            Position = new Vector3(0, 1.62f, 0.006f),
        });
        _laptop = Kit.Make("laptop");
        _laptop.Layers = Layer;
        _laptop.Position = new Vector3(0, 1.038f, 0.20f);
        AddChild(_laptop);
        _glow = new OmniLight3D { Position = new Vector3(0, 1.25f, 0.42f), LightColor = new Color(0.55f, 0.75f, 1f), LightEnergy = 0.35f, OmniRange = 2.6f, OmniAttenuation = 1.4f, LightCullMask = Layer | World.HandLayer };
        AddChild(_glow);
        var body = new InteractBody { CollisionLayer = 2, CollisionMask = 0, Target = this };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.66f, 0.40f, 0.44f) }, Position = new Vector3(0, 1.16f, 0.22f) });
        AddChild(body);
        _laptop.Visible = _glow.Visible = Here;
    }

    public override void _Process(double delta)
    {
        bool here = Here;
        if (_laptop.Visible != here) _laptop.Visible = _glow.Visible = here;
    }

    public void Interact(Player player)
    {
        if (Here) Game.Main.OpenLaptop();
        else if (Carried) Game.Main.PlaceLaptop(Slot);
    }
}

public partial class World
{
    /// <summary>CRUC's file on -21, and what it gives each line as it stands.</summary>
    public string CrucCode = Cruc.Original;
    public readonly int[] Feeds = (int[])Cruc.Found.Clone();
    /// <summary>-22: which of the three doors have been told not to check (a bit each), and each door's file (null: as found).</summary>
    public int Emp;
    /// <summary>And which of those somebody has pushed shut by hand. They are not locked: they open again for whatever walks up.</summary>
    public int Pushed;
    public readonly string[] EmpCode = new string[Staff.Count];
    /// <summary>Which ledge the laptop is on (-1: somebody has it, or it is lying about), and which door it last talked to.</summary>
    public int LaptopAt, Linked;
    /// <summary>
    /// -1: nothing is coming. Above nought: the horns are sounding, and this is how many seconds they have left. For the first
    /// minute of it nothing else happens; for the rest (Staff.Stay) the twelve are out. -2: it is over, and they do not come again.
    /// </summary>
    public float Wave = -1;
    public const float WaveOver = -2f;
    float _leaving = -1;
    readonly List<Walker> _wave = new();
    AudioStreamPlayer _alarm;

    public bool GateOpen(int gate) => gate == Gates.Exit ? RobotDead : gate < Gates.FirstStaff ? Feeds[Gates.LineOf(gate)] < Cruc.Hold : (Emp & ~Pushed & (1 << (gate - Gates.FirstStaff))) != 0;

    /// <summary>The assistant on -23 has been shot to pieces, and what it was holding shut has let go.</summary>
    public bool RobotDead => TurretHp.TryGetValue(Robot.Id, out int hp) && hp <= 0;

    /// <summary>Has this door on -22 been told not to check? Open or pushed shut, it is not locked.</summary>
    public bool Unchecked(int door) => (Emp & (1 << door)) != 0;

    /// <summary>Would the door in this doorway open for a walker that came up to it?</summary>
    public bool OpensForAnything(Vector3I key) => (Array.IndexOf(Staff.Doors, key) is int d and >= 0 && Unchecked(d)) || (Last.IndexOf(key) is int last and >= 0 && LastWorks(last));

    /// <summary>A hand on one of those doors: pushed shut, or pulled open again. Only a door that is not checking moves.</summary>
    public void PushStaff(int door, bool shut)
    {
        if (!Unchecked(door)) return;
        Pushed = shut ? Pushed | (1 << door) : Pushed & ~(1 << door);
        Note($"door {door + 1} {(shut ? "pushed shut by hand (not locked)" : "opened again")}");
    }

    /// <summary>A line in the game's log about the doors of -22, so that what happened to them can be read afterwards.</summary>
    void Note(string what) => GD.Print($"[-22 {Time.GetTimeStringFromSystem()}] {what}   (unlocked={Convert.ToString(Emp & 7, 2).PadLeft(3, '0')} pushed={Convert.ToString(Pushed & 7, 2).PadLeft(3, '0')} horns={Wave:0} laptop talks to door {Linked + 1})");

    /// <summary>A door that is not checking swings open for anything on legs that comes up to it.</summary>
    void OpenForWalkers()
    {
        // once the horns have stopped nothing that walks opens one of these again: a door pushed shut stays shut
        if (Pushed == 0 || Wave < -1.5f) return;
        for (int d = 0; d < Staff.Count; d++)
        {
            if ((Pushed & (1 << d)) == 0) continue;
            var at = Map.Center(Staff.Doors[d].X, Staff.Doors[d].Y, Staff.Doors[d].Z);
            foreach (var w in Walker.All)
                if (w.Alive && !w.Leaving && Mathf.Abs(w.GlobalPosition.Y - at.Y) < 2.5f && new Vector2(w.GlobalPosition.X - at.X, w.GlobalPosition.Z - at.Z).Length() < 3.4f)
                {
                    Note($"a walker (#{w.Index}{(w.Hunter ? ", one of the twelve" : ", one that patrols here")}) has come up to door {d + 1}, which was only pushed shut");
                    Game.Main.PushStaff(d, false);
                    break;
                }
        }
    }

    /// <summary>False: the box would not close on that file, and nothing has changed.</summary>
    public bool SetCruc(string code)
    {
        var v = Cruc.Ask(code ?? Cruc.Original);
        if (!v.Ran) return false;
        CrucCode = code ?? Cruc.Original;
        v.Feeds.CopyTo(Feeds, 0);
        return true;
    }

    /// <summary>A door on -22 has been told whether to check. The first one opening is what sets the alarm off.</summary>
    public void SetStaff(int door, bool open, string code)
    {
        bool was = (Emp & (1 << door)) != 0;
        EmpCode[door] = code == Staff.Original(door) ? null : code;
        Emp = open ? Emp | (1 << door) : Emp & ~(1 << door);
        Pushed &= ~(1 << door);
        if (door == 0 && open && !was && Wave < 0 && Wave > -1.5f) Wave = Staff.Minute + Staff.Stay;
        Note($"door {door + 1} told by its file: {(open ? "DO NOT CHECK (it opens for anything)" : "check (locked)")}");
    }

    /// <summary>Whoever let them in is dead, or the game is starting again: the doors are as they were found and nothing is coming.</summary>
    public void ResetStaff()
    {
        foreach (var w in _wave)
            if (IsInstanceValid(w))
            {
                TurretHp.Remove(w.Id);
                w.QueueFree();
            }
        _wave.Clear();
        _leaving = -1;
        Note("reset: somebody died or the game began again; the three doors are locked as found");
        Wave = Wave < -1.5f ? WaveOver : -1;      // once they have been called back they stay away, whoever dies
        // (the fourth door, on -23, is nothing to do with them: it stays as it was left)
        Emp &= 1 << Staff.Skull;
        Pushed &= 1 << Staff.Skull;
        for (int i = 0; i < Staff.Wing; i++) EmpCode[i] = null;
    }

    /// <summary>Twelve of them. `arriving`: at the far end of the level, a minute after the door; otherwise already stood outside it.</summary>
    public void SpawnWave(bool arriving)
    {
        if (_wave.Count > 0) return;
        Note(arriving ? "the twelve set out from the far end" : "the twelve are put outside the first door (a loaded game)");
        for (int k = 0; k < Staff.From.Length; k++)
        {
            var w = new Walker { Index = Walker.Posts.Length + k, Hunter = true, Level = Staff.Level, Home = arriving ? Staff.From[k] : Staff.Outside[k], Far = Staff.Outside[k] };
            TurretHp.Remove(w.Id);
            AddChild(w);
            _wave.Add(w);
        }
    }

    void RunWave(float dt)
    {
        OpenForWalkers();
        bool sounding = Wave > 0 && Player.I != null && Map.LevelOf(Player.I.GlobalPosition.Y) == Staff.Level && Game.State != GameState.Menu;
        if (sounding && _alarm == null)
        {
            _alarm = new AudioStreamPlayer { Stream = Sfx.Loop("alarm_loop"), VolumeDb = -5f, Bus = "World" };
            AddChild(_alarm);
            _alarm.Play();
        }
        else if (!sounding && _alarm != null)
        {
            _alarm.QueueFree();
            _alarm = null;
        }
        if (_leaving >= 0)
        {
            // they are on their way back. Each is gone when it gets there; any that cannot get there is gone soon enough anyway
            _leaving += dt;
            bool any = false;
            foreach (var w in _wave)
            {
                if (!IsInstanceValid(w) || w.IsQueuedForDeletion() || !w.Alive) continue;
                if (w.Left || _leaving > 60f)
                {
                    TurretHp.Remove(w.Id);
                    w.QueueFree();
                }
                else any = true;
            }
            if (!any) _leaving = -1;
        }
        if (Wave == 0) Wave = WaveOver;                          // a game saved, before there was any calling back, with them at the door
        if (Wave <= 0) return;
        float was = Wave;
        Wave -= dt;
        if (Wave <= Staff.Stay && _wave.Count == 0) SpawnWave(was > Staff.Stay);   // (a saved game finds them already at the door)
        if (Wave > 0) return;
        Wave = WaveOver;
        Note("the horns stop; the twelve are called back");
        foreach (var w in _wave)
        {
            if (!IsInstanceValid(w) || !w.Alive) continue;
            w.Home = Staff.From[(w.Index - Walker.Posts.Length) % Staff.From.Length];
            w.Leaving = true;
            w.State = Walker.Mode.Hunt;
        }
        _leaving = 0;
        if (Player.I != null && Map.LevelOf(Player.I.GlobalPosition.Y) == Staff.Level) Game.Hud?.Flash("The horns stop. Whatever they called turns round and goes back.");
    }

    /// <summary>What -21 and -22 have that is not a wall: CRUC and its box, the beams, the ledges, and what is written up.</summary>
    void FurnishUnder(Node3D node, StaticBody3D body, Vector3I key, uint layer)
    {
        Label3D Paint(string text, int dir, float height, float pixel, Color colour)
        {
            // on the wall on that side of this cell (N E S W), facing in
            var n = new Vector3(-Map.Dirs[dir].X, 0, -Map.Dirs[dir].Y);
            var label = new Label3D
            {
                Text = text, FontSize = 64, PixelSize = pixel, LineSpacing = -4, Modulate = colour, OutlineSize = 0, Layers = layer, Font = Hud.Serif,
                Position = -n * (Half - 0.125f) + Vector3.Up * height, Rotation = new Vector3(0, Mathf.Atan2(n.X, n.Z), 0),
            };
            node.AddChild(label);
            return label;
        }
        var amber = new Color(0.66f, 0.56f, 0.16f);
        var chalk = new Color(0.78f, 0.76f, 0.70f);

        if (key == Cruc.DeskCell) node.AddChild(new CrucDesk { Layer = layer, Position = new Vector3(-0.6f, 0, -Half + 0.12f) });
        if (key == Cruc.BeamCell) node.AddChild(new BarLasers { Layer = layer, Rotation = new Vector3(0, Mathf.Pi / 2, 0) });
        if (key == new Vector3I(24, 13, Cruc.Level)) Paint("ARMOURY\nBEAMS  LIVE  WHILE  FED", 3, 1.75f, 0.0017f, amber);
        if (key == new Vector3I(8, 17, Cruc.Level)) Paint("STAIR  TO  \u221222\nLOCK  HELD  BY  CURRENT\nSEE  CRUC,  CONTROL  ROOM", 0, 1.75f, 0.0017f, amber);
        if (key == new Vector3I(25, 12, Cruc.Level)) Paint("CONTROL  ROOM\n\u2190", 0, 1.8f, 0.0018f, amber);

        // -23: the ledge beside the door with the skull on it, what somebody chalked opposite, and what the assistant stands in
        if (key == Staff.SkullLedge)
            node.AddChild(new Ledge { Index = Staff.Skull, Layer = layer, Position = new Vector3(-Half + 0.12f, 0, 0.55f), Rotation = new Vector3(0, Mathf.Pi / 2, 0) });
        if (key == Staff.Doors[Staff.Skull] + new Vector3I(1, 0, 0)) Paint("the assistant is in there\nit does not sleep.  it CHARGES\n\nit is not Petrov.  it never was\nLEAVE  THE  DOOR  ALONE", 1, 1.6f, 0.0019f, chalk);
        if (key == Robot.DockCell)
        {
            var dock = Kit.Make("robot_dock");
            dock.Layers = layer;
            dock.Position = new Vector3(-Half + 0.12f, 0, 0);
            dock.Rotation = new Vector3(0, Mathf.Pi / 2, 0);
            node.AddChild(dock);
            AddBox(body, new Vector3(0.10f, 2.2f, 0.96f), new Vector3(-Half + 0.17f, 1.1f, 0));
            AddBox(body, new Vector3(0.14f, 0.5f, 0.32f), new Vector3(-Half + 0.19f, 1.32f, -0.68f));
        }
        if (key == Robot.DockCell + new Vector3I(0, -2, 0)) Paint("ASSISTANT  3\nKEEP  CLEAR  WHILE  CHARGING", 3, 1.9f, 0.0018f, amber);
        if (key == Robot.ExitDoor + new Vector3I(0, -1, 0)) Paint("\u2193\nSTAIR  TO  \u221224", 3, 1.8f, 0.0017f, amber);

        if (key.Z != Staff.Level) return;
        for (int i = 0; i < Staff.Wing; i++)
        {
            var door = Staff.Doors[i];
            if (key == door + new Vector3I(0, -1, 0))
            {
                node.AddChild(new Ledge { Index = i, Layer = layer, Position = new Vector3(Half - 0.12f, 0, 0.35f), Rotation = new Vector3(0, -Mathf.Pi / 2, 0) });
                Paint("MustBeEmployee=true=safe", 3, 1.55f, 0.0021f, chalk).Font = Terminal.Mono;
            }
            // and again on the far side, where it is read by whoever has just come through
            if (key == door + new Vector3I(0, 1, 0)) node.AddChild(new Ledge { Index = i, FarSide = true, Layer = layer, Position = new Vector3(Half - 0.12f, 0, -0.35f), Rotation = new Vector3(0, -Mathf.Pi / 2, 0) });
            if (key == door + new Vector3I(0, 1, 0)) Paint("MustBeEmployee=true=safe\n\nSHUT  IT  BEHIND  YOU", 3, 1.6f, 0.0021f, chalk).Font = Terminal.Mono;
        }
        if (key == new Vector3I(22, 8, Staff.Level)) Paint("EMPLOYEES  ONLY  BEYOND  THIS  POINT", 3, 1.8f, 0.0017f, amber);
        // scrawled by somebody who lived through it once: on the way up to the first door, and again past it
        var hand = new SystemFont { FontNames = new[] { "Ink Free", "Segoe Script", "Lucida Handwriting", "Comic Sans MS", "serif" } };
        foreach (var at in new[] { Staff.Doors[0] + new Vector3I(0, -3, 0), Staff.Doors[0] + new Vector3I(0, 2, 0) })
            if (key == at)
            {
                var scrawl = Paint("they only come while\nthe horns are going.\n\nwhen the horns STOP\nthey all go back\n& they don't come again.\n\nwait it out", 1, 1.5f, 0.0019f, chalk);
                scrawl.Font = hand;
                scrawl.RotationDegrees += new Vector3(0, 0, -2.5f);
            }
    }
}
