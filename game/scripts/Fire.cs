using Godot;

namespace Nothing;

/// <summary>
/// Level -14: the hall to the way out is on fire, and stays on fire. The sprinklers over it are fed
/// from the flooded plant room, through three lines with a wheel on each. Water takes the easy way:
/// it only goes up to the hall when the feed and the hall main are open and the way down is shut.
/// Leave it any other way and the hall takes light again.
/// </summary>
public static class Deep
{
    public const int Level = 6;
    /// <summary>The middle one of the three cells that burn.</summary>
    public static readonly Vector3I FireCell = new(12, 16, Level);
    public static readonly Vector3I PoolCell = new(17, 15, Level);
    public static readonly Vector3I ManifoldCell = new(19, 14, Level);
    public static readonly Vector3I DeskCell = new(24, 15, Level);

    public const int Feed = 0, Sump = 1, Main = 2;
    /// <summary>One bit per line, set is open. As found, only the way down is open.</summary>
    public const int StartMask = 1 << Sump, SprayMask = (1 << Feed) | (1 << Main);
    /// <summary>The band on each line, as one of Power.Colours: blue, red, yellow.</summary>
    public static readonly int[] Colour = { 2, 0, 1 };
    public static readonly float[] WheelX = { -0.8f, 0f, 0.8f };
    /// <summary>
    /// The tank let into the floor of the plant room: six cells against the north wall, under the three lines,
    /// this deep, and a row of three more south of them where the floor slopes back up out of it.
    /// </summary>
    public const float PoolDepth = 0.75f;
    /// <summary>Where the water stands, against the floor of the room: full it is level with the floor, drunk dry a film is left on the bottom.</summary>
    public const float PoolFull = -0.03f, PoolEmpty = -0.70f;
    public static bool TankCell(int x, int y, int l) => l == Level && x >= 18 && x <= 20 && y >= 14 && y <= 15;
    public static bool RampCell(int x, int y, int l) => l == Level && x >= 18 && x <= 20 && y == 16;
    public static bool Sunk(int x, int y, int l) => TankCell(x, y, l) || RampCell(x, y, l);

    public static bool Burning(int x, int y, int l) => l == Level && x == FireCell.X && Mathf.Abs(y - FireCell.Y) <= 1;
}

/// <summary>The burning hall: flames, smoke, the heat that stops you, and the sprinklers over it.</summary>
public partial class Blaze : Node3D
{
    public uint Layer = 256;
    const float Reach = 4.4f;   // half the length that burns
    CpuParticles3D _flames, _smoke, _rain, _steam;
    readonly OmniLight3D[] _lights = new OmniLight3D[3];
    readonly float[] _flicker = { 1, 1, 1 };
    AudioStreamPlayer3D _roar, _hiss;
    CollisionShape3D[] _heat;
    bool _blocked = true, _wasSpraying;
    float _burn, _told, _twitch;

    public override void _Ready()
    {
        var flame = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add, AlbedoTexture = GD.Load<Texture2D>("res://assets/ui/flame.png"),
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, VertexColorUseAsAlbedo = true, DisableFog = true,
        };
        var heat = new Gradient();
        heat.SetColor(0, new Color(1.5f, 1.2f, 0.6f, 0));
        heat.SetColor(1, new Color(0.5f, 0.08f, 0.02f, 0));
        heat.AddPoint(0.12f, new Color(1.6f, 1.15f, 0.45f, 1));
        heat.AddPoint(0.6f, new Color(1.25f, 0.45f, 0.10f, 0.85f));
        var swell = new Curve();
        swell.AddPoint(new Vector2(0, 0.45f));
        swell.AddPoint(new Vector2(0.3f, 1));
        swell.AddPoint(new Vector2(1, 0.35f));
        _flames = new CpuParticles3D
        {
            Mesh = new QuadMesh { Size = new Vector2(1.0f, 1.5f), Material = flame },
            Amount = 130, Lifetime = 0.9f, LifetimeRandomness = 0.4f, Randomness = 1f,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(1.2f, 0.05f, Reach),
            Direction = Vector3.Up, Spread = 14f, InitialVelocityMin = 0.5f, InitialVelocityMax = 1.6f, Gravity = new Vector3(0, 2.4f, 0),
            ScaleAmountMin = 0.7f, ScaleAmountMax = 1.5f, ScaleAmountCurve = swell, ColorRamp = heat,
            Position = new Vector3(0, 0.55f, 0), Layers = Layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityAabb = new Aabb(new Vector3(-2, -1, -Reach - 1), new Vector3(4, 5, 2 * Reach + 2)),
        };
        AddChild(_flames);

