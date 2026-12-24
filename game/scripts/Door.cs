using Godot;

namespace Nothing;

/// <summary>
/// A steel door across a doorway. Walk through an open one and, four times in ten, it slams
/// behind you a moment later. Turn quickly enough and you catch the end of the swing.
/// There is never anything there.
/// </summary>
public partial class Door : Node3D, IInteractable
{
    public const float SlamChance = 0.40f;
    const float OpenAngle = 1.78f;   // radians, a little past square

    public Vector3I Key;
    public uint Layer = 1;

    enum Motion { None, Opening, Closing, Slamming }

    Node3D _pivot;
    bool _open;
    int _sign = 1;          // +1: the leaf swings to the local -Z side
    float _angle;
    Motion _motion;
    float _from, _to, _t, _duration;
    float _lastZ;
    bool _hasLast;
    bool _armed;
    float _armTime, _armDelay;

    public string Prompt => _motion != Motion.None ? "" : _open ? "Close the door" : "Open the door";

    public override void _Ready()
    {
        if (!World.I.DoorStates.TryGetValue(Key, out var st))
            st = (Map.Rand(Key.X, Key.Y, Key.Z, 21) < 0.74f, Map.Rand(Key.X, Key.Y, Key.Z, 22) < 0.5f ? 1 : -1);
        _open = st.open;
        _sign = st.sign;
        _angle = _open ? _sign * OpenAngle : 0;

        _pivot = new Node3D { Position = new Vector3(-0.5f, 0, 0) };
        AddChild(_pivot);
        var leaf = Kit.Make("door");
        leaf.Layers = Layer;
        _pivot.AddChild(leaf);
        var body = new InteractBody { Target = this, CollisionLayer = 3 };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.0f, 2.1f, 0.07f) }, Position = new Vector3(0.5f, 1.05f, 0) });
        _pivot.AddChild(body);
        Apply();
        World.I.Doors[Key] = this;
    }

    public override void _ExitTree()
    {
        if (World.I != null && World.I.Doors.TryGetValue(Key, out var d) && d == this) World.I.Doors.Remove(Key);
    }

    /// <summary>The other player did this to the door: 0 closed it, 1 opened it, 2 had it slam behind them.</summary>
    public void Remote(int action, int sign)
    {
        _armed = false;
        if (action == 1)
        {
            _sign = sign;
            Start(Motion.Opening, _sign * OpenAngle, 1.5f);
            Sfx.At(SoundPos, "latch", -6f);
            Sfx.At(SoundPos, "creak_1", -7f, (float)GD.RandRange(0.9, 1.1));
        }
        else if (action == 0)
        {
            Start(Motion.Closing, 0, 1.15f);
            Sfx.At(SoundPos, "creak_2", -8f, (float)GD.RandRange(0.9, 1.1));
        }
        else Start(Motion.Slamming, 0, 0.42f);
    }

    void Apply() => _pivot.Rotation = new Vector3(0, _angle, 0);

    void Save() => World.I.DoorStates[Key] = (_open, _sign);

    Vector3 SoundPos => GlobalPosition + Vector3.Up * 1.1f;

    bool InSwingArc(Vector3 lp)
    {
        var fromHinge = new Vector2(lp.X + 0.5f, lp.Z);
        return fromHinge.Length() < 1.3f && lp.Z * -_sign > -0.1f;
    }

    public void Interact(Player player)
    {
        if (_motion != Motion.None) return;
        var lp = ToLocal(player.GlobalPosition);
        if (_open)
        {
            if (InSwingArc(lp)) return;
            Start(Motion.Closing, 0, 1.15f);
            Sfx.At(SoundPos, "creak_2", -8f, (float)GD.RandRange(0.9, 1.1));
        }
        else
        {
            _sign = lp.Z > 0 ? 1 : -1;   // always swing away from whoever opens it
            Start(Motion.Opening, _sign * OpenAngle, 1.5f);
            Sfx.At(SoundPos, "latch", -6f);
            Sfx.At(SoundPos, "creak_1", -7f, (float)GD.RandRange(0.9, 1.1));
        }
        _armed = false;
        Walker.Noise(GlobalPosition, 15f);   // a hinge is heard a good way down a hall
        Game.Main.Net.SendDoor(Key, _motion == Motion.Opening ? 1 : 0, _sign);
    }

    void Start(Motion m, float to, float duration)
    {
        _motion = m;
        _from = _angle;
        _to = to;
        _t = 0;
        _duration = duration;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var player = Player.I;
        if (player == null) return;
        var lp = ToLocal(player.GlobalPosition);

        // did they just walk through the doorway?
        if (_hasLast && _open && _motion == Motion.None && !_armed &&
            Mathf.Abs(lp.X) < 0.62f && Mathf.Abs(lp.Z) < 1.0f && lp.Z * _lastZ < 0)
        {
            if (GD.Randf() < SlamChance || Game.ForceSlam)
            {
                _armed = true;
                _armTime = 0;
                _armDelay = (float)GD.RandRange(0.25, 0.8);
            }
        }
        _lastZ = lp.Z;
        _hasLast = true;

        if (_armed)
        {
            _armTime += dt;
            if (!_open || _armTime > 8f) _armed = false;
            else if (_motion == Motion.None && _armTime > _armDelay && Mathf.Abs(lp.Z) > 1.15f && !InSwingArc(lp))
            {
                _armed = false;
                Start(Motion.Slamming, 0, 0.42f);
                Game.Main.Net.SendDoor(Key, 2, _sign);
            }
        }

        if (_motion == Motion.None) return;
        _t += dt / _duration;
        float k = Mathf.Clamp(_t, 0, 1);
        float eased = _motion == Motion.Slamming ? k * k * k : k * k * (3 - 2 * k);
        _angle = Mathf.Lerp(_from, _to, eased);
        Apply();
        if (_t < 1) return;

        var finished = _motion;
        _motion = Motion.None;
        _open = finished == Motion.Opening;
        Save();
        if (finished == Motion.Slamming)
        {
            Sfx.At(SoundPos, Sfx.Pick("slam_near", 3), 2f, (float)GD.RandRange(0.94, 1.05), 14f, 9000f);
            float d = player.GlobalPosition.DistanceTo(GlobalPosition);
            player.Shake(Mathf.Clamp(1.4f / (1 + d * 0.5f), 0, 0.8f));
            Game.SlamCount++;
            if (d < 12f) Walker.Noise(GlobalPosition, 22f);
        }
        else if (finished == Motion.Closing)
        {
            Sfx.At(SoundPos, "latch", -5f, 0.9f);
        }
    }
}

