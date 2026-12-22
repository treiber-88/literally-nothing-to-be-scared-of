using System;
using Godot;

namespace Nothing;

/// <summary>
/// The elevator. It stops at every level from -9 to -18, and until the box in the elevator room of -17 is
/// put right it does not stop anywhere, because it does not go.
///
/// There is one car, and it is on every level at once: each level has the same steel room behind the same
/// doors. When you choose a level the doors shut, the motor runs for as long as that many floors would take,
/// and you are in the car of the level you asked for. Nothing in the building lines up well enough for there
/// to be a real shaft, and from inside you cannot tell.
/// </summary>
public static class Lift
{
    /// <summary>The car on each level, and which way its doors face (N E S W).</summary>
    public static readonly (Vector3I cab, int dir)[] Stops =
    {
        (new(13, 22, 0), 3), (new(30, 12, 1), 3), (new(30, 14, 2), 3), (new(16, 13, 4), 3), (new(3, 20, 5), 1),
        (new(30, 12, 6), 3), (new(4, 2, 7), 1), (new(25, 2, 8), 3), (new(5, 15, 9), 2), (new(5, 15, 10), 2),
    };
    public static readonly string[] Floors = { "9", "10", "11", "12", "13", "14", "15", "16", "17", "18" };
    /// <summary>Where the car was left: the elevator room of -17.</summary>
    public const int Home = 8;

    public enum Phase { Idle, Coming, Closing, Moving }
    public static Phase State { get; private set; }
    /// <summary>The stop the car is at, the stop whose doors are wanted open (or -1), and where it is going.</summary>
    public static int Cab { get; private set; } = Home;
    public static int Open { get; set; } = -1;
    public static int Target { get; private set; } = -1;
    public static bool Busy => State != Phase.Idle;
    /// <summary>How many rides have ended (for the self-test).</summary>
    public static int Rides { get; private set; }
    static float _t, _total;

    public static int StopAt(Vector3I key)
    {
        for (int i = 0; i < Stops.Length; i++) if (Stops[i].cab == key) return i;
        return -1;
    }

    /// <summary>The cell in front of a car: a recess off the hall, with no door of its own.</summary>
    public static bool Doorway(Vector3I key)
    {
        foreach (var (cab, dir) in Stops)
            if (cab + new Vector3I(Map.Dirs[dir].X, Map.Dirs[dir].Y, 0) == key) return true;
        return false;
    }

    public static float Yaw(int stop) => Mathf.Atan2(Map.Dirs[Stops[stop].dir].X, Map.Dirs[Stops[stop].dir].Y);

    /// <summary>The car of a stop: its origin is the middle of its floor, and its doors are toward +Z.</summary>
    public static Transform3D Frame(int stop)
    {
        var c = Stops[stop].cab;
        return new Transform3D(new Basis(Vector3.Up, Yaw(stop)), Map.Center(c.X, c.Y, c.Z));
    }

    /// <summary>How far out from the middle of the car the gate across its recess stands.</summary>
    public const float GateZ = 4.38f;

    /// <summary>
    /// The gate across the way in to a car is held by the same supply as the car: no power, no way in. It never
    /// holds anybody who is already on the car's side of it, so losing the power cannot shut somebody in.
    /// </summary>
    public static bool Locked(int stop, Vector3 pos)
    {
        if (Wiring.Powered) return false;
        var p = Frame(stop).AffineInverse() * pos;
        bool within = Mathf.Abs(p.X) < 1.5f && p.Z < GateZ && p.Z > -1.5f && Mathf.Abs(p.Y) < 2.5f;
        return !within;
    }

    public static bool Inside(int stop, Vector3 pos)
    {
        var p = Frame(stop).AffineInverse() * pos;
        return Mathf.Abs(p.X) < 1.32f && p.Z > -1.32f && p.Z < 1.26f && p.Y > -0.5f && p.Y < 2.6f;
    }

    /// <summary>The number in the little window over the doors.</summary>
    public static string Shown
    {
        get
        {
            if (!Wiring.Powered) return "";
            if (State != Phase.Moving && State != Phase.Coming) return "\u2212" + Floors[Cab];
            float u = _total > 0 ? 1 - Mathf.Clamp(_t / _total, 0, 1) : 1;
            return "\u2212" + Floors[Mathf.RoundToInt(Mathf.Lerp(Cab, Target, u))];
        }
    }

    public static void Reset()
    {
        State = Phase.Idle;
        Cab = Home;
        Open = Target = -1;
        Rides = 0;
    }

    /// <summary>Somebody has died, or been taken somewhere else: whatever it was doing, it is not doing it now.</summary>
    public static void Abort()
    {
        State = Phase.Idle;
        Open = Target = -1;
    }

    /// <summary>The button beside the doors.</summary>
    public static void Call(int stop)
    {
        if (!Wiring.Powered)
        {
            Game.Hud?.Flash("You press it. Nothing lights. There is no power to it.");
            Sfx.Flat("key_beep", -22f, 0.5f);
            return;
        }
        Sfx.Flat("key_beep", -14f, 0.9f);
        if (Busy) return;
        if (Cab == stop)
        {
            if (Open != stop) Ding(stop);
            Open = stop;
            return;
        }
        Open = -1;
        Target = stop;
        State = Phase.Coming;
        _t = _total = Mathf.Min(1.2f + 0.45f * Mathf.Abs(stop - Cab), 5f);
    }

