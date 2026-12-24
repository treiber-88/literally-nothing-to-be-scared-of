using Godot;

namespace Nothing;

public partial class Player : CharacterBody3D
{
    public static Player I;

    const float EyeHeight = 1.62f;
    const float WalkSpeed = 2.4f;
    const float RunSpeed = 4.3f;
    const float MouseSens = 0.0022f;
    const float TorchEnergy = 7.5f;

    public Camera3D Cam;
    public IInteractable Target;
    public bool TorchOn;
    public Gun Gun;
    public float Pitch => _pitch;
    public Vector2 TorchLag => _torchLag;
    /// <summary>How far the head is off its rest position this frame, for things carried in the hand.</summary>
    public Vector3 Bob { get; private set; }

    SpotLight3D _torch;
    Node3D _torchRig;
    Vector2 _torchLag;
    Node3D _held;
    /// <summary>What is carried in the free hand, ready to throw. Still counted in the inventory.</summary>
    public ItemDef InHand { get; private set; }
    Node3D _handRig;
    float _handRaise;
    CameraAttributesPractical _attr;
    float _pitch;
    float _stride;
    float _shake;
    float _bobAmount;
    float _kick;
    /// <summary>On the slide: it moves you, and you sit low.</summary>
    public bool Riding;
    float _low;

