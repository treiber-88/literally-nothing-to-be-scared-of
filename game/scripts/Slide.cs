using System.Collections.Generic;
using Godot;

namespace Nothing;

/// <summary>
/// Behind the last door of -16: a round shaft with a steel slide going down it, round a column, for seventeen
/// turns and sixty-eight metres. At the bottom is -17. You get on by walking onto it, and you do not get off
/// until it ends. On the way down somebody shoots at you several times and misses, and in rooms that open
/// off the shaft there are people fighting who do not look round.
///
/// The shapes are Blender's (slide, shaft, shaft_slab, slide_rail in art/build_kit.py, which has these same
/// numbers in it). This node sits at the middle of the room at the top, on its floor: everything below is
/// measured from there, going down.
/// </summary>
public partial class Slide : Node3D
{
    public static Slide I;
    public static readonly Vector3I TopCell = new(27, 17, Sixteen.Level), BottomCell = new(27, 17, Sixteen.Level + 1);

    public const float Rc = 2.7f, ShaftR = 3.5f, ColR = 0.5f;
    public const float K = 4f / Mathf.Tau;
    public const float Drop = 68f, EndH = 0.15f;
    public const float T0 = -0.5f, EaseIn = 0.6f, EaseOut = Mathf.Pi / 2, Run = 1.6f;
    public const float D = Drop - EndH;
    public const float T1 = (D - K * EaseOut / 2) / K + EaseIn / 2;
    public const float TEnd = T1 + EaseOut;
    const int Segs = 48;
    const float Row = 0.5f;
    /// <summary>The rooms off the shaft: which turn, and how far round.</summary>
    static readonly (int turn, float phi)[] Rooms = { (2, 1.9f), (5, 4.4f), (8, 0.9f), (11, 3.4f), (14, 5.6f) };
    /// <summary>How many turns down you are each time somebody fires at you.</summary>
    static readonly float[] ShotTurns = { 1.3f, 3.4f, 4.1f, 6.6f, 9.3f, 10.2f, 12.7f, 15.2f };
    const float TopSpeed = 6.2f;

    public bool Riding { get; private set; }
    public float Theta { get; private set; }
    public int ShotsFired { get; private set; }

    Node3D _deep;
    AudioStreamPlayer _rush;
    readonly List<OmniLight3D> _lamps = new();
    float _speed, _run, _blend, _turn;
    Vector3 _from;
    int _joint, _nextShot;
    float _burst;
    int _burstLeft;

    /// <summary>How far the floor of the trough is below the floor of -16 (a negative number) when you are th radians round it.</summary>
    public static float SurfaceY(float th)
    {
        if (th <= 0) return 0;
        if (th < EaseIn) return -K * th * th / (2 * EaseIn);
        if (th <= T1) return -K * (th - EaseIn / 2);
        if (th < TEnd)
        {
            float u = th - T1;
            return -(K * (T1 - EaseIn / 2) + K * (u - u * u / (2 * EaseOut)));
        }
        return -D;
    }

    /// <summary>A point at radius r, th radians round from north going east, at height y. Measured from this node.</summary>
    public static Vector3 At(float r, float th, float y) => new(r * Mathf.Sin(th), y, -r * Mathf.Cos(th));

    static Vector3 Tangent(float th) => new(Mathf.Cos(th), 0, Mathf.Sin(th));

    /// <summary>Where somebody th round the slide is (d: metres along the run-off after the end).</summary>
    public static Vector3 Seat(float th, float d = 0)
    {
        if (th >= TEnd) return At(Rc, TEnd, SurfaceY(TEnd)) + Tangent(TEnd) * d;
        return At(Rc, th, SurfaceY(th));
    }

    /// <summary>The floor of one of the rooms, and the angle of the middle of its opening.</summary>
    static (float floor, float phi) Room(int i)
    {
        float seg = Mathf.Tau / Segs;
        int c = Mathf.RoundToInt(Rooms[i].phi / seg);
        float floor = Mathf.Floor((SurfaceY(Mathf.Tau * Rooms[i].turn + c * seg) + 0.95f - 1.45f) / Row) * Row;
        return (floor, c * seg);
    }