    /// <summary>One of the buttons inside.</summary>
    public static void Press(int stop)
    {
        if (!Wiring.Powered)
        {
            Game.Hud?.Flash("The buttons are dead.");
            return;
        }
        Sfx.Flat("key_beep", -14f, 0.9f);
        if (Busy) return;
        if (stop == Cab)
        {
            Open = Cab;
            return;
        }
        Open = -1;
        Target = stop;
        State = Phase.Closing;
        _t = 1.75f;
    }

    static void Ding(int stop) => Sfx.At(Frame(stop) * new Vector3(0, 2.3f, 1.3f), "lift_ding", -4f, 1f, 6f, 9000f);

    public static void Tick(float dt)
    {
        var p = Player.I;
        if (p == null || World.I == null) return;
        switch (State)
        {
            case Phase.Idle:
                // nobody is ever shut in: wherever you are standing in a car, that is where the car is
                for (int i = 0; i < Stops.Length; i++)
                    if (Stops[i].cab.Z == Map.LevelOf(p.GlobalPosition.Y) && Inside(i, p.GlobalPosition) && (Cab != i || Open != i))
                    {
                        Cab = i;
                        Open = i;
                    }
                break;
            case Phase.Coming:
                if ((_t -= dt) > 0) break;
                Cab = Target;
                Open = Cab;
                State = Phase.Idle;
                Ding(Cab);
                break;
            case Phase.Closing:
                if ((_t -= dt) > 0) break;
                if (!Inside(Cab, p.GlobalPosition))
                {
                    // you got out while they were shutting
                    State = Phase.Idle;
                    Target = -1;
                    break;
                }
                State = Phase.Moving;
                _t = _total = 2.4f + 0.8f * Mathf.Abs(Target - Cab);
                p.Shake(0.10f);
                break;
            case Phase.Moving:
                _t -= dt;
                if (Mathf.PosMod(_t, 0.9f) < dt) p.Shake(0.035f);
                if (_t > 0) break;
                var local = Frame(Cab).AffineInverse() * p.GlobalPosition;
                float turn = Yaw(Target) - Yaw(Cab);
                p.GlobalPosition = Frame(Target) * local + Vector3.Up * 0.02f;
                p.RotateY(turn);
                p.Velocity = Vector3.Zero;
                Cab = Target;
                Target = -1;
                State = Phase.Idle;
                World.I.UpdateAround(p.GlobalPosition, true);
                Open = Cab;
                Rides++;
                p.Shake(0.12f);
                Ding(Cab);
                break;
        }
    }
}

/// <summary>Keeps the elevator going whichever level's car happens to exist, and makes the noise of it.</summary>
public partial class LiftControl : Node
{
    AudioStreamPlayer _hum;

    public override void _Ready()
    {
        Lift.Reset();
        _hum = new AudioStreamPlayer { Stream = Sfx.Loop("lift_hum"), VolumeDb = -60f, Bus = "World" };
        AddChild(_hum);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (Game.State == GameState.Menu) return;
        if (!(Game.State == GameState.Paused && Game.Main.Net.PeerCount == 0)) Lift.Tick(dt);
        bool moving = Lift.State == Lift.Phase.Moving;
        _hum.VolumeDb = Mathf.MoveToward(_hum.VolumeDb, moving ? -9f : -60f, dt * (moving ? 90f : 50f));
        if (moving && !_hum.Playing) _hum.Play();
        else if (!moving && _hum.Playing && _hum.VolumeDb <= -59f) _hum.Stop();
    }
}

/// <summary>One of the buttons: the one outside, or one of the ten inside.</summary>
public class LiftButton : IInteractable
{
    public int Stop;
    /// <summary>-1 for the button that calls the car; otherwise the stop it sends the car to.</summary>
    public int To = -1;
    public string Prompt => To < 0 ? "Call the elevator" : $"Level \u2212{Lift.Floors[To]}";

    public void Interact(Player player)
    {
        if (To < 0) Lift.Call(Stop);
        else Lift.Press(To);
    }
}

/// <summary>The car on one level: the wall its doors are in, the doors, the inside, and the buttons. Origin: the middle of its floor; the doors are toward +Z.</summary>
public partial class Elevator : Node3D
{
    public int Stop;
    public uint Layer = 1024;

    readonly MeshInstance3D[] _leaves = new MeshInstance3D[2];
    readonly MeshInstance3D[] _buttons = new MeshInstance3D[Lift.Stops.Length];
    MeshInstance3D _call;
    Label3D _outside, _inside;
    CollisionShape3D _shut;
    OmniLight3D _lamp;
    float _open, _alone;
    bool _moving;
    static StandardMaterial3D _dark, _lit, _cap;

