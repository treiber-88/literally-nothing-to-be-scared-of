using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Nothing;

/// <summary>
/// Two-player co-op. One machine hosts, the other joins by address. Each machine builds the
/// building for itself (it is the same building: the plan and every random choice are fixed),
/// and only what the players do to it is sent: where they are, doors, pickups, shots.
/// What each of you sees out of the corner of your eye is not sent. That is yours alone.
/// </summary>
public partial class Net : Node
{
    public const int Port = 24565;
    public Mate Mate;
    public int PosesReceived, DoorEvents, ShotsHeard, TakesReceived;   // counters for the self-test

    float _sendIn;

    public bool Online => Multiplayer.MultiplayerPeer is ENetMultiplayerPeer p && p.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Disconnected;
    public bool Hosting => Online && Multiplayer.IsServer();
    public bool Joined => Online && !Multiplayer.IsServer();
    public int PeerCount => Online ? Multiplayer.GetPeers().Length : 0;

    public override void _Ready()
    {
        Multiplayer.PeerConnected += OnPeerConnected;
        Multiplayer.PeerDisconnected += OnPeerDisconnected;
        Multiplayer.ConnectionFailed += () => { Close(); Game.Main.ToMenu("Nobody answered at that address."); };
        Multiplayer.ServerDisconnected += () => { Close(); Game.Main.ToMenu("The connection to the host was lost."); };
    }

    public static string LocalAddress()
    {
        foreach (var a in IP.GetLocalAddresses())
            if (a.Contains('.') && !a.StartsWith("127.") && !a.StartsWith("169.254.")) return a;
        return "127.0.0.1";
    }

    public Error Host()
    {
        Close();
        var peer = new ENetMultiplayerPeer();
        var err = peer.CreateServer(Port, 1);
        if (err == Error.Ok) Multiplayer.MultiplayerPeer = peer;
        return err;
    }

    public Error Join(string address)
    {
        Close();
        var peer = new ENetMultiplayerPeer();
        var err = peer.CreateClient(address, Port);
        if (err == Error.Ok) Multiplayer.MultiplayerPeer = peer;
        return err;
    }

