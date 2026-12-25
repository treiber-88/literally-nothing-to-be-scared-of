using System.Collections.Generic;
using Godot;

namespace Nothing;

/// <summary>
/// The service pistol, once you have found one. Seven rounds to a magazine, and only as many
/// spare as you have picked up. Bullets mark whatever they hit. They do not seem to worry anything.
/// </summary>
public partial class Gun : Node3D
{
    public const int MagSize = 7, RifleMag = 20;
    const float ReloadTime = 1.7f;
    static readonly Vector3 Rest = new(0.17f, -0.165f, -0.42f), RifleRest = new(0.17f, -0.21f, -0.52f);
    static readonly Vector3 Muzzle = new(0, 0.042f, -0.13f), RifleMuzzle = new(0, 0.076f, -0.69f);

    public bool Drawn;
    /// <summary>Which of the two is in the hand, or would be: the pistol, or the rifle from the armoury of -14.</summary>
    public bool Rifle { get; private set; }
    public int Mag => Rifle ? RifleMag : MagSize;
    public bool Owned => Rifle ? Game.HasRifle : Game.HasPistol;
    static ref int LoadedOf(bool rifle) => ref (rifle ? ref Game.RifleLoaded : ref Game.Loaded);
    static ref int ReserveOf(bool rifle) => ref (rifle ? ref Game.RifleReserve : ref Game.Reserve);
    Node3D _short, _long;
    public float FlashHold = 0.055f;   // seconds the muzzle flash lasts
    public bool Reloading => _reload >= 0;

    Player _player;
    Node3D _rig;
    OmniLight3D _flash, _spill;
    MeshInstance3D _flare;
    float _raise, _recoil, _reload = -1, _cool, _flashTime, _avoid;
    bool _fed;
    readonly Queue<Decal> _holes = new();
    Texture2D _holeTex;
    StandardMaterial3D _dust;

    /// <summary>What one rifle round does to a turret. A pistol round does 1; a ceiling gun stands 3 and the tripod 12.</summary>
    public const int RifleDamage = 4;

    public Gun(Player player) => _player = player;

