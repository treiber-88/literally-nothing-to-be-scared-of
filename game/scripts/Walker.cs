using System;
using System.Collections.Generic;
using Godot;

namespace Nothing;

/// <summary>
/// The turrets that walk. A smaller head of the kind the tripods carry, on two legs that bend the wrong way.
/// Each has a length of hall it goes up and down. It goes to whatever it hears, and after whoever it sees for
/// as long as it can see them. It has no hands: a shut door stops it.
/// </summary>
public partial class Walker : CharacterBody3D
{
    /// <summary>Where each one walks: its level, the cell it starts in, and the cell at the other end of its beat.</summary>
    public static readonly (int level, Vector2I home, Vector2I far)[] Posts =
    {
        (11, new(8, 11), new(26, 11)), (11, new(17, 20), new(26, 22)), (11, new(6, 5), new(15, 3)), (Cistern.Bottom2, new(8, 18), new(6, 17)),
        (Twenty.Level, new(6, 10), new(26, 10)), (Twenty.Level, new(28, 5), new(28, 15)), (Twenty.Level, new(6, 3), new(26, 3)), (Twenty.Level, new(4, 6), new(4, 20)),
        // -21
        (Under.First, new(8, 3), new(28, 3)), (Under.First, new(6, 6), new(6, 20)), (Under.First, new(18, 5), new(18, 20)), (Under.First, new(8, 12), new(28, 12)),
        // -22: four, and three more on the way round to the doors
        (Under.Second, new(6, 3), new(16, 3)), (Under.Second, new(4, 5), new(4, 20)), (Under.Second, new(6, 10), new(16, 10)), (Under.Second, new(6, 22), new(16, 22)),
        (Under.Second, new(22, 5), new(22, 11)), (Under.Second, new(23, 4), new(28, 4)), (Under.Second, new(29, 5), new(29, 8)),
        // -23
        (Under.Third, new(6, 3), new(27, 3)), (Under.Third, new(6, 12), new(14, 12)), (Under.Third, new(16, 14), new(16, 21)), (Under.Third, new(8, 22), new(20, 22)),
        // and four more of them on -23
        (Under.Third, new(29, 5), new(29, 20)), (Under.Third, new(4, 5), new(4, 20)), (Under.Third, new(18, 12), new(28, 12)), (Under.Third, new(16, 4), new(16, 11)),
        // -24: ten
        (Tall.Level, new(17, 24), new(27, 24)), (Tall.Level, new(4, 6), new(4, 19)), (Tall.Level, new(15, 7), new(15, 18)), (Tall.Level, new(28, 6), new(28, 22)),
        (Tall.Level, new(6, 5), new(14, 5)), (Tall.Level, new(17, 5), new(27, 5)), (Tall.Level, new(6, 12), new(14, 12)), (Tall.Level, new(17, 12), new(27, 12)),
        (Tall.Level, new(6, 19), new(14, 19)), (Tall.Level, new(17, 19), new(27, 19)),
        // -25: one among the desks, and one to each stretch of the hall (which keep to the hall)
        (Last.Level, new(29, 2), new(25, 2)),
        (Last.Level, new(27, 6), new(27, 9)), (Last.Level, new(27, 11), new(27, 13)), (Last.Level, new(27, 15), new(27, 17)), (Last.Level, new(27, 19), new(27, 21)),
        (Last.Level, new(27, 23), new(25, 24)), (Last.Level, new(23, 24), new(21, 24)), (Last.Level, new(19, 24), new(17, 24)), (Last.Level, new(15, 24), new(13, 24)),
    };
    /// <summary>The one that stands in the cistern of -19, under the water, until the water is let out.</summary>
    public const int Sunk = 3;
    /// <summary>Their damage is kept with the turrets', from this number up.</summary>
    /// <summary>Six pistol rounds, or three from the rifle.</summary>
    public const int IdBase = 1000, FullHp = 6, RifleDamage = 2;
    public static readonly List<Walker> All = new();

    const float Hip = 1.10f, Thigh = 0.56f, Shin = 0.60f, Ankle = 0.09f, HeadUp = 0.36f, HeadScale = 0.55f;
    const float Stroll = 1.15f, Hurry = 2.5f, Chase = 3.4f, Sight = 26f, Near = 3.0f;
    public enum Mode { Patrol, Wait, Listen, Chase, Search, Asleep, Hunt }

    public int Index;
    /// <summary>For one that is not in Posts: where it is put, and where it goes to stand.</summary>
    public int Level = -1;
    public Vector2I Home, Far;
    /// <summary>One of the twelve on -22. It has no beat: it goes to wherever anybody is, for as long as there is a way.</summary>
    public bool Hunter;
    /// <summary>The horns have stopped: it is going back to where it came from (Home), and when it gets there it has Left.</summary>
    public bool Leaving, Left;
    float _lost;
    public int Id => IdBase + Index;
    public int Hp = FullHp;
    public Mode State = Mode.Patrol;
    public int ShotsFired;
    /// <summary>How many times it has gone after a sound, and after somebody it saw: for the tests.</summary>
    public int Heard, Spotted;