        var soot = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoTexture = GD.Load<Texture2D>("res://assets/ui/puff.png"),
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, VertexColorUseAsAlbedo = true,
        };
        var fade = new Gradient();
        fade.SetColor(0, new Color(0.05f, 0.045f, 0.04f, 0));
        fade.SetColor(1, new Color(0.03f, 0.03f, 0.03f, 0));
        fade.AddPoint(0.25f, new Color(0.05f, 0.045f, 0.04f, 0.55f));
        _smoke = new CpuParticles3D
        {
            Mesh = new QuadMesh { Size = Vector2.One, Material = soot },
            Amount = 36, Lifetime = 2.4f, Randomness = 1f,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(1.1f, 0.1f, Reach),
            Direction = Vector3.Up, Spread = 20f, InitialVelocityMin = 0.5f, InitialVelocityMax = 1.0f, Gravity = new Vector3(0, 0.2f, 0),
            ScaleAmountMin = 1.2f, ScaleAmountMax = 2.4f, ColorRamp = fade,
            Position = new Vector3(0, 1.5f, 0), Layers = Layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_smoke);

        for (int i = 0; i < 3; i++)
        {
            _lights[i] = new OmniLight3D
            {
                Position = new Vector3(0, 1.1f, (i - 1) * 3f), LightColor = new Color(1.0f, 0.50f, 0.16f), LightEnergy = 3f,
                OmniRange = 10f, OmniAttenuation = 1.1f, LightCullMask = Layer | World.HandLayer, ShadowEnabled = i == 1,
                LightVolumetricFogEnergy = 2.2f,
            };
            AddChild(_lights[i]);
        }

        // what is left of the walls and the floor
        var burn = GD.Load<Texture2D>("res://assets/ui/burn.png");
        for (int i = 0; i < 9; i++)
        {
            float z = -3.9f + i * 0.98f, s = 1.7f + 0.9f * Map.Rand(i, 3, 6, 91);
            bool floor = i % 3 == 1;
            float side = i % 2 == 0 ? -1 : 1;
            var basis = floor ? Basis.Identity : new Basis(new Vector3(0, 0, side), new Vector3(-side, 0, 0), Vector3.Down);
            AddChild(new Decal
            {
                Size = new Vector3(s, 0.4f, s * (floor ? 1 : 1.3f)), TextureAlbedo = burn, CullMask = Layer, NormalFade = 0.3f,
                Transform = new Transform3D(basis, floor ? new Vector3(0.3f * side, 0.05f, z) : new Vector3(side * 1.38f, 0.9f + 0.5f * Map.Rand(i, 4, 6, 92), z)),
            });
        }

        // the main along the ceiling, and a head over each cell
        for (int i = -1; i <= 1; i++)
        {
            var pipe = Kit.Make("sprinkler", false);
            pipe.Layers = Layer;
            pipe.Position = new Vector3(0, 3, i * 3f);
            AddChild(pipe);
        }
        var drop = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.75f, 0.85f, 0.9f, 0.35f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        _rain = new CpuParticles3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.006f, 0.16f, 0.006f), Material = drop },
            Amount = 320, Lifetime = 0.62f, Randomness = 1f, Emitting = false,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(1.3f, 0.02f, Reach),
            Direction = Vector3.Down, Spread = 9f, InitialVelocityMin = 3.5f, InitialVelocityMax = 5.5f, Gravity = new Vector3(0, -9.8f, 0),
            Position = new Vector3(0, 2.74f, 0), Layers = Layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _rain.SetParticleFlag(CpuParticles3D.ParticleFlags.AlignYToVelocity, true);
        AddChild(_rain);

        var white = (StandardMaterial3D)soot.Duplicate();
        var cloud = new Gradient();
        cloud.SetColor(0, new Color(0.8f, 0.8f, 0.78f, 0));
        cloud.SetColor(1, new Color(0.7f, 0.7f, 0.7f, 0));
        cloud.AddPoint(0.2f, new Color(0.8f, 0.8f, 0.78f, 0.35f));
        _steam = new CpuParticles3D
        {
            Mesh = new QuadMesh { Size = Vector2.One, Material = white },
            Amount = 40, Lifetime = 1.8f, Randomness = 1f, Emitting = false,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(1.2f, 0.1f, Reach),
            Direction = Vector3.Up, Spread = 25f, InitialVelocityMin = 0.8f, InitialVelocityMax = 1.8f, Gravity = new Vector3(0, 0.6f, 0),
            ScaleAmountMin = 1.0f, ScaleAmountMax = 2.2f, ColorRamp = cloud,
            Position = new Vector3(0, 0.4f, 0), Layers = Layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_steam);

        // too hot to walk into, from either end. Bullets and bombs do not mind.
        var wall = new StaticBody3D { CollisionLayer = 16, CollisionMask = 0 };
        _heat = new CollisionShape3D[2];
        for (int i = 0; i < 2; i++)
        {
            _heat[i] = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(3, 3, 0.2f) }, Position = new Vector3(0, 1.5f, (i == 0 ? -1 : 1) * (Reach + 0.25f)) };
            wall.AddChild(_heat[i]);
        }
        AddChild(wall);

        _roar = new AudioStreamPlayer3D { Stream = Sfx.Loop("fire_loop"), Bus = "World", VolumeDb = 2f, UnitSize = 9f, MaxDistance = 48f };
        AddChild(_roar);
        _hiss = new AudioStreamPlayer3D { Stream = Sfx.Loop("spray_loop"), Bus = "World", VolumeDb = -3f, UnitSize = 7f, MaxDistance = 36f, Position = new Vector3(0, 2.6f, 0) };
        AddChild(_hiss);
        _wasSpraying = World.I.Spraying;
        Apply(World.I.Fire);
    }

    void Apply(float fire)
    {
        bool alight = fire > 0.02f;
        _flames.Emitting = alight;
        _smoke.Emitting = fire > 0.1f;
        _flames.ScaleAmountMin = 0.25f + 0.45f * fire;
        _flames.ScaleAmountMax = 0.5f + 1.0f * fire;
        _flames.Position = new Vector3(0, 0.15f + 0.4f * fire, 0);
        for (int i = 0; i < 3; i++)
        {
            _lights[i].Visible = alight;
            _lights[i].LightEnergy = 3.2f * fire * _flicker[i];
        }
        bool block = fire > 0.3f;
        if (block != _blocked)
        {
            _blocked = block;
            foreach (var s in _heat) s.SetDeferred(CollisionShape3D.PropertyName.Disabled, !block);
        }
        if (alight)
        {
            _roar.VolumeDb = Mathf.Lerp(-22f, 2f, fire);
            if (!_roar.Playing) _roar.Play();
        }
        else if (_roar.Playing) _roar.Stop();
    }

    public override void _Process(double delta)
    {
        var world = World.I;
        if (world == null) return;
        float dt = (float)delta, fire = world.Fire;
        if ((_twitch -= dt) <= 0)
        {
            _twitch = 0.06f;
            for (int i = 0; i < 3; i++) _flicker[i] = (float)GD.RandRange(0.65, 1.15);
        }
        Apply(fire);

        bool spraying = world.Spraying;
        _rain.Emitting = spraying;
        _steam.Emitting = spraying && fire > 0.03f;
        if (spraying && !_hiss.Playing) _hiss.Play();
        else if (!spraying && _hiss.Playing) _hiss.Stop();
        if (spraying && !_wasSpraying && fire > 0.3f) Sfx.At(GlobalPosition + Vector3.Up, "steam", 4f, 1f, 16f);
        _wasSpraying = spraying;

        var player = Player.I;
        _told -= dt;
        _burn -= dt;
        if (player == null || Game.State == GameState.Menu || fire <= 0.3f) return;
        var p = ToLocal(player.GlobalPosition);
        if (Mathf.Abs(p.X) > 1.6f || p.Y < -1 || p.Y > 3.5f) return;
        float along = Mathf.Abs(p.Z);
        if (along < Reach + 1.5f && _told <= 0)
        {
            _told = 9f;
            Game.Hud.Flash(along < Reach ? "You are on fire." : "The hall is burning from one end to the other. You cannot walk into that.");
        }
        if (along < Reach + 0.1f && _burn <= 0)
        {
            _burn = 0.5f;
            Game.Main.Hurt(18 * fire, GlobalPosition);
        }
    }
}