    public override void _Ready()
    {
        _rig = new Node3D { Position = Rest, Visible = false };
        AddChild(_rig);
        foreach (bool rifle in new[] { false, true })
        {
            var holder = new Node3D { Rotation = new Vector3(0, Mathf.Pi / 2, 0), Visible = !rifle };
            _rig.AddChild(holder);
            foreach (var piece in new[] { rifle ? "rifle" : "pistol", "gunhand" })
            {
                var m = Kit.Make(piece, false);
                m.Layers = World.HandLayer;
                holder.AddChild(m);
            }
            if (rifle) _long = holder;
            else _short = holder;
        }
        // a little of the torch's own spill, so the pistol is not a hole in the picture
        _spill = new OmniLight3D
        {
            Position = new Vector3(-0.22f, 0.20f, 0.18f), LightColor = new Color(1.0f, 0.91f, 0.74f), LightEnergy = 0.35f,
            OmniRange = 1.2f, LightCullMask = World.HandLayer, Visible = false,
        };
        _rig.AddChild(_spill);

        _flash = new OmniLight3D
        {
            Position = Muzzle + new Vector3(0, 0.02f, -0.08f), LightColor = new Color(1.0f, 0.78f, 0.45f), LightEnergy = 6f,
            OmniRange = 11f, OmniAttenuation = 1.1f, LightCullMask = World.BothLayers | World.HandLayer, Visible = false,
        };
        _rig.AddChild(_flash);
        _flare = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(0.30f, 0.30f) },
            Position = Muzzle + new Vector3(0, 0, -0.07f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoTexture = GD.Load<Texture2D>("res://assets/ui/muzzle.png"),
                AlbedoColor = new Color(2.2f, 2.0f, 1.7f),
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                DisableFog = true,
            },
        };
        _rig.AddChild(_flare);

        _holeTex = GD.Load<Texture2D>("res://assets/ui/bullet_hole.png");
        _dust = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoTexture = GD.Load<Texture2D>("res://assets/ui/puff.png"),
            AlbedoColor = new Color(0.62f, 0.60f, 0.56f, 0.55f),
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            VertexColorUseAsAlbedo = true,
            BillboardKeepScale = true,
        };
    }

    void Show()
    {
        _short.Visible = !Rifle;
        _long.Visible = Rifle;
        var muzzle = Rifle ? RifleMuzzle : Muzzle;
        _flash.Position = muzzle + new Vector3(0, 0.02f, -0.08f);
        _flare.Position = muzzle + new Vector3(0, 0, -0.07f);
    }

    /// <summary>Takes up the pistol (false) or the rifle (true), if you have it.</summary>
    public void Select(bool rifle)
    {
        if (!(rifle ? Game.HasRifle : Game.HasPistol))
        {
            Game.Hud.Flash(rifle ? "You have no rifle." : "You have no pistol.");
            return;
        }
        if (Rifle != rifle)
        {
            Rifle = rifle;
            _reload = -1;
            _raise = 0;
            Show();
            if (Drawn) Sfx.Flat("rustle", -16f, 1.15f);
        }
        SetDrawn(true);
    }

    public void SetDrawn(bool on)
    {
        if (on == Drawn) return;
        if (on && !Owned)
        {
            // the other one, if that is all there is
            if (!(Rifle ? Game.HasPistol : Game.HasRifle)) return;
            Rifle = !Rifle;
            Show();
        }
        Drawn = on;
        if (!on) _reload = -1;
        Sfx.Flat("rustle", -16f, on ? 1.25f : 1.05f);
    }

    public void Reload()
    {
        if (!Drawn || Reloading || _raise < 0.99f) return;
        if (LoadedOf(Rifle) >= Mag) return;
        if (ReserveOf(Rifle) <= 0)
        {
            Game.Hud.Flash("No spare rounds.");
            return;
        }
        _reload = 0;
        _fed = false;
        Sfx.Flat("reload", -5f, 1f, "World");
    }

    public void Fire()
    {
        if (!Drawn || Reloading || _raise < 0.99f || _cool > 0) return;
        if (LoadedOf(Rifle) <= 0)
        {
            _cool = 0.08f;
            Sfx.Flat("dryfire", -6f, (float)GD.RandRange(0.96, 1.04));
            Game.Hud.Flash(ReserveOf(Rifle) > 0 ? "Empty.  R  reload" : "Empty.");
            return;
        }
        LoadedOf(Rifle)--;
        Game.ShotsFired++;
        Walker.Noise(Player.I.GlobalPosition, 38f);   // a shot is heard a long way off
        if (Rifle) Achievements.Unlock(Achievements.FunnyGun);
        _cool = Rifle ? 0.09f : 0.05f;   // as fast as the trigger is pulled
        _recoil = 1f;
        _flashTime = FlashHold;
        _flash.Visible = _flare.Visible = true;
        _flare.Rotation = new Vector3(0, 0, GD.Randf() * Mathf.Tau);
        Sfx.Flat(Rifle ? Sfx.Pick("rifle", 2) : Sfx.Pick("shot", 3), Rifle ? 3f : 1f, (float)GD.RandRange(0.96, 1.04), "World");
        _player.Kick(Rifle ? 0.065f : 0.045f);
        _player.Shake(Rifle ? 0.32f : 0.22f);
        GetTree().CreateTimer(0.5).Timeout += () => Sfx.Flat(Sfx.Pick("casing", 2), -15f, (float)GD.RandRange(0.92, 1.08), "World");
        Ambience.I?.Startle();

        var cam = _player.Cam;
        var from = cam.GlobalPosition;
        float loose = Rifle ? 0.0015f : 0.004f;
        var spread = new Vector3((float)GD.Randfn(0, loose), (float)GD.Randfn(0, loose), 0);
        var dir = (cam.GlobalBasis * (Vector3.Forward + spread)).Normalized();
        Game.Main.Net.SendShot(from, dir);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, from + dir * 70f, 1));
        float reach = hit.Count > 0 ? from.DistanceTo(hit["position"].AsVector3()) : 70f;

        foreach (var spider in Spider.All.ToArray())
        {
            var to = spider.GlobalPosition + Vector3.Up * 0.07f - from;
            float along = to.Dot(dir);
            if (along > 0 && along < reach + 0.2f && (to - dir * along).Length() < 0.26f) spider.Kill();
        }
        var guard = Guard.I;
        if (guard != null && IsInstanceValid(guard) && !guard.Dead)
        {
            float along = Turret.BodyHit(from, dir, guard.GlobalPosition, reach);
            if (along >= 0)
            {
                guard.Shot(true);
                return;
            }
        }
        // the other players are not bulletproof: the bullet stops in the first one it meets
        Mate struck = null;
        float nearest = float.MaxValue;
        foreach (var mate in Game.Main.Net.Others)
        {
            float along = Turret.BodyHit(from, dir, mate.GlobalPosition, reach);
            if (along >= 0 && along < nearest) { nearest = along; struck = mate; }
        }
        if (struck != null)
        {
            Game.Main.Net.SendHit(struck.Peer, Rifle ? 75 : 34, from);
            Sfx.At(from + dir * nearest, Sfx.Pick("hurt", 2), -2f, 1f, 8f);
            return;
        }
        if (hit.Count > 0 && hit["collider"].AsGodotObject() is TurretBody tb) tb.Damage(Rifle ? (tb.Walker != null ? Walker.RifleDamage : tb.Robot != null ? Robot.RifleDamage : RifleDamage) : 1, true);
        if (hit.Count > 0 && hit["collider"].AsGodotObject() is InteractBody { Target: IShootable target }) target.Shot();
        if (hit.Count > 0) Strike(hit["position"].AsVector3(), hit["normal"].AsVector3(), hit["collider"].AsGodotObject() as Node3D);
    }

    public void Strike(Vector3 pos, Vector3 normal, Node3D on)
    {
        Sfx.At(pos, Sfx.Pick("impact", 3), -2f, (float)GD.RandRange(0.9, 1.1), 7f);
        if (on == null) return;

        var side = Mathf.Abs(normal.Y) > 0.9f ? Vector3.Right : Vector3.Up;
        var x = side.Cross(normal).Normalized().Rotated(normal, GD.Randf() * Mathf.Tau);
        float size = (float)GD.RandRange(0.11, 0.17);
        var decal = new Decal { Size = new Vector3(size, 0.16f, size), TextureAlbedo = _holeTex, NormalFade = 0.4f, DistanceFadeEnabled = true, DistanceFadeBegin = 45f, DistanceFadeLength = 10f, CullMask = World.BothLayers };
        on.AddChild(decal);
        decal.GlobalTransform = new Transform3D(new Basis(x, normal, x.Cross(normal)), pos);
        _holes.Enqueue(decal);
        while (_holes.Count > 500)
        {
            var old = _holes.Dequeue();
            if (IsInstanceValid(old)) old.QueueFree();
        }

        var ramp = new Gradient();
        ramp.SetColor(0, new Color(1, 1, 1, 1));
        ramp.SetColor(1, new Color(1, 1, 1, 0));
        var puff = new CpuParticles3D
        {
            Mesh = new QuadMesh { Size = Vector2.One, Material = _dust },
            Amount = 12, Lifetime = 0.9f, OneShot = true, Explosiveness = 0.95f,
            Direction = normal, Spread = 38f, InitialVelocityMin = 0.3f, InitialVelocityMax = 1.7f,
            Gravity = new Vector3(0, -0.9f, 0), DampingMin = 1.5f, DampingMax = 2.5f,
            ScaleAmountMin = 0.06f, ScaleAmountMax = 0.16f, ColorRamp = ramp,
            Layers = World.BothLayers, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        Sfx.Holder.AddChild(puff);
        puff.GlobalPosition = pos + normal * 0.03f;
        puff.Emitting = true;
        GetTree().CreateTimer(1.4).Timeout += puff.QueueFree;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool up = Drawn && Game.State == GameState.Playing;
        _raise = Mathf.MoveToward(_raise, up ? 1 : 0, dt * 4.5f);
        _rig.Visible = _raise > 0.01f;
        _cool -= dt;
        _recoil = Mathf.Lerp(_recoil, 0, 1 - Mathf.Exp(-dt * 11f));
        if (_flashTime > 0)
        {
            _flashTime -= dt;
            if (_flashTime <= 0) _flash.Visible = _flare.Visible = false;
        }

        float dip = 0;
        if (_reload >= 0)
        {
            _reload += dt;
            float t = _reload / ReloadTime;
            dip = Mathf.Sin(Mathf.Pi * Mathf.Clamp(t, 0, 1));
            if (t >= 0.5f && !_fed)
            {
                _fed = true;
                int take = Mathf.Min(Mag - LoadedOf(Rifle), ReserveOf(Rifle));
                LoadedOf(Rifle) += take;
                ReserveOf(Rifle) -= take;
            }
            if (t >= 1) _reload = -1;
        }
        if (!_rig.Visible) return;
        _spill.Visible = _player.TorchOn;

        // keep the muzzle out of the wall you are standing against
        var cam = _player.Cam;
        var from = cam.GlobalPosition;
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, from - cam.GlobalBasis.Z * 0.85f, 1));
        float want = hit.Count > 0 ? Mathf.Clamp((0.85f - from.DistanceTo(hit["position"].AsVector3())) / 0.45f, 0, 1) : 0;
        _avoid = Mathf.Lerp(_avoid, want, 1 - Mathf.Exp(-dt * 10f));

        float low = 1 - _raise;
        var bob = _player.Bob;
        _rig.Position = (Rifle ? RifleRest : Rest) + new Vector3(bob.X, bob.Y - 0.30f * low - 0.10f * dip - 0.02f * _avoid, 0.05f * _recoil + 0.16f * _avoid);
        _rig.Rotation = new Vector3(-0.9f * low + 0.20f * _recoil - 0.45f * dip + 1.05f * _avoid + _player.TorchLag.X * 0.5f, _player.TorchLag.Y * 0.5f, 0.45f * dip);
    }
}