    public override void _Ready()
    {
        _dark ??= new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.62f, 0.58f), Roughness = 0.4f, Metallic = 0.3f };
        _lit ??= new StandardMaterial3D { AlbedoColor = new Color(1f, 0.75f, 0.35f), EmissionEnabled = true, Emission = new Color(1f, 0.62f, 0.2f), EmissionEnergyMultiplier = 3.5f };
        _cap ??= new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.05f, 0.055f), Roughness = 0.5f };

        foreach (string piece in new[] { "lift_front", "lift_cab" })
        {
            var m = Kit.Make(piece);
            m.Layers = Layer;
            AddChild(m);
        }
        for (int i = 0; i < 2; i++)
        {
            _leaves[i] = Kit.Make("lift_leaf");
            _leaves[i].Layers = Layer;
            AddChild(_leaves[i]);
        }

        // what you can walk into: the wall the doors are in, the lining, and the doors while they are shut
        var body = new StaticBody3D();
        AddChild(body);
        void Box(Vector3 size, Vector3 at) => body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = at });
        foreach (float sx in new[] { -1f, 1f })
        {
            Box(new Vector3(0.9f, 3f, 0.2f), new Vector3(sx * 1.05f, 1.5f, 1.40f));
            Box(new Vector3(0.1f, 2.6f, 2.6f), new Vector3(sx * 1.34f, 1.3f, 0));
        }
        Box(new Vector3(1.2f, 0.9f, 0.2f), new Vector3(0, 2.55f, 1.40f));
        Box(new Vector3(2.6f, 2.6f, 0.1f), new Vector3(0, 1.3f, -1.34f));
        var doors = new StaticBody3D();
        AddChild(doors);
        _shut = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.2f, 2.1f, 0.12f) }, Position = new Vector3(0, 1.05f, 1.40f) };
        doors.AddChild(_shut);

        var button = new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.03f, Height = 0.012f, RadialSegments = 16, Rings = 1 };
        MeshInstance3D Button(Vector3 at, bool inward, LiftButton what, string text)
        {
            var m = new MeshInstance3D
            {
                Mesh = button, MaterialOverride = _dark, Layers = Layer, Position = at, Rotation = new Vector3(Mathf.Pi / 2, 0, 0),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(m);
            var ib = new InteractBody { CollisionLayer = 2, CollisionMask = 0, Target = what, Position = at };
            ib.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.09f, 0.09f, 0.05f) } });
            AddChild(ib);
            if (text != null)
                AddChild(new Label3D
                {
                    Text = text, FontSize = 40, PixelSize = 0.00075f, Modulate = new Color(0.04f, 0.04f, 0.04f), OutlineSize = 0, Layers = Layer,
                    Position = at + new Vector3(0, 0, inward ? -0.008f : 0.008f), Rotation = new Vector3(0, inward ? Mathf.Pi : 0, 0), Font = Hud.Serif,
                });
            return m;
        }
        _call = Button(new Vector3(0.85f, 1.10f, 1.525f), false, new LiftButton { Stop = Stop }, null);
        // ten buttons in two columns, -9 at the top left as you face them
        for (int i = 0; i < Lift.Stops.Length; i++)
            _buttons[i] = Button(new Vector3(-0.95f + (i % 2 == 0 ? 0.055f : -0.055f), 1.50f - (i / 2) * 0.105f, 1.262f), true, new LiftButton { Stop = Stop, To = i }, Lift.Floors[i]);

        Label3D Window(Vector3 at, bool inward) => new()
        {
            FontSize = 64, PixelSize = 0.0015f, Modulate = new Color(1f, 0.55f, 0.15f), OutlineSize = 0, Layers = Layer, Font = Hud.Serif,
            Position = at, Rotation = new Vector3(0, inward ? Mathf.Pi : 0, 0),
        };
        AddChild(_outside = Window(new Vector3(0, 2.38f, 1.53f), false));
        AddChild(_inside = Window(new Vector3(0, 2.30f, 1.27f), true));

        _lamp = new OmniLight3D
        {
            Position = new Vector3(0, 2.2f, 0), LightColor = new Color(0.86f, 0.95f, 0.88f), LightEnergy = 2.2f, OmniRange = 5.5f, OmniAttenuation = 1.0f,
            LightCullMask = Layer | World.HandLayer, ShadowEnabled = true,
        };
        AddChild(_lamp);
        _open = Lift.Open == Stop ? 1 : 0;
        Place();
        AddChild(new LiftGate { Stop = Stop, Layer = Layer, Position = new Vector3(0, 0, Lift.GateZ) });
    }

    void Place()
    {
        float s = _open * _open * (3 - 2 * _open);
        for (int i = 0; i < 2; i++)
            _leaves[i].Position = new Vector3((i == 0 ? -1 : 1) * (0.305f + 0.60f * s), 0, 1.40f);
        _shut.SetDeferred(CollisionShape3D.PropertyName.Disabled, _open > 0.55f);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var p = Player.I;
        if (p == null) return;
        var local = ToLocal(p.GlobalPosition);

        // left open with nobody about, they shut again
        if (Lift.Open == Stop && !Lift.Busy)
        {
            _alone = new Vector2(local.X, local.Z).Length() > 6f || Mathf.Abs(local.Y) > 2f ? _alone + dt : 0;
            if (_alone > 5f) Lift.Open = -1;
        }
        else _alone = 0;

        float want = Lift.Open == Stop ? 1 : 0;
        // they do not shut on anybody standing in them
        if (want == 0 && _open > 0 && Mathf.Abs(local.X) < 0.7f && local.Z > 1.05f && local.Z < 1.75f) want = 1;
        bool moving = !Mathf.IsEqualApprox(_open, want);
        if (moving && !_moving) Sfx.At(GlobalTransform * new Vector3(0, 1.2f, 1.4f), "lift_door", -5f, want > 0 ? 1.0f : 0.94f, 5f, 8000f);
        _moving = moving;
        if (moving)
        {
            _open = Mathf.MoveToward(_open, want, dt / 1.3f);
            Place();
        }

        string shown = Lift.Shown;
        if (_outside.Text != shown) _outside.Text = _inside.Text = shown;
        bool power = Wiring.Powered;
        _lamp.LightEnergy = power ? 2.2f : 0.15f;
        _call.MaterialOverride = power && (Lift.State == Lift.Phase.Coming && Lift.Target == Stop) ? _lit : _dark;
        for (int i = 0; i < _buttons.Length; i++)
            _buttons[i].MaterialOverride = power && (i == Lift.Target || (Lift.Target < 0 && i == Lift.Cab)) ? _lit : _dark;
    }
}

