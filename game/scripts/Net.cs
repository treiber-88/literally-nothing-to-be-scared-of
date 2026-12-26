using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Nothing;

/// <summary>
/// Co-op for any number of players. One machine hosts, the others join by address (what one guest
/// sends, the host passes on to the rest). Each machine builds the
/// building for itself (it is the same building: the plan and every random choice are fixed),
/// and only what the players do to it is sent: where they are, doors, pickups, shots.
/// What each of you sees out of the corner of your eye is not sent. That is yours alone.
/// </summary>
public partial class Net : Node
{
    public const int Port = 24565;
    /// <summary>ENet will not take more than this many guests. Nothing in the game sets a limit below it.</summary>
    public const int MostGuests = 4095;
    /// <summary>Everyone else in the building, by the number their machine has on the network.</summary>
    public readonly Dictionary<int, Mate> Mates = new();
    public IEnumerable<Mate> Others => Mates.Values.Where(m => IsInstanceValid(m));
    /// <summary>Any one of them (the self-test has only one).</summary>
    public Mate Mate => Others.FirstOrDefault();
    /// <summary>Which player this machine is, for numbering what it puts down: the host is 0, guests are counted off as they arrive.</summary>
    public int Seat;
    int _seats;
    public int PosesReceived, DoorEvents, ShotsHeard, TakesReceived, DropsReceived, ThrowsSeen, HitsTaken, TurretEvents, BreakerEvents, ValveEvents;   // counters for the self-test
    readonly Dictionary<int, Thrown> _flying = new();

    float _sendIn;

    // ------------------------------------------------------------------ names, and the board everybody can write on
    public const int NameLength = 20, LineLength = 160, BoardKept = 60;
    /// <summary>What the others have said they are called, by the number their machine has on the network.</summary>
    public readonly Dictionary<int, string> Names = new();
    /// <summary>Everything written on the board since this machine came in, oldest first.</summary>
    public readonly List<string> Board = new();
    static string _myName;

    /// <summary>What this player has chosen to be called. Kept between games.</summary>
    public static string MyName
    {
        get
        {
            if (_myName != null) return _myName;
            _myName = "";
            if (FileAccess.FileExists("user://name.txt"))
            {
                using var f = FileAccess.Open("user://name.txt", FileAccess.ModeFlags.Read);
                _myName = Clean(f?.GetAsText() ?? "", NameLength);
            }
            return _myName;
        }
        set
        {
            _myName = Clean(value, NameLength);
            using var f = FileAccess.Open("user://name.txt", FileAccess.ModeFlags.Write);
            f?.StoreString(_myName);
        }
    }

    /// <summary>For the self-test: a name for this run only, not written down.</summary>
    public static void Pretend(string name) => _myName = Clean(name, NameLength);