    int _level;
    uint _layer;
    Node3D _frame, _yaw, _pitch;
    readonly Node3D[] _thigh = new Node3D[2], _shin = new Node3D[2], _foot = new Node3D[2];
    readonly float[] _wasPhase = new float[2];
    TurretBody _headBody, _legBody;
    OmniLight3D _muzzle, _glow;
    StandardMaterial3D _lens;
    AudioStreamPlayer3D _servo;
    readonly List<Vector2I> _path = new();
    readonly HashSet<Vector2I> _avoid = new();
    Vector2I _goal;
    Vector3 _aimAt, _lastSeen, _netPos, _wasAt;
    bool _toFar = true, _sees, _local, _moving, _netSet;
    float _crowded, _hunt, _age, _wait, _look, _lock, _cool, _flash, _spark, _stride, _stuck, _repath, _lean, _crouch, _netYaw, _netHead, _send, _avoidFor;
    int _burst;

    public Vector3 Eye => _pitch.GlobalPosition + Vector3.Up * 0.047f;
    public bool Alive => Hp > 0;
    Vector2I Cell => Map.CellOf(GlobalPosition);
    /// <summary>On a guest's machine it is a puppet: the host says where it is and when it fires.</summary>
    static bool Puppet => Game.Main.Net.Joined;