/// <summary>
/// The barred gate across the way in to a car, on every level. Its lock is electric and fed from the elevator's
/// supply, so until the box on -17 is put right it stays shut, and after that it stands open.
/// </summary>
public partial class LiftGate : Node3D, IInteractable
{
    public int Stop;
    public uint Layer = 1024;

    Node3D _hinge;
    InteractBody _body;
    float _open;
    bool _was;

    public string Prompt => "Try the gate";

    public void Interact(Player player)
    {
        Sfx.At(GlobalPosition + Vector3.Up, "gate_rattle", -3f, (float)GD.RandRange(0.92, 1.08));
        Game.Hud.Flash("Locked. The lock is electric, and there is no power to it.");
    }

    public override void _Ready()
    {
        var bars = Kit.Make("bars");
        bars.Layers = Layer;
        AddChild(bars);
        var sides = new StaticBody3D();
        AddChild(sides);
        foreach (float sx in new[] { -1f, 1f })
            sides.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.03f, 3, 0.08f) }, Position = new Vector3(sx * 0.985f, 1.5f, 0) });

        _hinge = new Node3D { Position = new Vector3(-0.45f, 0, 0) };
        AddChild(_hinge);
        var gate = Kit.Make("bars_gate");
        gate.Layers = Layer;
        _hinge.AddChild(gate);
        _body = new InteractBody { CollisionMask = 0, Target = this };
        _body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.9f, 2.05f, 0.07f) }, Position = new Vector3(0.45f, 1.03f, 0) });
        _hinge.AddChild(_body);

        // what it is the gate to
        AddChild(new Label3D
        {
            Text = "ELEVATOR", FontSize = 48, PixelSize = 0.0016f, Modulate = new Color(0.75f, 0.72f, 0.6f), OutlineSize = 0, Layers = Layer, Font = Hud.Serif,
            Position = new Vector3(0, 2.32f, 0.05f),
        });

        _was = Locked;
        _open = _was ? 0 : 1;
        Place();
    }

    bool Locked => Player.I == null ? !Wiring.Powered : Lift.Locked(Stop, Player.I.GlobalPosition);

    void Place()
    {
        float s = _open * _open * (3 - 2 * _open);
        _hinge.Rotation = new Vector3(0, 1.75f * s, 0);   // it swings in, toward the car
        _body.CollisionLayer = _open < 0.05f ? 3u : 0u;
    }

    public override void _Process(double delta)
    {
        bool locked = Locked;
        if (locked != _was)
        {
            _was = locked;
            Sfx.At(GlobalPosition + Vector3.Up, locked ? "gate_rattle" : "disconnect", locked ? -10f : -8f, locked ? 0.8f : 1.5f, 6f, 7000f);
        }
        float want = locked ? 0 : 1;
        if (Mathf.IsEqualApprox(_open, want)) return;
        _open = Mathf.MoveToward(_open, want, (float)delta / 1.1f);
        Place();
    }
}

/// <summary>
/// The five wires of the elevator's supply, and the box on -17 that they are supposed to end in. It is a
/// 480 volt, three-phase supply, coloured the way such a supply is coloured: brown, orange and yellow for the
/// three phases, grey for the neutral, green for the ground. Each has one right place. The three phases have
/// three right arrangements between them, because a motor only minds which order they come in, not where
/// the order starts.
/// </summary>
public static class Wiring
{
    public const int Count = 5, Loose = -1;
    public const int Brown = 0, Orange = 1, Yellow = 2, Grey = 3, Green = 4;
    public const int L1 = 0, L2 = 1, L3 = 2, N = 3, Ground = 4;
    public static readonly string[] Wires = { "brown", "orange", "yellow", "grey", "green" };
    public static readonly string[] Terminals = { "L1", "L2", "L3", "N", "GND" };
    public static readonly Color[] Colours =
    {
        new(0.36f, 0.19f, 0.08f), new(0.95f, 0.42f, 0.05f), new(0.93f, 0.78f, 0.10f), new(0.50f, 0.50f, 0.50f), new(0.06f, 0.52f, 0.14f),
    };
    /// <summary>Where each wire is landed, or Loose. As found: orange on L1, yellow on the neutral, grey on L3, and two hanging.</summary>
    public static readonly int[] At = { Loose, L1, N, L3, Loose };
    /// <summary>The disconnect is closed (handle up); and the elevator has what it needs.</summary>
    public static bool Closed { get; private set; }
    public static bool Powered { get; private set; }
    /// <summary>What happened last, for whoever has the box open. Changes: counts every change, for anything that draws the box.</summary>
    public static string Last = "";
    public static int Changes { get; private set; }
    public static Vector3 BoxAt;

    public static readonly int Found = Pack(new[] { Loose, L1, N, L3, Loose }, false, false);

    static int Pack(int[] at, bool closed, bool powered)
    {
        int w = 0;
        for (int i = Count - 1; i >= 0; i--) w = w * 6 + at[i] + 1;
        return (powered ? 1 : 0) | (closed ? 2 : 0) | (w << 2);
    }

    /// <summary>The whole state as one number: what is saved, and what is sent to the others.</summary>
    public static int Code => Pack(At, Closed, Powered);

    public static void Set(int code)
    {
        Powered = (code & 1) != 0;
        Closed = (code & 2) != 0;
        int w = code >> 2;
        for (int i = 0; i < Count; i++)
        {
            At[i] = Mathf.Clamp(w % 6 - 1, Loose, Count - 1);
            w /= 6;
        }
        Changes++;
    }