    public override void _Ready()
    {
        I = this;
        Position = Map.Center(TopCell.X, TopCell.Y, TopCell.Z);
        uint layer = World.LayerOf(Sixteen.Level);
        _deep = new Node3D();
        AddChild(_deep);

        MeshInstance3D Piece(string name, Vector3 at, bool shadows = true)
        {
            var m = Kit.Make(name, shadows);
            m.Layers = layer;
            m.Position = at;
            _deep.AddChild(m);
            return m;
        }
        Piece("slide", Vector3.Zero);
        Piece("shaft", Vector3.Zero);
        var top = Piece("shaft_slab", Vector3.Zero);
        Piece("shaft_slab", new Vector3(0, -(Drop - 4), 0));
        Piece("slide_rail", Vector3.Zero);

        // what can be walked on, and into: the slab at the top, its railing, the column, and the last of the trough at the bottom
        var body = new StaticBody3D();
        AddChild(body);
        var slab = top.Mesh.CreateTrimeshShape();
        slab.BackfaceCollision = true;
        body.AddChild(new CollisionShape3D { Shape = slab });
        float seg = Mathf.Tau / Segs;
        for (int i = 0; i < Segs; i++)
        {
            float a = (i + 0.5f) * seg;
            if (a > Mathf.Tau - 0.70f || a < 0.72f) continue;   // the gap where you get on
            body.AddChild(new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3(seg * ShaftR + 0.06f, 1.2f, 0.12f) },
                Position = At(ShaftR + 0.06f, a, 0.6f), Rotation = new Vector3(0, -a, 0),
            });
        }
        // the inside of the trough where you get on, so that nobody steps over it into the hole
        for (float a = T0; a < 0.75f; a += 0.25f)
        {
            // (and the plate itself, which is over the hole and has to hold you up)
            body.AddChild(new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3(0.95f, 0.2f, 1.7f) },
                Position = At(Rc + 0.1f, a + 0.125f, -0.1f), Rotation = new Vector3(0, -(a + 0.125f), 0),
            });
            body.AddChild(new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3(0.75f, 1.2f, 0.12f) },
                Position = At(Rc - 0.66f, a + 0.125f, 0.6f), Rotation = new Vector3(0, -(a + 0.125f), 0),
            });
        }
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.4f, 1.2f, 0.12f) }, Position = At(Rc, 0.78f, 0.6f), Rotation = new Vector3(0, -0.78f + Mathf.Pi / 2, 0) });
        body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = ColR, Height = 3f }, Position = new Vector3(0, 1.5f, 0) });
        body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = ColR, Height = 3f }, Position = new Vector3(0, -Drop + 1.5f, 0) });
        for (float a = TEnd - 4.4f; a < TEnd; a += 0.22f)
        {
            float y = SurfaceY(a);
            if (y + Drop > 2.1f) continue;   // high enough to walk under
            body.AddChild(new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3(0.66f, 0.42f, 1.36f) },
                Position = At(Rc, a, y + 0.17f), Rotation = new Vector3(0, -a, 0),
            });
        }
        var end = Seat(TEnd, Run / 2);
        body.AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(Run, 0.22f, 1.36f) }, Position = end + Vector3.Up * 0.04f, Rotation = new Vector3(0, -TEnd, 0),
        });

        // a lamp on the column every turn: enough to see the next one by
        for (int n = 0; n < 17; n++)
        {
            float th = Mathf.Tau * n + Mathf.Pi;
            bool red = n % 5 == 3;
            var lamp = new OmniLight3D
            {
                Position = At(ColR + 0.32f, th, SurfaceY(th) + 2.0f), LightColor = red ? new Color(1, 0.16f, 0.08f) : new Color(1.0f, 0.62f, 0.24f),
                LightEnergy = red ? 0.9f : 0.75f, OmniRange = 6.5f, OmniAttenuation = 1.3f, LightCullMask = layer | World.HandLayer,
                LightVolumetricFogEnergy = 1.2f, ShadowEnabled = n % 2 == 0,
            };
            _deep.AddChild(lamp);
            _lamps.Add(lamp);
        }

        // the rooms: a lamp that mostly works, and people who are busy
        for (int i = 0; i < Rooms.Length; i++)
        {
            var (floor, phi) = Room(i);
            var o = new Vector3(Mathf.Sin(phi), 0, -Mathf.Cos(phi));
            var t = new Vector3(Mathf.Cos(phi), 0, Mathf.Sin(phi));
            var basis = new Basis(Vector3.Up, -phi);
            _deep.AddChild(new Lamp { State = i % 2 == 0 ? 1 : 0, Mask = layer, Position = o * 5.9f + Vector3.Up * (floor + 2.5f), Rotation = new Vector3(0, -phi, 0) });
            var mid = o * (5.2f + 0.3f * (i % 3)) + Vector3.Up * floor;
            float apart = 0.55f;
            var a = mid - t * apart + o * 0.1f;
            var b = mid + t * apart - o * 0.1f;
            _deep.AddChild(new Figure { Fighting = true, From = a, To = b, Lead = 0 });
            _deep.AddChild(new Figure { Fighting = true, From = b, To = a, Lead = 0.5f });
            if (i % 2 == 1)
            {
                // and one more, who has been waiting for a turn
                var c = mid + o * 1.5f + t * (i == 1 ? 1.0f : -0.9f);
                _deep.AddChild(new Figure { Fighting = true, From = c, To = mid, Lead = 0.27f, Waiting = true });
            }
        }

        // the room at the bottom has the slab for a ceiling: one lamp under a corner of it, and it works
        _deep.AddChild(new Lamp { State = 0, Mask = layer, Position = new Vector3(-3.3f, -(Drop - 3), 3.3f) });

        _rush = new AudioStreamPlayer { Stream = Sfx.Loop("slide_loop"), VolumeDb = -40f, Bus = "World" };
        AddChild(_rush);
    }

    public override void _ExitTree()
    {
        if (I == this) I = null;
    }

    /// <summary>Where on the slide is level with a height (measured from this node)?</summary>
    static float ThetaAt(float y) => Mathf.Clamp(-y / K + EaseIn / 2, EaseIn, T1);

    /// <summary>Is the player near enough to the bottom that -17 should be there when they arrive?</summary>
    public bool NearBottom(Vector3 pos) => pos.Y < Map.FloorY(Sixteen.Level) - Drop + 26f && Mathf.Abs(pos.X - GlobalPosition.X) < 12f && Mathf.Abs(pos.Z - GlobalPosition.Z) < 12f;

    void Begin(Player p, float th)
    {
        Riding = true;
        p.Riding = true;
        p.Velocity = Vector3.Zero;
        Theta = th;
        _speed = 1.0f;
        _run = 0;
        _blend = 0;
        _from = p.GlobalPosition;
        _joint = Mathf.FloorToInt(th / (Mathf.Pi / 4));
        _nextShot = 0;
        while (_nextShot < ShotTurns.Length && ShotTurns[_nextShot] * Mathf.Tau < th) _nextShot++;
        // turn to face the way it goes
        float want = -(th + Mathf.Pi / 2);
        _turn = Mathf.Wrap(want - p.Rotation.Y, -Mathf.Pi, Mathf.Pi);
        if (!_rush.Playing) _rush.Play();
        Sfx.Flat(Sfx.Pick("slide_clack", 2), -6f, 0.8f, "World");
    }

    /// <summary>Stops the ride where it is (the player has been taken somewhere else).</summary>
    public void Stop()
    {
        Riding = false;
        if (Player.I != null) Player.I.Riding = false;
    }

    public override void _PhysicsProcess(double delta)
    {
        var p = Player.I;
        if (p == null) return;
        float dt = (float)delta;
        var local = p.GlobalPosition - GlobalPosition;
        float flat = new Vector2(local.X, local.Z).Length();

        // nothing down here is drawn, or thinks, unless somebody is near the shaft
        bool near = flat < 40f && local.Y < 9f && local.Y > -Drop - 6f;
        if (_deep.Visible != near)
        {
            _deep.Visible = near;
            _deep.ProcessMode = near ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
        }
        if (near)
            foreach (var lamp in _lamps)
                lamp.Visible = Mathf.Abs(lamp.Position.Y - local.Y) < 14f;

        float loud = Riding ? Mathf.Lerp(-22f, -6f, Mathf.Clamp(_speed / TopSpeed, 0, 1)) : -50f;
        _rush.VolumeDb = Mathf.MoveToward(_rush.VolumeDb, loud, dt * 60f);
        _rush.PitchScale = 0.8f + 0.25f * Mathf.Clamp(_speed / TopSpeed, 0, 1);
        if (!Riding && _rush.Playing && _rush.VolumeDb <= -49f) _rush.Stop();

        if (!Riding)
        {
            if (Game.State == GameState.Menu) return;
            var start = Seat(T0 + 0.3f);
            // getting on: you walk onto the top of it
            if (local.Y > -0.6f && local.Y < 0.7f && new Vector2(local.X - start.X, local.Z - start.Z).Length() < 0.6f) Begin(p, T0 + 0.3f);
            // or you are in the shaft some other way, in which case you are on it now
            else if (local.Y < -1.2f && local.Y > -(Drop - 3.3f) && flat < ShaftR + 0.3f) Begin(p, ThetaAt(local.Y));
            return;
        }
        if (Game.State == GameState.Paused && Game.Main.Net.PeerCount == 0) return;

        float before = Theta;
        if (Theta < TEnd)
        {
            // it lets go of you slowly, and holds you back at the very end
            float to = Theta > T1 ? Mathf.Lerp(TopSpeed, 2.2f, (Theta - T1) / EaseOut) : TopSpeed;
            _speed = Mathf.MoveToward(_speed, to, (Theta > T1 ? 6f : 1.7f) * dt);
            Theta += _speed * dt / Mathf.Sqrt(Rc * Rc + K * K);
        }
        else
        {
            _speed = Mathf.MoveToward(_speed, 0.9f, 3.5f * dt);
            _run += _speed * dt;
        }
        _blend = Mathf.Min(1, _blend + dt / 0.4f);
        var seat = GlobalPosition + Seat(Theta, _run) + Vector3.Up * 0.06f;
        p.GlobalPosition = _from.Lerp(seat, _blend * _blend * (3 - 2 * _blend));
        p.Velocity = Vector3.Zero;
        float swing = -(Mathf.Min(Theta, TEnd) - Mathf.Min(before, TEnd));
        float ease = _turn * (1 - Mathf.Exp(-dt * 4f));
        _turn -= ease;
        p.RotateY(swing + ease);

        // the joints in the sheet go by under you
        int joint = Mathf.FloorToInt(Theta / (Mathf.Pi / 4));
        if (joint != _joint && Theta < TEnd)
        {
            _joint = joint;
            Sfx.Flat(Sfx.Pick("slide_clack", 2), -13f, (float)GD.RandRange(0.9, 1.1), "World");
            p.Shake(0.07f);
        }

        // somebody, somewhere across the shaft, tries again
        if (_nextShot < ShotTurns.Length && Theta >= ShotTurns[_nextShot] * Mathf.Tau)
        {
            _nextShot++;
            _burstLeft = 2 + (int)(GD.Randi() % 3);
            _burst = 0;
        }
        if (_burstLeft > 0 && (_burst -= dt) <= 0)
        {
            _burst = (float)GD.RandRange(0.09, 0.2);
            _burstLeft--;
            Miss(p);
        }

        if (Theta >= TEnd && _run >= Run - 0.25f)
        {
            Riding = false;
            p.Riding = false;
            Sfx.Flat(Sfx.Pick("thud", 2), -8f, 1.1f, "World");
        }
    }

    /// <summary>One round from the far side of the shaft, a little below, that goes past your head and into the wall behind you.</summary>
    void Miss(Player p)
    {
        ShotsFired++;
        float th = Theta + (float)GD.RandRange(2.0, 3.6);
        var from = GlobalPosition + At(ShaftR - 0.15f, th, SurfaceY(Theta) - (float)GD.RandRange(1.0, 3.2));
        var head = p.Cam.GlobalPosition;
        // where your head will be in a moment, and then not quite there
        var ahead = Tangent(Theta) * 0.9f;
        var off = new Vector3((float)GD.RandRange(-1, 1), (float)GD.RandRange(0.2, 1), (float)GD.RandRange(-1, 1)).Normalized() * (float)GD.RandRange(0.35, 0.6);
        var past = head + ahead + off;
        var dir = (past - from).Normalized();
        var to = past + dir * 7f;
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(past, to, 1));
        Vector3 normal = -dir;
        if (hit.Count > 0)
        {
            to = hit["position"].AsVector3();
            normal = hit["normal"].AsVector3();
        }
        else
        {
            // the wall of the shaft, which is drawn but is not there to be walked into
            var rel = past - GlobalPosition;
            var d2 = new Vector2(dir.X, dir.Z);
            var p2 = new Vector2(rel.X, rel.Z);
            float a = d2.LengthSquared(), b = 2 * p2.Dot(d2), c = p2.LengthSquared() - ShaftR * ShaftR;
            float disc = b * b - 4 * a * c;
            if (a > 1e-5f && disc > 0)
            {
                float s = (-b + Mathf.Sqrt(disc)) / (2 * a);
                to = past + dir * s;
                var n = GlobalPosition - to;
                normal = new Vector3(n.X, 0, n.Z).Normalized();
            }
        }
        Tracer.Fire(from, to, 5f);
        Sfx.At(from, Sfx.Pick(GD.Randf() < 0.5f ? "shot" : "turret_shot", GD.Randf() < 0.5f ? 2 : 2), 7f, (float)GD.RandRange(0.92, 1.06), 22f, 8000f);
        Sfx.Flat(Sfx.Pick("whizz", 2), -3f, (float)GD.RandRange(0.9, 1.15), "World");
        p.Gun.Strike(to, normal, _deep);
        if (GD.Randf() < 0.6f) Sfx.At(to, Sfx.Pick("ricochet", 2), 2f, (float)GD.RandRange(0.9, 1.15), 12f, 9000f);
        p.Shake(0.16f);
        Ambience.I?.Startle();
    }
}