/// <summary>Something lying around that can be picked up.</summary>
public partial class Pickup : StaticBody3D, IInteractable
{
    public Spawn Spawn;
    public uint Layer = 1;
    ItemDef _def;

    public string Prompt => $"Pick up {_def.Name}";

    public override void _Ready()
    {
        _def = Items.All[Spawn.Item];
        CollisionLayer = 2;
        CollisionMask = 0;
        Position = Spawn.Pos;
        Rotation = new Vector3(0, Spawn.Yaw, 0);
        var mesh = Kit.Make(_def.Mesh);
        mesh.Layers = Layer;
        mesh.RotationDegrees = _def.RestRot;
        mesh.Position = new Vector3(0, _def.RestLift, 0);
        AddChild(mesh);
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.26f, 0.16f, 0.26f) }, Position = new Vector3(0, 0.07f, 0) });
        if (World.I != null) World.I.Pickups[Spawn.Id] = this;   // none: the game was left in the same frame this was made
    }

    public override void _ExitTree()
    {
        if (World.I != null && World.I.Pickups.TryGetValue(Spawn.Id, out var p) && p == this) World.I.Pickups.Remove(Spawn.Id);
    }

    public void Interact(Player player)
    {
        World.I.MarkTaken(Spawn.Id);
        Game.Main.Net.SendTook(Spawn.Id);
        Sfx.Flat(_def.Metal ? "pickup_metal" : "pickup", -8f, (float)GD.RandRange(0.95, 1.05), "World");
        Game.Take(_def, Spawn.Charge);
        QueueFree();
    }
}