    public static void Reset()
    {
        Set(Found);
        Last = "";
    }

    static void Done(string said)
    {
        Last = said;
        Changes++;
        Game.Main.Net.SendLift(Code);
    }

    static bool Live(string doing)
    {
        if (!Closed) return false;
        Sfx.Flat(Sfx.Pick("zap", 2), -2f, 1.0f);
        Game.Main.Hurt(25, BoxAt);
        Player.I?.Shake(0.35f);
        Last = $"The disconnect is closed. You {doing} a live wire, and it tells you so.";
        Changes++;
        return true;
    }

    /// <summary>Puts a wire under a terminal's screw. Whatever was there comes out.</summary>
    public static void Land(int wire, int terminal)
    {
        if (Live("take hold of")) return;
        if (At[wire] == terminal) return;
        string put = "";
        for (int i = 0; i < Count; i++)
            if (i != wire && At[i] == terminal)
            {
                At[i] = Loose;
                put = $" The {Wires[i]} comes out to make room.";
            }
        At[wire] = terminal;
        Sfx.Flat("pickup_metal", -12f, 1.5f);
        Done($"The {Wires[wire]} wire, under the screw of {(terminal == Ground ? "the ground bar" : Terminals[terminal])}.{put}");
    }

    public static void Pull(int wire)
    {
        if (At[wire] == Loose || Live("pull at")) return;
        At[wire] = Loose;
        Sfx.Flat("pickup_metal", -14f, 1.2f);
        Done($"The {Wires[wire]} wire hangs loose.");
    }

    static void Trip(string said, float hurt)
    {
        Closed = false;
        Powered = false;
        Sfx.Flat("trip", -1f);
        if (hurt > 0) Game.Main.Hurt(hurt, BoxAt);
        Player.I?.Shake(hurt > 0 ? 0.4f : 0.2f);
        Ambience.I?.Startle();
        Done(said);
    }

    /// <summary>Throws the disconnect over. Closing it is how you find out whether you were right.</summary>
    public static void Throw()
    {
        Sfx.Flat("disconnect", -3f);
        if (Closed)
        {
            bool was = Powered;
            Closed = Powered = false;
            Done(was ? "The handle comes down. The motor above the ceiling runs down, and the number goes out." : "The handle comes down. The box is dead, and safe to put your hands in.");
            return;
        }
        for (int w = Brown; w <= Yellow; w++)
            if (At[w] == Loose)
            {
                Trip($"The {Wires[w]} wire is live and landed on nothing. It finds the side of the cabinet before you find it. The disconnect throws itself open.", 20);
                return;
            }
        int onGround = Array.IndexOf(At, Ground), onNeutral = Array.IndexOf(At, N);
        if (onGround >= 0 && onGround <= Yellow)
        {
            Trip($"The {Wires[onGround]} wire is a phase, and it is bolted to the ground bar. For an instant the whole cabinet is the way home. The handle is thrown back out of your hand.", 15);
            return;
        }
        if (onNeutral >= 0 && onNeutral <= Yellow)
        {
            Trip($"A phase on the neutral: two hundred and seventy-seven volts where there should be none. Something small on the control board dies with a crack, and the disconnect trips.", 0);
            return;
        }
        Closed = true;
        if (At[Green] == Loose)
        {
            Done("The handle goes over and stays. Nothing else happens. There is no ground, and the monitor will not let the contactor in without one.");
            return;
        }
        if (At[Grey] == Loose)
        {
            Done("The handle goes over. The contactor chatters like teeth and will not hold: the control side has nothing to come home on.");
            return;
        }
        if (onGround == Grey)
        {
            Trip("It holds for one breath. Then the ground-fault relay throws it out: current is coming home along the green, where no current should ever be.", 0);
            return;
        }
        bool inOrder = (At[Orange] - At[Brown] + 3) % 3 == 1 && (At[Yellow] - At[Orange] + 3) % 3 == 1;
        if (!inOrder)
        {
            Sfx.Flat("motor_up", -8f, 0.7f);
            Done("The contactor pulls in. The motor starts, backwards, and the car drops an inch before the phase relay lets go of it. The handle stays up. The wires under it are live.");
            return;
        }
        Powered = true;
        Sfx.Flat("motor_up", -3f);
        Done("The contactor pulls in and holds. Above the ceiling a motor runs up and settles. Over the elevator doors, a number lights.");
    }
}

/// <summary>The box on the wall of the elevator room. Origin on the floor at the wall face; it stands out along +Z.</summary>
public partial class WiringBox : Node3D, IInteractable
{
    public uint Layer = 1024;
    Node3D _handle, _wires;
    MeshInstance3D _red, _green;
    OmniLight3D _pilot;
    int _seen = -1;
    static readonly float[] TerminalX = { -0.24f, -0.13f, -0.02f, 0.09f, 0.30f };
    static readonly StandardMaterial3D[] Mats = new StandardMaterial3D[Wiring.Count + 1];
    static CylinderMesh _wire;

    public string Prompt => "Look in the elevator's supply box";

