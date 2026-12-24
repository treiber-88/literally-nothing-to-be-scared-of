using System;
using Godot;

namespace Nothing;

/// <summary>
/// The laboratory's assistant, on -23: the one that has been running across the far end of the halls all the way down.
/// It is the shape of a person and a head taller, its arms are too long, and somebody gave it a gun. It is kept behind
/// the door with the skull on it, standing in a frame on the wall, until it sees someone. Then it does not stand still
/// for longer than it takes to aim: it runs, stops, raises its arm, fires, and runs again. It does not leave its room.
/// While it is working, it holds the lock on the door to the stair.
/// </summary>
public partial class Robot : CharacterBody3D
{
    /// <summary>Its damage is kept with the turrets'. Thirty pistol rounds, or fifteen from the rifle; its head counts double.</summary>
    public const int Id = 2000, FullHp = 30, RifleDamage = 2, BombDamage = 8, Level = Under.Third;
    public static Robot I;
    public static readonly Vector3I DockCell = new(6, 17, Level), ExitDoor = new(6, 21, Level);
    /// <summary>The room it keeps to.</summary>
    public const int X0 = 6, X1 = 14, Y0 = 14, Y1 = 20;
    public enum Mode { Asleep, Waking, Run, Aim, Fire, Rest, Watch, Dead }

    // art/build_kit.py has to agree with these
    const float Hip = 1.06f, Thigh = 0.50f, Upper = 0.44f, ShoulderOut = 0.25f, ShoulderUp = 0.62f, Neck = 0.76f, HipOut = 0.115f;
    static readonly Vector3 MuzzleAt = new(0, -0.76f, -0.075f);
    const float Speed = 5.6f, Hurry = 6.6f, WakeFor = 1.7f, SeeFor = 24f;
    /// <summary>Test hook: it stands where it was put and does nothing.</summary>
    public bool Held;

    public int Hp = FullHp;
    public Mode State = Mode.Asleep;
    public int ShotsFired;
    public bool Alive => Hp > 0;

    uint _layer;
    Node3D _rig, _hips, _waist, _neck, _muzzle;
    readonly Node3D[] _hip = new Node3D[2], _knee = new Node3D[2], _shoulder = new Node3D[2], _elbow = new Node3D[2];
    readonly TurretBody[] _bodies = new TurretBody[3];
    StandardMaterial3D _visor;
    OmniLight3D _glow, _flashLight;
    Vector3 _aimAt, _lastSeen, _to, _wasAt, _netPos;
    bool _sees, _netSet;
    float _age, _look, _timer, _blind, _stuck, _faceTo, _faceRate = 6f, _phase, _go, _raise, _kick, _flinch, _flinchSide = 1, _awake, _elev, _fall, _flash, _spark, _send, _netYaw, _lost;
    int _shots;

    static bool Puppet => Game.Main.Net.Joined;
    bool Hurt => Hp * 2 <= FullHp;
    Vector3 Chest => GlobalPosition + Vector3.Up * 1.45f;
    Vector3 Eye => GlobalPosition + Vector3.Up * 1.92f;
    static Vector3 Home => Map.Center(DockCell.X, DockCell.Y, Level) + new Vector3(-Map.Cell / 2 + 0.12f + 0.32f, 0, 0);
    const float HomeYaw = -Mathf.Pi / 2;   // it faces the door it will be seen through