    /// <summary>One line of plain text, no longer than it is allowed to be, whatever was sent.</summary>
    public static string Clean(string text, int most)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char c in text ?? "")
            sb.Append(char.IsControl(c) ? ' ' : c);
        string t = sb.ToString().Trim();
        return t.Length > most ? t[..most].TrimEnd() : t;
    }

    public string NameOf(int id) => Names.TryGetValue(id, out var n) && n.Length > 0 ? n : "Someone with no name";

    void Chalk(string line)
    {
        Board.Add(line);
        if (Board.Count > BoardKept) Board.RemoveRange(0, Board.Count - BoardKept);
        Game.Hud?.BoardChanged();
    }

    /// <summary>Writes a line on the board, here and on everybody else's.</summary>
    public void Post(string text)
    {
        text = Clean(text, LineLength);
        if (text.Length == 0) return;
        Chalk($"{(MyName.Length > 0 ? MyName : "You")}:  {text}");
        if (PeerCount > 0) Rpc(nameof(Said), text);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Said(string text)
    {
        text = Clean(text, LineLength);
        if (text.Length == 0) return;
        Chalk($"{NameOf(Multiplayer.GetRemoteSenderId())}:  {text}");
        Sfx.Flat("click", -16f, 1.3f);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Named(string name)
    {
        int who = Multiplayer.GetRemoteSenderId();
        bool first = !Names.ContainsKey(who);
        Names[who] = Clean(name, NameLength);
        if (!first || Game.Main.Session == null) return;
        Game.Hud?.Flash($"{NameOf(who)} is in the building now.");
        Chalk($"\u2014  {NameOf(who)} came in  \u2014");
    }

    /// <summary>What was on the board before a newcomer arrived.</summary>
    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void BoardIs(string[] lines)
    {
        Board.Clear();
        foreach (var l in lines.TakeLast(BoardKept)) Board.Add(Clean(l, LineLength + NameLength + 8));
        Game.Hud?.BoardChanged(false);
    }

    public bool Online => Multiplayer.MultiplayerPeer is ENetMultiplayerPeer p && p.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Disconnected;
    public bool Hosting => Online && Multiplayer.IsServer();
    public bool Joined => Online && !Multiplayer.IsServer();
    public int PeerCount => Online ? Multiplayer.GetPeers().Length : 0;

    public override void _Ready()
    {
        SetupVoice();
        SetupDoorman();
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
        var err = peer.CreateServer(Port, MostGuests);
        if (err == Error.Ok) Multiplayer.MultiplayerPeer = peer;
        if (err == Error.Ok && !Game.Main.Testing) OpenRouter();
        Seat = 0;
        _seats = 0;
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
        CloseRouter();
        Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
        foreach (int id in Mates.Keys.ToList()) DropMate(id);
        Names.Clear();
        Board.Clear();
        Seat = 0;
    }

    void DropMate(int id)
    {
        if (Mates.Remove(id, out var mate) && IsInstanceValid(mate)) mate.QueueFree();
    }

    void OnPeerConnected(long id)
    {
        // everybody tells everybody what they are called (and that is when the others say who has come in)
        RpcId(id, nameof(Named), MyName);
        if (World.I == null || Game.Main.Session == null) return;
        if (!Multiplayer.IsServer()) return;   // the host is the one who tells a newcomer about the building
        // tell the newcomer what the building has already lost and which doors have moved
        var doors = new Godot.Collections.Array<int>();
        foreach (var kv in World.I.DoorStates)
        {
            doors.Add(kv.Key.X); doors.Add(kv.Key.Y); doors.Add(kv.Key.Z);
            doors.Add(kv.Value.open ? 1 : 0); doors.Add(kv.Value.sign);
        }
        RpcId(id, nameof(Welcome), new Godot.Collections.Array<int>(World.I.Taken), doors, SaveGame.SpawnsTo(World.I.Dropped.Values),
            new Godot.Collections.Array<int>(World.I.TurretHp.SelectMany(kv => new[] { kv.Key, kv.Value })), World.I.BreakerMask, World.I.Valve, World.I.Water,
            (World.I.CodesOpen[0] ? 1 : 0) | (World.I.CodesOpen[1] ? 2 : 0) | (World.I.Sealed ? 4 : 0) | (World.I.CodesOpen[2] ? 8 : 0) | (World.I.Punched ? 16 : 0) | (World.I.GuardDead ? 32 : 0) | (World.I.CodesOpen[Code.Script] ? 64 : 0) | (World.I.CodesOpen[Code.Slide] ? 128 : 0) | (Wiring.Code << 8), World.I.Lines, World.I.Fire, World.I.Pool, 1 + _seats++ % MostGuests);
        RpcId(id, nameof(Deeper), World.I.CrucCode, World.I.Emp | (World.I.Pushed << 8), World.I.EmpCode[0] ?? "", World.I.EmpCode[1] ?? "", World.I.EmpCode[2] ?? "", World.I.EmpCode[3] ?? "", World.I.LaptopAt, World.I.Linked, World.I.Wave);
        RpcId(id, nameof(TallSet), World.I.PowerCode, World.I.GridCode, World.I.GridDown, World.I.GridH);
        RpcId(id, nameof(LastSet), LastArgs());
        RpcId(id, nameof(Below), World.I.Drain2, World.I.Water2, World.I.Sweeps[0], World.I.Sweeps[1], World.I.LaserCode, World.I.Signed);
        // one more of them: one more rifle in the armoury, and a fifth more of what lies in the rooms. Everybody is told.
        World.I.SetCrowd(1 + PeerCount);
        Rpc(nameof(CrowdIs), World.I.Crowd);
        if (Board.Count > 0) RpcId(id, nameof(BoardIs), Board.ToArray());
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void CrowdIs(int players) => World.I?.SetCrowd(players);

    // ------------------------------------------------------------------ -18 to -20
    /// <summary>What a newcomer has to be told about the levels below the elevator.</summary>
    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Below(bool drain, float water, float sweep0, float sweep1, string lasers, int signed)
    {
        if (World.I == null) return;
        World.I.Drain2 = drain;
        World.I.Water2 = water;
        World.I.Sweeps[0] = sweep0;
        World.I.Sweeps[1] = sweep1;
        World.I.SetLaserCode(lasers);
        World.I.Signed = signed;
        foreach (var w in Walker.All) w.Reload();
    }

    /// <summary>And about -21 and -22.</summary>
    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Deeper(string cruc, int emp, string emp0, string emp1, string emp2, string emp3, int laptopAt, int linked, float wave)
    {
        if (World.I == null) return;
        World.I.SetCruc(cruc);
        World.I.Emp = emp & 15;
        World.I.Pushed = (emp >> 8) & emp & 15;
        World.I.EmpCode[0] = emp0.Length > 0 ? emp0 : null;
        World.I.EmpCode[1] = emp1.Length > 0 ? emp1 : null;
        World.I.EmpCode[2] = emp2.Length > 0 ? emp2 : null;
        World.I.EmpCode[3] = emp3.Length > 0 ? emp3 : null;
        Robot.I?.Reload();
        World.I.LaptopAt = laptopAt;
        World.I.Linked = Mathf.Clamp(linked, 0, Staff.Count - 1);
        World.I.Wave = wave;
    }

    /// <summary>-24: the two files, whether the grid has been sent down, and where it has got to.</summary>
    public void SendTall()
    {
        if (PeerCount > 0) Rpc(nameof(TallSet), World.I.PowerCode, World.I.GridCode, World.I.GridDown, World.I.GridH);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void TallSet(string power, string grid, bool down, float h)
    {
        if (World.I == null || power.Length > 20000 || grid.Length > 20000) return;
        World.I.SetPower(power);
        World.I.SetGrid(grid);
        World.I.GridDown = down;
        World.I.GridH = Mathf.Clamp(h, Tall.Lowest, Tall.Parked);
    }

    // ------------------------------------------------------------------ -25
    Variant[] LastArgs()
    {
        var w = World.I;
        return new Variant[]
        {
            w.LastCode[0] ?? "", w.LastCode[1] ?? "", w.LastCode[2] ?? "", w.LastCode[3] ?? "", w.LiftCode, new Godot.Collections.Array<int>(w.Feed),
            w.LastYes | (w.FeedShot << 8) | (w.Ajar << 12) | (w.Broken << 20), w.Chase, w.Beast, w.BeastT, w.FinalAt, w.Gone,
        };
    }

    /// <summary>How -25 stands: the files, the wires, which doors are open or broken, and how far behind it is.</summary>
    public void SendLast()
    {
        if (PeerCount > 0) Rpc(nameof(LastSet), LastArgs());
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void LastSet(string c0, string c1, string c2, string c3, string lift, Godot.Collections.Array<int> feed, int bits, float chase, int beast, float beastT, float finalAt, bool gone)
    {
        var w = World.I;
        if (w == null || feed.Count != w.Feed.Length || lift.Length > 20000) return;
        string[] codes = { c0, c1, c2, c3 };
        for (int i = 0; i < 4; i++) w.LastCode[i] = codes[i].Length > 0 && codes[i].Length < 20000 ? codes[i] : null;
        w.SetLift(lift);
        for (int i = 0; i < feed.Count; i++) w.Feed[i] = Mathf.Clamp(feed[i], Last.Loose, Last.Wires - 1);
        w.LastYes = bits & 255;
        w.FeedShot = (bits >> 8) & 15;
        w.Ajar = (bits >> 12) & 255;
        w.Broken = (bits >> 20) & 255;
        w.Chase = chase;
        w.Beast = Mathf.Clamp(beast, -1, Last.Count);
        w.BeastT = beastT;
        w.FinalAt = finalAt;
        bool went = gone && !w.Gone;
        w.Gone = gone;
        if (went) Game.Main.LastGone();
    }

    public void SendLastReset()
    {
        if (PeerCount > 0) Rpc(nameof(LastReset));
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void LastReset()
    {
        if (World.I != null) Game.Main.LastRestarted();
    }

    public void SendCruc(string code)
    {
        if (PeerCount > 0) Rpc(nameof(CrucSet), code);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void CrucSet(string code)
    {
        if (World.I != null && code.Length < 20000) World.I.SetCruc(code);
    }

    public void SendStaff(int door, bool open, string code)
    {
        if (PeerCount > 0) Rpc(nameof(StaffSet), door, open, code);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void StaffSet(int door, bool open, string code)
    {
        if (World.I != null && door >= 0 && door < Staff.Count && code.Length < 20000) World.I.SetStaff(door, open, code);
    }

    public void SendStaffPush(int door, bool shut)
    {
        if (PeerCount > 0) Rpc(nameof(StaffPushed), door, shut);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void StaffPushed(int door, bool shut)
    {
        if (World.I != null && door >= 0 && door < Staff.Count) World.I.PushStaff(door, shut);
    }

    public void SendStaffReset()
    {
        if (PeerCount > 0) Rpc(nameof(StaffReset));
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void StaffReset()
    {
        World.I?.ResetStaff();
    }

    public void SendLaptop(int at, int linked)
    {
        if (PeerCount > 0) Rpc(nameof(LaptopMoved), at, linked);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void LaptopMoved(int at, int linked)
    {
        if (World.I == null) return;
        World.I.LaptopAt = Mathf.Clamp(at, -1, Staff.FarLedge + Staff.Wing - 1);
        World.I.Linked = Mathf.Clamp(linked, 0, Staff.Count - 1);
    }

    public void SendBeams(int i)
    {
        if (PeerCount > 0) Rpc(nameof(BeamsSent), i);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void BeamsSent(int i)
    {
        if (World.I != null && i >= 0 && i < Sweep.Count) World.I.StartSweep(i);
    }

    public void SendLaserCode(string code)
    {
        if (PeerCount > 0) Rpc(nameof(LaserCodeSet), code);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void LaserCodeSet(string code)
    {
        if (World.I != null && code.Length < 20000) World.I.SetLaserCode(code);
    }

    public void SendSigned(int signed)
    {
        if (PeerCount > 0) Rpc(nameof(SignedIn), signed);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SignedIn(int signed)
    {
        if (World.I != null) World.I.Signed |= signed;
    }

    public void SendDrain(bool open, float water)
    {
        if (PeerCount > 0) Rpc(nameof(DrainSet), open, water);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void DrainSet(bool open, float water)
    {
        if (World.I == null) return;
        World.I.SetDrain(open, true);
        World.I.Water2 = water;
    }

    /// <summary>The host says where one of the walking turrets is.</summary>
    public void SendWalker(int index, Vector3 pos, float yaw, float head, float pitch, int state)
    {
        if (Hosting && PeerCount > 0) Rpc(nameof(WalkerPose), index, pos, yaw, head, pitch, state);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    void WalkerPose(int index, Vector3 pos, float yaw, float head, float pitch, int state)
    {
        if (World.I != null && index >= 0 && index < Walker.All.Count && IsInstanceValid(Walker.All[index])) Walker.All[index].Told(pos, yaw, head, pitch, state);
    }

    public void SendWalkerShot(int index, bool left, Vector3 dir)
    {
        if (Hosting && PeerCount > 0) Rpc(nameof(WalkerShot), index, left, dir);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void WalkerShot(int index, bool left, Vector3 dir)
    {
        if (World.I != null && index >= 0 && index < Walker.All.Count && IsInstanceValid(Walker.All[index])) Walker.All[index].Shot(left, dir);
    }

    /// <summary>And where the assistant on -23 is, and what it is doing.</summary>
    public void SendRobot(Vector3 pos, float yaw, float elev, int state)
    {
        if (Hosting && PeerCount > 0) Rpc(nameof(RobotPose), pos, yaw, elev, state);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    void RobotPose(Vector3 pos, float yaw, float elev, int state)
    {
        if (World.I != null && Robot.I != null && IsInstanceValid(Robot.I)) Robot.I.Told(pos, yaw, elev, state);
    }

    public void SendRobotShot(Vector3 dir)
    {
        if (Hosting && PeerCount > 0) Rpc(nameof(RobotShot), dir);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void RobotShot(Vector3 dir)
    {
        if (World.I != null && Robot.I != null && IsInstanceValid(Robot.I)) Robot.I.Shot(dir);
    }

    /// <summary>A guest made a noise: it is the host's walkers that hear it.</summary>
    public void SendNoise(Vector3 at, float reach)
    {
        if (Joined) RpcId(1, nameof(NoiseMade), at, reach);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void NoiseMade(Vector3 at, float reach)
    {
        if (Hosting) Walker.Noise(at, Mathf.Min(reach, 60f));
    }

    void OnPeerDisconnected(long id)
    {
        DropMate((int)id);
        string who = NameOf((int)id);
        Names.Remove((int)id);
        if (id == 1 || Game.Main.Session == null) return;   // the host going is the end of the game, and is said elsewhere
        Game.Hud?.Flash(PeerCount == 0 ? $"{who} has left. You are alone again." : $"{who} has left the building.");
        Chalk($"\u2014  {who} left  \u2014");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Welcome(Godot.Collections.Array<int> taken, Godot.Collections.Array<int> doors, Godot.Collections.Array dropped, Godot.Collections.Array<int> turrets, int breakers, int valve, float water, int codes, int lines, float fire, float pool, int seat)
    {
        Seat = seat;
        var d = new SaveData();
        d.Taken.AddRange(taken);
        d.Dropped.AddRange(SaveGame.SpawnsFrom(dropped));
        for (int i = 0; i + 1 < turrets.Count; i += 2) d.Turrets[turrets[i]] = turrets[i + 1];
        d.Breakers = breakers;
        d.Valve = valve;
        d.Water = water;
        d.Code = (codes & 1) != 0;
        d.Code2 = (codes & 2) != 0;
        d.Sealed = (codes & 4) != 0;
        d.Code3 = (codes & 8) != 0;
        d.Punched = (codes & 16) != 0;
        d.GuardDead = (codes & 32) != 0;
        d.Code4 = (codes & 64) != 0;
        d.Code5 = (codes & 128) != 0;
        d.Lift = codes >> 8;
        d.Lines = lines;
        d.Fire = fire;
        d.Pool = pool;
        for (int i = 0; i + 4 < doors.Count; i += 5)
            d.Doors.Add((new Vector3I(doors[i], doors[i + 1], doors[i + 2]), doors[i + 3] != 0, doors[i + 4]));
        Game.Main.StartGame(d, guest: true);
    }

    // ------------------------------------------------------------------ sending
    public override void _Process(double delta)
    {
        RunVoice((float)delta);
        RunRouter();
        var player = Player.I;
        if (PeerCount == 0 || player == null || World.I == null) return;
        _sendIn -= (float)delta;
        if (_sendIn > 0) return;
        _sendIn = 0.05f;
        int flags = (player.TorchOn ? 1 : 0) | (player.Gun.Drawn ? 2 : 0) | (player.Gun.Rifle ? 4 : 0);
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

    public void SendDropped(Spawn s)
    {
        if (PeerCount > 0) Rpc(nameof(DroppedItem), s.Id, s.Item, s.Cell, s.Pos, s.Yaw, s.Charge);
    }

    public void SendThrew(int id, string item, Vector3 from, Vector3 push, Vector3 spin)
    {
        if (PeerCount > 0) Rpc(nameof(Threw), id, item, from, push, spin);
    }

    /// <summary>Only the one who was shot is told.</summary>
    public void SendHit(int peer, int amount, Vector3 from)
    {
        if (PeerCount > 0) RpcId(peer, nameof(Hit), amount, from);
    }

    public void SendTurret(int id, int hp)
    {
        if (PeerCount > 0) Rpc(nameof(TurretState), id, hp);
    }

    public void SendValve(int valve, float water)
    {
        if (PeerCount > 0) Rpc(nameof(ValveSet), valve, water);
    }

    public void SendCode(int door)
    {
        if (PeerCount > 0) Rpc(nameof(CodeGiven), door);
    }

    public void SendSeal()
    {
        if (PeerCount > 0) Rpc(nameof(DoorSealed));
    }

    public void SendPunch()
    {
        if (PeerCount > 0) Rpc(nameof(DoorPunched));
    }

    public void SendGuard()
    {
        if (PeerCount > 0) Rpc(nameof(GuardShot));
    }

    public void SendLines(int mask, float fire, float pool)
    {
        if (PeerCount > 0) Rpc(nameof(LinesSet), mask, fire, pool);
    }

    public void SendLift(int code)
    {
        if (PeerCount > 0) Rpc(nameof(LiftSet), code);
    }

    /// <summary>Somebody else has been in the elevator's supply box.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void LiftSet(int code)
    {
        if (World.I == null) return;
        bool was = Wiring.Powered;
        Wiring.Set(code);
        if (Wiring.Powered != was) Game.Hud?.Flash(Wiring.Powered ? "Somewhere below, a motor runs up. The elevator has power." : "The elevator has lost its power.");
    }

    public void SendBreakers(int mask)
    {
        if (PeerCount > 0) Rpc(nameof(BreakersSet), mask);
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
        int who = Multiplayer.GetRemoteSenderId();
        if (!Mates.TryGetValue(who, out var mate) || !IsInstanceValid(mate))
        {
            Mates[who] = mate = new Mate { Peer = who };
            Game.Main.Session.AddChild(mate);
            mate.Snap(pos, yaw);
        }
        mate.Target(pos, yaw, pitch, (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0);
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
        World.I.MarkTaken(id);
        if (World.I.Pickups.TryGetValue(id, out var p) && IsInstanceValid(p))
        {
            Sfx.At(p.GlobalPosition, "pickup", -10f);
            p.QueueFree();
        }
    }

    /// <summary>The other player shot you.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Hit(int amount, Vector3 from)
    {
        if (World.I == null || Player.I == null) return;
        HitsTaken++;
        Game.Main.Hurt(Mathf.Clamp(amount, 0, 50), from);
    }

    /// <summary>The other player has been at the breaker box.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void BreakersSet(int mask)
    {
        if (World.I == null) return;
        BreakerEvents++;
        World.I.ApplyBreakers(mask, true);
    }

    /// <summary>The other player has turned a wheel on the valve wall.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void ValveSet(int valve, float water)
    {
        if (World.I == null) return;
        ValveEvents++;
        World.I.Water = water;
        World.I.SetValve(valve, true);
    }

    /// <summary>The other player has opened the door to -14.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void CodeGiven(int door)
    {
        if (World.I != null && door >= 0 && door < World.I.CodesOpen.Length) World.I.CodesOpen[door] = true;
    }

    /// <summary>The other player watched the door to -15 being shut.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void DoorSealed()
    {
        if (World.I != null) World.I.Sealed = true;
    }

    /// <summary>The other player saw the man thrown out of the door on -15.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void DoorPunched()
    {
        if (World.I != null) World.I.Punched = true;
    }

    /// <summary>The other player shot the man behind it.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void GuardShot()
    {
        if (World.I == null) return;
        World.I.GuardDead = true;
        if (Guard.I != null && IsInstanceValid(Guard.I)) Guard.I.Shot(false);
    }

    /// <summary>The other player turned one of the wheels in the plant room of -14.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void LinesSet(int mask, float fire, float pool)
    {
        if (World.I == null) return;
        World.I.Fire = fire;
        World.I.Pool = pool;
        World.I.SetLines(mask, true);
    }

    /// <summary>The other player damaged a turret.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void TurretState(int id, int hp)
    {
        if (World.I == null) return;
        TurretEvents++;
        if (id == Robot.Id)
        {
            if (Robot.I != null && IsInstanceValid(Robot.I)) Robot.I.SetHp(hp);
            else World.I.TurretHp[id] = hp;
        }
        else if (id >= Walker.IdBase)
        {
            int k = id - Walker.IdBase;
            if (k < Walker.All.Count && IsInstanceValid(Walker.All[k])) Walker.All[k].SetHp(hp);
            else World.I.TurretHp[id] = hp;
        }
        else if (World.I.Turrets.TryGetValue(id, out var t) && IsInstanceValid(t)) t.SetHp(hp);
        else World.I.TurretHp[id] = hp;
    }

    /// <summary>The other player put something down, or something they threw has come to rest.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void DroppedItem(int id, string item, Vector3I cell, Vector3 pos, float yaw, int charge)
    {
        if (World.I == null || !Items.All.ContainsKey(item)) return;
        DropsReceived++;
        if (_flying.Remove(id, out var t) && IsInstanceValid(t)) t.QueueFree();
        else Sfx.At(Map.Center(cell.X, cell.Y, cell.Z) + pos, Items.All[item].Metal ? "pickup_metal" : "pickup", -12f, 0.75f);
        World.I.AddDropped(new Spawn { Id = id, Item = item, Cell = cell, Pos = pos, Yaw = yaw, Charge = charge });
    }

    /// <summary>The other player threw something: show it flying. Where it ends up is theirs to say.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Threw(int id, string item, Vector3 from, Vector3 push, Vector3 spin)
    {
        if (World.I == null || Game.Main.Session == null || !Items.All.ContainsKey(item)) return;
        ThrowsSeen++;
        var t = new Thrown { Id = id, Def = Items.All[item], Mine = false, Push = push, Spin = spin, Position = from, Layer = World.LayerOf(Map.LevelOf(from.Y)) };
        Game.Main.Session.AddChild(t);
        _flying[id] = t;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Shot(Vector3 from, Vector3 dir)
    {
        var player = Player.I;
        if (World.I == null || player == null) return;
        ShotsHeard++;
        Sfx.At(from, Sfx.Pick("shot", 3), 6f, (float)GD.RandRange(0.96, 1.04), 22f, 6000f);
        if (Mates.TryGetValue(Multiplayer.GetRemoteSenderId(), out var shooter) && IsInstanceValid(shooter)) shooter.Flash();
        Ambience.I?.Startle();
        var hit = player.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, from + dir * 70f, 1));
        if (hit.Count > 0) player.Gun.Strike(hit["position"].AsVector3(), hit["normal"].AsVector3(), hit["collider"].AsGodotObject() as Node3D);
    }
}

/// <summary>
/// The other player, as you see them: another prisoner in an orange jumpsuit and a full-face ski mask. The body is the
/// Blender-built mate_* pieces from the kit, hinged together here at hip, knee, shoulder and elbow.
/// </summary>
public partial class Mate : Node3D
{
    /// <summary>The number of their machine on the network.</summary>
    public int Peer;
    const float Hip = 0.935f;

    Vector3 _to;
    float _yawTo, _pitchTo, _phase, _speed, _flash;
    bool _torchOn, _drawn, _rifle;
    Node3D _torso, _head, _hipL, _hipR, _kneeL, _kneeR, _armL, _armR, _elbowL, _elbowR, _aim;
    SpotLight3D _torch;
    OmniLight3D _muzzle;
    MeshInstance3D _pistol, _long, _torchBody;
    Label3D _name;
    AudioStreamPlayer3D _voice;
    AudioStreamGeneratorPlayback _mouth;
    Vector3 _last;

    /// <summary>A piece of what they are saying has arrived: it comes out of their head.</summary>
    public void Hear(byte[] sound)
    {
        if (_voice == null)
        {
            // as loud wherever they are in the building, but from their direction
            _voice = new AudioStreamPlayer3D
            {
                Stream = new AudioStreamGenerator { MixRate = Net.VoiceRate, BufferLength = 0.6f }, Position = new Vector3(0, 1.6f, 0),
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled, VolumeDb = 2f, PanningStrength = 0.6f,
            };
            AddChild(_voice);
        }
        if (!_voice.Playing)
        {
            _voice.Play();
            _mouth = (AudioStreamGeneratorPlayback)_voice.GetStreamPlayback();
        }
        if (_mouth == null) return;
        // if it had run dry, a little silence first, so that the next piece has time to arrive before this one is used up
        if (_mouth.GetFramesAvailable() >= (int)(Net.VoiceRate * 0.6f) - 2)
            for (int i = 0; i < Net.VoiceRate / 12; i++) _mouth.PushFrame(Vector2.Zero);
        int room = _mouth.GetFramesAvailable();
        for (int i = 0; i < sound.Length && i < room; i++)
        {
            float s = Net.Unsqueeze(sound[i]);
            _mouth.PushFrame(new Vector2(s, s));
        }
    }

    /// <summary>A joint: a pivot with a kit piece hanging from it.</summary>
    static Node3D Joint(Node3D parent, string piece, Vector3 at)
    {
        var pivot = new Node3D { Position = at };
        parent.AddChild(pivot);
        var m = Kit.Make(piece);
        m.Layers = World.BothLayers;
        pivot.AddChild(m);
        return pivot;
    }

    public override void _Ready()
    {
        _torso = Joint(this, "mate_torso", new Vector3(0, Hip, 0));
        _head = Joint(_torso, "mate_head", new Vector3(0, 0.548f, 0.004f));
        _head.Scale = Vector3.One * 1.08f;
        _armR = Joint(_torso, "mate_upperarm", new Vector3(0.190f, 0.412f, 0));
        _armL = Joint(_torso, "mate_upperarm", new Vector3(-0.190f, 0.412f, 0));
        _elbowR = Joint(_armR, "mate_forearm", new Vector3(0, -0.300f, 0));
        _elbowL = Joint(_armL, "mate_forearm_l", new Vector3(0, -0.300f, 0));
        _hipR = Joint(this, "mate_thigh", new Vector3(0.092f, Hip - 0.02f, 0));
        _hipL = Joint(this, "mate_thigh", new Vector3(-0.092f, Hip - 0.02f, 0));
        _kneeR = Joint(_hipR, "mate_shin", new Vector3(0, -0.440f, 0));
        _kneeL = Joint(_hipL, "mate_shin", new Vector3(0, -0.440f, 0));

        // where they are looking: the torch beam and the pistol follow it
        _aim = new Node3D { Position = new Vector3(0, 1.45f, 0) };
        AddChild(_aim);
        _torch = new SpotLight3D
        {
            Position = new Vector3(-0.23f, -0.22f, -0.52f), LightColor = new Color(1.0f, 0.91f, 0.74f), LightEnergy = 7.5f,
            SpotRange = 18f, SpotAngle = 31f, SpotAngleAttenuation = 0.5f, SpotAttenuation = 0.95f,
            ShadowEnabled = true, ShadowBias = 0.05f, LightVolumetricFogEnergy = 0.55f, LightCullMask = World.BothLayers,
            LightProjector = GD.Load<Texture2D>("res://assets/ui/torch_cookie.png"), Visible = false,
        };
        _aim.AddChild(_torch);
        // the torch and the pistol sit in the hands, lying along the forearms
        var along = new Basis(Vector3.Right, -Mathf.Pi / 2);
        _torchBody = Kit.Make("mate_torch", false);
        _torchBody.Layers = World.HandLayer;      // lit by the lamps, not by its own beam
        _torchBody.Transform = new Transform3D(along, new Vector3(0.012f, -0.345f, -0.030f));
        _torchBody.Visible = false;
        _elbowL.AddChild(_torchBody);
        _pistol = Kit.Make("pistol", false);
        _pistol.Layers = World.BothLayers;
        _pistol.Transform = new Transform3D(along * new Basis(Vector3.Up, Mathf.Pi / 2), new Vector3(-0.012f, -0.330f, -0.045f));
        _pistol.Visible = false;
        _elbowR.AddChild(_pistol);
        // or the rifle, held the same way
        _long = Kit.Make("rifle", false);
        _long.Layers = World.BothLayers;
        _long.Transform = _pistol.Transform;
        _long.Visible = false;
        _elbowR.AddChild(_long);
        _muzzle = new OmniLight3D
        {
            Position = new Vector3(0.21f, -0.12f, -0.76f), LightColor = new Color(1.0f, 0.78f, 0.45f), LightEnergy = 6f,
            OmniRange = 11f, LightCullMask = World.BothLayers | World.HandLayer, Visible = false,
        };
        _aim.AddChild(_muzzle);
        // what they call themselves, over their head
        _name = new Label3D
        {
            Position = new Vector3(0, 1.98f, 0), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 44, PixelSize = 0.0020f, Font = Hud.Serif,
            Modulate = new Color(0.80f, 0.80f, 0.72f, 0.75f), OutlineModulate = new Color(0, 0, 0, 0.6f), OutlineSize = 6, Layers = World.BothLayers,
        };
        AddChild(_name);
    }

    public void Snap(Vector3 pos, float yaw)
    {
        Position = _to = _last = pos;
        Rotation = new Vector3(0, yaw, 0);
    }

    public void Target(Vector3 pos, float yaw, float pitch, bool torch, bool drawn, bool rifle = false)
    {
        _rifle = rifle;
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
        string called = Game.Main.Net.Names.TryGetValue(Peer, out var n) ? n : "";
        if (_name.Text != called) _name.Text = called;
        var eye = GetViewport().GetCamera3D();
        _name.Visible = called.Length > 0 && eye != null && eye.GlobalPosition.DistanceTo(GlobalPosition) < 14f;
        float k = 1 - Mathf.Exp(-dt * 14f);
        if (Position.DistanceTo(_to) > 6f) Position = _to;   // a jump that large is not walking
        Position = Position.Lerp(_to, k);
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, _yawTo, k), 0);
        _aim.Rotation = new Vector3(Mathf.Lerp(_aim.Rotation.X, _pitchTo, k), 0, 0);
        _torch.Visible = _torchOn;
        _pistol.Visible = _drawn && !_rifle;
        _long.Visible = _drawn && _rifle;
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
        float go = Mathf.Min(stride, 1);
        _torchBody.Visible = _torchOn;
        _hipL.Rotation = new Vector3(0.55f * s, 0, 0);
        _hipR.Rotation = new Vector3(-0.55f * s, 0, 0);
        _kneeL.Rotation = new Vector3(-(0.06f + 0.8f * Mathf.Max(0, -c) * go), 0, 0);
        _kneeR.Rotation = new Vector3(-(0.06f + 0.8f * Mathf.Max(0, c) * go), 0, 0);
        _torso.Position = new Vector3(0, Hip - 0.012f * go * Mathf.Abs(c), 0);
        _torso.Rotation = new Vector3(-0.05f * go, 0.07f * s, 0);
        _head.Rotation = new Vector3(Mathf.Clamp(_pitchTo, -0.7f, 0.7f) * 0.7f, -0.07f * s, 0);
        // an arm that is holding something brings the forearm level with where they are looking; the other swings
        float look = Mathf.Clamp(_pitchTo, -0.9f, 0.9f) * 0.9f;
        _armL.Rotation = _torchOn ? new Vector3(0.72f + look, -0.30f, 0) : new Vector3(-0.45f * s, 0, -0.07f);
        _elbowL.Rotation = new Vector3(_torchOn ? 0.85f : 0.15f + 0.25f * go * Mathf.Max(0, -s), 0, 0);
        _armR.Rotation = _drawn ? new Vector3(1.22f + look, 0.16f, 0) : new Vector3(0.45f * s, 0, 0.07f);
        _elbowR.Rotation = new Vector3(_drawn ? 0.35f : 0.15f + 0.25f * go * Mathf.Max(0, s), 0, 0);
    }
}