    public override void _Ready()
    {
        var box = Kit.Make("lift_box");
        box.Layers = Layer;
        AddChild(box);
        _handle = new Node3D { Position = new Vector3(0.22f, 1.66f, 0.135f) };
        var h = Kit.Make("lift_handle", false);
        h.Layers = Layer;
        _handle.AddChild(h);
        AddChild(_handle);
        _wires = new Node3D();
        AddChild(_wires);
        var ball = new SphereMesh { Radius = 0.016f, Height = 0.032f, RadialSegments = 10, Rings = 6 };
        MeshInstance3D Pilot(float x) => new() { Mesh = ball, Layers = Layer, Position = new Vector3(x, 1.985f, 0.20f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_red = Pilot(0.24f));
        AddChild(_green = Pilot(0.31f));
        _pilot = new OmniLight3D { Position = new Vector3(0.27f, 1.95f, 0.45f), LightEnergy = 0.35f, OmniRange = 3f, LightCullMask = Layer | World.HandLayer };
        AddChild(_pilot);
        var body = new InteractBody { CollisionLayer = 3, CollisionMask = 0, Target = this };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.82f, 1.12f, 0.26f) }, Position = new Vector3(0, 1.40f, 0.13f) });
        AddChild(body);
        Wiring.BoxAt = GlobalPosition + Vector3.Up * 1.4f;
    }

    public void Interact(Player player) => Game.Main.OpenWiring();

    static StandardMaterial3D Glow(Color c, bool on) => new()
    {
        AlbedoColor = on ? c : c * 0.12f, EmissionEnabled = on, Emission = c, EmissionEnergyMultiplier = 4f, Roughness = 0.3f,
    };

    void Segment(int colour, Vector3 a, Vector3 b, float radius)
    {
        _wire ??= new CylinderMesh { TopRadius = 1, BottomRadius = 1, Height = 1, RadialSegments = 6, Rings = 1 };
        Mats[colour] ??= colour < Wiring.Count
            ? new StandardMaterial3D { AlbedoColor = Wiring.Colours[colour] * 0.8f, Roughness = 0.5f }
            : new StandardMaterial3D { AlbedoColor = new Color(0.72f, 0.36f, 0.16f), Metallic = 1, Roughness = 0.35f };
        var d = b - a;
        float len = d.Length();
        if (len < 0.0005f) return;
        var y = d / len;
        var x = y.Cross(Mathf.Abs(y.Y) < 0.99f ? Vector3.Up : Vector3.Right).Normalized();
        _wires.AddChild(new MeshInstance3D
        {
            Mesh = _wire, MaterialOverride = Mats[colour], Layers = Layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Transform = new Transform3D(new Basis(x * radius, y * len, x.Cross(y) * radius), (a + b) / 2),
        });
    }

    /// <summary>The wires as they are now: each one from the gland to its screw, or hanging out of the front.</summary>
    void Rebuild()
    {
        foreach (var c in _wires.GetChildren()) c.QueueFree();
        for (int w = 0; w < Wiring.Count; w++)
        {
            var from = new Vector3(-0.10f + (w - 2) * 0.014f, 1.90f, 0.07f);
            int t = Wiring.At[w];
            Vector3[] pts = t == Wiring.Loose
                ? new[] { from, new Vector3(-0.22f + w * 0.09f, 1.70f, 0.13f), new Vector3(-0.30f + w * 0.12f, 1.38f, 0.27f + 0.02f * (w % 2)), new Vector3(-0.26f + w * 0.11f, 1.06f + 0.04f * w, 0.35f), new Vector3(-0.22f + w * 0.10f, 0.90f + 0.05f * w, 0.36f) }
                : new[] { from, new Vector3(from.X + (TerminalX[t] - from.X) * 0.3f, 1.72f, 0.09f + 0.006f * w), new Vector3(TerminalX[t] + (w - 2) * 0.01f, 1.44f, 0.11f + 0.006f * w), new Vector3(TerminalX[t], 1.32f, t == Wiring.Ground ? 0.07f : 0.10f), new Vector3(TerminalX[t], t == Wiring.Ground ? 1.18f : 1.215f, t == Wiring.Ground ? 0.07f : 0.10f) };
            // rounded off between the points
            Vector3 last = pts[0];
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector3 p0 = pts[Math.Max(i - 1, 0)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Math.Min(i + 2, pts.Length - 1)];
                for (int k = 1; k <= 6; k++)
                {
                    float u = k / 6f;
                    var q = 0.5f * (2 * p1 + (p2 - p0) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (3 * p1 - p0 - 3 * p2 + p3) * u * u * u);
                    Segment(w, last, q, 0.0075f);
                    last = q;
                }
            }
            Segment(Wiring.Count, last, last + (pts[^1] - pts[^2]).Normalized() * 0.025f, 0.004f);
        }
    }

    public override void _Process(double delta)
    {
        if (_seen == Wiring.Changes) return;
        _seen = Wiring.Changes;
        Rebuild();
        _handle.Rotation = new Vector3(Wiring.Closed ? 0.6f : -0.6f, 0, 0);
        _red.MaterialOverride = Glow(new Color(1f, 0.1f, 0.05f), !Wiring.Powered);
        _green.MaterialOverride = Glow(new Color(0.15f, 1f, 0.3f), Wiring.Powered);
        _pilot.LightColor = Wiring.Powered ? new Color(0.2f, 1f, 0.35f) : new Color(1f, 0.12f, 0.06f);
    }
}

/// <summary>The inside of that box, close to: the wires, the terminals, and the disconnect.</summary>
public partial class WiringView : Control
{
    public int Held = -1;
    readonly Font _font = Hud.Serif;
    readonly Vector2[] _ends = new Vector2[Wiring.Count];
    readonly Rect2[] _terms = new Rect2[Wiring.Count];
    Rect2 _switch;
    float _grab = 30;

    public void Open()
    {
        Held = -1;
        Wiring.Last = "";
        Visible = true;
    }