    public void Close()
    {
        if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer p) p.Close();
        Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
        DropMate();
    }

    void DropMate()
    {
        if (Mate != null && IsInstanceValid(Mate)) Mate.QueueFree();
        Mate = null;
    }

    void OnPeerConnected(long id)
    {
        if (!Multiplayer.IsServer() || World.I == null) return;
        // tell the newcomer what the building has already lost and which doors have moved
        var doors = new Godot.Collections.Array<int>();
        foreach (var kv in World.I.DoorStates)
        {
            doors.Add(kv.Key.X); doors.Add(kv.Key.Y); doors.Add(kv.Key.Z);
            doors.Add(kv.Value.open ? 1 : 0); doors.Add(kv.Value.sign);
        }
        RpcId(id, nameof(Welcome), new Godot.Collections.Array<int>(World.I.Taken), doors);
        Game.Hud?.Flash("Someone else is in the building now.");
    }

    void OnPeerDisconnected(long id)
    {
        DropMate();
        if (Multiplayer.IsServer()) Game.Hud?.Flash("You are alone again.");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Welcome(Godot.Collections.Array<int> taken, Godot.Collections.Array<int> doors)
    {
        var d = new SaveData();
        d.Taken.AddRange(taken);
        for (int i = 0; i + 4 < doors.Count; i += 5)
            d.Doors.Add((new Vector3I(doors[i], doors[i + 1], doors[i + 2]), doors[i + 3] != 0, doors[i + 4]));
        Game.Main.StartGame(d, guest: true);
    }

    // ------------------------------------------------------------------ sending
    public override void _Process(double delta)
    {
        var player = Player.I;
        if (PeerCount == 0 || player == null || World.I == null) return;
        _sendIn -= (float)delta;
        if (_sendIn > 0) return;
        _sendIn = 0.05f;
        int flags = (player.TorchOn ? 1 : 0) | (player.Gun.Drawn ? 2 : 0);
        Rpc(nameof(Pose), player.GlobalPosition, player.Rotation.Y, player.Pitch, flags);
    }

    public void SendDoor(Vector3I key, int action, int sign)
    {
        if (PeerCount > 0) Rpc(nameof(DoorMoved), key, action, sign);
    }

    public void SendTook(int id)
    {
        if (PeerCount > 0) Rpc(nameof(Took), id);
    }

    public void SendShot(Vector3 from, Vector3 dir)
    {
        if (PeerCount > 0) Rpc(nameof(Shot), from, dir);
    }

    // ------------------------------------------------------------------ receiving
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    void Pose(Vector3 pos, float yaw, float pitch, int flags)
    {
        if (World.I == null || Game.Main.Session == null) return;
        PosesReceived++;
        if (Mate == null || !IsInstanceValid(Mate))
        {
            Mate = new Mate();
            Game.Main.Session.AddChild(Mate);
            Mate.Snap(pos, yaw);
        }
        Mate.Target(pos, yaw, pitch, (flags & 1) != 0, (flags & 2) != 0);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void DoorMoved(Vector3I key, int action, int sign)
    {
        if (World.I == null) return;
        DoorEvents++;
        if (World.I.Doors.TryGetValue(key, out var door) && IsInstanceValid(door)) door.Remote(action, sign);
        else World.I.DoorStates[key] = (action == 1, sign);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Took(int id)
    {
        if (World.I == null) return;
        TakesReceived++;
        World.I.Taken.Add(id);
        if (World.I.Pickups.TryGetValue(id, out var p) && IsInstanceValid(p))
        {
            Sfx.At(p.GlobalPosition, "pickup", -10f);
            p.QueueFree();
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Shot(Vector3 from, Vector3 dir)
    {
        var player = Player.I;
        if (World.I == null || player == null) return;
        ShotsHeard++;
        Sfx.At(from, Sfx.Pick("shot", 3), 6f, (float)GD.RandRange(0.96, 1.04), 22f, 6000f);
        if (Mate != null && IsInstanceValid(Mate)) Mate.Flash();
        Ambience.I?.Startle();
        var hit = player.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, from + dir * 70f, 1));
        if (hit.Count > 0) player.Gun.Strike(hit["position"].AsVector3(), hit["normal"].AsVector3(), hit["collider"].AsGodotObject() as Node3D);
    }
}

/// <summary>The other player, as you see them: a figure in a prison jumpsuit with a torch.</summary>
public partial class Mate : Node3D
{
    Vector3 _to;
    float _yawTo, _pitchTo, _phase, _speed, _flash;
    bool _torchOn, _drawn;
    Node3D _chest, _hipL, _hipR, _kneeL, _kneeR, _armL, _armR, _aim;
    SpotLight3D _torch;
    OmniLight3D _muzzle;
    MeshInstance3D _pistol;
    Vector3 _last;

    static MeshInstance3D Part(Node3D parent, Mesh mesh, Vector3 pos, Material mat)
    {
        var m = new MeshInstance3D { Mesh = mesh, Position = pos, MaterialOverride = mat, Layers = World.BothLayers };
        parent.AddChild(m);
        return m;
    }

    public override void _Ready()
    {
        var suit = new StandardMaterial3D { AlbedoColor = new Color(0.34f, 0.15f, 0.05f), Roughness = 0.9f };
        var skin = new StandardMaterial3D { AlbedoColor = new Color(0.46f, 0.34f, 0.27f), Roughness = 0.7f };
        var dark = new StandardMaterial3D { AlbedoColor = new Color(0.03f, 0.03f, 0.03f), Roughness = 0.8f };

        _chest = new Node3D { Position = new Vector3(0, 0.92f, 0) };
        AddChild(_chest);
        Part(_chest, new CapsuleMesh { Radius = 0.17f, Height = 0.62f }, new Vector3(0, 0.30f, 0), suit);
        Part(_chest, new SphereMesh { Radius = 0.105f, Height = 0.24f }, new Vector3(0, 0.74f, -0.01f), skin);
        Part(_chest, new CapsuleMesh { Radius = 0.055f, Height = 0.16f }, new Vector3(0, 0.60f, 0), skin);
        Part(_chest, new SphereMesh { Radius = 0.108f, Height = 0.16f }, new Vector3(0, 0.79f, 0.01f), dark);   // cropped hair

        Node3D Limb(Node3D parent, Vector3 at, float radius, float length, Material mat)
        {
            var pivot = new Node3D { Position = at };
            parent.AddChild(pivot);
            Part(pivot, new CapsuleMesh { Radius = radius, Height = length }, new Vector3(0, -length / 2 + radius, 0), mat);
            return pivot;
        }

        _armL = Limb(_chest, new Vector3(-0.23f, 0.53f, 0), 0.05f, 0.66f, suit);
        _armR = Limb(_chest, new Vector3(0.23f, 0.53f, 0), 0.05f, 0.66f, suit);
        _hipL = Limb(this, new Vector3(-0.10f, 0.92f, 0), 0.08f, 0.50f, suit);
        _hipR = Limb(this, new Vector3(0.10f, 0.92f, 0), 0.08f, 0.50f, suit);
        _kneeL = Limb(_hipL, new Vector3(0, -0.44f, 0), 0.065f, 0.52f, suit);
        _kneeR = Limb(_hipR, new Vector3(0, -0.44f, 0), 0.065f, 0.52f, suit);
        Part(_kneeL, new BoxMesh { Size = new Vector3(0.11f, 0.09f, 0.27f) }, new Vector3(0, -0.44f, -0.05f), dark);
        Part(_kneeR, new BoxMesh { Size = new Vector3(0.11f, 0.09f, 0.27f) }, new Vector3(0, -0.44f, -0.05f), dark);

        // where they are looking: the torch and the pistol follow it
        _aim = new Node3D { Position = new Vector3(0, 1.45f, 0) };
        AddChild(_aim);
        _torch = new SpotLight3D
        {
            Position = new Vector3(-0.2f, -0.15f, -0.35f), LightColor = new Color(1.0f, 0.91f, 0.74f), LightEnergy = 7.5f,
            SpotRange = 18f, SpotAngle = 31f, SpotAngleAttenuation = 0.5f, SpotAttenuation = 0.95f,
            ShadowEnabled = true, ShadowBias = 0.05f, LightVolumetricFogEnergy = 0.55f, LightCullMask = World.BothLayers,
            LightProjector = GD.Load<Texture2D>("res://assets/ui/torch_cookie.png"), Visible = false,
        };
        _aim.AddChild(_torch);
        _pistol = Kit.Make("pistol", false);
        _pistol.Layers = World.BothLayers;
        _pistol.Position = new Vector3(0.20f, -0.12f, -0.52f);
        _pistol.Rotation = new Vector3(0, Mathf.Pi / 2, 0);
        _pistol.Visible = false;
        _aim.AddChild(_pistol);
        _muzzle = new OmniLight3D
        {
            Position = new Vector3(0.20f, -0.08f, -0.72f), LightColor = new Color(1.0f, 0.78f, 0.45f), LightEnergy = 6f,
            OmniRange = 11f, LightCullMask = World.BothLayers | World.HandLayer, Visible = false,
        };
        _aim.AddChild(_muzzle);
    }

    public void Snap(Vector3 pos, float yaw)
    {
        Position = _to = _last = pos;
        Rotation = new Vector3(0, yaw, 0);
    }

    public void Target(Vector3 pos, float yaw, float pitch, bool torch, bool drawn)
    {
        _to = pos;
        _yawTo = yaw;
        _pitchTo = pitch;
        _torchOn = torch;
        _drawn = drawn;
    }

    public void Flash() => _flash = 0.06f;

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        float k = 1 - Mathf.Exp(-dt * 14f);
        if (Position.DistanceTo(_to) > 6f) Position = _to;   // a jump that large is not walking
        Position = Position.Lerp(_to, k);
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, _yawTo, k), 0);
        _aim.Rotation = new Vector3(Mathf.Lerp(_aim.Rotation.X, _pitchTo, k), 0, 0);
        _torch.Visible = _torchOn;
        _pistol.Visible = _drawn;
        if (_flash > 0)
        {
            _flash -= dt;
            _muzzle.Visible = _flash > 0;
        }

        var moved = Position - _last;
        _last = Position;
        moved.Y = 0;
        float speed = dt > 0 ? moved.Length() / dt : 0;
        _speed = Mathf.Lerp(_speed, speed, 1 - Mathf.Exp(-dt * 8f));
        float stride = Mathf.Clamp(_speed / 2.4f, 0, 1.6f);
        float before = _phase;
        _phase += dt * _speed * 4.1f;
        if (stride > 0.2f && Mathf.FloorToInt(before / Mathf.Pi) != Mathf.FloorToInt(_phase / Mathf.Pi))
            Sfx.At(GlobalPosition + Vector3.Up * 0.1f, Sfx.Pick("step", 6), _speed > 3.2f ? -4f : -8f, (float)GD.RandRange(0.92, 1.08), 5f);

        float s = Mathf.Sin(_phase) * Mathf.Min(stride, 1.3f), c = Mathf.Cos(_phase);
        _hipL.Rotation = new Vector3(0.55f * s, 0, 0);
        _hipR.Rotation = new Vector3(-0.55f * s, 0, 0);
        _kneeL.Rotation = new Vector3(-0.7f * Mathf.Max(0, -c) * Mathf.Min(stride, 1), 0, 0);
        _kneeR.Rotation = new Vector3(-0.7f * Mathf.Max(0, c) * Mathf.Min(stride, 1), 0, 0);
        _armL.Rotation = new Vector3(_torchOn ? 0.9f + _pitchTo * 0.6f : -0.45f * s, 0, 0.08f);
        _armR.Rotation = new Vector3(_drawn ? 1.35f + _pitchTo * 0.8f : 0.45f * s, 0, -0.08f);
    }
}