/// <summary>
/// The water in the tank in the plant room floor, and the sides of the tank. Sits at the middle of the room;
/// the tank is the nine metres east of that and runs from the north wall to the top of the slope.
/// </summary>
public partial class Pool : Node3D
{
    public uint Layer = 256;
    MeshInstance3D _surface;
    StandardMaterial3D _mat;
    float _told;

    public override void _Ready()
    {
        var ripples = new NoiseTexture2D
        {
            Width = 256, Height = 256, Seamless = true, AsNormalMap = true, BumpStrength = 5f,
            Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.035f, FractalOctaves = 3 },
        };
        _mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.012f, 0.020f, 0.016f, 0.93f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.12f, Metallic = 0.25f, MetallicSpecular = 0.9f,
            NormalEnabled = true, NormalTexture = ripples, NormalScale = 0.16f, Uv1Scale = new Vector3(3, 3, 3),
        };
        _surface = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(8.88f, 8.88f), Material = _mat },
            Layers = Layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_surface);

        // the sides of the tank: poured concrete, the same as the floor it is cut into
        Material side = null;
        if (Kit.Mesh("floor").SurfaceGetMaterial(0) is BaseMaterial3D floor)
        {
            var m = (BaseMaterial3D)floor.Duplicate();
            m.Uv1Triplanar = true;
            m.Uv1WorldTriplanar = true;
            m.Uv1Scale = Vector3.One / 3f;
            side = m;
        }
        var body = new StaticBody3D();
        AddChild(body);
        void Side(Vector3 size, Vector3 at)
        {
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size, Material = side }, Position = at, Layers = Layer });
            body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = at });
        }
        float h = Deep.PoolDepth + 0.1f, mid = -h / 2 - 0.004f;
        Side(new Vector3(9.24f, h, 0.24f), new Vector3(4.5f, mid, -6f));     // under the north wall
        Side(new Vector3(0.24f, h, 9f), new Vector3(9f, mid, -1.5f));        // under the east wall
        Side(new Vector3(0.24f, h, 9f), new Vector3(0f, mid, -1.5f));        // the kerb the rest of the room stops at
    }

    public override void _Process(double delta)
    {
        var world = World.I;
        if (world == null) return;
        float dt = (float)delta, y = Mathf.Lerp(Deep.PoolEmpty, Deep.PoolFull, world.Pool);
        _surface.Position = new Vector3(4.44f, y, -1.44f);
        _mat.Uv1Offset += new Vector3(0.010f, 0.006f, 0) * dt * (world.Spraying && world.Pool > 0 ? 4f : 1f);
        _told -= dt;
        var player = Player.I;
        if (player == null || _told > 0 || world.Pool < 0.5f || Game.State != GameState.Playing) return;
        var p = ToLocal(player.GlobalPosition);
        if (p.X < 0 || p.X > 9 || p.Z < -6 || p.Z > 1.5f || p.Y > -0.4f || p.Y < -1.5f) return;
        _told = 60f;
        Game.Hud.Flash("The water is to your knees and very cold. Something under it gets out of your way.");
    }
}

