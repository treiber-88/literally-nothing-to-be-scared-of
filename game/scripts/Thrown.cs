using System.Linq;
using Godot;

namespace Nothing;

/// <summary>
/// Something in the air: thrown by you (then it decides where it lands and becomes a pickup
/// again) or by the other player (then it is only a picture of theirs until they say where it landed).
/// </summary>
public partial class Thrown : RigidBody3D
{
    public int Id;
    public ItemDef Def;
    public int Charge = -1;
    public bool Mine = true;
    public uint Layer = 1;
    public Vector3 Push, Spin;
    float _age, _still, _quiet, _speed;
    bool _gone;

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 1;
        Mass = Def.Heavy ? 6f : 0.5f;
        ContinuousCd = true;
        ContactMonitor = true;
        MaxContactsReported = 3;
        AngularDamp = 1.2f;
        PhysicsMaterialOverride = new PhysicsMaterial { Bounce = 0.22f, Friction = 0.9f };
        var mesh = Kit.Make(Def.Mesh);
        mesh.Layers = Layer;
        mesh.RotationDegrees = Def.RestRot;
        AddChild(mesh);
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.17f, 0.07f, 0.13f) } });
        LinearVelocity = Push;
        AngularVelocity = Spin;
        BodyEntered += body =>
        {
            // the speed it arrived at, not what is left after the bounce
            if (Def.Explosive && _speed > 2.5f)
            {
                if (_gone) return;
                _gone = true;
                Boom.At(GlobalPosition, Mine);
                Mine = false;
                QueueFree();
                return;
            }
            if (Mine && Def.Heavy && _speed > 3.0f && body is TurretBody tb) tb.Damage(Turret.FullHp, true, Def.Id == "chunk" ? Achievements.Rocks : null);
            if (Mine && _speed > 1.5f) Walker.Noise(GlobalPosition, Def.Heavy ? 16f : 12f);   // anything thrown is heard where it lands
            Knock();
        };
    }

    /// <summary>The sound of it hitting something, louder the harder it hits.</summary>
    void Knock()
    {
        float speed = Mathf.Max(_speed, LinearVelocity.Length());
        if (_quiet > 0 || speed < 0.5f) return;
        _quiet = 0.11f;
        float db = Mathf.Clamp(-16f + speed * 2.2f, -18f, 2f);
        if (Def.Heavy) Sfx.At(GlobalPosition, Sfx.Pick("thud", 2), db + 6f, (float)GD.RandRange(0.9, 1.1), 10f);
        else Sfx.At(GlobalPosition, Def.Metal ? "pickup_metal" : "pickup", db, (float)GD.RandRange(0.62, 0.80), 7f);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        _quiet -= dt;
        if (!Mine)
        {
            _speed = LinearVelocity.Length();
            if (_age > 12f) QueueFree();
            return;
        }
        _speed = LinearVelocity.Length();
        _still = LinearVelocity.Length() < 0.12f && AngularVelocity.Length() < 0.7f ? _still + dt : 0;
        if (_still > 0.35f || _age > 7f || GlobalPosition.Y < Map.FloorY(Map.LevelCount - 1) - 20f) Land();
    }

    void Land()
    {
        Mine = false;
        var world = World.I;
        if (world == null) { QueueFree(); return; }
        var from = GlobalPosition + Vector3.Up * 0.12f;
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, from + Vector3.Down * 1.5f, 1));
        var at = hit.Count > 0 ? hit["position"].AsVector3() : GlobalPosition;
        var spawn = world.DropAt(Def.Id, at, Rotation.Y, Charge, Id);
        Game.Main.Net.SendDropped(spawn);
        QueueFree();
    }
}

/// <summary>What a tin bomb does where it lands.</summary>
public static class Boom
{
    public const float TurretReach = 3.6f, BodyReach = 4.6f;

