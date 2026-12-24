using Godot;

namespace Nothing;

/// <summary>The part of a turret that bullets and thrown things hit.</summary>
public partial class TurretBody : StaticBody3D
{
    public Turret Turret;
    /// <summary>Or it is part of one of the ones that walk.</summary>
    public Walker Walker;
    /// <summary>Or of the assistant on -23. Its head is worth twice the rest of it.</summary>
    public Robot Robot;
    public bool Head;

    public void Damage(int amount, bool mine, string with = null)
    {
        if (Robot != null) Robot.Damage(Head ? amount * 2 : amount, mine);
        else if (Walker != null) Walker.Damage(amount, mine, with);
        else Turret.Damage(amount, mine, with);
    }
}

/// <summary>
/// A gun on the ceiling, cast in the same concrete as the walls. It sweeps the hall, and when it
/// sees someone it turns on them, takes a moment to be sure, and fires in short bursts.
/// Three pistol rounds will kill it. So will a lump of concrete, thrown hard.
/// </summary>
public partial class Turret : Node3D
{
    public const int FullHp = 3, BigHp = 12;
    /// <summary>The tripod in the cistern: the same thing, larger in every way.</summary>
    public bool Big => World.IsBig(Id);
    float Range => Big ? 30f : 17f;
    float Turn => Big ? 1.5f : 2.3f;

    /// <summary>Test hook: no turret sees anyone.</summary>
    public static bool Blind;
    public int Id;
    public uint Layer = 1;
    public int Hp = FullHp;
    public int ShotsFired;

    Node3D _yaw, _pitch;
    TurretBody _body;
    OmniLight3D _muzzle, _glow;
    StandardMaterial3D _lens;
    AudioStreamPlayer3D _servo;
    float _age, _lock, _cool, _look, _flash, _spark;
    int _burst;
    bool _sees, _local;
    Vector3 _aimAt;

    public Vector3 Eye => _pitch.GlobalPosition + (Big ? Vector3.Up * 0.085f : Vector3.Down * 0.14f);