    public override void _Ready()
    {
        I = this;
        _layer = World.LayerOf(Level);
        CollisionLayer = 0;
        CollisionMask = 1;
        MotionMode = MotionModeEnum.Floating;
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.28f, Height = 1.9f }, Position = new Vector3(0, 0.97f, 0) });

        _rig = new Node3D();
        AddChild(_rig);
        _hips = new Node3D { Position = new Vector3(0, Hip, 0) };
        _rig.AddChild(_hips);
        _waist = new Node3D();
        _hips.AddChild(_waist);
        Piece(_waist, "robot_torso");
        _neck = new Node3D { Position = new Vector3(0, Neck, 0.01f) };
        _waist.AddChild(_neck);
        var head = Piece(_neck, "robot_head");
        _visor = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.07f, 0.08f), EmissionEnabled = true, Emission = new Color(0.70f, 0.88f, 1.0f), EmissionEnergyMultiplier = 0, Roughness = 0.2f };
        int strip = Kit.SurfaceOf("robot_head", "visor");
        if (strip >= 0) head.SetSurfaceOverrideMaterial(strip, _visor);
        _glow = new OmniLight3D { Position = new Vector3(0, 0.13f, -0.22f), LightColor = new Color(0.70f, 0.88f, 1.0f), LightEnergy = 0, OmniRange = 3.4f, LightVolumetricFogEnergy = 4f, LightCullMask = _layer | World.HandLayer };
        _neck.AddChild(_glow);
        for (int k = 0; k < 2; k++)
        {
            float side = k == 0 ? -1 : 1;   // 0: its left. 1: its right, which is the one with the gun in it.
            _shoulder[k] = new Node3D { Position = new Vector3(side * ShoulderOut, ShoulderUp, 0.005f) };
            _waist.AddChild(_shoulder[k]);
            Piece(_shoulder[k], "robot_upper_arm");
            _elbow[k] = new Node3D { Position = new Vector3(0, -Upper, 0) };
            _shoulder[k].AddChild(_elbow[k]);
            Piece(_elbow[k], k == 1 ? "robot_forearm_gun" : "robot_forearm");
            _hip[k] = new Node3D { Position = new Vector3(side * HipOut, 0, 0) };
            _hips.AddChild(_hip[k]);
            Piece(_hip[k], "robot_thigh");
            _knee[k] = new Node3D { Position = new Vector3(0, -Thigh, 0) };
            _hip[k].AddChild(_knee[k]);
            Piece(_knee[k], "robot_shin");
        }
        _muzzle = new Node3D { Position = MuzzleAt };
        _elbow[1].AddChild(_muzzle);
        _flashLight = new OmniLight3D { LightColor = new Color(1, 0.82f, 0.55f), LightEnergy = 5f, OmniRange = 10f, LightCullMask = _layer | World.HandLayer, Visible = false };
        _muzzle.AddChild(_flashLight);

        // what a bullet finds: the legs, the chest, and the head
        (Vector3 size, Vector3 at, bool head)[] parts =
        {
            (new Vector3(0.36f, 1.04f, 0.30f), new Vector3(0, 0.54f, 0), false), (new Vector3(0.56f, 0.78f, 0.34f), new Vector3(0, 1.44f, 0), false), (new Vector3(0.24f, 0.28f, 0.27f), new Vector3(0, 1.95f, 0), true),
        };
        for (int i = 0; i < parts.Length; i++)
        {
            _bodies[i] = new TurretBody { Robot = this, Head = parts[i].head, CollisionLayer = 1, CollisionMask = 0 };
            _bodies[i].AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = parts[i].size }, Position = parts[i].at });
            AddChild(_bodies[i]);
            AddCollisionExceptionWith(_bodies[i]);
        }

        if (World.I.TurretHp.TryGetValue(Id, out int hp)) Hp = hp;
        Stand();
        if (Hp <= 0) Die(false);
    }

    public override void _ExitTree()
    {
        if (I == this) I = null;
    }

    MeshInstance3D Piece(Node3D parent, string name)
    {
        var m = Kit.Make(name);
        m.Layers = _layer;
        parent.AddChild(m);
        return m;
    }

    /// <summary>In its frame, switched off, as it was found.</summary>
    void Stand()
    {
        State = Mode.Asleep;
        Position = Home;
        Rotation = new Vector3(0, HomeYaw, 0);
        _faceTo = HomeYaw;
        _wasAt = Position;
        _sees = false;
        _awake = _raise = _go = _fall = 0;
        _rig.Position = Vector3.Zero;
        _rig.Rotation = Vector3.Zero;
        foreach (var b in _bodies) b.CollisionLayer = 1;
        Pose(0, 0);
    }

    /// <summary>The game has been loaded, or the host has said how things are.</summary>
    public void Reload()
    {
        int hp = World.I.TurretHp.TryGetValue(Id, out int h) ? h : FullHp;
        if (hp == Hp && (Hp > 0) == (State != Mode.Dead)) return;
        Hp = hp;
        if (Hp <= 0) Die(false);
        else Stand();
    }

    // ------------------------------------------------------------------ what it sees
    Godot.Collections.Array<Rid> Mine()
    {
        var a = new Godot.Collections.Array<Rid>();
        foreach (var b in _bodies) a.Add(b.GetRid());
        return a;
    }

    bool Sight(Vector3 from, Vector3 to)
    {
        var q = PhysicsRayQueryParameters3D.Create(from, to, 1);
        q.Exclude = Mine();
        return GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }

    /// <summary>Could it walk straight from one place to the other?</summary>
    bool Clear(Vector3 from, Vector3 to)
    {
        foreach (float h in new[] { 0.35f, 1.3f })
            if (!Sight(from + Vector3.Up * h, to + Vector3.Up * h)) return false;
        return true;
    }

    void Look()
    {
        _sees = false;
        if (Turret.Blind) return;
        // (the air down here is thick: it sees about as far as anybody else does, except from its frame, where it is waiting for the door)
        float best = State == Mode.Asleep ? 34f : SeeFor;
        var eye = Eye;
        var player = Player.I;
        void Try(Vector3 feet)
        {
            var chest = feet + Vector3.Up * 1.15f;
            float far = eye.DistanceTo(chest);
            if (far >= best || Mathf.Abs(feet.Y - GlobalPosition.Y) > 2.5f || !Sight(eye, chest)) return;
            _sees = true;
            _aimAt = chest;
            best = far;
        }
        if (player != null && Game.State != GameState.Menu) Try(player.GlobalPosition);
        foreach (var mate in Game.Main.Net.Others) Try(mate.GlobalPosition);
        if (_sees) _lastSeen = _aimAt - Vector3.Up * 1.15f;
    }

    // ------------------------------------------------------------------ every frame
    public override void _PhysicsProcess(double delta)
    {
        if (World.I == null) return;
        float dt = (float)delta;
        _age += dt;
        if (_flash > 0 && (_flash -= dt) <= 0) _flashLight.Visible = false;
        var player = Player.I;
        bool here = player != null && Mathf.Abs(player.GlobalPosition.Y - GlobalPosition.Y) < 9f;
        Visible = here;
        if (State == Mode.Dead)
        {
            if (_fall < 3f)
            {
                _fall += dt;
                Pose(0, dt);
            }
            if (here && (_spark -= dt) < 0)
            {
                _spark = (float)GD.RandRange(2.5, 9.0);
                if (player.GlobalPosition.DistanceTo(GlobalPosition) < 14f) Turret.SparksAt(_waist.GlobalPosition + Vector3.Up * 0.1f, 5);
            }
            return;
        }
        if (Game.State == GameState.Paused && Game.Main.Net.PeerCount == 0) return;
        if (!here && Game.Main.Net.PeerCount == 0) return;
        if (Puppet)
        {
            Mirror(dt);
            return;
        }
        if (Held)
        {
            Pose(0, dt);
            return;
        }

        if ((_look -= dt) < 0)
        {
            _look = 0.1f;
            Look();
        }
        _lost = _sees ? 0 : _lost + dt;
        switch (State)
        {
            case Mode.Asleep:
                if (_sees) Wake();
                break;
            case Mode.Waking:
                _timer -= dt;
                // the last of it is spent stepping down out of the frame
                if (_timer < 0.8f) Step(Home + new Vector3(1.5f, 0, 0), 1.9f, dt);
                if (_timer <= 0) BeginAim();
                break;
            case Mode.Aim:
                Face(_sees ? _aimAt : _lastSeen, 9f);
                if (_sees)
                {
                    _blind = 0;
                    _timer -= dt;
                    if (_timer <= 0 && _raise > 0.95f && Mathf.Abs(Mathf.AngleDifference(Rotation.Y, _faceTo)) < 0.12f)
                    {
                        State = Mode.Fire;
                        _shots = Hurt ? 4 : 3;
                        _timer = 0;
                    }
                }
                else if ((_blind += dt) > 0.6f && !PickSpot(true)) State = Mode.Watch;   // whoever it was has gone where it cannot follow
                break;
            case Mode.Fire:
                Face(_aimAt, 9f);
                if ((_timer -= dt) > 0) break;
                if (_shots-- > 0 && _sees)
                {
                    Fire();
                    _timer = 0.13f;
                }
                else
                {
                    State = Mode.Rest;
                    _timer = Hurt ? 0.12f : 0.3f;
                }
                break;
            case Mode.Rest:
                if ((_timer -= dt) <= 0 && !PickSpot(false)) BeginAim();
                break;
            case Mode.Run:
                _timer -= dt;
                if (Step(_to, Hurt ? Hurry : Speed, dt) || _timer <= 0 || _stuck > 0.4f) BeginAim();
                break;
            case Mode.Watch:
                Face(_lastSeen, 3f);
                if (_sees) BeginAim();
                else if (_lost > 6f && GlobalPosition.DistanceTo(Centre) > 2.5f) Step(Centre, 2.2f, dt);   // back to the middle of its room, to wait
                break;
        }

        Position = new Vector3(Position.X, Map.FloorY(Level), Position.Z);
        float moved = new Vector2(GlobalPosition.X - _wasAt.X, GlobalPosition.Z - _wasAt.Z).Length();
        _wasAt = GlobalPosition;
        _stuck = State == Mode.Run && moved < 1.0f * dt ? _stuck + dt : 0;
        Rotation = new Vector3(0, Mathf.RotateToward(Rotation.Y, _faceTo, _faceRate * dt), 0);
        if (_sees)
        {
            var d = _aimAt - (GlobalPosition + Vector3.Up * (Hip + ShoulderUp));
            _elev = Mathf.Lerp(_elev, Mathf.Clamp(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()), -0.7f, 0.7f), 1 - Mathf.Exp(-dt * 14f));
        }
        Pose(moved, dt);
        // hurt badly, it lets everybody know
        if (Hurt && here && (_spark -= dt) < 0)
        {
            _spark = (float)GD.RandRange(0.8, 2.6);
            Turret.SparksAt(_waist.GlobalPosition + Vector3.Up * 0.35f, 4);
        }
        Tell(dt);
    }

    static Vector3 Centre => Map.Center((X0 + X1) / 2, (Y0 + Y1) / 2, Level);

    void Wake()
    {
        State = Mode.Waking;
        _timer = WakeFor;
        Sfx.At(Chest, "robot_wake", 4f, 1f, 14f);
    }

    void BeginAim()
    {
        State = Mode.Aim;
        _timer = Hurt ? 0.34f : 0.5f;
        _blind = 0;
    }

    void Face(Vector3 at, float rate)
    {
        var d = at - GlobalPosition;
        if (new Vector2(d.X, d.Z).LengthSquared() < 0.01f) return;
        _faceTo = Mathf.Atan2(-d.X, -d.Z);
        _faceRate = rate;
    }

    /// <summary>One frame's worth of going there. True when it has arrived.</summary>
    bool Step(Vector3 to, float speed, float dt)
    {
        var d = to - GlobalPosition;
        d.Y = 0;
        float far = d.Length();
        if (far < 0.35f) return true;
        Face(to, 14f);
        Velocity = d / far * Mathf.Min(speed, far / dt);
        MoveAndSlide();
        return false;
    }

    /// <summary>
    /// Somewhere else in its room to stand: not next to whoever it is shooting at, a clear run from where it is,
    /// and for preference across their line of sight and with a view of them when it gets there.
    /// </summary>
    bool PickSpot(bool needSight)
    {
        var threat = _lastSeen;
        var toThreat = threat - GlobalPosition;
        toThreat.Y = 0;
        float bestScore = -1;
        var best = Vector3.Zero;
        for (int k = 0; k < 16; k++)
        {
            int cx = GD.RandRange(X0, X1), cy = GD.RandRange(Y0, Y1);
            if (Array.IndexOf(Under.Columns, new Vector3I(cx, cy, Level)) >= 0) continue;
            var p = Map.Center(cx, cy, Level) + new Vector3((float)GD.RandRange(-0.7, 0.7), 0, (float)GD.RandRange(-0.7, 0.7));
            var d = p - GlobalPosition;
            d.Y = 0;
            float far = d.Length();
            if (far < 4f || far > 18f) continue;
            float off = new Vector2(p.X - threat.X, p.Z - threat.Z).Length();
            if (off < 5f || (needSight && off > SeeFor - 4f)) continue;
            if (!Clear(GlobalPosition, p)) continue;
            bool sight = Sight(p + Vector3.Up * 1.9f, threat + Vector3.Up * 1.15f);
            if (needSight && !sight) continue;
            float across = toThreat.Length() > 0.5f ? Mathf.Abs((d / far).Cross(toThreat.Normalized()).Y) : 0.5f;
            float score = GD.Randf() * 0.7f + (sight ? 1f : 0f) + across * 0.8f + 0.7f * Mathf.Clamp(1 - Mathf.Abs(off - 11f) / 11f, 0, 1);   // and near enough to be seen coming
            if (score <= bestScore) continue;
            bestScore = score;
            best = p;
        }
        if (bestScore < 0) return false;
        _to = best;
        State = Mode.Run;
        _timer = 4f;
        _stuck = 0;
        return true;
    }

    // ------------------------------------------------------------------ the gun
    void Fire()
    {
        var from = _muzzle.GlobalPosition;
        var aim = (_aimAt - from).Normalized();
        var side = aim.Cross(Vector3.Up).Normalized();
        float spread = Hurt ? 0.030f : 0.036f;
        var dir = (aim + side * (float)GD.Randfn(0, spread) + side.Cross(aim) * (float)GD.Randfn(0, spread)).Normalized();
        Game.Main.Net.SendRobotShot(dir);
        Shot(dir);
    }

    /// <summary>One round, on this machine: the flash and the noise, and whether it was this machine's player it found.</summary>
    public void Shot(Vector3 dir)
    {
        if (State == Mode.Dead) return;
        ShotsFired++;
        _kick = 1;
        _flash = 0.05f;
        _flashLight.Visible = true;
        var from = _muzzle.GlobalPosition;
        Sfx.At(from, Sfx.Pick("robot_shot", 2), 4f, (float)GD.RandRange(0.95, 1.05), 20f, 7000f);
        var q = PhysicsRayQueryParameters3D.Create(from, from + dir * 60f, 1);
        q.Exclude = Mine();
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
        float reach = hit.Count > 0 ? from.DistanceTo(hit["position"].AsVector3()) : 60f;
        var player = Player.I;
        if (player == null) return;
        if (Turret.BodyHit(from, dir, player.GlobalPosition, reach) >= 0)
        {
            Game.Main.Hurt(9, from);
            return;
        }
        foreach (var mate in Game.Main.Net.Others)
            if (Turret.BodyHit(from, dir, mate.GlobalPosition, reach) >= 0) return;
        if (hit.Count > 0) player.Gun.Strike(hit["position"].AsVector3(), hit["normal"].AsVector3(), hit["collider"].AsGodotObject() as Node3D);
    }

    // ------------------------------------------------------------------ being shot
    public void Damage(int amount, bool mine)
    {
        if (Hp <= 0) return;
        SetHp(Hp - amount);
        if (!mine) return;
        Game.Main.Net.SendTurret(Id, Hp);
        if (Hp <= 0) Achievements.Unlock(Achievements.Assistant);
        else if (Player.I != null && !Puppet && !_sees) _lastSeen = Player.I.GlobalPosition;   // it knows where that came from
    }

    public void SetHp(int hp)
    {
        if (Hp <= 0) return;
        Hp = Mathf.Max(0, hp);
        World.I.TurretHp[Id] = Hp;
        Turret.SparksAt(Chest, Hp <= 0 ? 40 : 8);
        _flinch = 1;
        _flinchSide = GD.Randf() < 0.5f ? -1 : 1;
        if (Hp <= 0) Die(true);
        else if (State == Mode.Asleep && !Puppet) Wake();
    }

    void Die(bool loudly)
    {
        bool was = State != Mode.Dead;
        State = Mode.Dead;
        _sees = false;
        Velocity = Vector3.Zero;
        _flashLight.Visible = false;
        foreach (var b in _bodies) b.CollisionLayer = 0;   // what is left of it is on the floor, and is not in anybody's way
        if (!loudly)
        {
            // found already down: a little way out from its frame, where it would have got to
            Position = Home + new Vector3(4.5f, 0, 0.8f);
            Rotation = new Vector3(0, HomeYaw + 0.4f, 0);
            _fall = 3f;
            Pose(0, 0);
            return;
        }
        if (!was) return;
        _fall = 0;
        Sfx.At(Chest, "robot_die", 6f, 1f, 16f);
        var player = Player.I;
        if (player != null && Map.LevelOf(player.GlobalPosition.Y) == Level) Game.Hud?.Flash("It goes down, and stays down. Across the room, a lock lets go.");
    }

    // ------------------------------------------------------------------ how it stands
    /// <summary>Put every joint where it should be. `moved`: how far it went this frame.</summary>
    void Pose(float moved, float dt)
    {
        if (State == Mode.Dead)
        {
            Fallen();
            return;
        }
        float speed = dt > 0 ? moved / dt : 0;
        _go = Mathf.Lerp(_go, Mathf.Clamp(speed / 4.5f, 0, 1), 1 - Mathf.Exp(-dt * 10f));
        float was = _phase;
        _phase += moved * 2.9f;
        // a foot comes down every half turn
        if (_go > 0.3f && Visible && Mathf.Floor(_phase / Mathf.Pi) != Mathf.Floor(was / Mathf.Pi))
            Sfx.At(GlobalPosition + Vector3.Up * 0.1f, Sfx.Pick("robot_step", 3), -2f, (float)GD.RandRange(0.94, 1.08), 8f, 5000f);
        bool aiming = State == Mode.Aim || State == Mode.Fire;
        _raise = Mathf.MoveToward(_raise, aiming ? 1 : 0, dt * (aiming ? 3.4f : 2.4f));
        _kick = Mathf.MoveToward(_kick, 0, dt * 10f);
        _flinch = Mathf.MoveToward(_flinch, 0, dt * 3.5f);
        _awake = Mathf.MoveToward(_awake, State == Mode.Asleep ? 0 : 1, dt / 1.3f);
        float s = Mathf.Sin(_phase), c = Mathf.Cos(_phase), slump = 1 - _awake;
        float breath = Mathf.Sin(_age * 1.7f) * 0.012f * _awake * (1 - _go);

        _rig.Position = Vector3.Zero;
        _rig.Rotation = Vector3.Zero;
        _hips.Position = new Vector3(0, Hip + Mathf.Abs(c) * 0.05f * _go - 0.012f * slump, 0);
        _waist.Rotation = new Vector3(-0.32f * _go - 0.10f * slump + 0.18f * _flinch + breath, 0.10f * s * _go, 0.20f * _flinch * _flinchSide);
        _neck.Rotation = new Vector3(-0.55f * slump + 0.26f * _go + _elev * 0.5f * _awake, 0, 0);
        for (int k = 0; k < 2; k++)
        {
            float sg = k == 0 ? 1 : -1;
            _hip[k].Rotation = new Vector3(0.85f * s * sg * _go, 0, -sg * 0.02f);
            _knee[k].Rotation = new Vector3(-(0.05f + (0.2f + 1.1f * Mathf.Max(0, -c * sg)) * _go), 0, 0);
        }
        // its left arm swings, or hangs; its right has the gun in it, and when that comes up it points where the gun is to go
        _shoulder[0].Rotation = new Vector3((-0.8f * s + 0.3f) * _go + 0.04f, 0, -0.07f - 0.10f * _raise);
        _elbow[0].Rotation = new Vector3(0.12f + 0.9f * _go + 0.25f * _raise, 0, 0);
        float swing = (0.8f * s + 0.3f) * _go + 0.04f;
        float level = Mathf.Pi / 2 + _elev + 0.10f * _kick;
        _shoulder[1].Rotation = new Vector3(Mathf.Lerp(swing, level, Ease(_raise)), 0, 0.07f * (1 - _raise));
        _elbow[1].Rotation = new Vector3(Mathf.Lerp(0.12f + 0.9f * _go, 0, Ease(_raise)), 0, 0);

        float bright = _awake * _awake * (2.6f + (Hurt ? 1.6f * Mathf.Sin(_age * 31f) * Mathf.Sin(_age * 7.3f) : 0)) + 4f * _kick;
        _visor.EmissionEnergyMultiplier = Mathf.Max(0, bright) * 1.6f;
        _glow.LightEnergy = Mathf.Max(0, bright) * 0.22f;
    }

    static float Ease(float t) => t * t * (3 - 2 * t);

    /// <summary>Shot to pieces: its knees go, and then the rest of it goes forward onto its face.</summary>
    void Fallen()
    {
        float kneel = Ease(Mathf.Clamp(_fall / 0.45f, 0, 1)), down = Ease(Mathf.Clamp((_fall - 0.35f) / 0.6f, 0, 1));
        float bent = kneel * (1 - down);
        float thigh = 1.0f * bent, knee = -2.0f * bent;
        _rig.Rotation = new Vector3(-Mathf.Pi / 2 * down, 0, 0.10f * down);
        _rig.Position = new Vector3(0, 0.13f * down, 0);
        _hips.Position = new Vector3(0, Thigh * Mathf.Cos(thigh) + (Hip - Thigh) * Mathf.Cos(knee + thigh), 0);
        _waist.Rotation = new Vector3(-0.25f * bent, 0.15f * down, 0);
        _neck.Rotation = new Vector3(-0.5f * kneel + 0.75f * down, 0.6f * down, 0);
        for (int k = 0; k < 2; k++)
        {
            float sg = k == 0 ? 1 : -1;
            _hip[k].Rotation = new Vector3(thigh + 0.10f * down * sg, 0, -sg * (0.02f + 0.14f * down));
            _knee[k].Rotation = new Vector3(knee - (k == 0 ? 0.5f : 0.08f) * down, 0, 0);
        }
        _shoulder[0].Rotation = new Vector3(0.5f * kneel + 0.4f * down, 0, -0.07f - 0.55f * down);
        _elbow[0].Rotation = new Vector3(0.3f + 0.9f * down, 0, 0);
        _shoulder[1].Rotation = new Vector3(Mathf.Lerp(Mathf.Pi / 2 * _raise, 2.6f, down), 0, 0.07f + 0.30f * down);
        _elbow[1].Rotation = new Vector3(0.25f * down, 0, 0);
        // the light in its face does not go out all at once
        float bright = _fall < 1.1f ? 2.6f * (1 - _fall / 1.1f) * (Mathf.Sin(_fall * 47f) > -0.2f ? 1 : 0.1f) : 0;
        _visor.EmissionEnergyMultiplier = bright * 1.6f;
        _glow.LightEnergy = bright * 0.22f;
    }

    // ------------------------------------------------------------------ two machines
    void Tell(float dt)
    {
        if ((_send -= dt) > 0 || Game.Main.Net.PeerCount == 0) return;
        _send = 0.066f;
        Game.Main.Net.SendRobot(GlobalPosition, Rotation.Y, _elev, (int)State);
    }

    /// <summary>On a guest's machine: where the host says it is, and what it is doing.</summary>
    public void Told(Vector3 pos, float yaw, float elev, int state)
    {
        if (State == Mode.Dead) return;
        _netPos = pos;
        _netYaw = yaw;
        _elev = elev;
        _netSet = true;
        var to = (Mode)state;
        if (to == Mode.Dead) return;   // that comes with its damage, not with where it is
        if (to == Mode.Waking && State == Mode.Asleep) Sfx.At(Chest, "robot_wake", 4f, 1f, 14f);
        State = to;
    }

    void Mirror(float dt)
    {
        if (!_netSet)
        {
            Pose(0, dt);
            return;
        }
        var was = GlobalPosition;
        GlobalPosition = was.Lerp(_netPos, 1 - Mathf.Exp(-dt * 14f));
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, _netYaw, 1 - Mathf.Exp(-dt * 14f)), 0);
        Pose(new Vector2(GlobalPosition.X - was.X, GlobalPosition.Z - was.Z).Length(), dt);
    }

    /// <summary>Test hook: awake, and standing there.</summary>
    public void Place(Vector3 at, float yaw)
    {
        GlobalPosition = at;
        Rotation = new Vector3(0, yaw, 0);
        _faceTo = yaw;
        _wasAt = at;
        if (State == Mode.Asleep) { State = Mode.Watch; _awake = 1; }
    }
}