    /// <summary>mine: this machine's player threw it, so this machine says what it did to the turrets.</summary>
    public static void At(Vector3 pos, bool mine)
    {
        var world = World.I;
        if (world == null) return;
        Sfx.At(pos, "explosion", 9f, (float)GD.RandRange(0.94, 1.06), 40f, 9000f);

        var flash = new OmniLight3D
        {
            LightColor = new Color(1.0f, 0.74f, 0.42f), LightEnergy = 14f, OmniRange = 16f,
            LightCullMask = World.BothLayers | World.HandLayer, ShadowEnabled = true,
        };
        Sfx.Holder.AddChild(flash);
        flash.GlobalPosition = pos + Vector3.Up * 0.15f;
        var fade = flash.CreateTween();
        fade.TweenProperty(flash, "light_energy", 0f, 0.35f);
        fade.TweenCallback(Callable.From(flash.QueueFree));

        // bits of the tin, white-hot
        var hot = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add, VertexColorUseAsAlbedo = true, DisableFog = true,
        };
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(3.2f, 2.8f, 2.0f, 1));
        ramp.SetColor(1, new Color(1.0f, 0.2f, 0.04f, 0));
        var bits = new CpuParticles3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.012f, 0.16f, 0.012f), Material = hot },
            Amount = 90, Lifetime = 0.8f, LifetimeRandomness = 0.6f, OneShot = true, Explosiveness = 1f,
            Direction = Vector3.Up, Spread = 180f, InitialVelocityMin = 3f, InitialVelocityMax = 13f,
            Gravity = new Vector3(0, -9.8f, 0), DampingMin = 1f, DampingMax = 3f, ScaleAmountMin = 0.5f, ScaleAmountMax = 1.5f,
            ColorRamp = ramp, Layers = World.BothLayers, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        bits.SetParticleFlag(CpuParticles3D.ParticleFlags.AlignYToVelocity, true);
        // and the smoke and dust it leaves hanging
        var grey = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoTexture = GD.Load<Texture2D>("res://assets/ui/puff.png"),
            AlbedoColor = new Color(0.30f, 0.29f, 0.27f, 0.7f), BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            VertexColorUseAsAlbedo = true, BillboardKeepScale = true,
        };
        var thin = new Gradient();
        thin.SetColor(0, new Color(1, 1, 1, 1));
        thin.SetColor(1, new Color(1, 1, 1, 0));
        var smoke = new CpuParticles3D
        {
            Mesh = new QuadMesh { Size = Vector2.One, Material = grey },
            Amount = 34, Lifetime = 2.8f, OneShot = true, Explosiveness = 0.95f,
            Direction = Vector3.Up, Spread = 180f, InitialVelocityMin = 0.6f, InitialVelocityMax = 4.5f,
            Gravity = new Vector3(0, 0.25f, 0), DampingMin = 2.5f, DampingMax = 4f, ScaleAmountMin = 0.7f, ScaleAmountMax = 1.9f,
            ColorRamp = thin, Layers = World.BothLayers, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        foreach (var p in new[] { bits, smoke })
        {
            Sfx.Holder.AddChild(p);
            p.GlobalPosition = pos + Vector3.Up * 0.1f;
            p.Emitting = true;
            var gone = p;
            p.GetTree().CreateTimer(3.4).Timeout += gone.QueueFree;
        }

        // each machine decides what it did to its own player
        var player = Player.I;
        if (player != null && Game.State != GameState.Menu)
        {
            float d = (player.GlobalPosition + Vector3.Up * 1.0f).DistanceTo(pos);
            player.Shake(Mathf.Clamp(1.6f - d * 0.1f, 0, 1.2f));
            if (d < BodyReach) Game.Main.Hurt(75f * (1 - d / BodyReach), pos);
        }
        if (!mine) return;
        foreach (var w in Walker.All.ToArray())
            if (GodotObject.IsInstanceValid(w) && w.Alive && (w.GlobalPosition + Vector3.Up * 1.0f).DistanceTo(pos) < TurretReach + 0.4f) w.Damage(6, true, Achievements.Clapped);
        if (Robot.I != null && GodotObject.IsInstanceValid(Robot.I) && Robot.I.Alive && (Robot.I.GlobalPosition + Vector3.Up * 1.0f).DistanceTo(pos) < TurretReach + 0.4f) Robot.I.Damage(Robot.BombDamage, true);
        Walker.Noise(pos, 45f);
        foreach (var t in world.Turrets.Values.ToArray())
        {
            if (!GodotObject.IsInstanceValid(t) || t.Hp <= 0) continue;
            float d = t.Eye.DistanceTo(pos);
            if (t.Big) d = Mathf.Min(d, (t.GlobalPosition + Vector3.Up * 1.5f).DistanceTo(pos) - 0.8f);   // anywhere under it counts
            if (d < TurretReach) t.Damage(t.Big ? 6 : Turret.FullHp, true, Achievements.Clapped);
        }
    }
}