    public override void _Ready()
    {
        I = this;
        CollisionLayer = 4;
        CollisionMask = 1 | 16;   // the building, and the laser gate
        FloorSnapLength = 0.4f;
        FloorConstantSpeed = true;
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.32f, Height = 1.75f }, Position = new Vector3(0, 0.875f, 0) });

        _attr = new CameraAttributesPractical { DofBlurFarDistance = 0.7f, DofBlurFarTransition = 0.6f, DofBlurAmount = 0.11f };
        Cam = new Camera3D { Position = new Vector3(0, EyeHeight, 0), Fov = 72, Near = 0.04f, Far = 70, Attributes = _attr, Current = true };
        AddChild(Cam);

        _torchRig = new Node3D();
        Cam.AddChild(_torchRig);
        _torch = new SpotLight3D
        {
            Position = new Vector3(0.17f, -0.17f, -0.05f),
            LightColor = new Color(1.0f, 0.91f, 0.74f),
            LightEnergy = TorchEnergy,
            SpotRange = 18f,
            SpotAngle = 31f,
            SpotAngleAttenuation = 0.5f,
            SpotAttenuation = 0.95f,
            ShadowEnabled = true,
            ShadowBias = 0.05f,
            LightVolumetricFogEnergy = 0.55f,
            LightCullMask = World.BothLayers,
            LightProjector = TorchCookie(),
            Visible = false,
        };
        _torchRig.AddChild(_torch);

        Gun = new Gun(this);
        Cam.AddChild(Gun);
    }

    /// <summary>The uneven beam of a cheap torch: hot centre, dark ring, soft spill (painted by art/make_textures.py).</summary>
    static Texture2D TorchCookie() => GD.Load<Texture2D>("res://assets/ui/torch_cookie.png");

    public void Teleport(Vector3 pos, float yawDeg, float pitchDeg = 0)
    {
        GlobalPosition = pos;
        Rotation = new Vector3(0, Mathf.DegToRad(yawDeg), 0);
        _pitch = Mathf.DegToRad(pitchDeg);
        Cam.Rotation = new Vector3(_pitch, 0, 0);
        Velocity = Vector3.Zero;
    }

    public void SetTorch(bool on, bool click = true)
    {
        TorchOn = on;
        _torch.Visible = on;
        if (click) Sfx.Flat("click", -10f, on ? 1.0f : 0.85f);
    }

    public void Shake(float amount) => _shake = Mathf.Max(_shake, amount);

    /// <summary>Recoil: the view jumps up and settles back.</summary>
    public void Kick(float radians) => _kick += radians;

    // ------------------------------------------------------------------ examining things
    public void ShowHeld(ItemDef def)
    {
        HideHeld();
        _held = new Node3D { Position = new Vector3(0, -0.012f, -0.36f) };
        Cam.AddChild(_held);
        var mesh = Kit.Make(def.Mesh, false);
        mesh.Layers = 2;
        mesh.Scale = Vector3.One * def.HeldScale;
        mesh.RotationDegrees = def.HeldRot;
        mesh.Position = -(mesh.Basis * mesh.Mesh.GetAabb().GetCenter());
        _held.AddChild(mesh);
        _held.AddChild(new OmniLight3D
        {
            Position = new Vector3(-0.16f, 0.20f, 0.30f), LightEnergy = 1.1f, OmniRange = 1.6f,
            LightColor = new Color(1, 0.92f, 0.78f), LightCullMask = 2,
        });
        _held.AddChild(new OmniLight3D
        {
            Position = new Vector3(0.30f, -0.05f, 0.22f), LightEnergy = 0.5f, OmniRange = 1.6f,
            LightColor = new Color(0.70f, 0.85f, 1.0f), LightCullMask = 2,
        });
        _attr.DofBlurFarEnabled = true;
    }

    public void HideHeld()
    {
        _held?.QueueFree();
        _held = null;
        _attr.DofBlurFarEnabled = false;
    }

    // ------------------------------------------------------------------ carrying one thing ready to throw
    static readonly Vector3 HandRest = new(0.21f, -0.19f, -0.44f);

    /// <summary>Takes the thing into the hand (null empties it). It comes up from below each time.</summary>
    public void SetInHand(ItemDef def)
    {
        InHand = def;
        _handRig?.QueueFree();
        _handRig = null;
        _handRaise = 0;
        if (def == null) return;
        _handRig = new Node3D { Position = HandRest + Vector3.Down * 0.3f, Visible = false };
        Cam.AddChild(_handRig);
        var mesh = Kit.Make(def.Mesh, false);
        mesh.Layers = World.HandLayer;
        var box = mesh.Mesh.GetAabb();
        float longest = Mathf.Max(box.Size.X, Mathf.Max(box.Size.Y, box.Size.Z));
        mesh.Scale = Vector3.One * Mathf.Min(1f, 0.19f / Mathf.Max(longest, 0.01f));   // true size, unless it would fill the view
        mesh.RotationDegrees = def.HeldRot + new Vector3(8, 25, 0);
        mesh.Position = -(mesh.Basis * box.GetCenter());
        _handRig.AddChild(mesh);
        // enough light of its own that it is not a hole in the picture
        _handRig.AddChild(new OmniLight3D
        {
            Position = new Vector3(-0.20f, 0.22f, 0.22f), LightColor = new Color(1.0f, 0.91f, 0.74f), LightEnergy = 0.22f,
            OmniRange = 1.2f, LightCullMask = World.HandLayer,
        });
    }

    // ------------------------------------------------------------------ input
    public override void _UnhandledInput(InputEvent ev)
    {
        if (ev is not InputEventMouseMotion mm || Input.MouseMode != Input.MouseModeEnum.Captured) return;
        if (Game.State == GameState.Playing)
        {
            RotateY(-mm.Relative.X * MouseSens);
            _pitch = Mathf.Clamp(_pitch - mm.Relative.Y * MouseSens, -1.45f, 1.45f);
            Cam.Rotation = new Vector3(_pitch, 0, Cam.Rotation.Z);
            _torchLag += new Vector2(mm.Relative.Y, mm.Relative.X) * MouseSens * 0.55f;
            _torchLag = _torchLag.LimitLength(0.16f);
        }
        else if (Game.State == GameState.Inspecting && _held != null)
        {
            _held.Basis = new Basis(Vector3.Up, mm.Relative.X * 0.008f) * new Basis(Vector3.Right, mm.Relative.Y * 0.008f) * _held.Basis;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (Riding)
        {
            World.I?.UpdateAround(GlobalPosition);
            return;
        }
        var v = Velocity;
        bool playing = Game.State == GameState.Playing;
        var input = playing ? Input.GetVector("left", "right", "forward", "back") : Vector2.Zero;
        bool running = playing && Input.IsActionPressed("sprint") && input.Y < -0.1f;
        var wish = Transform.Basis * new Vector3(input.X, 0, input.Y) * (running ? RunSpeed : WalkSpeed);
        var flat = new Vector3(v.X, 0, v.Z).MoveToward(wish, (wish == Vector3.Zero ? 16f : 12f) * dt);
        v = new Vector3(flat.X, IsOnFloor() ? -0.5f : v.Y - 12f * dt, flat.Z);
        Velocity = v;
        MoveAndSlide();

        float speed = new Vector3(Velocity.X, 0, Velocity.Z).Length();
        float strideLength = running ? 1.08f : 0.76f;
        _bobAmount = Mathf.MoveToward(_bobAmount, speed > 0.4f ? 1 : 0, dt * 5);
        if (speed > 0.4f)
        {
            _stride += speed * dt / strideLength;
            if (_stride >= 1f)
            {
                _stride -= 1f;
                Sfx.Flat(Sfx.Pick("step", 6), running ? -9f : -14f, (float)GD.RandRange(0.92, 1.08), "World");
                if (running) Walker.Noise(GlobalPosition, 11f);   // running is heard; walking is not
            }
        }
        if (GlobalPosition.Y < Map.FloorY(Map.LevelCount - 1) - 6f)   // should never happen; do not let it be fatal
            Teleport(Map.Center(Map.StartCell.X, Map.StartCell.Y, Map.StartCell.Z) + new Vector3(-0.2f, 0.1f, 0.5f), 180);
        World.I?.UpdateAround(GlobalPosition);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;

        // head bob and the jolt from a slamming door
        float bob = Mathf.Sin(_stride * Mathf.Pi);
        var offset = new Vector3(0, -bob * 0.028f * _bobAmount, 0);
        float roll = Mathf.Sin(_stride * Mathf.Tau) * 0.004f * _bobAmount;
        if (_shake > 0.001f)
        {
            offset += new Vector3(GD.Randf() - 0.5f, GD.Randf() - 0.5f, 0) * _shake * 0.05f;
            roll += (GD.Randf() - 0.5f) * _shake * 0.03f;
            _shake = Mathf.MoveToward(_shake, 0, dt * 1.8f);
        }
        _kick = Mathf.Lerp(_kick, 0, 1 - Mathf.Exp(-dt * 9f));
        _low = Mathf.MoveToward(_low, Riding ? 0.62f : 0, dt * 2.2f);
        Cam.Position = new Vector3(0, EyeHeight - _low, 0) + offset;
        Cam.Rotation = new Vector3(_pitch + _kick, 0, roll);
        Bob = new Vector3(Mathf.Sin(_stride * Mathf.Pi * 2) * 0.004f, bob * 0.006f, 0) * _bobAmount;

        // the torch beam trails a little behind the eyes, and the bulb is not well
        _torchLag = _torchLag.Lerp(Vector2.Zero, 1 - Mathf.Exp(-dt * 7f));
        _torchRig.Rotation = new Vector3(_torchLag.X, _torchLag.Y, 0);
        if (TorchOn)
        {
            float n = Mathf.Sin((float)Time.GetTicksMsec() * 0.013f) * Mathf.Sin((float)Time.GetTicksMsec() * 0.0031f);
            _torch.LightEnergy = TorchEnergy * (n > 0.93f ? 0.55f : 1f - 0.04f * n);
        }

        if (_handRig != null)
        {
            bool up = Game.State == GameState.Playing && !Gun.Drawn;
            _handRaise = Mathf.MoveToward(_handRaise, up ? 1 : 0, dt * 5f);
            _handRig.Visible = _handRaise > 0.01f;
            float low = 1 - _handRaise;
            _handRig.Position = HandRest + new Vector3(Bob.X, Bob.Y - 0.30f * low, 0);
            _handRig.Rotation = new Vector3(_torchLag.X * 0.5f - 0.5f * low, _torchLag.Y * 0.5f, 0);
        }

        // what is under the crosshair
        Target = null;
        if (Game.State == GameState.Playing)
        {
            var from = Cam.GlobalPosition;
            var to = from - Cam.GlobalBasis.Z * 2.3f;
            var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, 3));
            if (hit.Count > 0)
            {
                var col = hit["collider"].AsGodotObject();
                if (col is Pickup p) Target = p;
                else if (col is InteractBody ib) Target = ib.Target;
            }
        }
        Game.Hud?.SetPrompt(Target?.Prompt ?? "");
    }
}