    public override void _Process(double delta)
    {
        if (Visible) QueueRedraw();
    }

    /// <summary>1-5 take hold of a wire; 6-0 land it; X lets it hang; space throws the disconnect.</summary>
    public bool Key(Key key)
    {
        if (key >= Godot.Key.Key1 && key <= Godot.Key.Key5) Held = Held == key - Godot.Key.Key1 ? -1 : (int)(key - Godot.Key.Key1);
        else if (key >= Godot.Key.Key6 && key <= Godot.Key.Key9) LandOn((int)(key - Godot.Key.Key6));
        else if (key == Godot.Key.Key0) LandOn(4);
        else if (key == Godot.Key.X || key == Godot.Key.Backspace) { if (Held >= 0) Wiring.Pull(Held); Held = -1; }
        else if (key == Godot.Key.Space) { Held = -1; Wiring.Throw(); }
        else return false;
        return true;
    }

    void LandOn(int terminal)
    {
        if (Held < 0)
        {
            Wiring.Last = "You are not holding a wire.";
            return;
        }
        Wiring.Land(Held, terminal);
        Held = -1;
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb) return;
        AcceptEvent();
        if (_switch.HasPoint(mb.Position))
        {
            Held = -1;
            Wiring.Throw();
            return;
        }
        // the end of a wire is nearer the finger than the terminal it sits on, so try the ends first when nothing is held
        int near = -1;
        for (int i = 0; i < Wiring.Count; i++)
            if (_ends[i].DistanceTo(mb.Position) < _grab && (near < 0 || _ends[i].DistanceTo(mb.Position) < _ends[near].DistanceTo(mb.Position))) near = i;
        if (Held < 0)
        {
            Held = near;
            return;
        }
        for (int t = 0; t < Wiring.Count; t++)
            if (_terms[t].HasPoint(mb.Position))
            {
                LandOn(t);
                return;
            }
        if (near == Held) { Wiring.Pull(Held); Held = -1; }
        else Held = near;
    }

    public override void _Draw()
    {
        var size = Size;
        DrawRect(new Rect2(Vector2.Zero, size), new Color(0, 0, 0, 0.84f));
        float h = size.Y * 0.74f, w = h * 1.02f;
        var box = new Rect2((size.X - w) / 2, (size.Y - h) / 2 - size.Y * 0.045f, w, h);
        _grab = w * 0.045f;
        DrawRect(box, new Color(0.14f, 0.155f, 0.15f));
        DrawRect(box.Grow(-w * 0.025f), new Color(0.085f, 0.09f, 0.088f));
        DrawRect(box, new Color(0.02f, 0.02f, 0.02f), false, 4f);
        // where it burned
        DrawCircle(box.Position + new Vector2(w * 0.40f, h * 0.60f), w * 0.20f, new Color(0, 0, 0, 0.30f));
        DrawCircle(box.Position + new Vector2(w * 0.52f, h * 0.52f), w * 0.13f, new Color(0, 0, 0, 0.30f));

        float top = box.Position.Y + h * 0.085f, rail = box.Position.Y + h * 0.70f;
        float Gland(int i) => box.Position.X + w * (0.20f + 0.055f * i);
        float Slot(int t) => box.Position.X + w * (t < 4 ? 0.13f + 0.125f * t : 0.74f);
        int px = (int)(h * 0.036f), small = (int)(h * 0.026f);
        var pale = new Color(0.80f, 0.82f, 0.76f);
        var dim = new Color(0.55f, 0.57f, 0.52f);

        // the gland the five come in by
        DrawRect(new Rect2(Gland(0) - w * 0.04f, box.Position.Y + h * 0.03f, Gland(4) - Gland(0) + w * 0.08f, h * 0.055f), new Color(0.03f, 0.03f, 0.035f));
        DrawString(_font, new Vector2(Gland(4) + w * 0.06f, top - h * 0.012f), "480 V   3 PHASE   4 WIRE + GROUND", HorizontalAlignment.Left, -1, small, dim);

        // the rail, the four terminals on it and the ground bar beside them
        DrawRect(new Rect2(Slot(0) - w * 0.07f, rail + h * 0.035f, Slot(3) - Slot(0) + w * 0.14f, h * 0.02f), new Color(0.35f, 0.36f, 0.35f));
        for (int t = 0; t < Wiring.Count; t++)
        {
            float x = Slot(t), bw = w * 0.092f, bh = h * 0.09f;
            var r = new Rect2(x - bw / 2, rail, bw, bh);
            _terms[t] = r.Grow(w * 0.012f);
            if (t < 4)
            {
                DrawRect(r, new Color(0.46f, 0.47f, 0.45f));
                DrawRect(r, new Color(0.1f, 0.1f, 0.1f), false, 2f);
            }
            else
            {
                DrawRect(new Rect2(x - bw * 0.8f, rail + bh * 0.2f, bw * 1.6f, bh * 0.6f), new Color(0.62f, 0.33f, 0.16f));
                DrawRect(new Rect2(x - bw * 0.8f, rail + bh * 0.2f, bw * 1.6f, bh * 0.6f), new Color(0.1f, 0.05f, 0.03f), false, 2f);
            }
            DrawCircle(new Vector2(x, rail + bh * 0.5f), bw * 0.20f, new Color(0.70f, 0.56f, 0.24f));
            DrawLine(new Vector2(x - bw * 0.15f, rail + bh * 0.5f), new Vector2(x + bw * 0.15f, rail + bh * 0.5f), new Color(0.2f, 0.15f, 0.05f), 2f);
            DrawString(_font, new Vector2(x - bw, rail + bh + px * 1.25f), Wiring.Terminals[t], HorizontalAlignment.Center, bw * 2, px, pale);
            DrawString(_font, new Vector2(x - bw, rail + bh + px * 2.25f), ((t + 6) % 10).ToString(), HorizontalAlignment.Center, bw * 2, small, dim);
        }
        // the mark for ground, stamped over the bar
        for (int j = 0; j < 3; j++)
            DrawLine(new Vector2(Slot(4) - w * (0.022f - 0.007f * j), rail - h * (0.040f - 0.012f * j)), new Vector2(Slot(4) + w * (0.022f - 0.007f * j), rail - h * (0.040f - 0.012f * j)), dim, 2f);

        // the wires
        for (int pass = 0; pass < Wiring.Count; pass++)
        {
            int i = (pass * 2 + 1) % Wiring.Count;
            int t = Wiring.At[i];
            var p0 = new Vector2(Gland(i), top);
            Vector2 p3 = t == Wiring.Loose ? new Vector2(box.Position.X + w * (0.10f + 0.085f * i), box.Position.Y + h * (0.50f + 0.022f * ((i * 3) % 5))) : new Vector2(Slot(t), rail + h * 0.012f);
            var p1 = new Vector2(p0.X, top + (p3.Y - top) * 0.45f);
            var p2 = t == Wiring.Loose ? new Vector2(p3.X + w * 0.05f, p3.Y - h * 0.16f) : new Vector2(p3.X, p3.Y - (p3.Y - top) * 0.45f);
            var pts = new Vector2[33];
            for (int k = 0; k <= 32; k++)
            {
                float u = k / 32f, v = 1 - u;
                pts[k] = v * v * v * p0 + 3 * v * v * u * p1 + 3 * v * u * u * p2 + u * u * u * p3;
            }
            _ends[i] = p3;
            bool held = Held == i;
            DrawPolyline(pts, held ? new Color(1, 1, 1, 0.9f) : new Color(0, 0, 0, 0.9f), w * (held ? 0.036f : 0.030f), true);
            var c = Wiring.Colours[i];
            DrawPolyline(pts, c, w * 0.020f, true);
            // the bare end
            var dir = (pts[32] - pts[30]).Normalized();
            DrawLine(p3, p3 + dir * w * 0.022f, new Color(0.80f, 0.45f, 0.20f), w * 0.009f);
            DrawString(_font, new Vector2(Gland(i) - w * 0.05f, box.Position.Y + h * 0.025f), (i + 1).ToString(), HorizontalAlignment.Center, w * 0.10f, small, pale);
        }

        // the disconnect: up is closed
        float sx = box.Position.X + w * 0.80f, sy = box.Position.Y + h * 0.16f, sw = w * 0.13f, sh = h * 0.30f;
        _switch = new Rect2(sx - sw / 2, sy, sw, sh);
        DrawRect(_switch, new Color(0.02f, 0.02f, 0.022f));
        DrawRect(_switch, new Color(0.22f, 0.23f, 0.22f), false, 2f);
        var knob = new Rect2(sx - sw * 0.30f, Wiring.Closed ? sy + sh * 0.10f : sy + sh * 0.58f, sw * 0.60f, sh * 0.32f);
        DrawRect(knob, new Color(0.58f, 0.59f, 0.55f));
        DrawRect(new Rect2(knob.Position.X, Wiring.Closed ? knob.Position.Y : knob.End.Y - sh * 0.06f, knob.Size.X, sh * 0.06f), Wiring.Closed ? new Color(0.95f, 0.12f, 0.06f) : new Color(0.25f, 0.06f, 0.04f));
        DrawString(_font, new Vector2(sx - sw, sy - small * 0.5f), "DISCONNECT", HorizontalAlignment.Center, sw * 2, small, pale);
        DrawString(_font, new Vector2(sx - sw, sy + sh + small * 1.3f), Wiring.Closed ? "closed  \u00b7  LIVE" : "open  \u00b7  dead", HorizontalAlignment.Center, sw * 2, small, Wiring.Closed ? new Color(0.95f, 0.35f, 0.25f) : dim);
        // two lamps
        DrawCircle(new Vector2(sx - sw * 0.25f, sy + sh + h * 0.10f), w * 0.014f, Wiring.Powered ? new Color(0.22f, 0.05f, 0.04f) : new Color(1f, 0.15f, 0.08f));
        DrawCircle(new Vector2(sx + sw * 0.25f, sy + sh + h * 0.10f), w * 0.014f, Wiring.Powered ? new Color(0.2f, 1f, 0.35f) : new Color(0.04f, 0.18f, 0.07f));

        string holding = Held >= 0 ? $"In your hand: the {Wiring.Wires[Held]} wire." : "";
        DrawString(_font, new Vector2(box.Position.X, box.End.Y - small * 1.0f), holding, HorizontalAlignment.Center, w, small, pale);
        DrawMultilineString(_font, new Vector2(size.X * 0.16f, box.End.Y + size.Y * 0.05f), Wiring.Last, HorizontalAlignment.Center, size.X * 0.68f, 19, 3, pale);
        DrawString(_font, new Vector2(0, size.Y - 22), "click, or:   1 \u2013 5  take hold of a wire     \u00b7     6 7 8 9 0  land it     \u00b7     X  let it hang     \u00b7     Space  the disconnect     \u00b7     E  close the box", HorizontalAlignment.Center, size.X, 15, dim);
    }
}