    public override void _Ready()
    {
        string headName = Big ? "tripod_head" : "turret_head";
        var mount = Kit.Make(Big ? "tripod_legs" : "turret_base");
        mount.Layers = Layer;
        AddChild(mount);
        _yaw = new Node3D { Position = new Vector3(0, Big ? 3.47f : -0.25f, 0) };
        AddChild(_yaw);
        _pitch = new Node3D();
        _yaw.AddChild(_pitch);
        var head = Kit.Make(headName);
        head.Layers = Layer;
        _lens = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.01f, 0.01f), EmissionEnabled = true, Emission = new Color(1, 0.06f, 0.03f), Roughness = 0.15f };
        int surface = Kit.SurfaceOf(headName, "lens");
        if (surface >= 0) head.SetSurfaceOverrideMaterial(surface, _lens);
        _pitch.AddChild(head);
        _body = new TurretBody { Turret = this, CollisionLayer = 1, CollisionMask = 0 };
        _body.AddChild(Big
            ? new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.68f, 0.50f, 1.0f) }, Position = new Vector3(0, 0, -0.08f) }
            : new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.38f, 0.27f, 0.56f) }, Position = new Vector3(0, -0.14f, -0.05f) });
        _pitch.AddChild(_body);
        if (Big)
        {
            // the block the legs meet in: hitting it counts, and you cannot walk through it
            var hub = new TurretBody { Turret = this, CollisionLayer = 1, CollisionMask = 0 };
            hub.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.30f, Height = 1.1f }, Position = new Vector3(0, 2.65f, 0) });
            AddChild(hub);
            Hp = BigHp;
        }
        _muzzle = new OmniLight3D
        {
            Position = Big ? new Vector3(0.15f, -0.07f, -1.58f) : new Vector3(0.055f, -0.165f, -0.70f), LightColor = new Color(1, 0.8f, 0.5f), LightEnergy = Big ? 9f : 5f, OmniRange = Big ? 16f : 9f,
            LightCullMask = Layer | World.HandLayer, Visible = false,
        };
        _pitch.AddChild(_muzzle);
        _glow = new OmniLight3D
        {
            Position = Big ? new Vector3(0, 0.085f, -0.68f) : new Vector3(-0.075f, -0.115f, -0.46f), LightColor = new Color(1, 0.08f, 0.04f), LightEnergy = 0.25f, OmniRange = Big ? 4f : 2.2f,
            LightCullMask = Layer | World.HandLayer,
        };
        _pitch.AddChild(_glow);
        _servo = new AudioStreamPlayer3D { Stream = Sfx.Loop("servo_loop"), Bus = "World", VolumeDb = -24f, UnitSize = 3f, MaxDistance = 26f };
        AddChild(_servo);
        _age = Id * 1.7f;
        _pitch.Rotation = new Vector3(Big ? -0.02f : -0.45f, 0, 0);
        World.I.Turrets[Id] = this;
        if (World.I.TurretHp.TryGetValue(Id, out int hp)) Hp = hp;
        if (Hp <= 0) Dead(false);
        else _servo.Play();
    }

    public override void _ExitTree()
    {
        if (World.I != null && World.I.Turrets.TryGetValue(Id, out var t) && t == this) World.I.Turrets.Remove(Id);
    }

    /// <summary>Does a shot from `from` along `dir` pass through someone standing at `feet`? Returns how far along, or -1.</summary>
    public static float BodyHit(Vector3 from, Vector3 dir, Vector3 feet, float reach)
    {
        for (int i = 0; i < 8; i++)
        {
            var p = feet + Vector3.Up * (0.22f + i * 0.21f) - from;
            float along = p.Dot(dir);
            if (along > 0 && along < reach && (p - dir * along).Length() < (i >= 6 ? 0.20f : 0.29f)) return along;
        }
        return -1;
    }

    bool CanSee(Vector3 chest)
    {
        var eye = Eye;
        if (eye.DistanceTo(chest) > Range || Mathf.Abs(eye.Y - chest.Y) > 3.2f) return false;
        var q = PhysicsRayQueryParameters3D.Create(eye, chest, 1);
        q.Exclude = new Godot.Collections.Array<Rid> { _body.GetRid() };
        return GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }

    /// <summary>Test hook: could it see somebody whose chest was there?</summary>
    public bool Sees(Vector3 chest) => CanSee(chest);

    /// <summary>The nearest person it can see: you, or one of the others.</summary>
    void Look()
    {
        _sees = false;
        if (Blind) return;
        float best = float.MaxValue;
        var player = Player.I;
        if (player != null && Game.State != GameState.Menu)
        {
            var chest = player.GlobalPosition + Vector3.Up * 1.15f;
            if (CanSee(chest)) { _sees = true; _local = true; _aimAt = chest; best = Eye.DistanceTo(chest); }
        }
        foreach (var mate in Game.Main.Net.Others)
        {
            var chest = mate.GlobalPosition + Vector3.Up * 1.15f;
            float far = Eye.DistanceTo(chest);
            if (far < best && CanSee(chest)) { _sees = true; _local = false; _aimAt = chest; best = far; }
        }
    }

    public override void _Process(double delta)
    {
        if (World.I == null) return;   // the game it belonged to is being put away
        float dt = (float)delta;
        _age += dt;
        if (Tall.TripodOf(Id) >= 0) Cook(dt);
        if (_flash > 0 && (_flash -= dt) <= 0) _muzzle.Visible = false;
        if (Hp <= 0)
        {
            // hanging from its mount, spitting the occasional spark
            _pitch.Rotation = new Vector3(Mathf.Lerp(_pitch.Rotation.X, Big ? -0.5f : -1.15f, 1 - Mathf.Exp(-dt * 3f)), 0, 0);
            if ((_spark -= dt) < 0)
            {
                _spark = (float)GD.RandRange(2.5, 9.0);
                if (Player.I != null && Player.I.GlobalPosition.DistanceTo(GlobalPosition) < 14f) Sparks(5);
            }
            return;
        }
        if (Game.State == GameState.Paused && Game.Main.Net.PeerCount == 0) return;
        // the turrets of level -10 are on a breaker
        if (World.TurretCells[Id].Z == Power.BoxCell.Z && !World.I.Breakers[Power.Turrets])
        {
            _sees = false;
            _lock = 0;
            _lens.EmissionEnergyMultiplier = 0;
            _glow.Visible = false;
            _servo.VolumeDb = -60f;
            _pitch.Rotation = new Vector3(Mathf.Lerp(_pitch.Rotation.X, -0.95f, 1 - Mathf.Exp(-dt * 2f)), 0, 0);
            return;
        }
        _glow.Visible = true;

        bool saw = _sees;
        if ((_look -= dt) < 0)
        {
            _look = 0.12f;
            Look();
        }
        if (_sees && !saw && _lock <= 0) Sfx.At(Eye, "turret_alert", -4f, 1f, 8f);

        float yawTo, pitchTo;
        if (_sees)
        {
            var d = _aimAt - Eye;
            yawTo = Mathf.Atan2(-d.X, -d.Z) - GlobalRotation.Y;
            pitchTo = Mathf.Clamp(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()), Big ? -0.9f : -1.3f, Big ? 0.6f : 0.25f);
        }
        else
        {
            yawTo = Big ? Mathf.Sin(_age * 0.3f) * 0.8f : Mathf.Sin(_age * 0.45f) * 1.5f + Id * 1.3f;
            pitchTo = Big ? -0.02f : -0.45f;
        }
        float step = (_sees ? Turn : 0.7f) * dt;
        float dy = Mathf.AngleDifference(_yaw.Rotation.Y, yawTo), dp = pitchTo - _pitch.Rotation.X;
        _yaw.Rotation = new Vector3(0, _yaw.Rotation.Y + Mathf.Clamp(dy, -step, step), 0);
        _pitch.Rotation = new Vector3(_pitch.Rotation.X + Mathf.Clamp(dp, -step, step), 0, 0);
        bool moving = Mathf.Abs(dy) > 0.02f || Mathf.Abs(dp) > 0.02f;
        _servo.VolumeDb = Mathf.Lerp(_servo.VolumeDb, moving ? (_sees ? -9f : -20f) : -40f, 1 - Mathf.Exp(-dt * 8f));
        _servo.PitchScale = _sees ? 1.5f : 1f;

        bool onTarget = _sees && Mathf.Abs(dy) < 0.10f && Mathf.Abs(dp) < 0.10f;
        _lock = onTarget ? _lock + dt : Mathf.Max(0, _lock - dt * 0.6f);
        float bright = _sees ? 3.5f + 2.5f * Mathf.Sin(_age * 22f) : 1.0f;
        _lens.EmissionEnergyMultiplier = bright;
        _glow.LightEnergy = bright * 0.22f;

        _cool -= dt;
        if (onTarget && _lock > (Big ? 0.5f : 0.75f) && _cool <= 0) Fire();
    }

    void Fire()
    {
        ShotsFired++;
        _burst++;
        _cool = Big ? (_burst % 4 == 0 ? 1.0f : 0.12f) : (_burst % 3 == 0 ? 1.25f : 0.17f);
        _flash = 0.05f;
        if (Big) _muzzle.Position = new Vector3(_burst % 2 == 0 ? 0.15f : -0.15f, -0.07f, -1.58f);   // the barrels take turns
        _muzzle.Visible = true;
        var from = _muzzle.GlobalPosition;
        if (Big) Sfx.At(from, Sfx.Pick("cannon", 2), 6f, (float)GD.RandRange(0.95, 1.05), 30f, 6000f);
        else Sfx.At(from, Sfx.Pick("turret_shot", 2), 3f, (float)GD.RandRange(0.95, 1.05), 18f, 6000f);
        var aim = (_aimAt - from).Normalized();
        var side = aim.Cross(Vector3.Up).Normalized();
        float loose = Big ? 0.022f : 0.032f;
        var dir = (aim + side * (float)GD.Randfn(0, loose) + side.Cross(aim) * (float)GD.Randfn(0, loose)).Normalized();
        var q = PhysicsRayQueryParameters3D.Create(from, from + dir * 60f, 1);
        q.Exclude = new Godot.Collections.Array<Rid> { _body.GetRid() };
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
        float reach = hit.Count > 0 ? from.DistanceTo(hit["position"].AsVector3()) : 60f;
        var player = Player.I;
        if (player == null) return;
        // each machine decides only whether its own player was hit
        if (BodyHit(from, dir, player.GlobalPosition, reach) >= 0)
        {
            Game.Main.Hurt(Big ? 24 : 9, from);
            return;
        }
        foreach (var mate in Game.Main.Net.Others)
            if (BodyHit(from, dir, mate.GlobalPosition, reach) >= 0) return;
        if (hit.Count > 0) player.Gun.Strike(hit["position"].AsVector3(), hit["normal"].AsVector3(), hit["collider"].AsGodotObject() as Node3D);
    }

    /// <summary>mine: this machine's player did it, so the other machine has to be told.</summary>
    /// <param name="with">What did it, when it was something thrown: the achievement for finishing a turret that way.</param>
    public void Damage(int amount, bool mine, string with = null)
    {
        if (Hp <= 0) return;
        SetHp(Hp - amount);
        if (!mine) return;
        Game.Main.Net.SendTurret(Id, Hp);
        if (Hp > 0) return;
        Achievements.Unlock(Achievements.Turret);
        if (with != null) Achievements.Unlock(with);
    }

    public void SetHp(int hp)
    {
        if (Hp <= 0) return;
        bool was = Hp > 0;
        Hp = Mathf.Max(0, hp);
        World.I.TurretHp[Id] = Hp;
        Sparks(Hp <= 0 ? 34 : 9);
        if (Hp <= 0 && was) Dead(true);
        else _lock = Mathf.Max(_lock, 0.4f);   // being shot at makes up its mind faster
    }

    void Dead(bool loudly)
    {
        _sees = false;
        _servo.Stop();
        _muzzle.Visible = false;
        _lens.EmissionEnergyMultiplier = 0;
        _glow.Visible = false;
        if (loudly) Sfx.At(Eye, "turret_die", 2f, (float)GD.RandRange(0.94, 1.06), 14f);
    }

    public void Sparks(int count) => SparksAt(Eye, count);

    public static void SparksAt(Vector3 at, int count)
    {
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1, 0.72f, 0.3f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            VertexColorUseAsAlbedo = true, DisableFog = true,
        };
        // white-hot, then orange, then gone
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(3.0f, 2.6f, 1.9f, 1));
        ramp.SetColor(1, new Color(1.0f, 0.25f, 0.05f, 0));
        ramp.AddPoint(0.35f, new Color(2.2f, 1.2f, 0.4f, 1));
        var shrink = new Curve();
        shrink.AddPoint(new Vector2(0, 1));
        shrink.AddPoint(new Vector2(1, 0.25f));
        // each spark is a thin streak a few centimetres long, lying along the way it flies
        var sparks = new CpuParticles3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.009f, 0.10f, 0.009f), Material = mat },
            Amount = count * 2, Lifetime = 0.55f, LifetimeRandomness = 0.6f, OneShot = true, Explosiveness = 0.92f,
            Direction = Vector3.Down, Spread = 85f, InitialVelocityMin = 1.5f, InitialVelocityMax = 5.5f,
            Gravity = new Vector3(0, -9.8f, 0), DampingMin = 0.5f, DampingMax = 1.5f,
            ScaleAmountMin = 0.6f, ScaleAmountMax = 1.6f, ScaleAmountCurve = shrink, ColorRamp = ramp,
            Layers = World.BothLayers, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        sparks.SetParticleFlag(CpuParticles3D.ParticleFlags.AlignYToVelocity, true);
        Sfx.Holder.AddChild(sparks);
        sparks.GlobalPosition = at;
        sparks.Emitting = true;
        Sfx.Holder.GetTree().CreateTimer(1.2).Timeout += sparks.QueueFree;

        // and the brief light they throw on the wall
        var glint = new OmniLight3D
        {
            LightColor = new Color(1.0f, 0.72f, 0.38f), LightEnergy = 0.5f + count * 0.05f, OmniRange = 3.5f,
            LightCullMask = World.BothLayers, ShadowEnabled = false,
        };
        Sfx.Holder.AddChild(glint);
        glint.GlobalPosition = at;
        var fade = glint.CreateTween();
        fade.TweenProperty(glint, "light_energy", 0f, 0.18f);
        fade.TweenCallback(Callable.From(glint.QueueFree));
    }
}