    public override void _Ready()
    {
        if (Index < Posts.Length) (Level, Home, Far) = Posts[Index];
        var post = (level: Level, home: Home, far: Far);
        _level = post.level;
        _layer = World.LayerOf(_level);
        All.Add(this);
        CollisionLayer = 0;
        CollisionMask = 1;
        MotionMode = MotionModeEnum.Floating;
        Position = Map.Center(post.home.X, post.home.Y, _level);
        Rotation = new Vector3(0, Heading(post.far - post.home), 0);
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.30f, Height = 1.2f }, Position = new Vector3(0, 1.05f, 0) });

        _frame = new Node3D { Position = new Vector3(0, Hip, 0) };
        AddChild(_frame);
        var hub = Kit.Make("walker_hub");
        hub.Layers = _layer;
        _frame.AddChild(hub);
        for (int k = 0; k < 2; k++)
        {
            float side = k == 0 ? -1 : 1;
            _thigh[k] = new Node3D { Position = new Vector3(side * 0.26f, 0, 0) };
            _frame.AddChild(_thigh[k]);
            _shin[k] = new Node3D { Position = new Vector3(0, -Thigh, 0) };
            _thigh[k].AddChild(_shin[k]);
            _foot[k] = new Node3D { Position = new Vector3(0, -Shin, 0) };
            _shin[k].AddChild(_foot[k]);
            foreach (var (name, parent) in new[] { ("walker_thigh", _thigh[k]), ("walker_shin", _shin[k]), ("walker_foot", _foot[k]) })
            {
                var m = Kit.Make(name);
                m.Layers = _layer;
                parent.AddChild(m);
            }
        }
        _yaw = new Node3D { Position = new Vector3(0, HeadUp, 0) };
        _frame.AddChild(_yaw);
        _pitch = new Node3D();
        _yaw.AddChild(_pitch);
        var head = Kit.Make("walker_head");
        head.Layers = _layer;
        _lens = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.01f, 0.01f), EmissionEnabled = true, Emission = new Color(1, 0.06f, 0.03f), Roughness = 0.15f };
        int surface = Kit.SurfaceOf("walker_head", "lens");
        if (surface >= 0) head.SetSurfaceOverrideMaterial(surface, _lens);
        _pitch.AddChild(head);

        _headBody = new TurretBody { Walker = this, CollisionLayer = 1, CollisionMask = 0 };
        _headBody.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.40f, 0.30f, 0.58f) }, Position = new Vector3(0, 0, -0.04f) });
        _pitch.AddChild(_headBody);
        _legBody = new TurretBody { Walker = this, CollisionLayer = 1, CollisionMask = 0 };
        _legBody.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.62f, 1.15f, 0.44f) }, Position = new Vector3(0, 0.66f, 0.04f) });
        AddChild(_legBody);
        AddCollisionExceptionWith(_headBody);
        AddCollisionExceptionWith(_legBody);
        // they do not shoulder one another aside either: keeping apart is done in Walk
        foreach (var other in All)
        {
            if (other == this || !IsInstanceValid(other) || other._legBody == null) continue;
            AddCollisionExceptionWith(other._headBody);
            AddCollisionExceptionWith(other._legBody);
            other.AddCollisionExceptionWith(_headBody);
            other.AddCollisionExceptionWith(_legBody);
        }

        _muzzle = new OmniLight3D
        {
            Position = new Vector3(0.083f, -0.04f, -0.87f), LightColor = new Color(1, 0.8f, 0.5f), LightEnergy = 6f, OmniRange = 11f, LightCullMask = _layer | World.HandLayer, Visible = false,
        };
        _pitch.AddChild(_muzzle);
        _glow = new OmniLight3D
        {
            Position = new Vector3(0, 0.047f, -0.40f), LightColor = new Color(1, 0.08f, 0.04f), LightEnergy = 0.25f, OmniRange = 3f, LightCullMask = _layer | World.HandLayer,
        };
        _pitch.AddChild(_glow);
        _servo = new AudioStreamPlayer3D { Stream = Sfx.Loop("servo_loop"), Bus = "World", VolumeDb = -30f, UnitSize = 3f, MaxDistance = 24f, PitchScale = 1.3f, Position = new Vector3(0, 1.2f, 0) };
        AddChild(_servo);

        _age = Index * 2.3f;
        _goal = post.far;
        _wasAt = Position;
        _faceTo = Rotation.Y;
        if (World.I.TurretHp.TryGetValue(Id, out int hp)) Hp = hp;
        if (Index == Sunk && World.I.Water2 > 0.02f) State = Mode.Asleep;
        if (Hunter) State = Mode.Hunt;
        if (Hp <= 0) Dead(false);
        else _servo.Play();
        Pose(0, 0);
    }

    public override void _ExitTree() => All.Remove(this);

    /// <summary>The game has been loaded, or the host has said how things are: what it knew when it was made may be wrong.</summary>
    public void Reload()
    {
        if (World.I.TurretHp.TryGetValue(Id, out int hp) && hp != Hp)
        {
            Hp = hp;
            if (Hp <= 0) Dead(false);
        }
        if (Index == Sunk && Hp > 0) State = World.I.Water2 > 0.02f ? Mode.Asleep : Mode.Wait;
    }

    static float Heading(Vector2I d) => Mathf.Atan2(-d.X, -d.Y);

    // ------------------------------------------------------------------ what it hears
    /// <summary>Something made a noise at `at` that carries `reach` metres. Any of them near enough comes to see what it was.</summary>
    public static void Noise(Vector3 at, float reach)
    {
        if (World.I == null || All.Count == 0) return;
        if (Puppet)
        {
            Game.Main.Net.SendNoise(at, reach);
            return;
        }
        foreach (var w in All)
            if (IsInstanceValid(w)) w.Hear(at, reach);
    }

    void Hear(Vector3 at, float reach)
    {
        if (!Alive || State == Mode.Asleep || State == Mode.Chase || Hunter) return;
        if (Mathf.Abs(at.Y - GlobalPosition.Y) > 2.5f || at.DistanceTo(GlobalPosition) > reach) return;
        var cell = Map.CellOf(at);
        if (!Route(cell))
        {
            // it cannot get there (a door is shut): it turns and looks that way, which is all it can do
            _wait = 2.5f;
            if (State != Mode.Listen && State != Mode.Search) State = Mode.Wait;
            FaceTo(at, 10f);
            return;
        }
        if (State != Mode.Listen) Sfx.At(Eye, "turret_alert", -7f, 1.25f, 7f);
        State = Mode.Listen;
        Heard++;
    }

    // ------------------------------------------------------------------ finding its way
    bool Open(Vector2I c)
    {
        char ch = Map.At(c.X, c.Y, _level);
        if (Map.Solid(ch) || Map.Stair(ch) || ch == 'c' || ch == 'e') return false;
        if (_level == Cistern.Top2 && (ch == 'J' || ch == 'j' || ch == 'o')) return false;       // not out along the gallery: the rail is all there is
        if (_level == Cistern.Bottom2 && c.Y == Cistern.StairTop2.Y && c.X <= Cistern.StairTop2.X + 1) return false;   // the foot of the flight
        var key = new Vector3I(c.X, c.Y, _level);
        if (Array.IndexOf(Twenty.Tripods, key) >= 0 || Array.IndexOf(Twenty.Columns, key) >= 0 || Array.IndexOf(Under.Tripods, key) >= 0 || Array.IndexOf(Under.Columns, key) >= 0) return false;
        if (Barred(c)) return false;
        if (_avoid.Contains(c)) return false;
        return ch != 'D' || World.I.DoorOpen(key) || World.I.OpensForAnything(key);
    }

    /// <summary>The ones in the hall of -25 do not come into the computer room, whatever they hear or see in it.</summary>
    bool Barred(Vector2I c) => _level == Last.Level && c.Y <= Last.RoomDoor.Y && Home.Y > Last.RoomDoor.Y;

    /// <summary>The shortest way from where it stands to that cell, by cells that are open to it. False: there is none.</summary>
    bool Route(Vector2I to)
    {
        var from = Cell;
        _path.Clear();
        _repath = 1.0f;
        if (from == to) return true;
        if (!Open(to)) return false;
        var came = new Dictionary<Vector2I, Vector2I> { [from] = from };
        var queue = new Queue<Vector2I>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            if (c == to) break;
            for (int d = 0; d < 4; d++)
            {
                var n = c + Map.Dirs[d];
                if (came.ContainsKey(n) || Map.EdgeBetween(c.X, c.Y, _level, d) != Map.Edge.None || !Open(n)) continue;
                came[n] = c;
                queue.Enqueue(n);
            }
        }
        if (!came.ContainsKey(to)) return false;
        for (var c = to; c != from; c = came[c]) _path.Add(c);
        _path.Reverse();
        _goal = to;
        return true;
    }

    void FaceTo(Vector3 at, float rate)
    {
        var d = at - GlobalPosition;
        if (new Vector2(d.X, d.Z).LengthSquared() < 0.01f) return;
        _faceTo = Mathf.Atan2(-d.X, -d.Z);
        _faceRate = rate;
    }
    float _faceTo, _faceRate;

    /// <summary>One step along the way it has worked out. True when it has got to the end of it.</summary>
    bool Follow(float speed, float dt)
    {
        if ((_repath -= dt) < 0 && _path.Count > 0 && !Route(_goal)) return true;   // a door has shut in front of it
        if (_path.Count == 0) return true;
        var next = Map.Center(_path[0].X, _path[0].Y, _level);
        var d = next - GlobalPosition;
        d.Y = 0;
        if (d.Length() < 0.35f)
        {
            _path.RemoveAt(0);
            return _path.Count == 0;
        }
        Walk(d.Normalized(), speed, dt);
        return false;
    }

    void Walk(Vector3 dir, float speed, float dt)
    {
        _faceTo = Mathf.Atan2(-dir.X, -dir.Z);
        _faceRate = 5f;
        // it does not set off sideways: the legs only go one way
        float off = Mathf.Abs(Mathf.AngleDifference(Rotation.Y, _faceTo));
        float pace = speed * Mathf.Clamp(1.3f - off, 0.15f, 1f);
        // and it does not step off the plan of the building: out over the cistern, or through a doorway that is shut
        var ahead = Map.CellOf(GlobalPosition + dir * 0.9f);
        if (ahead != Cell && !Open(ahead)) return;
        // and not through one another
        var apart = Vector3.Zero;
        foreach (var other in All)
        {
            if (other == this || other._level != _level || !other.Alive) continue;
            var d = GlobalPosition - other.GlobalPosition;
            d.Y = 0;
            float far = d.Length();
            if (far < 1.1f && far > 0.01f) { apart += d / far * (1.1f - far) * 2f; _crowded = 0.5f; }
        }
        Velocity = dir * pace + apart;
        MoveAndSlide();
        _moving = true;
    }

    // ------------------------------------------------------------------ what it sees
    bool CanSee(Vector3 chest, out float far)
    {
        var eye = Eye;
        far = eye.DistanceTo(chest);
        if (far > Sight || Mathf.Abs(eye.Y - chest.Y) > 3.0f) return false;
        // in front of its eye, or close enough to be heard breathing
        var to = (chest - eye).Normalized();
        var ahead = -_yaw.GlobalTransform.Basis.Z;
        if (far > Near && to.Dot(ahead) < 0.26f) return false;
        var q = PhysicsRayQueryParameters3D.Create(eye, chest, 1);
        q.Exclude = new Godot.Collections.Array<Rid> { _headBody.GetRid(), _legBody.GetRid() };
        return GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }

    void Look()
    {
        _sees = false;
        if (Turret.Blind || Leaving) return;
        float best = float.MaxValue;
        var player = Player.I;
        if (player != null && Game.State != GameState.Menu)
        {
            var chest = player.GlobalPosition + Vector3.Up * 1.15f;
            if (CanSee(chest, out float far)) { _sees = true; _local = true; _aimAt = chest; best = far; }
        }
        foreach (var mate in Game.Main.Net.Others)
        {
            var chest = mate.GlobalPosition + Vector3.Up * 1.15f;
            if (CanSee(chest, out float far) && far < best) { _sees = true; _local = false; _aimAt = chest; best = far; }
        }
        if (_sees) _lastSeen = _aimAt - Vector3.Up * 1.15f;
    }

    // ------------------------------------------------------------------ every frame
    public override void _PhysicsProcess(double delta)
    {
        if (World.I == null) return;
        float dt = (float)delta;
        _age += dt;
        if (_flash > 0 && (_flash -= dt) <= 0) _muzzle.Visible = false;
        var player = Player.I;
        bool here = player != null && Mathf.Abs(player.GlobalPosition.Y - GlobalPosition.Y) < 9f;
        Visible = here;
        if (Hp <= 0)
        {
            _crouch = Mathf.MoveToward(_crouch, 1, dt * 1.6f);
            _pitch.Rotation = new Vector3(Mathf.Lerp(_pitch.Rotation.X, -0.7f, 1 - Mathf.Exp(-dt * 3f)), 0, 0);
            Pose(0, dt);
            if (here && (_spark -= dt) < 0)
            {
                _spark = (float)GD.RandRange(3.0, 10.0);
                if (player.GlobalPosition.DistanceTo(GlobalPosition) < 14f) Sparks(5);
            }
            return;
        }
        if (Game.State == GameState.Paused && Game.Main.Net.PeerCount == 0) return;
        if (!here && Game.Main.Net.PeerCount == 0) return;   // nobody is on its level: it stands where it was
        if (Puppet)
        {
            Mirror(dt);
            return;
        }
        if (State == Mode.Asleep)
        {
            // under the water, folded down, with its eye out
            _crouch = 1;
            _lens.EmissionEnergyMultiplier = 0;
            _glow.Visible = false;
            _servo.VolumeDb = -60f;
            _pitch.Rotation = new Vector3(-0.5f, 0, 0);
            Pose(0, dt);
            if (World.I.Water2 <= 0.02f)
            {
                State = Mode.Wait;
                _wait = 2.5f;
                if (here) Sfx.At(Eye, "turret_alert", -2f, 0.8f, 10f);
            }
            Tell(dt);
            return;
        }
        _crouch = Mathf.MoveToward(_crouch, 0, dt * 0.7f);
        _glow.Visible = true;
        _moving = false;
        if (_avoid.Count > 0 && (_avoidFor -= dt) < 0) _avoid.Clear();

        bool saw = _sees;
        if ((_look -= dt) < 0)
        {
            _look = 0.12f;
            Look();
        }
        if (_sees && State != Mode.Chase)
        {
            if (!saw) Sfx.At(Eye, "turret_alert", -3f, 1.15f, 9f);
            State = Mode.Chase;
            Spotted++;
        }

        var post = (level: Level, home: Home, far: Far);
        switch (State)
        {
            case Mode.Patrol:
                if (Follow(Stroll, dt))
                {
                    State = Mode.Wait;
                    _wait = (float)GD.RandRange(1.5, 4.0);
                }
                break;
            case Mode.Hunt:
                if (Leaving)
                {
                    // called off: back the way it came, looking at nobody
                    if (Cell == Home) { Left = true; break; }
                    if ((_hunt -= dt) < 0)
                    {
                        _hunt = 1.5f;
                        // no way back (a door has been shut on it): it does not stand about waiting for one
                        if (!Route(Home) && (_lost += 1.5f) > 4f) { Left = true; break; }
                    }
                    Follow(Chase, dt);
                    break;
                }
                if ((_hunt -= dt) < 0)
                {
                    _hunt = 0.7f;
                    // whoever is nearest, if there is a way to them; and if there is not, as near as it can get
                    Vector2I? to = null;
                    float best = float.MaxValue;
                    if (player != null && Mathf.Abs(player.GlobalPosition.Y - GlobalPosition.Y) < 2.5f) { to = Map.CellOf(player.GlobalPosition); best = player.GlobalPosition.DistanceTo(GlobalPosition); }
                    foreach (var mate in Game.Main.Net.Others)
                        if (Mathf.Abs(mate.GlobalPosition.Y - GlobalPosition.Y) < 2.5f && mate.GlobalPosition.DistanceTo(GlobalPosition) < best) { to = Map.CellOf(mate.GlobalPosition); best = mate.GlobalPosition.DistanceTo(GlobalPosition); }
                    if (to == null || !Route(to.Value)) Route(Far);
                }
                Follow(Chase, dt);
                break;
            case Mode.Wait:
                if (Hunter) { State = Mode.Hunt; break; }
                if ((_wait -= dt) < 0)
                {
                    // back to its beat, from wherever it has ended up
                    var to = _toFar ? post.far : post.home;
                    if (Cell == to) { _toFar = !_toFar; to = _toFar ? post.far : post.home; }
                    if (Route(to)) State = Mode.Patrol;
                    else if (Route(_toFar ? post.home : post.far)) { _toFar = !_toFar; State = Mode.Patrol; }
                    else _wait = 2f;   // shut in. It stands and waits for a door.
                }
                break;
            case Mode.Listen:
                if (Follow(Hurry, dt))
                {
                    State = Mode.Wait;
                    _wait = 4f;
                }
                break;
            case Mode.Chase:
                if (_sees)
                {
                    var flat = _lastSeen - GlobalPosition;
                    flat.Y = 0;
                    float far = flat.Length();
                    // down the same hall it comes straight on; round a corner it has to go by the cells
                    if (far > 4.5f && !Barred(Map.CellOf(_lastSeen)))
                    {
                        if (Cell == Map.CellOf(_lastSeen) || Clear(_lastSeen)) Walk(flat / far, Chase, dt);
                        else if (_path.Count > 0 && _goal == Map.CellOf(_lastSeen) || Route(Map.CellOf(_lastSeen))) Follow(Chase, dt);
                    }
                    else FaceTo(_lastSeen, 6f);
                }
                else
                {
                    // out of sight: as far as where it last saw them, and no further
                    State = Mode.Search;
                    if (!Route(Map.CellOf(_lastSeen))) { State = Mode.Wait; _wait = 3f; }
                }
                break;
            case Mode.Search:
                if (Follow(Chase, dt))
                {
                    State = Mode.Wait;
                    _wait = 3.5f;
                }
                break;
        }

        // stuck against something that is not in the plan of the building: go round by another way
        float moved = new Vector2(GlobalPosition.X - _wasAt.X, GlobalPosition.Z - _wasAt.Z).Length();
        _wasAt = GlobalPosition;
        // (waiting its turn behind another of them is not being stuck)
        _crowded -= dt;
        if (_moving && _crowded <= 0 && moved < 0.2f * dt) _stuck += dt;
        else _stuck = Mathf.Max(0, _stuck - dt * 2);
        if (_stuck > 1.2f)
        {
            _stuck = 0;
            if (_path.Count > 0)
            {
                _avoid.Add(_path[0]);
                _avoidFor = 12f;
                if (!Route(_goal)) { _avoid.Clear(); State = Mode.Wait; _wait = 1.5f; }
            }
        }
        Position = new Vector3(Position.X, Map.FloorY(_level), Position.Z);

        // the body turns to where it is going; the head to what it is looking at
        Rotation = new Vector3(0, Mathf.RotateToward(Rotation.Y, _faceTo, _faceRate * dt), 0);
        float yawTo, pitchTo;
        if (_sees)
        {
            var d = _aimAt - Eye;
            yawTo = Mathf.Atan2(-d.X, -d.Z) - Rotation.Y;
            pitchTo = Mathf.Clamp(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()), -0.8f, 0.6f);
        }
        else
        {
            float sweep = State == Mode.Wait ? 1.5f : State == Mode.Patrol ? 0.7f : 0.35f;
            yawTo = Mathf.Sin(_age * (State == Mode.Wait ? 0.9f : 0.6f)) * sweep;
            pitchTo = -0.03f;
        }
        float step = (_sees ? 3.2f : 1.4f) * dt;
        float dy = Mathf.AngleDifference(_yaw.Rotation.Y, yawTo), dp = pitchTo - _pitch.Rotation.X;
        _yaw.Rotation = new Vector3(0, _yaw.Rotation.Y + Mathf.Clamp(dy, -step, step), 0);
        _pitch.Rotation = new Vector3(_pitch.Rotation.X + Mathf.Clamp(dp, -step, step), 0, 0);
        _servo.VolumeDb = Mathf.Lerp(_servo.VolumeDb, _moving ? -12f : Mathf.Abs(dy) > 0.02f ? -20f : -40f, 1 - Mathf.Exp(-dt * 8f));

        bool onTarget = _sees && Mathf.Abs(dy) < 0.12f && Mathf.Abs(dp) < 0.12f;
        _lock = onTarget ? _lock + dt : Mathf.Max(0, _lock - dt * 0.6f);
        float bright = State == Mode.Chase || State == Mode.Search ? 3.5f + 2.5f * Mathf.Sin(_age * 22f) : State == Mode.Listen ? 2.4f : 1.0f;
        _lens.EmissionEnergyMultiplier = bright;
        _glow.LightEnergy = bright * 0.22f;
        _cool -= dt;
        if (onTarget && _lock > 0.6f && _cool <= 0) Fire();

        Pose(moved, dt);
        Tell(dt);
    }

    /// <summary>Is there nothing of the building between it and that place, at the height of its knees and of its head?</summary>
    bool Clear(Vector3 feet)
    {
        var space = GetWorld3D().DirectSpaceState;
        foreach (float h in new[] { 0.5f, 1.3f })
        {
            var q = PhysicsRayQueryParameters3D.Create(GlobalPosition + Vector3.Up * h, feet + Vector3.Up * h, 1);
            q.Exclude = new Godot.Collections.Array<Rid> { _headBody.GetRid(), _legBody.GetRid() };
            if (space.IntersectRay(q).Count > 0) return false;
        }
        return true;
    }

    // ------------------------------------------------------------------ the legs
    /// <summary>Stand the legs under it. `moved`: how far it went this frame.</summary>
    void Pose(float moved, float dt)
    {
        const float Step = 1.05f;   // one stride of one leg, in metres
        _stride += moved / (2 * Step);
        bool walking = dt > 0 && moved / dt > 0.15f;
        _lean = Mathf.Lerp(_lean, walking ? Mathf.Clamp(moved / Mathf.Max(dt, 1e-4f) / Chase, 0, 1) : 0, 1 - Mathf.Exp(-dt * 6f));
        float reach = 0.24f + 0.26f * _lean;
        float sink = 0.10f + 0.03f * _lean + 0.50f * _crouch;
        float bob = walking ? 0.022f * Mathf.Sin(_stride * Mathf.Tau * 2) : 0;
        float hip = Hip - sink + bob;
        _frame.Position = new Vector3(0, hip, 0);
        _frame.Rotation = new Vector3(-0.10f * _lean - 0.25f * _crouch, 0, walking ? 0.035f * Mathf.Sin(_stride * Mathf.Tau) : 0);
        for (int k = 0; k < 2; k++)
        {
            float q = Mathf.PosMod(_stride + k * 0.5f, 1f);
            float ahead, lift;
            if (!walking && _lean < 0.05f) { ahead = k == 0 ? 0.05f : -0.05f; lift = 0; }
            else if (q < 0.6f) { ahead = Mathf.Lerp(reach, -reach, q / 0.6f) * Mathf.Min(1, _lean * 4); lift = 0; }
            else
            {
                float t = (q - 0.6f) / 0.4f;
                ahead = Mathf.Lerp(-reach, reach, t * t * (3 - 2 * t)) * Mathf.Min(1, _lean * 4);
                lift = 0.16f * Mathf.Sin(t * Mathf.Pi) * (0.5f + 0.5f * _lean);
            }
            if (walking && q < _wasPhase[k] && Visible) Footfall();
            _wasPhase[k] = q;

            // two bones from the hip to the ankle, with the knee behind
            float down = hip - Ankle - lift;
            float far = Mathf.Min(Mathf.Sqrt(ahead * ahead + down * down), Thigh + Shin - 0.005f);
            float to = Mathf.Atan2(ahead, down);
            float a = Mathf.Acos(Mathf.Clamp((Thigh * Thigh + far * far - Shin * Shin) / (2 * Thigh * far), -1, 1));
            float b = Mathf.Acos(Mathf.Clamp((Thigh * Thigh + Shin * Shin - far * far) / (2 * Thigh * Shin), -1, 1));
            float thigh = to - a - _frame.Rotation.X, shin = Mathf.Pi - b;
            _thigh[k].Rotation = new Vector3(thigh, 0, 0);
            _shin[k].Rotation = new Vector3(shin, 0, 0);
            _foot[k].Rotation = new Vector3(-(thigh + shin) - _frame.Rotation.X, 0, 0);
        }
    }

    void Footfall()
    {
        var player = Player.I;
        if (player == null || player.GlobalPosition.DistanceTo(GlobalPosition) > 45f) return;
        Sfx.At(GlobalPosition + Vector3.Up * 0.1f, Sfx.Pick("walker_step", 3), -3f + 5f * _lean, (float)GD.RandRange(0.92, 1.08), 7f, 4200f);
    }

    // ------------------------------------------------------------------ the gun
    void Fire()
    {
        _burst++;
        _cool = _burst % 3 == 0 ? 1.1f : 0.16f;
        var aim = (_aimAt - _muzzle.GlobalPosition).Normalized();
        var side = aim.Cross(Vector3.Up).Normalized();
        var dir = (aim + side * (float)GD.Randfn(0, 0.034f) + side.Cross(aim) * (float)GD.Randfn(0, 0.034f)).Normalized();
        bool left = _burst % 2 == 0;
        Game.Main.Net.SendWalkerShot(Index, left, dir);
        Shot(left, dir);
    }

    /// <summary>One round, on this machine: the flash and the noise, and whether it was this machine's player it found.</summary>
    public void Shot(bool left, Vector3 dir)
    {
        ShotsFired++;
        _flash = 0.05f;
        _muzzle.Position = new Vector3(left ? -0.083f : 0.083f, -0.04f, -0.87f);
        _muzzle.Visible = true;
        var from = _muzzle.GlobalPosition;
        Sfx.At(from, Sfx.Pick("turret_shot", 2), 4f, (float)GD.RandRange(0.84, 0.92), 20f, 6000f);
        var q = PhysicsRayQueryParameters3D.Create(from, from + dir * 60f, 1);
        q.Exclude = new Godot.Collections.Array<Rid> { _headBody.GetRid(), _legBody.GetRid() };
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
        float reach = hit.Count > 0 ? from.DistanceTo(hit["position"].AsVector3()) : 60f;
        var player = Player.I;
        if (player == null) return;
        if (Turret.BodyHit(from, dir, player.GlobalPosition, reach) >= 0)
        {
            Game.Main.Hurt(11, from);
            return;
        }
        foreach (var mate in Game.Main.Net.Others)
            if (Turret.BodyHit(from, dir, mate.GlobalPosition, reach) >= 0) return;
        if (hit.Count > 0) player.Gun.Strike(hit["position"].AsVector3(), hit["normal"].AsVector3(), hit["collider"].AsGodotObject() as Node3D);
    }

    // ------------------------------------------------------------------ being shot
    public void Damage(int amount, bool mine, string with = null)
    {
        if (Hp <= 0) return;
        SetHp(Hp - amount);
        if (!mine) return;
        Game.Main.Net.SendTurret(Id, Hp);
        // whoever shot it, it now knows where from
        if (Hp > 0 && Player.I != null)
        {
            if (Puppet) Game.Main.Net.SendNoise(Player.I.GlobalPosition, 30f);
            else Hear(Player.I.GlobalPosition, 60f);
        }
        if (Hp > 0) return;
        Achievements.Unlock(Achievements.Turret);
        if (with != null) Achievements.Unlock(with);
    }

    public void SetHp(int hp)
    {
        if (Hp <= 0) return;
        Hp = Mathf.Max(0, hp);
        World.I.TurretHp[Id] = Hp;
        Sparks(Hp <= 0 ? 34 : 9);
        if (Hp <= 0) Dead(true);
    }

    void Dead(bool loudly)
    {
        _sees = false;
        State = Mode.Wait;
        _path.Clear();
        _servo.Stop();
        _muzzle.Visible = false;
        _lens.EmissionEnergyMultiplier = 0;
        _glow.Visible = false;
        Velocity = Vector3.Zero;
        if (!loudly) _crouch = 1;
        else
        {
            Sfx.At(Eye, "turret_die", 3f, (float)GD.RandRange(1.0, 1.12), 14f);
            Sfx.At(GlobalPosition + Vector3.Up * 0.3f, Sfx.Pick("thud", 2), 2f, 0.8f, 10f);
        }
    }

    void Sparks(int count) => Turret.SparksAt(Eye, count);

    // ------------------------------------------------------------------ two machines
    /// <summary>The host says where each one is, ten times a second.</summary>
    void Tell(float dt)
    {
        if ((_send -= dt) > 0 || Game.Main.Net.PeerCount == 0) return;
        _send = 0.1f;
        Game.Main.Net.SendWalker(Index, GlobalPosition, Rotation.Y, _yaw.Rotation.Y, _pitch.Rotation.X, (int)State);
    }

    /// <summary>On a guest's machine: where the host says it is.</summary>
    public void Told(Vector3 pos, float yaw, float head, float pitch, int state)
    {
        _netPos = pos;
        _netYaw = yaw;
        _netHead = head;
        _netSet = true;
        State = (Mode)state;
        _pitch.Rotation = new Vector3(pitch, 0, 0);
    }

    void Mirror(float dt)
    {
        if (!_netSet) { Pose(0, dt); return; }
        var was = GlobalPosition;
        GlobalPosition = was.Lerp(_netPos, 1 - Mathf.Exp(-dt * 12f));
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, _netYaw, 1 - Mathf.Exp(-dt * 12f)), 0);
        _yaw.Rotation = new Vector3(0, Mathf.LerpAngle(_yaw.Rotation.Y, _netHead, 1 - Mathf.Exp(-dt * 12f)), 0);
        bool asleep = State == Mode.Asleep;
        _crouch = Mathf.MoveToward(_crouch, asleep ? 1 : 0, dt * 0.7f);
        float bright = asleep ? 0 : State == Mode.Chase || State == Mode.Search ? 3.5f + 2.5f * Mathf.Sin(_age * 22f) : 1.0f;
        _lens.EmissionEnergyMultiplier = bright;
        _glow.Visible = !asleep;
        _glow.LightEnergy = bright * 0.22f;
        Pose(new Vector2(GlobalPosition.X - was.X, GlobalPosition.Z - was.Z).Length(), dt);
    }

    /// <summary>Test hook: put it somewhere, standing still, as if it had always been there.</summary>
    public void Place(Vector2I cell, float yaw)
    {
        GlobalPosition = Map.Center(cell.X, cell.Y, _level);
        Rotation = new Vector3(0, yaw, 0);
        _faceTo = yaw;
        _path.Clear();
        State = Mode.Wait;
        _wait = 1e6f;
        _wasAt = GlobalPosition;
    }
}