/// <summary>The three lines on the wall of the plant room, each with a band of paint and a handwheel.</summary>
public partial class Manifold : Node3D
{
    public uint Layer = 256;

    public override void _Ready()
    {
        var header = Kit.Make("valve_header");
        header.Layers = Layer;
        AddChild(header);
        for (int i = 0; i < 3; i++)
        {
            float x = Deep.WheelX[i];
            var pipe = Kit.Make("valve_pipe");
            pipe.Layers = Layer;
            pipe.Position = new Vector3(x, 0, 0);
            AddChild(pipe);
            Power.Wire(this, Deep.Colour[i], new Vector3(x, 1.84f, 0.18f), new Vector3(x, 1.98f, 0.18f), Layer, 0.074f);
            AddChild(new SprayWheel { Index = i, Layer = Layer, Position = new Vector3(x, 1.15f, 0.585f) });
            // and on down past the floor, into the tank
            int paint = Kit.SurfaceOf("valve_pipe", "door");
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.07f, Height = Deep.PoolDepth + 0.1f, RadialSegments = 16, Material = paint >= 0 ? Kit.Mesh("valve_pipe").SurfaceGetMaterial(paint) : null },
                Position = new Vector3(x, -(Deep.PoolDepth + 0.1f) / 2 + 0.03f, 0.18f), Layers = Layer,
            });
        }
    }
}

public partial class SprayWheel : Node3D, IInteractable
{
    public int Index;
    public uint Layer = 256;
    MeshInstance3D _wheel;
    float _turn;

    bool Open => World.I != null && (World.I.Lines & (1 << Index)) != 0;
    public string Prompt => Open ? "Close the valve" : "Open the valve";

    public override void _Ready()
    {
        _wheel = Kit.Make("valve_hand");
        _wheel.Layers = Layer;
        AddChild(_wheel);
        var body = new InteractBody { CollisionLayer = 2, CollisionMask = 0, Target = this };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.44f, 0.44f, 0.5f) }, Position = new Vector3(0, 0, -0.15f) });
        AddChild(body);
        _turn = Open ? 1 : 0;
        _wheel.Rotation = new Vector3(0, 0, _turn * 9f);
    }

    public override void _Process(double delta)
    {
        if (World.I == null) return;
        float to = Open ? 1 : 0;
        if (_turn == to) return;
        _turn = Mathf.MoveToward(_turn, to, (float)delta / 1.3f);
        _wheel.Rotation = new Vector3(0, 0, _turn * 9f);
    }

    public void Interact(Player player) => Game.Main.TurnLine(Index);
}
