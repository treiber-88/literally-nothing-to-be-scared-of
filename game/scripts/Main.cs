using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Nothing;

public enum GameState { Menu, Playing, Inspecting, Inventory, Reading, Paused, Map, Panel, Keypad, Computer, Wiring, Station, Feed, Board, Caught, Ending }

public static class Game
{
    public static GameState State = GameState.Menu;
    public static Main Main;
    public static Hud Hud;
    public static readonly List<ItemDef> Order = new();
    public static readonly Dictionary<string, int> Counts = new();
    public static bool ForceSlam;   // test hook: every doorway slams
    public static int SlamCount;
    public static bool HasPistol, HasRifle;
    public static int Loaded, Reserve, ShotsFired, Deaths;
    /// <summary>The rifle's rounds are its own: what is in it, and what is spare.</summary>
    public static int RifleLoaded, RifleReserve;
    public static float Health = 100;

    public const int KitRounds = 20;

    /// <summary>What everyone has to begin with in a multiplayer game.</summary>
    public static void StartingKit()
    {
        var pistol = Items.All["pistol"];
        if (!Counts.ContainsKey(pistol.Id))
        {
            Counts[pistol.Id] = 0;
            Order.Add(pistol);
        }
        Counts[pistol.Id]++;
        HasPistol = true;
        Loaded = Gun.MagSize;
        Reserve += KitRounds - Gun.MagSize;
    }

    /// <summary>Takes one of these out of what you carry. Returns the rounds that go with it (-1 if it holds none).</summary>
    public static int Remove(ItemDef def)
    {
        int charge = -1;
        if (def.Id == "pistol")
        {
            if (Counts[def.Id] == 1) { charge = Loaded; Loaded = 0; HasPistol = false; }
            else { charge = Mathf.Min(Gun.MagSize, Reserve); Reserve -= charge; }
        }
        else if (def.Id == "rifle")
        {
            if (Counts[def.Id] == 1) { charge = RifleLoaded; RifleLoaded = 0; HasRifle = false; }
            else charge = 0;
        }
        else if (def.RifleRounds > 0)
        {
            charge = Mathf.Min(def.RifleRounds, RifleReserve);
            RifleReserve -= charge;
        }
        else if (def.Rounds > 0)
        {
            charge = Mathf.Min(def.Rounds, Reserve);
            Reserve -= charge;
        }
        if (--Counts[def.Id] <= 0)
        {
            Counts.Remove(def.Id);
            Order.Remove(def);
        }
        return charge;
    }

    /// <summary>rounds: what it holds if it has been carried before and put down; -1 for as found.</summary>
    public static void Take(ItemDef def, int rounds = -1)
    {
        if (!Counts.ContainsKey(def.Id))
        {
            Counts[def.Id] = 0;
            Order.Add(def);
        }
        Counts[def.Id]++;
        if (def.Id == "pistol")
        {
            // the first one is the one you carry; any other is good for its magazine
            int mag = rounds >= 0 ? rounds : Gun.MagSize;
            if (!HasPistol) { HasPistol = true; Loaded = mag; }
            else Reserve += mag;
        }
        else if (def.Id == "rifle")
        {
            // it is found empty; put down and taken up again, it has whatever was left in it
            int mag = rounds >= 0 ? rounds : 0;
            if (!HasRifle) { HasRifle = true; RifleLoaded = mag; }
            else RifleReserve += mag;
        }
        else if (def.RifleRounds > 0) RifleReserve += rounds >= 0 ? rounds : def.RifleRounds;
        else Reserve += rounds >= 0 ? rounds : def.Rounds;
        if (def.Id == "can") Achievements.Unlock(Achievements.TinCan);
        else if (def.Id == "pistol") Achievements.Unlock(Achievements.Pistol);
        // something made to be thrown goes straight into an empty hand
        var player = Player.I;
        if ((def.Explosive || def.Heavy) && player != null && player.InHand == null && !player.Gun.Drawn) player.SetInHand(def);
        Main.BeginInspect(def, true);
    }
}

public partial class Main : Node3D
{
    public Net Net;
    /// <summary>Everything that belongs to the game in progress; freed when you leave to the menu.</summary>
    public Node3D Session;

    Player _player;
    Hud _hud;
    World _world;
    Menu _menu;
    ItemDef _inspecting;
    bool _justFound;
    Book _book;
    int _spread;
    bool _testing;
    /// <summary>A self-test is running: nothing happens by itself that a test does not ask for.</summary>
    public bool Testing => _testing;
    bool _guest;        // playing in someone else's building: cannot save
    int _slot = 1;      // the slot F5 writes to
    Environment _env;
    int _level;
    float _sinceHurt = 100;

    public override void _Ready()
    {
        Game.Main = this;
        SetupInput();
        SetupAudio();
        Kit.Load();
        Sfx.Holder = new Node { Name = "Sounds" };
        AddChild(Sfx.Holder);
        _env = MakeEnvironment();
        AddChild(new WorldEnvironment { Environment = _env });
        Net = new Net { Name = "Net" };
        AddChild(Net);
        _menu = new Menu();
        AddChild(_menu);

        string shots = null, join = null, mptest = null;
        bool host = false;
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--shots=")) shots = arg.Substring(8);
            else if (arg.StartsWith("--join=")) join = arg.Substring(7);
            else if (arg.StartsWith("--mptest=")) mptest = arg.Substring(9);
            else if (arg == "--host") host = true;
        }
        _testing = shots != null || mptest != null;
        Achievements.Dry = _testing;
        AddChild(new Music { Name = "Music", Mute = _testing });
        if (!_testing) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);

        if (mptest != null) Net.Pretend(host ? "Host  Tester\n" : "A guest with a name that is far too long");
        if (mptest != null) Net.Password = host || !mptest.EndsWith("wrong") ? "the right word" : "some other word";   // (not written down: this is a test)
        if (shots != null && shots.EndsWith("menu")) ShotMenu(shots);
        else if (shots != null && shots.EndsWith("ach")) ShotAchievements(shots);
        else if (shots != null)
        {
            StartGame(null);
            RunShots(shots);
        }
        else if (host) HostGame(0);
        else if (join != null) JoinGame(join);
        else
        {
            ToMenu("");
        }
        if (mptest != null) RunNetTest(mptest, host);
    }

    Backdrop _backdrop;

    // ------------------------------------------------------------------ starting and leaving a game
    void EndSession()
    {
        if (Session != null) Session.QueueFree();
        Session = null;
        _ride = null;
        _maw = null;
        SetSurface(0);
        _player = null;
        _hud = null;
        _world = null;
        _inspecting = null;
        Player.I = null;
        World.I = null;
        Game.Hud = null;
        Ambience.I = null;
        Haunt.I = null;
    }

    /// <summary>Starts playing: a fresh game, a saved one, or (guest) someone else's building as they have left it.</summary>
    public void StartGame(SaveData data, bool guest = false)
    {
        EndSession();
        if (_backdrop != null)
        {
            _backdrop.QueueFree();
            _backdrop = null;
        }
        Game.Order.Clear();
        Game.Counts.Clear();
        ForgetWalks();
        Game.HasPistol = Game.HasRifle = false;
        Game.Loaded = Game.Reserve = Game.ShotsFired = Game.Deaths = 0;
        Game.RifleLoaded = Game.RifleReserve = 0;
        Game.Health = 100;
        _sinceHurt = 100;
        _guest = guest;

        Session = new Node3D { Name = "Session" };
        AddChild(Session);
        Wiring.Reset();
        _world = new World();
        Session.AddChild(_world);
        if (data != null)
        {
            foreach (int id in data.Taken) _world.Taken.Add(id);
            _world.SetCrowd(data.Crowd);
            foreach (var (key, open, sign) in data.Doors) _world.DoorStates[key] = (open, sign);
            foreach (var s in data.Dropped) _world.AddDropped(s);
            foreach (var kv in data.Turrets) _world.TurretHp[kv.Key] = kv.Value;
            _world.ApplyBreakers(data.Breakers, false);
            _world.Valve = data.Valve;
            _world.CodeOpen = data.Code;
            _world.CodesOpen[Code.Last] = data.Code2;
            _world.Sealed = data.Sealed;
            _world.CodesOpen[Code.Joke] = data.Code3;
            _world.Punched = data.Punched;
            _world.GuardDead = data.GuardDead;
            _world.CodesOpen[Code.Script] = data.Code4;
            _world.CodesOpen[Code.Slide] = data.Code5;
            _world.Crossfire = data.Crossfire;
            Wiring.Set(data.Lift);
            if (data.Script != null) _world.Script = data.Script;
            _world.Lines = data.Lines;
            _world.Fire = Mathf.Clamp(data.Fire, 0, 1);
            _world.Pool = Mathf.Clamp(data.Pool, 0, 1);
            _world.Water = Mathf.Clamp(data.Water, 0, 1);
            _world.Drain2 = data.Drain2;
            _world.Water2 = Mathf.Clamp(data.Water2, 0, 1);
            _world.Sweeps[0] = data.Sweep0;
            _world.Sweeps[1] = data.Sweep1;
            _world.Signed = data.Signed;
            if (data.LaserCode != null) _world.SetLaserCode(data.LaserCode);
            if (data.CrucCode != null) _world.SetCruc(data.CrucCode);
            if (data.PowerCode != null) _world.SetPower(data.PowerCode);
            if (data.GridCode != null) _world.SetGrid(data.GridCode);
            _world.GridDown = data.GridDown;
            _world.GridH = Mathf.Clamp(data.GridH, Tall.Lowest, Tall.Parked);
            _world.Emp = data.Emp;
            _world.Pushed = data.Pushed & data.Emp;
            GD.Print($"[-22] a saved game is loaded: unlocked={System.Convert.ToString(data.Emp & 7, 2).PadLeft(3, '0')} pushed={System.Convert.ToString(data.Pushed & 7, 2).PadLeft(3, '0')} horns={data.Wave:0}");
            for (int i = 0; i < Staff.Count; i++) _world.EmpCode[i] = data.EmpCode[i];
            _world.LaptopAt = data.LaptopAt;
            _world.Linked = Mathf.Clamp(data.Linked, 0, Staff.Count - 1);
            _world.Wave = data.Wave;
            foreach (var w in Walker.All) w.Reload();
            Robot.I?.Reload();
            if (!guest) Game.Health = Mathf.Clamp(data.Health, 1, 100);
            if (!guest)
                for (int l = 0; l < data.Seen.Count && l < Map.LevelCount; l++)
                    for (int i = 0; i < data.Seen[l].Length && i < Map.W * Map.H; i++)
                        _world.Seen[l][i] = data.Seen[l][i] == '1';
        }
        if (_testing && data == null) _world.DoorStates[new Vector3I(17, 6, 0)] = (true, 1);

        _player = new Player();
        Session.AddChild(_player);
        bool resume = data != null && !guest;
        if (resume)
        {
            _player.Teleport(data.Pos, data.Yaw, data.Pitch);
            foreach (string id in data.Order)
                if (data.Counts.TryGetValue(id, out int n) && n > 0)
                {
                    Game.Order.Add(Items.All[id]);
                    Game.Counts[id] = n;
                }
            Game.HasPistol = data.HasPistol;
            Game.Loaded = data.Loaded;
            Game.Reserve = data.Reserve;
            Game.HasRifle = data.HasRifle;
            Game.RifleLoaded = data.RifleLoaded;
            Game.RifleReserve = data.RifleReserve;
        }
        else
        {
            var offset = guest ? new Vector3(0.45f, 0, 0.2f) : new Vector3(-0.2f, 0, 0.5f);
            _player.Teleport(Map.Center(Map.StartCell.X, Map.StartCell.Y, Map.StartCell.Z) + offset, 180);
        }
        // with two in the building nobody starts unarmed: a pistol, loaded, and the rest of twenty rounds spare
        if ((guest || Net.Online) && !Game.HasPistol) Game.StartingKit();
        _level = Map.LevelOf(_player.GlobalPosition.Y);
        _world.UpdateAround(_player.GlobalPosition, true);

        _hud = new Hud();
        Session.AddChild(_hud);
        Session.AddChild(new Ambience());
        Session.AddChild(new Haunt());
        Session.AddChild(new SealWatch());
        Session.AddChild(new PunchWatch());
        Session.AddChild(new Crossfire());
        if (resume)
        {
            _hud.SkipIntro();
            _player.SetTorch(data.Torch, false);
            if (data.Drawn && data.RifleDrawn) _player.Gun.Select(true);
            else if (data.Drawn) _player.Gun.SetDrawn(true);
        }

        Game.State = GameState.Playing;
        _menu.Visible = false;
        _menu.SetStatus("");
        Input.MouseMode = _testing ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
    }

    public void StartFromSlot(int slot, bool host)
    {
        var data = SaveGame.Read(slot);
        if (data == null) return;
        _slot = slot;
        StartGame(data);
    }

    /// <summary>The board everybody in a multiplayer game can write on.</summary>
    void OpenBoard()
    {
        if (!Net.Online)
        {
            _hud.Flash("There is nobody to write to. The message board is for multiplayer games.");
            return;
        }
        Game.State = GameState.Board;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _hud.OpenBoard();
    }

    public void CloseBoard()
    {
        _hud.CloseBoard();
        if (Game.State != GameState.Board) return;
        Game.State = GameState.Playing;
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    public void HostGame(int slot)
    {
        var err = Net.Host();
        if (err != Error.Ok)
        {
            _menu.SetStatus($"Could not open port {Net.Port} ({err}). Is another copy of the game already hosting?");
            return;
        }
        if (slot > 0) StartFromSlot(slot, true);
        else StartGame(null);
        _hud?.Flash($"Hosting. In this house the others join at {Net.LocalAddress()}. Esc shows the address for anybody further away.");
    }

    public void JoinGame(string address)
    {
        var err = Net.Join(address);
        _menu.SetStatus(err == Error.Ok ? $"Looking for a game at {address} \u2026" : $"That address cannot be used ({err}).");
    }

    /// <summary>After the end: the title screen's room again, with the credits over it and the song going on.</summary>
    public void ToCredits()
    {
        Net.Close();
        Music.I.Credits = true;      // before anything else, so that the song is never let go of
        ToMenu("");
        if (!_testing) _menu.ShowCredits();
    }

    /// <summary>Leaves whatever is going on and shows the title screen.</summary>
    public void ToMenu(string status)
    {
        EndSession();
        Game.State = GameState.Menu;
        if (_testing)
        {
            GD.Print($"TO MENU: {status}");
            return;
        }
        if (_backdrop == null)
        {
            _backdrop = new Backdrop { Name = "Backdrop" };
            AddChild(_backdrop);
        }
        _menu.Visible = true;
        _menu.ShowMain();
        _menu.SetStatus(status);
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    // ------------------------------------------------------------------ saving
    SaveData Snapshot()
    {
        var d = new SaveData
        {
            Pos = _player.GlobalPosition,
            Yaw = _player.RotationDegrees.Y,
            Pitch = Mathf.RadToDeg(_player.Pitch),
            Torch = _player.TorchOn,
            Drawn = _player.Gun.Drawn,
            HasPistol = Game.HasPistol,
            Loaded = Game.Loaded,
            Reserve = Game.Reserve,
            HasRifle = Game.HasRifle,
            RifleDrawn = _player.Gun.Drawn && _player.Gun.Rifle,
            RifleLoaded = Game.RifleLoaded,
            RifleReserve = Game.RifleReserve,
            When = Time.GetDatetimeStringFromSystem(false, true).Substring(0, 16),
        };
        foreach (var def in Game.Order) d.Order.Add(def.Id);
        foreach (var kv in Game.Counts) d.Counts[kv.Key] = kv.Value;
        d.Taken.AddRange(_world.Taken);
        foreach (var kv in _world.DoorStates) d.Doors.Add((kv.Key, kv.Value.open, kv.Value.sign));
        d.Dropped.AddRange(_world.Dropped.Values);
        foreach (var kv in _world.TurretHp) d.Turrets[kv.Key] = kv.Value;
        d.Health = Game.Health;
        d.Breakers = _world.BreakerMask;
        d.Valve = _world.Valve;
        d.Code = _world.CodeOpen;
        d.Code2 = _world.CodesOpen[Code.Last];
        d.Sealed = _world.Sealed;
        d.Code3 = _world.CodesOpen[Code.Joke];
        d.Punched = _world.Punched;
        d.GuardDead = _world.GuardDead;
        d.Code4 = _world.CodesOpen[Code.Script];
        d.Code5 = _world.CodesOpen[Code.Slide];
        d.Crossfire = _world.Crossfire;
        d.Lift = Wiring.Code;
        d.Script = _world.Script == DoorScript.Original ? null : _world.Script;
        d.Lines = _world.Lines;
        d.Fire = _world.Fire;
        d.Pool = _world.Pool;
        d.Water = _world.Water;
        d.Drain2 = _world.Drain2;
        d.Water2 = _world.Water2;
        d.Sweep0 = _world.Sweeps[0];
        d.Sweep1 = _world.Sweeps[1];
        d.Signed = _world.Signed;
        d.LaserCode = _world.LaserCode == LaserScript.Original ? null : _world.LaserCode;
        d.CrucCode = _world.CrucCode == Cruc.Original ? null : _world.CrucCode;
        d.PowerCode = _world.PowerCode == Tall.PowerOriginal ? null : _world.PowerCode;
        d.GridCode = _world.GridCode == Tall.GridOriginal ? null : _world.GridCode;
        d.GridDown = _world.GridDown;
        d.GridH = _world.GridH;
        d.Crowd = _world.Crowd;
        d.Emp = _world.Emp;
        d.Pushed = _world.Pushed;
        for (int i = 0; i < Staff.Count; i++) d.EmpCode[i] = _world.EmpCode[i];
        d.LaptopAt = _world.LaptopAt;
        d.Linked = _world.Linked;
        d.Wave = _world.Wave;
        foreach (var level in _world.Seen) d.Seen.Add(new string(level.Select(b => b ? '1' : '0').ToArray()));
        return d;
    }

    public bool MenuOpen => _menu != null && _menu.Visible;

    /// <summary>Back from the list of slots to the pause screen.</summary>
    public void CloseSaveScreen()
    {
        _menu.Visible = false;
        _menu.SetStatus("");
        _hud?.SetPauseText(PauseText());
    }

    /// <summary>name: what to call it. Left out (the quick save), the slot keeps the name it has.</summary>
    public bool Save(int slot, string name = null)
    {
        if (_player == null) return false;
        if (_guest)
        {
            _hud.Flash("Only the host can save. This is their building.");
            return false;
        }
        if (_world.Chase >= 0 || Away)
        {
            _hud.Flash("Not now.");
            return false;
        }
        if (!_player.IsOnFloor() || _player.Riding || Lift.Busy)
        {
            _hud.Flash("Not while falling.");
            return false;
        }
        var data = Snapshot();
        data.Name = (name ?? SaveGame.NameOf(slot)).Trim();
        if (data.Name.Length > SaveGame.NameLength) data.Name = data.Name.Substring(0, SaveGame.NameLength);
        bool ok = SaveGame.Write(slot, data);
        if (ok) _slot = slot;
        _hud.Flash(!ok ? "The save could not be written." : data.Name.Length > 0 ? $"Saved to slot {slot}: {data.Name}." : $"Saved to slot {slot}.");
        return ok;
    }

    string PauseText()
    {
        string t = "Paused\n\nEsc   resume";
        if (_guest) t += "\n\n(Only the host can save.)";
        else t += $"\n\nS   save the game\nF5   save again to slot {_slot}";
        if (CanRestart) t += _restartArmed ? "\n\nR   again, to begin this level again" : "\n\nR   begin this level again";
        t += "\n\nQ   leave to the main menu";
        int others = Net.PeerCount;
        if (Net.Hosting)
        {
            t += $"\n\nHosting. " + (others == 0 ? "Nobody has joined yet." : others == 1 ? "One other player is here." : $"{others} other players are here.");
            t += $"\nIn this house the others join at  {Net.LocalAddress()}";
            if (Net.RouterLine().Length > 0) t += "\n" + Net.RouterLine();
            t += Net.Password.Length > 0 ? $"\nPassword:  {Net.Password}" : "\nNo password.";
        }
        else if (Net.Joined) t += "\n\nPlaying in the host's building.";
        if (Net.Online) t += "\nEnter, while playing, opens the message board. Hold V to talk.";
        return t;
    }

    static void SetupInput()
    {
        void Bind(string action, params Key[] keys)
        {
            if (InputMap.HasAction(action)) return;
            InputMap.AddAction(action);
            foreach (var k in keys) InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = k });
        }

        Bind("forward", Key.W, Key.Up);
        Bind("back", Key.S, Key.Down);
        Bind("left", Key.A);
        Bind("right", Key.D);
        Bind("sprint", Key.Shift);
    }

    static void SetupAudio()
    {
        if (AudioServer.GetBusIndex("World") >= 0) return;
        AudioServer.AddBus();
        int i = AudioServer.BusCount - 1;
        AudioServer.SetBusName(i, "World");
        AudioServer.SetBusSend(i, "Master");
        AudioServer.AddBusEffect(i, new AudioEffectReverb
        {
            RoomSize = 0.86f, Damping = 0.55f, Spread = 0.9f, Hipass = 0.12f, Dry = 1.0f, Wet = 0.20f, PredelayMsec = 40f,
        });
    }

    static Environment MakeEnvironment()
    {
        return new Environment
        {
            BackgroundMode = Environment.BGMode.Color,
            BackgroundColor = Colors.Black,
            AmbientLightSource = Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.42f, 0.50f, 0.55f),
            AmbientLightEnergy = 0.085f,
            ReflectedLightSource = Environment.ReflectionSource.Disabled,
            TonemapMode = Environment.ToneMapper.Aces,
            TonemapExposure = 1.0f,
            TonemapWhite = 5.0f,
            SsaoEnabled = true,
            SsaoRadius = 1.3f,
            SsaoIntensity = 2.6f,
            SsaoPower = 1.6f,
            GlowEnabled = true,
            GlowIntensity = 0.7f,
            GlowBloom = 0.06f,
            GlowHdrThreshold = 1.0f,
            FogEnabled = true,
            FogLightColor = new Color(0.016f, 0.020f, 0.022f),
            FogDensity = 0.020f,
            FogSkyAffect = 1f,
            VolumetricFogEnabled = true,
            VolumetricFogDensity = 0.024f,
            VolumetricFogAlbedo = new Color(0.82f, 0.88f, 0.86f),
            VolumetricFogAnisotropy = 0.55f,
            VolumetricFogLength = 42f,
            VolumetricFogAmbientInject = 0.0f,
            VolumetricFogGIInject = 0.0f,
            AdjustmentEnabled = true,
            AdjustmentSaturation = 0.86f,
            AdjustmentContrast = 1.06f,
        };
    }

    public override void _Process(double delta)
    {
        if (_player == null) return;
        _world.See(_player.GlobalPosition);
        // left alone for a while, you get your breath back
        _sinceHurt += (float)delta;
        if (_sinceHurt > 6f && Game.Health < 100) Game.Health = Mathf.Min(100, Game.Health + 7f * (float)delta);
        // the lower level is darker and the air is thicker
        float depth = Mathf.Clamp(-_player.GlobalPosition.Y / Map.Drop, 0, 2.3f);   // past 1 the lerps run on: darker and thicker again
        _env.AmbientLightEnergy = Mathf.Lerp(0.085f, 0.055f, depth);
        _env.FogDensity = Mathf.Lerp(0.020f, 0.030f, depth);
        _env.VolumetricFogDensity = Mathf.Lerp(0.024f, 0.036f, depth);
        if (_surface > 0) ApplySurface();

        int level = Map.LevelOf(_player.GlobalPosition.Y);
        if (level != _level && Mathf.Abs(_player.GlobalPosition.Y - Map.FloorY(level)) < 0.4f)
        {
            _level = level;
            _hud.ShowTitle(Map.Names[level]);
            if (level >= 1) Achievements.Unlock(Achievements.LevelDown);
        }
        Earn();
    }

    // ------------------------------------------------------------------ achievements that are noticed rather than done
    readonly Dictionary<Vector3I, int> _passes = new();   // hall cell -> times gone through
    readonly HashSet<Vector3I> _away = new();             // the ones you have been well away from since
    Vector3I _cell = new(-1, -1, -1);
    bool _wet;
    const int HallPasses = 5, HallAway = 4;

    void ForgetWalks()
    {
        _passes.Clear();
        _away.Clear();
        _cell = new Vector3I(-1, -1, -1);
        _wet = false;
    }

    void Earn()
    {
        int rounds = Game.Loaded + Game.Reserve + Game.RifleLoaded + Game.RifleReserve;
        if (rounds > 50) Achievements.Unlock(Achievements.Loaded);
        if (rounds > 100) Achievements.Unlock(Achievements.Excessive);

        // the cistern: it has to go from having water in it to having none while you are in the building
        if (_wet && _world.Water <= 0) Achievements.Unlock(Achievements.Plumber);
        _wet = _world.Water > 0;

        // a stretch of hall counts as gone through again only once you have been somewhere else in between
        var p = _player.GlobalPosition;
        int level = Map.LevelOf(p.Y);
        if (Mathf.Abs(p.Y - Map.FloorY(level)) > 0.4f) return;
        var at = Map.CellOf(p);
        var cell = new Vector3I(at.X, at.Y, level);
        if (cell == _cell) return;
        _cell = cell;
        foreach (var c in _passes.Keys)
            if (c.Z != level || Mathf.Abs(c.X - at.X) + Mathf.Abs(c.Y - at.Y) >= HallAway) _away.Add(c);
        if (!Map.Hall(Map.At(at.X, at.Y, level))) return;
        bool before = _passes.TryGetValue(cell, out int n);
        if (before && !_away.Remove(cell)) return;
        _passes[cell] = n + 1;
        if (n + 1 > HallPasses) Achievements.Unlock(Achievements.Lost);
    }

    // ------------------------------------------------------------------ state changes
    public void BeginInspect(ItemDef def, bool justFound)
    {
        _inspecting = def;
        _justFound = justFound;
        Game.State = GameState.Inspecting;
        _hud.HideInventory();
        _hud.ShowInspect(def, justFound);
        _player.ShowHeld(def);
        if (!_testing) Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    void EndInspect()
    {
        _hud.HideInspect();
        _player.HideHeld();
        if (_justFound)
        {
            Game.State = GameState.Playing;
            Sfx.Flat("rustle", -14f);
            if (_inspecting?.Id == "pistol" && !_player.Gun.Drawn) _hud.Flash("Q  draw the pistol");
            else if (_inspecting?.Id == "rifle" && !_player.Gun.Drawn) _hud.Flash("2  take up the rifle   \u00b7   R  load it   \u00b7   1  the pistol");
        }
        else OpenInventory(false);
    }

    void OpenInventory(bool sound = true)
    {
        Game.State = GameState.Inventory;
        _hud.ShowInventory();
        Input.MouseMode = Input.MouseModeEnum.Visible;
        if (sound) Sfx.Flat("rustle", -12f);
    }

    void CloseInventory()
    {
        _hud.HideInventory();
        Game.State = GameState.Playing;
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    // ------------------------------------------------------------------ being shot
    public void Hurt(float amount, Vector3 from)
    {
        if (_player == null || Game.Health <= 0 || Game.State == GameState.Caught || Game.State == GameState.Ending) return;
        Game.Health -= amount;
        _sinceHurt = 0;
        _hud.Hurt();
        _player.Shake(0.5f);
        Sfx.Flat(Sfx.Pick("hurt", 2), -3f, (float)GD.RandRange(0.92, 1.08));
        if (Game.Health <= 0) Die();
    }

    /// <summary>Where you come to on a level: the foot of the stair that brought you down to it. On -9, the cell.</summary>
    static (Vector3 at, float yaw) LevelStart(int level)
    {
        // -17 is reached by the slide, and begins where it lets you off
        if (level == Slide.BottomCell.Z) return (Map.Center(Slide.BottomCell.X, Slide.BottomCell.Y, level) + new Vector3(-2.6f, 0, 2.6f), 180);
        // and -18 by the elevator: you wake in the hall outside it. Below that it is stairs again.
        if (level == Cistern.Bottom2) level = Cistern.Top2;
        if (level == Slide.BottomCell.Z + 1)
        {
            var (cab, dir) = Lift.Stops[^1];
            return (Map.Center(cab.X + 2 * Map.Dirs[dir].X, cab.Y + 2 * Map.Dirs[dir].Y, level), 180);
        }
        for (int l = level; l > 0; l--)
            foreach (var s in Map.StairTops)
                if (s.Z == l - 1) return (Map.Center(s.X + 2, s.Y, l), -90);
        return (Map.Center(Map.StartCell.X, Map.StartCell.Y, Map.StartCell.Z) + new Vector3(-0.2f, 0, 0.5f), 180);
    }

    /// <summary>Nobody dies down here. You wake up where the level you were on begins, with whatever you were carrying.</summary>
    void Die()
    {
        Game.Deaths++;
        if (Game.State == GameState.Inventory) CloseInventory();
        else if (Game.State == GameState.Map) CloseMap();
        else if (Game.State == GameState.Panel) ClosePanel();
        else if (Game.State == GameState.Keypad) CloseKeypad();
        else if (Game.State == GameState.Computer) CloseComputer();
        else if (Game.State == GameState.Wiring) CloseWiring();
        else if (Game.State == GameState.Feed) CloseFeed();
        else if (Game.State == GameState.Station) CloseStation();
        else if (Game.State == GameState.Reading) { CloseBook(); _justFound = true; EndInspect(); }
        else if (Game.State == GameState.Inspecting) { _justFound = true; EndInspect(); }
        if (_player.Gun.Drawn) _player.Gun.SetDrawn(false);
        // whatever was let in on -22 has done what it came for: the doors are as they were found
        if (_world.Wave >= 0 || (_world.Emp & ((1 << Staff.Wing) - 1)) != 0)
        {
            _world.ResetStaff();
            Net.SendStaffReset();
        }
        // and -25 begins again, for whoever dies on it
        if (Last.Here(_player.GlobalPosition) && !Away)
        {
            _world.ResetLast();
            Net.SendLastReset();
        }
        Slide.I?.Stop();
        Lift.Abort();
        var (wake, facing) = LevelStart(Map.LevelOf(_player.GlobalPosition.Y));
        _player.Teleport(wake, facing);
        _world.UpdateAround(_player.GlobalPosition, true);
        Game.Health = 100;
        _sinceHurt = 100;
        _hud.Blackout("You wake up again.");
    }

    // ------------------------------------------------------------------ putting things down, and throwing them
    /// <summary>Drops the chosen thing at your feet, or throws it where you are looking.</summary>
    void DropSelected(bool thrown)
    {
        int i = _hud.SelectedIndex;
        if (i < 0 || i >= Game.Order.Count) return;
        Discard(Game.Order[i], thrown);
        if (thrown) CloseInventory();
        else _hud.ShowInventory(i);
    }

    /// <summary>Takes the chosen thing into the free hand and goes back to the game, to throw it when ready.</summary>
    void HoldSelected()
    {
        int i = _hud.SelectedIndex;
        if (i < 0 || i >= Game.Order.Count) return;
        var def = Game.Order[i];
        CloseInventory();
        Hold(def);
    }

    void Hold(ItemDef def)
    {
        if (_player.Gun.Drawn) _player.Gun.SetDrawn(false);
        _player.SetInHand(def);
        Sfx.Flat("rustle", -13f, 1.15f);
        _hud.Flash($"{def.Name} in hand.   Click or T  throw   \u00b7   G  put down");
    }

    void ThrowHeld()
    {
        if (_player.InHand == null) { _hud.Flash("Your hand is empty.   Tab, then H to hold something"); return; }
        if (_player.Gun.Drawn) { _hud.Flash("Put the pistol away first.   Q"); return; }
        Discard(_player.InHand, true);
    }

    void Discard(ItemDef def, bool thrown)
    {
        int charge = Game.Remove(def);
        // the next one of the same comes to hand, if there is one
        if (_player.InHand == def) _player.SetInHand(Game.Counts.ContainsKey(def.Id) ? def : null);
        if (_player.Gun.Drawn && !_player.Gun.Owned) _player.Gun.SetDrawn(false);
        var space = _player.GetWorld3D().DirectSpaceState;
        var eye = _player.Cam.GlobalPosition;
        var fwd = -_player.Cam.GlobalTransform.Basis.Z;
        if (thrown)
        {
            // start it just in front of the face, unless a wall is closer than that
            var from = eye + fwd * 0.45f + Vector3.Down * 0.10f;
            var wall = space.IntersectRay(PhysicsRayQueryParameters3D.Create(eye, eye + fwd * 0.65f, 1));
            if (wall.Count > 0) from = eye + fwd * 0.05f + Vector3.Down * 0.10f;
            var push = fwd * (def.Explosive ? 17f : def.Heavy ? 8.5f : 9.5f) + Vector3.Up * (def.Explosive ? 2.6f : 2.0f) + _player.Velocity * 0.6f;   // a bomb is thrown as if you meant it
            var spin = new Vector3((float)GD.RandRange(-7, 7), (float)GD.RandRange(-7, 7), (float)GD.RandRange(-7, 7));
            int id = _world.NextDropId();
            Session.AddChild(new Thrown { Id = id, Def = def, Charge = charge, Push = push, Spin = spin, Position = from, Layer = World.LayerOf(Map.LevelOf(from.Y)) });
            Net.SendThrew(id, def.Id, from, push, spin);
            Achievements.Unlock(Achievements.Yeet);
            Sfx.Flat("rustle", -9f, 1.5f);
            return;
        }
        var flat = new Vector3(fwd.X, 0, fwd.Z).Normalized();
        var chest = _player.GlobalPosition + Vector3.Up * 0.9f;
        var over = chest + flat * 0.65f;
        if (space.IntersectRay(PhysicsRayQueryParameters3D.Create(chest, over, 1)).Count > 0) over = chest;
        var floor = space.IntersectRay(PhysicsRayQueryParameters3D.Create(over, over + Vector3.Down * 2.5f, 1));
        var at = floor.Count > 0 ? floor["position"].AsVector3() : _player.GlobalPosition;
        var spawn = _world.DropAt(def.Id, at, (float)GD.RandRange(0, Mathf.Tau), charge);
        Net.SendDropped(spawn);
        Sfx.At(at, def.Heavy ? Sfx.Pick("thud", 2) : def.Metal ? "pickup_metal" : "pickup", -8f, 0.72f, 6f);
    }

    // ------------------------------------------------------------------ the breaker box
    public void OpenPanel()
    {
        Game.State = GameState.Panel;
        _hud.ShowPanel(true);
        Sfx.Flat("latch", -10f, 1.2f);
    }

    void ClosePanel()
    {
        _hud.ShowPanel(false);
        Game.State = GameState.Playing;
    }

    /// <summary>Throws breaker number `slot` (0 to 5, left to right) and says what, if anything, could be noticed.</summary>
    void ThrowBreaker(int slot)
    {
        int circuit = Power.BoxOrder[slot];
        bool on = !_world.Breakers[circuit];
        _world.SetBreaker(circuit, on, true);
        Net.SendBreakers(_world.BreakerMask);
        Sfx.Flat("breaker", -3f, on ? 1.06f : 0.96f, "World");
        bool lasers = _world.Breakers[Power.LaserA] || _world.Breakers[Power.LaserB];
        _hud.Flash(circuit switch
        {
            Power.Lights => on ? "The lights come back. Most of them." : "The lights go out.",
            Power.Pumps => on ? "The pumps start again, unwillingly." : "The pumps wind down. You had stopped hearing them.",
            Power.Turrets => on ? "Something on the ceiling wakes up." : "Something on the ceiling lets go.",
            Power.Kennels => on ? "The latches close again. Mostly." : "In the kennels, every latch opens at once.",
            _ => on ? "Far off, a hum starts up." : lasers ? "Far off, a hum drops in pitch." : "Far off, a hum stops.",
        });
    }

    // ------------------------------------------------------------------ the door to -14
    public void OpenKeypad(int door)
    {
        Game.State = GameState.Keypad;
        _hud.Keypad.Reset(door);
        _hud.MoveChild(_hud.Keypad, -1);
        _hud.Keypad.Visible = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Sfx.Flat("key_beep", -14f, 0.7f);
    }

    void CloseKeypad()
    {
        _hud.Keypad.Visible = false;
        Game.State = GameState.Playing;
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    /// <summary>The pad took the number.</summary>
    public void CodeAccepted(int door)
    {
        CloseKeypad();
        _world.CodesOpen[door] = true;
        Net.SendCode(door);
        _hud.Flash(door == Code.Slide ? "Nineteen across, and fifteen down. The bolts go back, and cold air comes up from under the door." : door == Code.Joke ? "Thirteen, and fourteen. It was written on the wall. The bolts go back anyway." : door == Code.Last ? "Fourteen, and eighteen. It counted them for him. The bolts go back." : "Seventeen, and seventeen. The bolts go back one after another.");
    }

    // ------------------------------------------------------------------ the elevator's supply box on -17
    public void OpenWiring()
    {
        Game.State = GameState.Wiring;
        _hud.MoveChild(_hud.Wires, -1);
        _hud.Wires.Open();
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Sfx.Flat("latch", -10f, 1.1f);
    }

    void CloseWiring()
    {
        _hud.Wires.Visible = false;
        Game.State = GameState.Playing;
        if (!_testing) Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    // ------------------------------------------------------------------ the door to -16, and the machine that holds it
    public void OpenComputer()
    {
        Game.State = GameState.Computer;
        _hud.MoveChild(_hud.Computer, -1);
        _hud.Computer.Open();
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Sfx.Flat("key_beep", -14f, 0.6f);
    }

    void CloseComputer()
    {
        _hud.Computer.Close();
        Game.State = GameState.Playing;
        if (!_testing) Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    // ------------------------------------------------------------------ the workstations of -17, the beams they send, and the drain on -19
    public void OpenStation(int number)
    {
        // the backend, once it knows you, is a file and an editor
        if (number == Stations.Backend && Stations.SignedIn(number))
        {
            Game.State = GameState.Computer;
            _hud.MoveChild(_hud.Computer, -1);
            _hud.Computer.Open(true);
        }
        else
        {
            Game.State = GameState.Station;
            _hud.MoveChild(_hud.Station, -1);
            _hud.Station.Open(number);
        }
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Sfx.Flat("key_beep", -14f, 0.6f);
    }

    void CloseStation()
    {
        _hud.Station.Close();
        Game.State = GameState.Playing;
        if (!_testing) Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    /// <summary>The right password was typed at one of them.</summary>
    public void SignIn(int number)
    {
        _world.Signed |= 1 << number;
        Net.SendSigned(_world.Signed);
        if (number != Stations.Backend || Game.State != GameState.Station) return;
        CloseStation();
        OpenStation(number);
    }

    /// <summary>Send the beams of one of the two halls away down it. False: they are out already.</summary>
    public bool SendBeams(int i, bool fromDesk)
    {
        if (!_world.StartSweep(i))
        {
            if (!fromDesk) _hud.Flash("Nothing. They are on their way already.");
            return false;
        }
        Net.SendBeams(i);
        if (fromDesk) Sfx.Flat("key_beep", -8f, 1.2f);
        else
        {
            Sfx.Flat("click", -4f);
            _hud.Flash("Behind the door, something heavy starts to move.");
        }
        return true;
    }

    /// <summary>F5 on the backend, with a file that runs: both carriages go by it from now on.</summary>
    public void SetLaserCode(string code)
    {
        _world.SetLaserCode(code);
        Net.SendLaserCode(_world.LaserCode);
    }

    // ------------------------------------------------------------------ CRUC on -21, and the laptop and its three doors on -22
    public void OpenCruc()
    {
        Game.State = GameState.Computer;
        _hud.MoveChild(_hud.Computer, -1);
        _hud.Computer.Open(TerminalView.CrucFile);
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Sfx.Flat("key_beep", -14f, 0.6f);
    }

    /// <summary>One of the two machines in the control room of -24 that have a file on them.</summary>
    public void OpenTall(int which)
    {
        Game.State = GameState.Computer;
        _hud.MoveChild(_hud.Computer, -1);
        _hud.Computer.Open(which == 0 ? TerminalView.PowerFile : TerminalView.GridFile);
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Sfx.Flat("key_beep", -14f, 0.6f);
    }

    public void SetPower(string code)
    {
        bool live = _world.ButtonLive, lit = _world.TallFeeds[Tall.Lamps] >= Tall.Hold;
        if (!_world.SetPower(code)) return;
        Net.SendTall();
        if (!live && _world.ButtonLive) _hud.Flash("On the wall by the window, a small lamp comes on.");
        else if (lit && _world.TallFeeds[Tall.Lamps] < Tall.Hold) _hud.Flash("The lamps go out.");
    }

    public void SetGrid(string code)
    {
        if (!_world.SetGrid(code)) return;
        Net.SendTall();
    }

    /// <summary>The third machine has no file on it, only how things stand.</summary>
    public void ReadGrid()
    {
        Sfx.Flat("key_beep", -14f, 0.6f);
        _hud.Flash(_world.TripodsLeft == 0 ? "Grid at " + Mathf.RoundToInt(_world.GridH) + " cm. Guns: none."
            : $"Grid at {Mathf.RoundToInt(_world.GridH)} cm, to stop at {_world.GridStop}. Button: {_world.TallFeeds[Tall.Button]} A of {Tall.ButtonNeeds}. Guns: {_world.TripodsLeft}.");
    }

    /// <summary>The button on the wall of the control room: down to where the file says, and the next time back up.</summary>
    public void PressGrid()
    {
        Sfx.Flat("click", -4f);
        if (!_world.ButtonLive)
        {
            _hud.Flash("Nothing. The lamp over the button is dark.");
            return;
        }
        if (!_world.GridDown && _world.GridStop >= Tall.Parked)
        {
            _hud.Flash($"Over the hall the motors take up, and let go. The grid has been told to stop at {Tall.Parked}, and it is there.");
            return;
        }
        _world.GridDown = !_world.GridDown;
        Net.SendTall();
        Sfx.At(Tall.Middle + Vector3.Up * 5f, "klaxon", 2f, 1f, 40f, 7000f);
        _hud.Flash(_world.GridDown ? "Over the hall, the grid starts down." : "The grid goes back up.");
    }

    /// <summary>F5 on CRUC, with a file the box will close on.</summary>
    public void SetCruc(string code)
    {
        bool stair = _world.GateOpen(0);
        if (!_world.SetCruc(code)) return;
        Net.SendCruc(_world.CrucCode);
        if (!stair && _world.GateOpen(0)) _hud.Flash("Somewhere on the far side of the level, a lock lets go.");
    }

    /// <summary>The laptop: on a ledge, or out of a pocket. It talks to the door it was last plugged in beside.</summary>
    public void OpenLaptop()
    {
        if (Game.State == GameState.Inspecting)
        {
            _hud.HideInspect();
            _player.HideHeld();
        }
        Game.State = GameState.Computer;
        _hud.MoveChild(_hud.Computer, -1);
        _hud.Computer.Open(TerminalView.StaffFile);
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Sfx.Flat("key_beep", -14f, 0.9f);
    }

    public void PlaceLaptop(int ledge)
    {
        var def = Items.All["laptop"];
        if (!Game.Counts.ContainsKey(def.Id)) return;
        Game.Remove(def);
        if (_player.InHand == def) _player.SetInHand(null);
        _world.LaptopAt = ledge;
        ledge = _world.Linked = ledge % Staff.FarLedge;      // (the ledge past a door talks to the same door)
        Net.SendLaptop(_world.LaptopAt, _world.Linked);
        Sfx.Flat("pickup", -8f, 0.8f);
        _hud.Flash(ledge == Staff.Skull ? "It finds the door at once. Door 4. There were only meant to be three." : $"It finds the door at once. Door {ledge + 1} of 3.");
    }

    /// <summary>F9 in the laptop's editor, while it is on a ledge.</summary>
    void TakeLaptop()
    {
        if (_hud.Computer.Mode != TerminalView.StaffFile || _world.LaptopAt < 0) return;
        CloseComputer();
        _world.LaptopAt = -1;
        Net.SendLaptop(_world.LaptopAt, _world.Linked);
        Game.Take(Items.All["laptop"]);
        Sfx.Flat("pickup", -8f);
        _hud.Flash($"You have the computer. It still talks to door {_world.Linked + 1}:  Tab, then E to look at it, then R.");
    }

    /// <summary>F5 on the laptop, with a file that makes sense.</summary>
    public void SetStaff(int door, bool open, string code)
    {
        bool sounding = _world.Wave > 0;
        _world.SetStaff(door, open, code);
        Net.SendStaff(door, open, code);
        if (!sounding && _world.Wave > 0) _hud.Flash("Every horn on the level goes off at once.");
    }

    /// <summary>A door on -22 that is not checking: pushed shut by hand, or opened again (by a hand, or for a walker).</summary>
    public void PushStaff(int door, bool shut)
    {
        if (!_world.Unchecked(door)) return;
        _world.PushStaff(door, shut);
        Net.SendStaffPush(door, shut);
    }

    /// <summary>The hand wheel in the plant room of -19.</summary>
    public void TurnDrain()
    {
        _world.SetDrain(!_world.Drain2, true);
        Net.SendDrain(_world.Drain2, _world.Water2);
        if (!_world.Drain2) _hud.Flash("The wheel comes back hard against its stop.");
        else _hud.Flash(_world.Water2 > 0 ? "The wheel gives all at once. Along the hall, a great deal of water begins to go somewhere else." : "Air sighs down the pipe. Whatever it emptied is empty.");
    }

    /// <summary>The file was asked whether the door is locked, and said no.</summary>
    public void ScriptAccepted()
    {
        if (Game.State == GameState.Computer) CloseComputer();
        if (_world.CodesOpen[Code.Script]) return;
        _world.CodesOpen[Code.Script] = true;
        Achievements.Unlock(Achievements.CSharp);
        Net.SendCode(Code.Script);
        _hud.Flash("The door asks its file, and the file says no. Round the corner, the bolts go back.");
    }

    /// <summary>Whatever it was has gone through the door to -15, and shut it.</summary>
    public void SealDoor()
    {
        if (_world.Sealed) return;
        _world.Sealed = true;
        Music.I?.EndChase();
        Net.SendSeal();
        _hud.Flash("It did not look back. The door has a number pad on it.");
    }

    /// <summary>Somebody has left the DO NOT ENTER room on -15 the hard way, and the door has shut after him.</summary>
    public void Punch()
    {
        if (_world.Punched) return;
        _world.Punched = true;
        Net.SendPunch();
        _hud.Flash("He did not touch the floor once. The door he came out of has a number pad on it.");
    }

    /// <summary>You were faster than the rabbit behind that door.</summary>
    public void GuardDown()
    {
        if (_world.GuardDead) return;
        _world.GuardDead = true;
        Net.SendGuard();
        _hud.Flash("The rabbit does not get up. There is a book on the desk.");
    }

    // ------------------------------------------------------------------ the three wheels on -14
    public void TurnLine(int i)
    {
        bool was = _world.Spraying;
        _world.SetLines(_world.Lines ^ (1 << i), true);
        Net.SendLines(_world.Lines, _world.Fire, _world.Pool);
        bool open = (_world.Lines & (1 << i)) != 0;
        if (_world.Spraying) _hud.Flash("The pipes shudder, cough, and somewhere to the west it begins to rain indoors.");
        else if (was) _hud.Flash("The rain over the hall stops. It will not stay out for long.");
        else _hud.Flash(i switch
        {
            Deep.Feed => open ? "The line takes a long drink from the room." : "The line goes slack.",
            Deep.Sump => open ? "Under the floor, water finds the way down and takes it." : "The way down is shut. The pipes do not like it.",
            _ => open ? "Air sighs up the line toward the hall. Only air." : "The wheel comes back hard against its stop.",
        });
    }

    // ------------------------------------------------------------------ the valve wall
    /// <summary>Opens line number `i` of the valve wall, or closes it if it is the open one.</summary>
    public void TurnValve(int i)
    {
        if (_world.Valve >= 0 && _world.Valve != i)
        {
            Sfx.Flat("latch", -8f, 0.7f);
            _hud.Flash("It will not turn. Another one is open.");
            return;
        }
        bool open = _world.Valve != i;
        _world.SetValve(open ? i : -1, true);
        Net.SendValve(_world.Valve, _world.Water);
        if (!open) { _hud.Flash("The wheel comes back hard against its stop."); return; }
        _hud.Flash(i switch
        {
            Cistern.Drain => _world.Water > 0 ? "Far below, a great deal of water begins to move." : "Air sighs down the pipe. Whatever it emptied is empty.",
            Cistern.Fill => "The pipe goes cold under your hand. Water is going down it.",
            2 => "The pipe knocks three times, and is quiet.",
            4 => "A smell comes up out of the pipe. Nothing else does.",
            _ => "Nothing. The wheel turns too easily.",
        });
    }

    void OpenMap()
    {
        Game.State = GameState.Map;
        _hud.ShowMap(Map.LevelOf(_player.GlobalPosition.Y));
        Sfx.Flat("page", -10f, 0.85f);
    }

    void CloseMap()
    {
        _hud.HideMap();
        Game.State = GameState.Playing;
        Sfx.Flat("page", -12f, 1.1f);
    }

    public void InspectSelected()
    {
        if (Game.State != GameState.Inventory) return;
        int i = _hud.SelectedIndex;
        if (i >= 0 && i < Game.Order.Count) BeginInspect(Game.Order[i], false);
    }

    void OpenBook()
    {
        if (_inspecting?.Book == null) return;
        _book = Items.Books[_inspecting.Book];
        _spread = 0;
        Game.State = GameState.Reading;
        _hud.HideInspect();
        _hud.ShowBook(_book, _spread);
        Sfx.Flat("page", -8f);
    }

    void TurnPage(int by)
    {
        int next = Mathf.Clamp(_spread + by, 0, _book.Spreads.Length - 1);
        if (next == _spread) return;
        _spread = next;
        _hud.ShowBook(_book, _spread);
        Sfx.Flat("page", -8f, (float)GD.RandRange(0.92, 1.08));
    }

    void CloseBook()
    {
        _hud.HideBook();
        Game.State = GameState.Inspecting;
        _hud.ShowInspect(_inspecting, _justFound);
    }

    public override void _Input(InputEvent ev)
    {
        if (ev is InputEventKey f11 && f11.Pressed && !f11.Echo && f11.PhysicalKeycode == Key.F11)
        {
            bool full = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
            DisplayServer.WindowSetMode(full ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (Game.State == GameState.Menu || _player == null) return;
        if (_menu.Visible)
        {
            // the list of save slots is up over the pause screen: the keys belong to it (a name may have a Q in it)
            if (ev is InputEventKey esc && esc.Pressed && !esc.Echo && esc.PhysicalKeycode == Key.Escape)
            {
                CloseSaveScreen();
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        if (ev is InputEventMouseButton click)
        {
            if (click.Pressed && click.ButtonIndex == MouseButton.Left && Game.State == GameState.Playing && Input.MouseMode == Input.MouseModeEnum.Captured)
            {
                if (_player.InHand != null && !_player.Gun.Drawn) ThrowHeld();
                else _player.Gun.Fire();
            }
            return;
        }
        if (ev is not InputEventKey k || !k.Pressed || k.Echo) return;
        var key = k.PhysicalKeycode;
        bool handled = true;

        switch (Game.State)
        {
            case GameState.Playing:
                if (key == Key.Escape) { Game.State = GameState.Paused; _restartArmed = false; _hud.SetPauseText(PauseText()); Input.MouseMode = Input.MouseModeEnum.Visible; }
                else if (key == Key.F5) Save(_slot);
                else if (key == Key.E) _player.Target?.Interact(_player);
                else if (key == Key.Tab || key == Key.I) OpenInventory();
                else if (key == Key.M) OpenMap();
                else if (key == Key.F) _player.SetTorch(!_player.TorchOn);
                else if (key == Key.Key1 || key == Key.Key2)
                {
                    _player.Gun.Select(key == Key.Key2);
                    if (_player.Gun.Drawn) _player.SetInHand(null);
                }
                else if (key == Key.Q)
                {
                    if (Game.HasPistol || Game.HasRifle)
                    {
                        _player.Gun.SetDrawn(!_player.Gun.Drawn);
                        if (_player.Gun.Drawn) _player.SetInHand(null);   // one or the other
                    }
                    else _hud.Flash("You have nothing to draw.");
                }
                else if (key == Key.R) _player.Gun.Reload();
                else if (key == Key.T) ThrowHeld();
                else if (key == Key.G)
                {
                    if (_player.InHand != null) Discard(_player.InHand, false);
                    else _hud.Flash("Your hand is empty.");
                }
                else if (key == Key.Enter || key == Key.KpEnter) OpenBoard();
                else handled = false;
                break;
            case GameState.Board:
                // every other key belongs to whoever is typing
                if (key == Key.Escape) CloseBoard();
                else handled = false;
                break;
            case GameState.Paused:
                if (key == Key.Escape) { Game.State = GameState.Playing; Input.MouseMode = Input.MouseModeEnum.Captured; }
                else if (key == Key.S && !_guest && !_testing)
                {
                    _menu.Visible = true;
                    _menu.ShowSave();
                }
                else if (key == Key.F5)
                {
                    if (Save(_slot)) _hud.SetPauseText(PauseText());
                }
                else if (key == Key.R && CanRestart)
                {
                    if (_restartArmed) RestartLevel();
                    else
                    {
                        _restartArmed = true;
                        _hud.SetPauseText(PauseText());
                    }
                }
                else if (key == Key.Q)
                {
                    Net.Close();
                    ToMenu("");
                }
                else handled = false;
                break;
            case GameState.Feed:
                if (key == Key.E || key == Key.Escape || key == Key.Tab) CloseFeed();
                else if (!_hud.Feed.Key(key)) handled = false;
                break;
            case GameState.Ending:
                if (_hud.Ended && (key == Key.Escape || key == Key.Enter || key == Key.Space || key == Key.E)) ToCredits();
                break;
            case GameState.Inspecting:
                if (key == Key.E || key == Key.Escape || key == Key.Tab) EndInspect();
                else if (key == Key.R && _inspecting?.Id == "laptop") OpenLaptop();
                else if (key == Key.R) OpenBook();
                else handled = false;
                break;
            case GameState.Inventory:
                if (key == Key.Tab || key == Key.Escape || key == Key.I) CloseInventory();
                else if (key == Key.E || key == Key.Enter) InspectSelected();
                else if (key == Key.H) HoldSelected();
                else if (key == Key.G) DropSelected(false);
                else if (key == Key.T) DropSelected(true);
                else handled = false;
                break;
            case GameState.Keypad:
                if (key == Key.E || key == Key.Escape || key == Key.Tab) CloseKeypad();
                else if (key >= Key.Key0 && key <= Key.Key9) _hud.Keypad.Press(((int)(key - Key.Key0)).ToString());
                else if (key >= Key.Kp0 && key <= Key.Kp9) _hud.Keypad.Press(((int)(key - Key.Kp0)).ToString());
                else if (key == Key.Backspace || key == Key.Delete) _hud.Keypad.Press("back");
                else if (key == Key.Enter || key == Key.KpEnter) _hud.Keypad.Press("enter");
                break;
            case GameState.Computer:
                // every other key belongs to whoever is typing
                if (key == Key.Escape) CloseComputer();
                else if (key == Key.F5) _hud.Computer.Run();
                else if (key == Key.F8) _hud.Computer.Restore();
                else if (key == Key.F9 && _hud.Computer.Mode == TerminalView.StaffFile) TakeLaptop();
                else handled = false;
                break;
            case GameState.Station:
                if (key == Key.Escape || (!_hud.Station.SigningIn && (key == Key.E || key == Key.Tab))) CloseStation();
                else if (!_hud.Station.SigningIn && _hud.Station.Key(key)) { }
                else handled = false;
                break;
            case GameState.Wiring:
                if (key == Key.E || key == Key.Escape || key == Key.Tab) CloseWiring();
                else if (!_hud.Wires.Key(key)) handled = false;
                break;
            case GameState.Panel:
                if (key == Key.E || key == Key.Escape || key == Key.Tab) ClosePanel();
                else if (key >= Key.Key1 && key <= Key.Key6) ThrowBreaker((int)(key - Key.Key1));
                else handled = false;
                break;
            case GameState.Map:
                if (key == Key.M || key == Key.Escape || key == Key.Tab) CloseMap();
                else if (key == Key.Pageup || key == Key.Pagedown || key == Key.Up || key == Key.Down)
                {
                    bool down = key == Key.Pagedown || key == Key.Down;
                    _hud.ShowMap(Mathf.Clamp(_hud.MapLevel + (down ? 1 : -1), 0, Map.LevelCount - 1));
                    Sfx.Flat("page", -10f);
                }
                else handled = false;
                break;
            case GameState.Reading:
                if (key == Key.A || key == Key.Left) TurnPage(-1);
                else if (key == Key.D || key == Key.Right) TurnPage(1);
                else if (key == Key.R || key == Key.E || key == Key.Escape) CloseBook();
                else if (key == Key.L && _book.Spreads[_spread].Link != null)
                {
                    if (!_testing) OS.ShellOpen(_book.Spreads[_spread].Link);
                    _hud.Flash("It said not to.");
                }
                else handled = false;
                break;
        }
        if (handled) GetViewport().SetInputAsHandled();
    }

    // ------------------------------------------------------------------ automated screenshots / self-test
    async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>Wait until something is true, or give up after that many seconds of real time.</summary>
    async Task Until(System.Func<bool> done, double seconds)
    {
        ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000);
        while (!done() && Time.GetTicksMsec() < end) await Frames(1);
    }

    async Task Shot(string dir, string name)
    {
        // with no window there is nothing to take a picture of, and no frame is ever drawn to wait for
        if (DisplayServer.GetName() == "headless")
        {
            await Frames(2);
            return;
        }
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png");
        GD.Print($"SHOT {name}  fps={Engine.GetFramesPerSecond():0}");
    }

    void Go(float x, float z, float yaw, float pitch = 0, int level = 0, bool torch = false)
    {
        _player.Teleport(new Vector3(x, Map.FloorY(level), z), yaw, pitch);
        _player.SetTorch(torch, false);
        _world.UpdateAround(_player.GlobalPosition, true);
    }

    async void RunShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir);
        _hud.SkipIntro();
        await Frames(90);
        if (dir.EndsWith("save"))
        {
            await RunSaveTest();
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("drop"))
        {
            await RunDropTest(dir);
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("cistern"))
        {
            await RunCisternTest(dir);
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("odd"))
        {
            // level -15, to look at: the long hall, the door, what is behind it, and the white room
            Turret.Blind = true;
            Go(25 * Map.Cell, 13.2f * Map.Cell, 0, 2, 7, true);
            await Frames(260);
            await Shot(dir, "a_hall_after");
            Go(25.2f * Map.Cell, 11.6f * Map.Cell, 70, 0, 7, true);
            await Frames(30);
            await Shot(dir, "b_door");
            _world.CodesOpen[Code.Joke] = true;
            Game.Health = 100000;
            Go(23.3f * Map.Cell, 11 * Map.Cell, 90, -4, 7, true);
            await Frames(50);
            await Shot(dir, "c_rabbit");
            await Frames(60);
            await Shot(dir, "d_rabbit_aiming");
            Go(22.75f * Map.Cell, 10.75f * Map.Cell, 100, -6, 7, true);
            await Frames(12);
            await Shot(dir, "e_rabbit_close");
            Game.Take(Items.All["pistol"]);
            EndInspect();
            _player.Gun.SetDrawn(true);
            Go(23.3f * Map.Cell, 11 * Map.Cell, 90, -4, 7, true);
            await Frames(40);
            if (Guard.I != null) AimAt(Guard.I.GlobalPosition + Vector3.Up * 0.9f);
            await Frames(4);
            _player.Gun.Fire();
            await Frames(80);
            GD.Print($"ODD TEST: {(_world.GuardDead ? "one round put the rabbit down" : "FAILED to shoot the rabbit")}  punched={_world.Punched}");
            await Shot(dir, "f_rabbit_down");
            _player.Gun.SetDrawn(false);
            Game.Health = 100;
            Go(15 * Map.Cell, 5.4f * Map.Cell, 180, 4, 7, false);
            await Frames(60);
            await Shot(dir, "g_white_room");
            Go(15 * Map.Cell, 8.6f * Map.Cell, 180, 6, 7, false);
            await Frames(30);
            await Shot(dir, "h_if_shot");
            Go(21 * Map.Cell, 8.3f * Map.Cell, 0, 8, 6, true);
            await Frames(50);
            await Shot(dir, "i_funny_gun");
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("term"))
        {
            await RunTermTest(dir);
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("deep"))
        {
            await RunDeepTest(dir);
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("relock"))
        {
            // as it is played, with their eyes working: open the first door from the ledge, carry the laptop through, lock the door by radio, and stand there
            Go(29 * Map.Cell - 0.4f, 9 * Map.Cell + 0.35f, -90, -22, Under.Second, true);
            await Frames(5);
            // (the three that walk this end of the level have been dealt with, as they have to be before anybody can stand here)
            foreach (var w in Walker.All.Where(w => !w.Hunter && w.Level == Under.Second && Map.CellOf(w.GlobalPosition).X >= 20).ToList()) w.QueueFree();
            await Frames(40);
            _world.LaptopAt = _world.Linked = 0;
            OpenLaptop();
            _hud.Computer.Source = Staff.Original(0).Replace("MustBeEmployee=true;", "MustBeEmployee=false;");
            _hud.Computer.Run();
            await Frames(10);
            GD.Print($"RELOCK TEST: opened  emp={_world.Emp} wave={_world.Wave:0.0} state={Game.State} mode={_hud.Computer.Mode}");
            TakeLaptop();
            if (Game.State == GameState.Inspecting) EndInspect();
            GD.Print($"RELOCK TEST: taken  emp={_world.Emp} wave={_world.Wave:0.0} state={Game.State} laptop={Game.Counts.ContainsKey("laptop")}");
            await Until(() => false, 4);
            GD.Print($"RELOCK TEST: waited  emp={_world.Emp} wave={_world.Wave:0.0} state={Game.State}");
            Go(29 * Map.Cell, 12 * Map.Cell, 0, 0, Under.Second, true);
            BeginInspect(Items.All["laptop"], false);
            await Frames(20);
            OpenLaptop();
            _hud.Computer.Source = Staff.Original(0);
            _hud.Computer.Run();
            await Frames(10);
            CloseComputer();
            if (Game.State == GameState.Inspecting) EndInspect();
            GD.Print($"RELOCK TEST: locked  emp={_world.Emp} pushed={_world.Pushed} door={_world.DoorOpen(Staff.Doors[0])} state={Game.State} wave={_world.Wave:0.0}");
            ulong t0 = Time.GetTicksMsec();
            int emp = _world.Emp, lastIn = -1;
            bool everIn = false, everOpen = false;
            while (Time.GetTicksMsec() - t0 < 150000)
            {
                await Frames(1);
                int inside = Walker.All.Count(w => w.Alive && w.Level == Under.Second && Map.CellOf(w.GlobalPosition).X >= 24 && Map.CellOf(w.GlobalPosition).Y > 10);
                bool open = _world.DoorOpen(Staff.Doors[0]);
                if (_world.Emp != emp || inside != lastIn || open != everOpen && open)
                {
                    GD.Print($"RELOCK TEST: t={(Time.GetTicksMsec() - t0) / 1000f:0.0}s emp={_world.Emp} pushed={_world.Pushed} door={open} inside={inside} wave={_world.Wave:0.0} state={Game.State} at={Map.CellOf(_player.GlobalPosition)}");
                    emp = _world.Emp; lastIn = inside;
                }
                everIn |= inside > 0; everOpen |= open;
            }
            GD.Print($"RELOCK TEST: {(!everIn && !everOpen ? "a door locked by radio stays shut for two and a half minutes and nothing gets past it" : "FAILED")}  wave={_world.Wave} hunters={Walker.All.Count(w => w.Hunter)}");
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("horns"))
        {
            // the whole of it in real time, as it is played: open the first door, go through, lock it again, and wait
            Turret.Blind = true;
            Go(29 * Map.Cell, 9 * Map.Cell, 180, 0, Under.Second, true);
            SetStaff(0, true, Staff.Original(0).Replace("MustBeEmployee=true;", "MustBeEmployee=false;"));
            await Until(() => false, 3);
            Go(29 * Map.Cell, 12 * Map.Cell, 0, 0, Under.Second, true);
            SetStaff(0, false, Staff.Original(0));
            ulong t0 = Time.GetTicksMsec();
            bool everIn = false;
            for (int k = 0; k < 20; k++)
            {
                await Until(() => false, 10);
                var h = Walker.All.Where(w => w.Hunter).ToList();
                int inside = h.Count(w => Map.CellOf(w.GlobalPosition).Y > 10 && Map.CellOf(w.GlobalPosition).X == 29);
                everIn |= inside > 0;
                GD.Print($"HORNS TEST: t={(Time.GetTicksMsec() - t0) / 1000f:0}s wave={_world.Wave:0.0} twelve={h.Count} leaving={h.Count(w => w.Leaving)} inside={inside} door={_world.DoorOpen(Staff.Doors[0])}");
            }
            bool done = _world.Wave < -1.5f && !Walker.All.Any(w => w.Hunter) && !everIn && !_world.DoorOpen(Staff.Doors[0]);
            GD.Print($"HORNS TEST: {(done ? "two minutes of horns, the twelve out for the second of them and kept out by a locked door, and then they are gone" : "FAILED")}");
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("last"))
        {
            await RunLastTest(dir);
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("tall"))
        {
            await RunTallTest(dir);
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("robot"))
        {
            await RunRobotTest(dir);
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("wave"))
        {
            await RunWaveTest();
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("under"))
        {
            await RunUnderTest(dir);
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("below"))
        {
            await RunBelowTest(dir);
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("seventeen"))
        {
            await RunSeventeenTest(dir);
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("feeds"))
        {
            await TakeFeeds(dir);
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("sixteen"))
        {
            await RunSixteenTest(dir);
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("code"))
        {
            await RunCodeTest(dir);
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("laser"))
        {
            await RunLaserTest(dir);
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("turret"))
        {
            await RunTurretTest(dir);
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("mate"))
        {
            // a close look at the other player's model from all round, standing, armed and walking
            Go(15.6f, 21.2f, -90, -4, 0, false);
            var lamp = new OmniLight3D { Position = new Vector3(16.2f, 2.2f, 21.9f), LightEnergy = 2.2f, OmniRange = 7f, LightColor = new Color(1, 0.96f, 0.9f) };
            Session.AddChild(lamp);
            var mate = new Mate();
            Session.AddChild(mate);
            var at = new Vector3(17.9f, 0, 21.2f);
            float deg = Mathf.Pi / 180;
            mate.Snap(at, 90 * deg);
            mate.Target(at, 90 * deg, 0, false, false);
            await Frames(40);
            await Shot(dir, "a_front");
            mate.Target(at, 55 * deg, 0, true, true);
            await Frames(40);
            await Shot(dir, "b_armed");
            mate.Target(at, 55 * deg, 0, true, true, true);
            await Frames(40);
            await Shot(dir, "b_rifle");
            mate.Target(at, 0, 0, false, true, true);
            await Frames(40);
            await Shot(dir, "b_rifle_side");
            // and what there is more of when there are more of them
            int Rifles() => _world.Lying("rifle").Count(sp => sp.Cell.Z == 6);
            int Ammo() => new[] { "ammobox", "magazine", "riflemag", "rounds" }.Sum(k => _world.Lying(k).Count(sp => Map.Room(Map.At(sp.Cell.X, sp.Cell.Y, sp.Cell.Z))));
            int Halls() => new[] { "ammobox", "magazine", "riflemag", "rounds" }.Sum(k => _world.Lying(k).Count(sp => !Map.Room(Map.At(sp.Cell.X, sp.Cell.Y, sp.Cell.Z))));
            int r1 = Rifles(), a1 = Ammo(), h1 = Halls();
            _world.SetCrowd(2);
            int r2 = Rifles(), a2 = Ammo();
            _world.SetCrowd(4);
            int r4 = Rifles(), a4 = Ammo(), h4 = Halls();
            _world.SetCrowd(2);
            bool kept = Rifles() == r4 && Snapshot().Crowd == 4;
            bool ok = r1 == 1 && r2 == 2 && r4 == 4 && Mathf.Abs(a2 - a1 * 1.2f) <= 1 && Mathf.Abs(a4 - a1 * 1.6f) <= 2 && h4 == h1 && kept;
            GD.Print($"CROWD TEST: {(ok ? "a rifle in the armoury for each player, and a fifth more ammunition in the rooms for each one after the first" : "FAILED")}  rifles={r1},{r2},{r4} ammo={a1},{a2},{a4} halls={h1},{h4} kept={kept}");
            mate.Target(at, 0, 0, false, false);
            await Frames(40);
            await Shot(dir, "c_side");
            mate.Target(at, -90 * deg, 0, false, false);
            await Frames(40);
            await Shot(dir, "d_back");
            _player.Teleport(new Vector3(16.9f, 0, 21.2f), -90, 2);
            mate.Target(at, 70 * deg, 0, false, false);
            await Frames(40);
            await Shot(dir, "e_head");
            _player.Teleport(new Vector3(15.6f, 0, 20.7f), -90, -4);
            for (int i = 0; i < 46; i++)
            {
                mate.Target(new Vector3(20.6f - i * 0.045f, 0, 21.6f), 90 * deg, 0, true, false);
                await Frames(1);
            }
            await Shot(dir, "f_walk");
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("hand"))
        {
            // quick look at the pistol in the hand, lamp-lit and torch-lit
            Game.Take(Items.All["pistol"]);
            EndInspect();
            _player.Gun.SetDrawn(true);
            Go(75, 12, 90, -4, 0, false);
            await Frames(60);
            await Shot(dir, "a_lamp");
            Go(79, 8.7f, 0, -4, 0, true);
            await Frames(60);
            await Shot(dir, "b_torch");
            GetTree().Quit();
            return;
        }
        if (dir.EndsWith("perf"))
        {
            // frame-rate probe, no screenshots
            Go(51, 21, 180, -3, 0, true);
            await Frames(240);
            GD.Print($"PERF doorway+torch fps={Engine.GetFramesPerSecond():0}");
            Game.Take(Items.All["pistol"]);
            await Frames(240);
            GD.Print($"PERF examine fps={Engine.GetFramesPerSecond():0}");
            EndInspect();
            Go(6, 21, -90, 0, 0, true);
            await Frames(240);
            GD.Print($"PERF long hall+torch fps={Engine.GetFramesPerSecond():0}");
            Go(32.3f, 30, -90, -20, 0, true);
            await Frames(240);
            GD.Print($"PERF stair head fps={Engine.GetFramesPerSecond():0}");
            Go(12, 36, -90, 0, 1, true);
            await Frames(240);
            GD.Print($"PERF level -10 hall fps={Engine.GetFramesPerSecond():0}");
            GetTree().Quit();
            return;
        }
        var views = new (float x, float z, float yaw, float pitch, int level, bool torch, string name)[]
        {
            (Map.StartCell.X * 3 - 0.2f, Map.StartCell.Y * 3 + 0.6f, 180, -4, 0, false, "01_cell"),
            (6, 21, -90, 0, 0, false, "02_long_hall"),
            (75, 12, 90, -6, 0, true, "03_mess_torch"),
            (12, 30, 60, -8, 0, true, "04_interview_torch"),
            (15, 48, 50, -5, 0, true, "05_records_torch"),
            (50, 12.5f, 150, -8, 0, true, "06_infirmary_torch"),
            (32.3f, 30, -90, -24, 0, false, "07_stair_head"),
            (34.2f, 30, -90, -36, 0, true, "08_stair_head_torch"),
            (42.6f, 30, 90, 16, 1, true, "09_stair_foot"),
            (9, 36, -90, 0, 1, false, "10_lower_hall"),
            (19, 21, -60, -8, 1, true, "11_kennels_torch"),
            (52, 20, -120, -3, 1, true, "12_boiler_torch"),
            (20, 45, 70, -8, 1, true, "13_morgue_torch"),
        };
        foreach (var v in views)
        {
            Go(v.x, v.z, v.yaw, v.pitch, v.level, v.torch);
            await Frames(110);
            await Shot(dir, v.name);
        }

        // stairs: walk down a flight under the player's own physics and see where it ends
        Go(32.5f, 30, -90);
        await Frames(5);
        Input.ActionPress("forward");
        for (int i = 0; i < 420 && _player.GlobalPosition.X < 42f; i++) await Frames(1);
        Input.ActionRelease("forward");
        await Frames(20);
        var end = _player.GlobalPosition;
        GD.Print($"STAIR TEST: {(Mathf.Abs(end.Y + Map.Drop) < 0.15f && end.X > 41.5f ? "walked down to level -10" : "FAILED")}  ended at {end}");
        Go(42f, 30, 90, 0, 1);
        await Frames(5);
        Input.ActionPress("forward");
        for (int i = 0; i < 520 && _player.GlobalPosition.X > 33f; i++) await Frames(1);
        Input.ActionRelease("forward");
        await Frames(20);
        end = _player.GlobalPosition;
        GD.Print($"STAIR TEST: {(Mathf.Abs(end.Y) < 0.15f && end.X < 33.5f && end.X > 31f && Mathf.Abs(end.Z - 30) < 1 ? "walked back up to level -9" : "FAILED")}  ended at {end}");

        // door self-test: walk through door (17,6) from north to south with slams forced on
        Game.ForceSlam = true;
        Go(51, 16.3f, 180, 0, 0, true);
        await Frames(10);
        _player.Teleport(new Vector3(51, 0, 18.6f), 0);
        await Frames(3);
        _player.Teleport(new Vector3(51, 0, 20.4f), 0, -3);
        int before = Game.SlamCount;
        for (int i = 0; i < 240 && Game.SlamCount == before; i++)
        {
            await Frames(1);
            if (i % 8 == 0 && i > 12 && i < 70) await Shot(dir, $"14_slam_{i:000}");
        }
        GD.Print($"SLAM TEST: {(Game.SlamCount > before ? "door slammed behind the player" : "FAILED, door never closed")}");
        Game.ForceSlam = false;

        // spider: step into the mess hall and have one cross the floor
        Go(75, 10.5f, 180, -28, 0, true);
        await Frames(30);
        bool spider = Haunt.I.TrySpider(_player);
        GD.Print($"SPIDER TEST: {(spider ? "spider crossed in front of the player" : "FAILED, no room for one")}");
        for (int i = 0; i < 4; i++)
        {
            await Frames(7);
            await Shot(dir, $"15_spider_{i}");
        }

        // figure: look down the long hall toward a crossing
        Go(48, 21, 90, 0, 0, false);
        await Frames(60);
        bool figure = Haunt.I.TryFigure(_player, true);
        GD.Print($"FIGURE TEST: {(figure ? "figure ran across the hall" : "FAILED, no crossing in view")}");
        for (int i = 0; i < 6; i++)
        {
            await Frames(9);
            await Shot(dir, $"16_figure_{i}");
        }

        // pistol: pick up, draw, fire at a wall until empty, reload
        Go(75, 12, 90, -4, 0, true);
        Game.Take(Items.All["pistol"]);
        await Frames(40);
        await Shot(dir, "17_inspect_pistol");
        EndInspect();
        Game.Take(Items.All["rounds"]);
        EndInspect();
        _player.Gun.SetDrawn(true);
        await Frames(40);
        await Shot(dir, "18_pistol_drawn");
        _player.Gun.FlashHold = 0.5f;
        _player.Gun.Fire();
        await Frames(2);
        await Shot(dir, "19_pistol_flash");
        _player.Gun.FlashHold = 0.055f;
        await Frames(40);
        for (int i = 0; i < 8; i++)
        {
            await Frames(22);
            _player.Gun.Fire();
        }
        await Frames(30);
        await Shot(dir, "20_bullet_holes");
        bool empty = Game.Loaded == 0 && Game.ShotsFired == Gun.MagSize;
        _player.Gun.Reload();
        await Frames(50);
        await Shot(dir, "21_reloading");
        await Frames(90);
        GD.Print($"PISTOL TEST: {(empty && Game.Loaded == 4 && Game.Reserve == 0 ? "7 shots fired, 8th and 9th dry, reloaded the 4 spare" : "FAILED")}  loaded={Game.Loaded} reserve={Game.Reserve} fired={Game.ShotsFired}");
        Go(79, 8.7f, 0, -12, 0, true);
        _player.Gun.SetDrawn(true);
        await Frames(40);
        for (int i = 0; i < 3; i++)
        {
            _player.Teleport(new Vector3(79, 0, 8.7f), (i - 1) * 9, -12 + i * 8);
            await Frames(22);
            _player.Gun.Fire();
        }
        await Frames(4);
        await Shot(dir, "22_holes_close");
        Go(79, 8.0f, 0, 0, 0, true);
        await Frames(40);
        await Shot(dir, "22b_against_wall");

        Game.Take(Items.All["book_kennel"]);
        await Frames(40);
        await Shot(dir, "23_inspect_book");
        OpenBook();
        await Frames(10);
        await Shot(dir, "24_book_p1");
        TurnPage(1);
        await Frames(10);
        await Shot(dir, "25_book_p2");
        CloseBook();
        EndInspect();
        OpenInventory();
        await Frames(10);
        await Shot(dir, "26_inventory");
        GD.Print("SHOTS DONE");
        GetTree().Quit();
    }
    async void ShotMenu(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir);
        _testing = false;
        ToMenu("");
        _testing = true;
        await Frames(30);
        await Shot(dir, "menu");
        _menu.ShowCredits();
        await Frames(10);
        await Shot(dir, "credits");
        bool song = Music.I.SongWanted && !Music.I.TitleWanted;
        _menu.ShowMain();
        await Frames(3);
        GD.Print($"CREDITS TEST: {(song && Music.I.TitleWanted && !Music.I.SongWanted ? "the song plays over the credits and the title music comes back after them" : "FAILED")}");
        _menu.Visible = false;
        await Frames(2);
        await Shot(dir, "backdrop");
        await Frames(400);
        await Shot(dir, "backdrop_later");
        StartGame(null);
        await Frames(30);
        await Shot(dir, "then_playing");
        GD.Print($"MENU TEST: backdrop gone={_backdrop == null} world={World.I != null && World.I.GetParent() == Session}");
        GetTree().Quit();
    }

    /// <summary>The card, the list on the title screen, and the ones that can be earned without leaving the first hall.</summary>
    async void ShotAchievements(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir);
        StartGame(null);
        await Frames(30);
        _hud.SkipIntro();
        bool none = Achievements.Count == 0;
        Game.Take(Items.All["can"]);
        EndInspect();
        Game.Take(Items.All["pistol"]);
        EndInspect();
        await Frames(40);
        await Shot(dir, "card");
        bool card = _hud.AwardShowing == Achievements.All[0].Name;
        Hold(Items.All["can"]);
        ThrowHeld();
        // up and down one stretch of hall: five times is not enough, six is
        Vector3I a = default, b = default;
        for (int y = 0; y < Map.H && a == default; y++)
            for (int x = 0; x + 5 < Map.W; x++)
                if (Enumerable.Range(x, 6).All(i => Map.Hall(Map.At(i, y, 0)))) { a = new Vector3I(x, y, 0); b = new Vector3I(x + 5, y, 0); break; }
        bool early = false;
        for (int i = 0; i < 6; i++)
        {
            if (i == 5) early = Achievements.Has(Achievements.Lost);
            _player.Teleport(Map.Center(a.X, a.Y, 0), -90);
            await Frames(4);
            _player.Teleport(Map.Center(b.X, b.Y, 0), 90);
            await Frames(4);
        }
        Game.Reserve = 60;
        await Frames(3);
        bool fifty = Achievements.Has(Achievements.Loaded) && !Achievements.Has(Achievements.Excessive);
        bool ok = none && card && !early && fifty && Achievements.Has(Achievements.TinCan) && Achievements.Has(Achievements.Pistol)
            && Achievements.Has(Achievements.Yeet) && Achievements.Has(Achievements.Lost) && !Achievements.Has(Achievements.LevelDown) && !Achievements.Has(Achievements.Plumber);
        GD.Print($"ACH TEST: {(ok ? "the can, the pistol, the throw, the hall on the sixth pass and fifty rounds; nothing else" : "FAILED")}  none={none} card={card} early={early} fifty={fifty} got={Achievements.Count} hall={a}");
        // the music: none in the hall, the tripod's on its gallery until it is dead, the title's on every page of the menu
        bool quiet = !Music.I.TitleWanted && !Music.I.BattleWanted;
        _player.Teleport(Map.Center(Cistern.StairTop.X, Cistern.StairTop.Y, Cistern.Top), 0);
        await Frames(4);
        bool fight = Music.I.BattleWanted;
        _world.TurretHp[World.BigTurret] = 0;
        await Frames(2);
        bool over = !Music.I.BattleWanted;
        _testing = false;
        ToMenu("");
        _testing = true;
        _menu.ShowAchievements();
        await Frames(20);
        GD.Print($"MUSIC TEST: {(quiet && fight && over && Music.I.TitleWanted ? "quiet in the hall, the tripod's while it lives, the title's on the achievements page" : "FAILED")}  quiet={quiet} fight={fight} over={over} title={Music.I.TitleWanted}");
        await Shot(dir, "list");
        GetTree().Quit();
    }

    /// <summary>Turns the player to look straight at a point.</summary>
    void AimAt(Vector3 target)
    {
        var d = target - _player.Cam.GlobalPosition;
        _player.Teleport(_player.GlobalPosition, Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)), Mathf.RadToDeg(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length())));
    }

    async Task RunDropTest(string dir)
    {
        // put a book down and pick it up again
        var book = _world.Pickups.Values.First(p => p.Spawn.Cell == Map.StartCell);
        book.Interact(_player);
        EndInspect();
        var def = Game.Order[0];
        Discard(def, false);
        await Frames(10);
        var lying = _world.Pickups.Values.FirstOrDefault(p => p.Spawn.Id >= 1000);
        bool dropped = Game.Order.Count == 0 && _world.Dropped.Count == 1 && lying != null;
        _player.Teleport(_player.GlobalPosition, 180, -55);
        await Frames(30);
        await Shot(dir, "a_dropped");
        lying?.Interact(_player);
        EndInspect();
        await Frames(5);
        bool back = Game.Order.Count == 1 && _world.Dropped.Count == 0;
        GD.Print($"DROP TEST: {(dropped && back ? "put a book down and picked it up again" : "FAILED")}  dropped={dropped} back={back}");

        // a pistol keeps what was in it
        Game.Take(Items.All["pistol"]);
        EndInspect();
        _player.Teleport(_player.GlobalPosition, 180, 0);
        _player.Gun.SetDrawn(true);
        await Frames(50);
        for (int i = 0; i < 2; i++) { _player.Gun.Fire(); await Frames(30); }
        Discard(Items.All["pistol"], false);
        await Frames(10);
        bool gone = !Game.HasPistol && !_player.Gun.Drawn;
        _world.Pickups.Values.FirstOrDefault(p => p.Spawn.Id >= 1000 && p.Spawn.Item == "pistol")?.Interact(_player);
        EndInspect();
        GD.Print($"DROP TEST: {(gone && Game.HasPistol && Game.Loaded == 5 ? "the pistol came back with the 5 rounds it had" : "FAILED")}  gone={gone} loaded={Game.Loaded}");

        // throw a can down the hall
        Game.Take(Items.All["can"]);
        EndInspect();
        Go(15.6f, 21.2f, -90, 4, 0, false);
        await Frames(30);
        var stood = _player.GlobalPosition;
        Discard(Items.All["can"], true);
        await Frames(14);
        await Shot(dir, "b_in_the_air");
        await Until(() => _world.Dropped.Count == 1, 12);
        var can = _world.Dropped.Values.FirstOrDefault();
        float far = can == null ? 0 : (Map.Center(can.Cell.X, can.Cell.Y, can.Cell.Z) + can.Pos).DistanceTo(stood);
        GD.Print($"THROW TEST: {(can != null && far > 3 ? "the can landed down the hall and can be picked up" : "FAILED")}  distance={far:0.0} m");
        await Frames(20);
        await Shot(dir, "c_landed");

        // the map, after walking about a little
        foreach (var (x, z) in new[] { (18f, 21f), (33f, 21f), (33f, 30f), (45f, 30f), (60f, 21f), (60f, 12f), (33f, 39f), (9f, 12f) })
        {
            Go(x, z, 0);
            await Frames(3);
        }
        Go(15.6f, 21.2f, -90);
        await Frames(10);
        OpenMap();
        await Frames(10);
        await Shot(dir, "d_map");
        int seen = _world.Seen[0].Count(b => b);
        _hud.ShowMap(1);
        await Frames(10);
        await Shot(dir, "e_map_lower");
        CloseMap();
        GD.Print($"MAP TEST: {(seen > 40 && seen < Map.W * Map.H / 2 ? "the map shows where the player has been and nowhere else" : "FAILED")}  cells seen={seen}");

        // all of it survives a save
        const int slot = 3;
        string keep = SaveGame.Exists(slot) ? FileAccess.GetFileAsString(SaveGame.Path(slot)) : null;
        var before = Snapshot();
        SaveGame.Write(slot, before);
        var after = SaveGame.Read(slot);
        bool same = after != null && after.Dropped.Count == before.Dropped.Count && after.Dropped[0].Item == "can"
            && after.Dropped[0].Pos.DistanceTo(before.Dropped[0].Pos) < 0.01f && after.Seen.SequenceEqual(before.Seen);
        if (keep != null) { using var f = FileAccess.Open(SaveGame.Path(slot), FileAccess.ModeFlags.Write); f.StoreString(keep); }
        else SaveGame.Delete(slot);
        GD.Print($"SAVE TEST: {(same ? "dropped things and the map are saved and read back" : "FAILED")}");
    }

    async Task RunLaserTest(string dir)
    {
        float gateX = Power.GateCell.X * Map.Cell + 1.42f, gateZ = Power.GateCell.Y * Map.Cell;
        // the glow from the south hall, then the gate itself
        Go(54f, 66f, -90, 0, 1, false);
        await Frames(40);
        await Shot(dir, "a_from_the_hall");
        Go(gateX - 2.6f, gateZ, -90, -4, 1, false);
        await Frames(40);
        await Shot(dir, "b_gate");
        Input.ActionPress("forward");
        await Frames(110);
        Input.ActionRelease("forward");
        bool blocked = _player.GlobalPosition.X < gateX && Game.Health < 100 && Map.LevelOf(_player.GlobalPosition.Y) == 1;
        GD.Print($"LASER TEST: {(blocked ? "the lasers stop the player and burn" : "FAILED")}  x={_player.GlobalPosition.X:0.00} gate={gateX:0.00} health={Game.Health:0}");
        Game.Health = 100;

        // the cables overhead, and the box they come from
        Go(63f, 36f, 90, 32, 1, true);
        await Frames(40);
        await Shot(dir, "c_cables");
        Go(Power.BoxCell.X * Map.Cell, Power.BoxCell.Y * Map.Cell + 0.3f, 0, 4, 1, true);
        await Frames(40);
        await Shot(dir, "d_box");
        bool aimed = _player.Target is BreakerBox;
        _player.Target?.Interact(_player);
        await Frames(10);
        await Shot(dir, "e_panel");
        GD.Print($"LASER TEST: {(aimed && Game.State == GameState.Panel ? "the breaker box opens when used" : "FAILED to open the box")}");

        // one of the two circuits: some beams go, the gate still holds
        ThrowBreaker(System.Array.IndexOf(Power.BoxOrder, Power.LaserA));
        if (Game.State == GameState.Panel) ClosePanel();
        Go(gateX - 2.6f, gateZ, -90, -4, 1, false);
        await Frames(40);
        await Shot(dir, "f_half_off");
        Input.ActionPress("forward");
        await Frames(80);
        Input.ActionRelease("forward");
        bool still = _player.GlobalPosition.X < gateX;
        Game.Health = 100;

        // both: the way down is open
        ThrowBreaker(System.Array.IndexOf(Power.BoxOrder, Power.LaserB));
        Go(gateX - 2.6f, gateZ, -90, -4, 1, false);
        await Frames(40);
        await Shot(dir, "g_off");
        Input.ActionPress("forward");
        await Until(() => _player.GlobalPosition.Y < Map.FloorY(2) + 0.3f && _player.GlobalPosition.X > gateX + 6.5f, 12);
        Input.ActionRelease("forward");
        await Frames(30);
        bool down = Map.LevelOf(_player.GlobalPosition.Y) == 2 && _player.IsOnFloor();
        GD.Print($"LASER TEST: {(still && down ? "one breaker is not enough; with both off the player walked down to level -11" : "FAILED")}  still={still} down={down} pos={_player.GlobalPosition}");
        await Shot(dir, "h_level_11");
        Go(84f, 54f, 0, 0, 2, true);
        await Frames(60);
        await Shot(dir, "i_level_11_hall");

        // the other breakers do other things
        ThrowBreaker(System.Array.IndexOf(Power.BoxOrder, Power.Lights));
        ThrowBreaker(System.Array.IndexOf(Power.BoxOrder, Power.Turrets));
        Go(45f, 36f, -90, 0, 1, false);
        await Frames(60);
        await Shot(dir, "j_lights_out");
        bool dark = Lamp.All.Count > 0;
        var before = Snapshot();
        GD.Print($"LASER TEST: breakers saved as {before.Breakers} (lights, turrets and both laser circuits off = {63 - 1 - 2 - 8 - 16})  {(before.Breakers == 36 && dark ? "ok" : "FAILED")}");
    }

    /// <summary>-15: the book about C#, the hall, the door with no pad, the computer, and the stair it opens.</summary>
    async Task RunTermTest(string dir)
    {
        string o = DoorScript.Original;
        const string Head = "class D { bool Locked() { ", Tail = " } }";
        // what the machine makes of a file: 'L' locked, 'O' open, 'X' it does not make sense
        var cases = new (string source, char want)[]
        {
            (o, 'L'),
            (o.Replace("itIsLoose = true", "itIsLoose = false"), 'L'),
            (o.Replace("howls = 18", "howls = 13"), 'O'),
            (o.Replace("word = \"please\"", "word = \"now\""), 'O'),
            (o.Replace("howls < 14", "howls > 14"), 'O'),
            (o.Replace("left = 17;", "left = 16;"), 'L'),
            (o.Replace("left = 17;", "left = 17"), 'X'),
            (o.Replace("itIsLoose = true", "itIsLoose = True"), 'X'),
            (o.Replace("howls < 14", "howls = 14"), 'X'),
            (o.Replace("int howls = 18", "bool howls = 18"), 'X'),
            (o.Replace("Tampered())", "tampered())"), 'X'),
            (o + "}", 'X'),
            (Head + "return false;" + Tail, 'O'),
            (Head + "while (true) { } return false;" + Tail, 'X'),
            (Head + "return Locked();" + Tail, 'X'),
            (Head + "return true && false || false;" + Tail, 'O'),
            (Head + "return !(1 + 2 * 3 == 7);" + Tail, 'O'),
            (Head + "return \"a\" + 1 == \"a1\";" + Tail, 'L'),
            (Head + "int n = 0; while (n < 5) { n++; } if (n == 5) { return false; } else { return true; }" + Tail, 'O'),
            (Head + "if (false) { return false; }" + Tail, 'X'),
            ("class D { int n = 3; bool Big(int k) { return k > n; } bool Locked() { return Big(2 + 2); } }", 'L'),
            ("class D { bool locked() { return false; } }", 'X'),
        };
        var wrong = new List<int>();
        for (int i = 0; i < cases.Length; i++)
        {
            var v = DoorScript.Ask(cases[i].source);
            if ((!v.Ran ? 'X' : v.Locked ? 'L' : 'O') != cases[i].want) wrong.Add(i);
        }
        var semi = DoorScript.Ask(o.Replace("left = 17;", "left = 17"));
        GD.Print($"TERM TEST: {(wrong.Count == 0 && semi.Line == 11 ? $"the machine reads all {cases.Length} files as it should" : "FAILED")}  wrong=[{string.Join(",", wrong)}] line={semi.Line}");

        // the book, on the first table of the white room
        var book = _world.Lying("book_csharp").FirstOrDefault();
        Go(12 * Map.Cell + 1.3f, 7 * Map.Cell, 90, -28, 7, false);
        await Frames(60);
        await Shot(dir, "a_table");
        int pages = 0;
        if (book != null && _world.Pickups.TryGetValue(book.Id, out var lying))
        {
            lying.Interact(_player);
            await Frames(20);
            await Shot(dir, "b_book");
            OpenBook();
            for (int i = 0; i < Items.Books["csharp"].Spreads.Length; i++)
            {
                await Frames(20);
                await Shot(dir, $"c_spread{i + 1}");
                pages++;
                TurnPage(1);
            }
            CloseBook();
            _justFound = true;
            EndInspect();
        }
        GD.Print($"TERM TEST: {(book != null && book.Cell == Odd.Tables[0] && pages == 4 ? "the book is on the table in the white room, and has four spreads" : "FAILED")}  book={(book == null ? "none" : book.Cell.ToString())} pages={pages}");

        // the hall, the door and the recess
        Go(7 * Map.Cell, 8 * Map.Cell, 90, -2, 7, false);
        await Frames(60);
        await Shot(dir, "d_hall");
        Go(1 * Map.Cell, 9 * Map.Cell, 180, -4, 7, false);
        await Frames(60);
        await Shot(dir, "e_corner");
        Go(2 * Map.Cell - 1.4f, 10 * Map.Cell, -90, -6, 7, false);
        await Frames(40);
        await Shot(dir, "f_door");
        bool door = _player.Target is CodeDoor;
        _player.Target?.Interact(_player);
        Go(1 * Map.Cell, 11 * Map.Cell - 0.55f, 180, -16, 7, false);
        await Frames(40);
        await Shot(dir, "g_computer");
        bool aimed = _player.Target is Terminal;
        _player.Target?.Interact(_player);
        await Frames(20);
        bool sat = Game.State == GameState.Computer;
        await Shot(dir, "h_screen");
        _hud.Computer.Run();
        await Frames(10);
        bool still = !_world.CodesOpen[Code.Script];
        await Shot(dir, "i_locked");
        _hud.Computer.Source = o.Replace("left = 17;", "left = 17");
        _hud.Computer.Run();
        await Frames(10);
        await Shot(dir, "j_refused");
        _hud.Computer.Source = o.Replace("itIsLoose = true", "itIsLoose = false");
        _hud.Computer.Run();
        await Frames(100);
        bool trap = !_world.CodesOpen[Code.Script] && Game.State == GameState.Computer;
        _hud.Computer.Source = cases[2].source;
        _hud.Computer.Run();
        await Frames(10);
        await Shot(dir, "k_answer");
        await Until(() => _world.CodesOpen[Code.Script], 4);
        bool left = Game.State == GameState.Playing && _world.Script == cases[2].source;
        GD.Print($"TERM TEST: {(door && aimed && sat && still && trap && _world.CodesOpen[Code.Script] && left ? "the door has no pad; the computer keeps it shut as found, and as trapped, and lets go when the file says so" : "FAILED")}  door={door} aimed={aimed} sat={sat} still={still} trap={trap} open={_world.CodesOpen[Code.Script]} left={left}");

        // through it, and down
        Go(2 * Map.Cell - 1.4f, 10 * Map.Cell, -90, -6, 7, false);
        await Frames(220);
        await Shot(dir, "l_open");
        Input.ActionPress("forward");
        await Until(() => _player.GlobalPosition.X > 5.3f * Map.Cell, 16);
        Input.ActionRelease("forward");
        await Frames(30);
        await Shot(dir, "m_below");
        var saved = Snapshot();
        bool below = Map.LevelOf(_player.GlobalPosition.Y) == 8 && _player.IsOnFloor();
        GD.Print($"TERM TEST: {(below && saved.Code4 && saved.Script == _world.Script ? "the stair goes down to -16, and the door and its file are saved" : "FAILED")}  level={Map.LevelOf(_player.GlobalPosition.Y)} pos={_player.GlobalPosition} saved={saved.Code4}");
    }

    /// <summary>
    /// The pictures on the big screen of -17: what a camera at the way in to each level would see. Run with
    /// --shots=(the repository)/art/feeds, then python art/make_textures.py bigscreen.
    /// </summary>
    async Task TakeFeeds(string dir)
    {
        float C = Map.Cell;
        Turret.Blind = true;
        _hud.Visible = false;
        _player.Gun.Visible = false;
        var views = new List<(int number, int level, float x, float z, float yaw, float pitch)> { (9, 0, 3 * C, 7 * C, -90, 2) };
        foreach (var (number, level) in new[] { (10, 1), (11, 2), (12, 3), (13, 5), (14, 6), (15, 7), (16, 8) })
        {
            var top = Map.StairTops.First(t => t.Z == level - 1);
            views.Add((number, level, (top.X + 2.6f) * C, top.Y * C, 90, 12));   // from the foot of the stair, looking back up it
        }
        views.Add((17, 9, 27 * C, 21.4f * C, 0, 2));
        views.Add((18, 10, 5 * C, 18.7f * C, 0, 2));
        foreach (var (number, level, x, z, yaw, pitch) in views)
        {
            Go(x, z, yaw, pitch, level, false);
            await Frames(220);
            await Shot(dir, $"feed_{number:00}");
        }
    }

    /// <summary>Level -17: the computer room, the box, the elevator, and a ride down to -18 and up to -9.</summary>
    /// <summary>-23: the door with the skull on it, what is behind it, and the way down that it holds shut.</summary>
    async Task RunTallTest(string dir)
    {
        const float C = Map.Cell;
        const int L = Tall.Level;
        Turret.Blind = true;
        string p0 = Tall.PowerOriginal, g0 = Tall.GridOriginal;
        var found = Tall.AskPower(p0);
        var greedy = Tall.AskPower(p0.Replace("button = 5", "button = 15"));
        var capped = Tall.AskPower(p0.Replace("button = 5", "button = 15").Replace("lamps = 25", "lamps = 15"));
        string fixedPower = p0.Replace("Most = 5", "Most = 15").Replace("button = 5", "button = 15").Replace("lamps = 25", "lamps = 15");
        var right = Tall.AskPower(fixedPower);
        var over = Tall.AskPower(p0.Replace("Most = 5", "Most = 30").Replace("button = 5", "button = 30").Replace("lamps = 25", "lamps = 0"));
        var gFound = Tall.AskGrid(g0);
        var gFar = Tall.AskGrid(g0.Replace("stopAt = 640", "stopAt = 900"));
        var gHead = Tall.AskGrid(g0.Replace("stopAt = 640", "stopAt = 350"));
        bool files = found.Ran && found.Feeds[Tall.Button] == 5 && greedy.Ran && greedy.Feeds[Tall.Button] == 5 && !capped.Ran && right.Ran && right.Feeds[Tall.Button] == 15 && !over.Ran
            && gFound.Ran && gFound.Stop == Tall.Parked && !gFar.Ran && gHead.Ran && gHead.Stop == 350;
        GD.Print($"TALL TEST: {(files ? "the box gives the button 5 as found, will not lose current, keeps the button to 5 until the guard is changed, and then gives it 15; the grid file stops where it says and not off its rails" : "FAILED")}  found={found.Ran} greedy={greedy.Ran} capped={capped.Ran} right={right.Ran} over={over.Ran} far={gFar.Ran} head={gHead.Ran}");

        // ---- what is there
        void Up(float x, float z, float yaw, float pitch)
        {
            Go(x, z, yaw, pitch, L, false);
            _player.Teleport(new Vector3(x, Map.FloorY(L) + Tall.Rise, z), yaw, pitch);
        }
        Go(12 * C, 5 * C, 0, 0, L, true);
        await Until(() => false, 1.5);
        await Shot(dir, "01_hall_door");
        Go(8 * C - 0.6f, 1 * C, -90, 12, L, true);
        await Until(() => false, 0.8);
        await Shot(dir, "02_control_stair");
        Up(10 * C - 0.7f, 1 * C, -90, 2);
        await Until(() => false, 1.5);
        await Shot(dir, "03_window");
        Up(10 * C - 0.2f, 1 * C - 0.6f, -75, 14);
        await Until(() => false, 0.5);
        await Shot(dir, "04_window_up");
        Up(10 * C + 0.35f, 0 * C + 0.2f, 0, -18);
        await Frames(20);
        bool deskA = _player.Target is TallDesk { Which: 0 };
        await Shot(dir, "05_desk_power");
        Up(10 * C + 0.35f, 2 * C - 0.2f, 180, -18);
        await Frames(20);
        bool deskB = _player.Target is TallDesk { Which: 1 };
        await Shot(dir, "06_desk_grid");
        Up(10 * C + 0.45f, 1 * C + 1.5f, -90, -6);
        await Frames(20);
        bool button = _player.Target is GridButton;
        await Shot(dir, "07_button");
        OpenTall(0);
        await Frames(10);
        await Shot(dir, "08_power_file");
        _hud.Computer.Source = p0.Replace("button = 5", "button = 15").Replace("lamps = 25", "lamps = 15");
        _hud.Computer.Run();
        await Frames(10);
        bool refused = !_world.ButtonLive;
        await Shot(dir, "09_power_refused");
        CloseComputer();
        OpenTall(1);
        await Frames(10);
        await Shot(dir, "10_grid_file");
        CloseComputer();
        int ceiling = World.TurretCells.Count(t => t.Z == L) - Tall.Tripods.Length, walkers = Walker.Posts.Count(p => p.level == L), mags = _world.Lying("riflemag").Count(sp => sp.Cell.Z == L);
        var (w25, _) = LevelStart(L + 1);
        bool there = deskA && deskB && button && refused && ceiling == 11 && walkers == 10 && mags >= 30 && Map.CellOf(w25) == new Vector2I(24, 1);
        GD.Print($"TALL TEST: {(there ? "the control room has its two machines and its button, and the level has its guns, its walkers and its ammunition" : "FAILED")}  deskA={deskA} deskB={deskB} button={button} refused={refused} ceiling={ceiling} walkers={walkers} mags={mags} wake25={Map.CellOf(w25)}");

        // ---- the window
        Turret.Blind = false;
        Up(10 * C + 0.5f, 1 * C, -90, 2);
        Game.Health = 100;
        await Until(() => false, 4);
        var guns = Tall.Tripods.Select(c => _world.Turrets.TryGetValue(System.Array.IndexOf(World.TurretCells, c), out var t) ? t : null).ToArray();
        bool built = guns.All(g => g != null);
        var chest = _player.GlobalPosition + Vector3.Up * 1.15f;
        var inHall = new Vector3(12 * C, Map.FloorY(L) + 1.15f, 2 * C);
        bool blind = built && guns.All(g => !g.Sees(chest) && g.ShotsFired == 0) && Game.Health >= 100;
        bool seesHall = built && guns.All(g => g.Sees(inHall));
        GD.Print($"TALL TEST: {(blind && seesHall ? "three tripods stand in the hall, any of them would see somebody who walked in, and none of them sees or shoots through the window" : "FAILED")}  built={built} blind={blind} seesHall={seesHall} health={Game.Health:0}");

        // ---- the button and the grid
        PressGrid();
        bool dead = !_world.GridDown;
        SetPower(fixedPower);
        PressGrid();
        bool nowhere = _world.ButtonLive && !_world.GridDown;
        SetGrid(g0.Replace("stopAt = 640", "stopAt = 200"));
        PressGrid();
        bool went = _world.GridDown;
        await Until(() => !_world.GridMoving, 12);
        await Until(() => false, 3);
        bool low = Mathf.Abs(_world.GridH - 200) < 0.5f && _world.Heat <= 0 && _world.TripodsLeft == 3;
        await Shot(dir, "11_too_low");
        SetGrid(g0.Replace("stopAt = 640", "stopAt = 350"));
        await Until(() => !_world.GridMoving, 12);
        bool at = Mathf.Abs(_world.GridH - 350) < 0.5f;
        await Until(() => _world.Heat > Tall.FlameAfter + 1.5f, 10);
        bool burning = _world.Heat > Tall.FlameAfter && _world.TripodsLeft == 3;
        await Shot(dir, "12_burning");
        await Until(() => _world.TripodsLeft == 0, 12);
        bool blown = _world.TripodsLeft == 0 && guns.All(g => g.Hp <= 0);
        await Until(() => false, 0.6);
        await Shot(dir, "13_blown");
        var s = Snapshot();
        bool kept = s.GridDown && s.PowerCode == fixedPower && s.GridCode != null && Mathf.Abs(s.GridH - 350) < 0.5f;
        GD.Print($"TALL TEST: {(dead && nowhere && went && low && at && burning && blown && kept ? "the button does nothing until it is given 15, the grid stops where it is told, burns nothing below the heads, and across them the three burn and then burst" : "FAILED")}  dead={dead} nowhere={nowhere} went={went} low={low} at={at} burning={burning} blown={blown} kept={kept} h={_world.GridH:0}");

        // ---- and then the hall can be walked
        Game.Health = 100;
        Go(12 * C, 2 * C, -90, 8, L, true);
        await Until(() => false, 2.5);
        bool safe = Game.Health >= 100;
        await Shot(dir, "14_hall_after");
        Go(19 * C, 1 * C, 90, 10, L, true);
        await Until(() => false, 1.0);
        await Shot(dir, "15_hall_back");
        SetGrid(g0.Replace("stopAt = 640", "stopAt = 100"));
        await Until(() => Game.Health < 100, 8);
        bool burnt = Game.Health < 100;
        GD.Print($"TALL TEST: {(safe && burnt ? "with the three of them out the hall can be crossed under the grid, and the grid still burns whoever it is brought down on" : "FAILED")}  safe={safe} burnt={burnt}");
        Turret.Blind = false;
    }

    async Task RunRobotTest(string dir)
    {
        const float C = Map.Cell;
        const int L = Under.Third;
        bool Opens(string code) { var v = Staff.Ask(code); return v.Ran && v.Open; }
        string found = Staff.Original(Staff.Skull);
        string one = found.Replace("MustBeEmployee=true;", "MustBeEmployee=false;"), other = found.Replace("AssistantInside=true;", "AssistantInside=false;");
        string both = one.Replace("AssistantInside=true;", "AssistantInside=false;");
        bool file = Staff.Ask(found).Ran && !Opens(found) && !Opens(one) && !Opens(other) && Opens(both);
        GD.Print($"ROBOT TEST: {(file ? "the fourth door's file wants two things changed, and opens on neither one alone" : "FAILED")}  found={Opens(found)} one={Opens(one)} other={Opens(other)} both={Opens(both)}");

        var bot = Robot.I;
        Turret.Blind = true;
        Go(16 * C, 17 * C, 90, 0, L, true);
        await Until(() => false, 1.5);
        bool asleep = bot.State == Robot.Mode.Asleep && !_world.DoorOpen(Staff.Doors[Staff.Skull]) && !_world.GateOpen(Gates.Exit);
        await Shot(dir, "01_skull_door");
        Go(16 * C + 0.5f, 16 * C + 0.4f, 90, -12, L, true);
        await Frames(4);
        bool ledge = _player.Target is Ledge;
        await Shot(dir, "02_ledge");
        Game.Take(Items.All["laptop"]);
        PlaceLaptop(Staff.Skull);
        await Frames(3);
        if (Game.State == GameState.Inspecting) { _justFound = true; EndInspect(); }
        bool linked = _world.LaptopAt == Staff.Skull && _world.Linked == Staff.Skull;
        Go(16 * C, 17 * C, 90, 0, L, true);
        SetStaff(Staff.Skull, true, both);
        await Until(() => false, 2.0);
        bool open = _world.DoorOpen(Staff.Doors[Staff.Skull]) && _world.Wave < 0;
        await Shot(dir, "03_door_open");
        Turret.Blind = false;
        await Until(() => bot.State != Robot.Mode.Asleep, 4);
        bool woke = bot.State == Robot.Mode.Waking;
        await Until(() => false, 1.0);
        await Shot(dir, "04_it_wakes");
        GD.Print($"ROBOT TEST: {(asleep && ledge && linked && open && woke ? "it stands switched off until the door is opened on it, and then it wakes" : "FAILED")}  asleep={asleep} ledge={ledge} linked={linked} open={open} woke={woke}");

        // what it looks like, close to, with nobody being shot at
        Turret.Blind = true;
        await Until(() => bot.State == Robot.Mode.Watch || bot.State == Robot.Mode.Aim, 6);
        Go(12 * C, 17 * C, 90, 4, L, true);
        bot.Place(new Vector3(11 * C, Map.FloorY(L), 17 * C), -Mathf.Pi / 2);
        bot.Held = true;
        Go(11 * C + 2.3f, 17 * C, 90, 6, L, true);
        await Until(() => false, 1.2);
        await Shot(dir, "05_close");
        Go(11 * C + 0.5f, 17 * C + 2.0f, 15, 4, L, true);
        await Until(() => false, 0.4);
        await Shot(dir, "06_side");
        bot.Held = false;

        // and with somebody being shot at
        Turret.Blind = false;
        Go(13 * C, 17 * C, 90, 0, L, true);
        var from = bot.GlobalPosition;
        float ran = 0, least = 100;
        int modes = 0;
        ulong end = Time.GetTicksMsec() + 9000;
        bool pictured = false;
        while (Time.GetTicksMsec() < end)
        {
            await Frames(1);
            ran = Mathf.Max(ran, bot.GlobalPosition.DistanceTo(from));
            modes |= 1 << (int)bot.State;
            least = Mathf.Min(least, Game.Health);
            if (Game.Health < 60) Game.Health = 100;
            var c = Map.CellOf(bot.GlobalPosition);
            if (c.X < Robot.X0 || c.X > Robot.X1 || c.Y < Robot.Y0 || c.Y > Robot.Y1) modes |= 1 << 20;
            if (!pictured && bot.State == Robot.Mode.Fire && bot.ShotsFired > 3)
            {
                pictured = true;
                var d = bot.GlobalPosition - _player.GlobalPosition;
                _player.Teleport(_player.GlobalPosition, Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)), 2);
                await Shot(dir, "07_firing");
            }
        }
        bool fights = bot.ShotsFired >= 6 && ran > 4 && (modes & (1 << (int)Robot.Mode.Run)) != 0 && (modes & (1 << 20)) == 0 && least < 100;
        GD.Print($"ROBOT TEST: {(fights ? "it runs, stops, shoots and runs again, and does not leave its room" : "FAILED")}  shots={bot.ShotsFired} ran={ran:0.0} modes={modes} least={least:0}");

        // thirty will do it; the head counts double
        Turret.Blind = true;
        bot.Damage(1, true);
        int afterOne = bot.Hp;
        bot.Damage(14, true);
        bool hurt = bot.Alive && bot.Hp == Robot.FullHp - 15 && !_world.GateOpen(Gates.Exit);
        bot.Damage(Robot.FullHp, true);
        bool dead = !bot.Alive && bot.State == Robot.Mode.Dead && _world.RobotDead && _world.GateOpen(Gates.Exit) && _world.DoorOpen(Robot.ExitDoor);
        var lie = bot.GlobalPosition;
        Go(lie.X + 2.6f, lie.Z + 1.8f, 55, -22, L, true);
        await Until(() => false, 2.4);
        await Shot(dir, "08_down");
        Go(6 * C, 19 * C, 180, 0, L, true);
        await Until(() => false, 1.5);
        await Shot(dir, "09_way_out");
        var saved = Snapshot();
        var (w24, _) = LevelStart(L + 1);
        int walkers = Walker.Posts.Count(p => p.level == L), mags = _world.Lying("riflemag").Count(s => s.Cell.Z == L);
        bool rest = saved.Turrets.TryGetValue(Robot.Id, out int kept) && kept == 0 && walkers == 8 && mags >= 20 && Map.CellOf(w24) == new Vector2I(8, 24);
        GD.Print($"ROBOT TEST: {(afterOne == Robot.FullHp - 1 && hurt && dead && rest ? "thirty rounds put it down, the lock lets go, and the save knows" : "FAILED")}  afterOne={afterOne} hurt={hurt} dead={dead} kept={kept} walkers={walkers} mags={mags} wake24={Map.CellOf(w24)}");
    }

    /// <summary>The twelve on -22, and nothing else: how long they take to get to a shut door, and where each one is.</summary>
    async Task RunWaveTest()
    {
        Turret.Blind = true;
        Go(29 * Map.Cell, 12 * Map.Cell, 0, 0, Under.Second, true);
        _world.Wave = Staff.Stay + 0.2f;
        await Until(() => Walker.All.Count(w => w.Hunter) == 12, 3);
        ulong t0 = Time.GetTicksMsec();
        for (int k = 0; k < 7; k++)
        {
            await Until(() => false, 10);
            var at = string.Join(" ", Walker.All.Where(w => w.Hunter).Select(w => $"{Map.CellOf(w.GlobalPosition).X},{Map.CellOf(w.GlobalPosition).Y}:{w.State.ToString()[0]}"));
            GD.Print($"WAVE TEST: t={(Time.GetTicksMsec() - t0) / 1000f:0}s fps={Engine.GetFramesPerSecond():0}  {at}");
        }
        int outside = Walker.All.Where(w => w.Hunter).Count(w => Map.CellOf(w.GlobalPosition).X >= 23 && Map.CellOf(w.GlobalPosition).Y < 10);
        GD.Print($"WAVE TEST: {(outside == 12 ? "all twelve are stood outside the shut door" : "FAILED")}  outside={outside}");
        // the door told not to check, and pushed shut by hand: it is not locked, and it opens for them
        _world.SetStaff(0, true, Staff.Original(0).Replace("MustBeEmployee=true;", "MustBeEmployee=false;"));
        bool swung = _world.DoorOpen(Staff.Doors[0]);
        PushStaff(0, true);
        bool pushed = !_world.DoorOpen(Staff.Doors[0]);
        await Until(() => _world.DoorOpen(Staff.Doors[0]), 5);
        bool reopened = _world.DoorOpen(Staff.Doors[0]);
        await Until(() => Walker.All.Any(w => w.Hunter && Map.CellOf(w.GlobalPosition).Y > 10), 20);
        int inside = Walker.All.Count(w => w.Hunter && Map.CellOf(w.GlobalPosition).Y > 10);
        // the horns stop: every one of them goes back, and they are not sent for again
        Go(4 * Map.Cell, 4 * Map.Cell, 0, 0, Under.Second, true);
        _world.Wave = 0.1f;
        await Until(() => _world.Wave < 0, 2);
        bool called = Walker.All.Where(w => w.Hunter).All(w => w.Leaving) && Walker.All.Count(w => w.Hunter) == 12;
        await Until(() => false, 12);
        int nearer = Walker.All.Count(w => w.Hunter && Map.CellOf(w.GlobalPosition).X < 23);
        await Until(() => !Walker.All.Any(w => w.Hunter), 110);
        int left = Walker.All.Count(w => w.Hunter);
        _world.SetStaff(0, false, Staff.Original(0));
        _world.SetStaff(0, true, Staff.Original(0).Replace("MustBeEmployee=true;", "MustBeEmployee=false;"));
        await Until(() => false, 1);
        bool never = _world.Wave < -1.5f && !Walker.All.Any(w => w.Hunter);
        _world.ResetStaff();
        never &= _world.Wave < -1.5f;
        GD.Print($"WAVE TEST: {(called && left == 0 && never ? "when the horns stop all twelve turn back, are gone when they get there, and do not come again" : "FAILED")}  called={called} nearer={nearer} left={left} never={never}");
        GD.Print($"WAVE TEST: {(swung && pushed && reopened && inside > 0 ? "a door that is not checking can be pushed shut, and opens again for the walkers, who come through" : "FAILED")}  swung={swung} pushed={pushed} reopened={reopened} inside={inside}");
    }

    /// <summary>Levels -21 to -23: CRUC and what it feeds, the laptop and its three doors, and the twelve that come if the first is left open.</summary>
    async Task RunUnderTest(string dir)
    {
        Turret.Blind = true;
        const float C = Map.Cell;
        // ---- the files
        string o = Cruc.Original;
        var found = Cruc.Ask(o);
        var starved = Cruc.Ask(o.Replace("stairDoor = 20", "stairDoor = 0"));
        var guarded = Cruc.Ask(o.Replace("stairDoor = 20", "stairDoor = 0").Replace("lasers = 20", "lasers = 30").Replace("storeA = 10", "storeA = 15").Replace("storeB = 10", "storeB = 15"));
        var over = Cruc.Ask(o.Replace("Least = 10", "Least = 0").Replace("stairDoor = 20", "stairDoor = 0").Replace("lasers = 20", "lasers = 40"));
        string solved = o.Replace("Least = 10", "Least = 0").Replace("stairDoor = 20", "stairDoor = 0").Replace("lasers = 20", "lasers = 30").Replace("storeA = 10", "storeA = 15").Replace("storeB = 10", "storeB = 15");
        var right = Cruc.Ask(solved);
        var d0 = Staff.Ask(Staff.Original(0));
        var d1 = Staff.Ask(Staff.Original(0).Replace("MustBeEmployee=true;", "MustBeEmployee=false;"));
        bool files = found.Ran && found.Feeds[0] == 20 && !starved.Ran && !guarded.Ran && !over.Ran && right.Ran && right.Feeds[0] == 0 && d0.Ran && !d0.Open && d1.Ran && d1.Open;
        GD.Print($"UNDER TEST: {(files ? "CRUC holds the stair door as found, will not lose current, guards the door, and lets it go when the current is sent elsewhere; the door file opens on false" : "FAILED")}  found={found.Ran} starved={starved.Ran} guarded={guarded.Ran}:{guarded.Message} over={over.Ran} right={right.Ran} d0={d0.Ran}/{d0.Open} d1={d1.Ran}/{d1.Open}");

        // ---- -21
        Go(29 * C, 22 * C, 0, 0, Under.First, true);
        await Frames(80);
        await Shot(dir, "u_21_start");
        Go(24 * C - 0.6f, 5 * C + 0.3f, 0, -18, Under.First, false);
        await Frames(60);
        bool desk = _player.Target is CrucDesk;
        await Shot(dir, "u_cruc_desk");
        Go(24 * C + 0.9f, 6 * C + 0.6f, 0, 2, Under.First, false);
        await Frames(20);
        await Shot(dir, "u_cruc_box");
        OpenCruc();
        await Frames(10);
        await Shot(dir, "u_cruc_file");
        _hud.Computer.Source = o.Replace("stairDoor = 20", "stairDoor = 0");
        _hud.Computer.Run();
        await Frames(10);
        bool refused = !_world.GateOpen(0);
        await Shot(dir, "u_cruc_refused");
        _hud.Computer.Source = solved;
        _hud.Computer.Run();
        await Frames(10);
        bool letGo = _world.GateOpen(0) && !_world.GateOpen(1) && _world.Feeds[Cruc.Beams] == 30;
        await Shot(dir, "u_cruc_solved");
        CloseComputer();
        Go(24 * C, 12 * C, 180, 0, Under.First, true);
        await Frames(60);
        await Shot(dir, "u_beams");
        Go(7 * C, 17 * C, -90, 0, Under.First, true);
        await Frames(90);
        await Shot(dir, "u_stair_door_open");
        _world.SetCruc(o);
        await Frames(120);
        bool shut = !_world.DoorOpen(Cruc.StairDoor);
        bool tried = _player.Target is PowerDoor;
        await Shot(dir, "u_stair_door_shut");
        Go(15 * C, 6 * C, -90, 0, Under.First, true);
        await Frames(60);
        await Shot(dir, "u_21_tripod");
        GD.Print($"UNDER TEST: {(desk && refused && letGo && shut ? "the machine in the control room can be sat at; the box refuses a file that loses current and lets the stair door go on one that moves it" : "FAILED")}  desk={desk} refused={refused} letGo={letGo} shut={shut} tried={tried} feeds={string.Join(",", _world.Feeds)}");

        // ---- -22: the ledge and the laptop
        Go(13 * C, 17 * C, -90, 0, Under.Second, true);
        await Frames(80);
        await Shot(dir, "u_22_start");
        Go(29 * C - 0.4f, 9 * C + 0.35f, -90, -22, Under.Second, true);
        await Frames(60);
        bool ledge = _player.Target is Ledge;
        await Shot(dir, "u_ledge");
        Go(29 * C, 8 * C, 180, 0, Under.Second, true);
        await Frames(30);
        await Shot(dir, "u_door1");
        Go(29 * C - 0.4f, 9 * C + 0.35f, -90, -22, Under.Second, true);
        await Frames(30);
        _player.Target?.Interact(_player);
        await Frames(10);
        bool editing = Game.State == GameState.Computer && _hud.Computer.Mode == TerminalView.StaffFile;
        await Shot(dir, "u_laptop_file");
        _hud.Computer.Source = Staff.Original(0).Replace("MustBeEmployee=true;", "MustBeEmployee=false;");
        _hud.Computer.Run();
        await Frames(10);
        bool opened = _world.DoorOpen(Staff.Doors[0]) && _world.Wave > 55;
        await Shot(dir, "u_laptop_open");
        TakeLaptop();
        bool carried = Game.Counts.ContainsKey("laptop") && _world.LaptopAt == -1;
        if (Game.State == GameState.Inspecting) EndInspect();
        Go(29 * C, 8 * C, 180, 0, Under.Second, true);
        await Frames(140);
        await Shot(dir, "u_door1_open");
        // through, and shut it from the other side, by radio
        Go(29 * C, 12 * C, 180, 0, Under.Second, true);
        BeginInspect(Items.All["laptop"], false);
        await Frames(20);
        await Shot(dir, "u_laptop_held");
        OpenLaptop();
        _hud.Computer.Source = Staff.Original(0);
        _hud.Computer.Run();
        await Frames(10);
        bool closed = !_world.DoorOpen(Staff.Doors[0]) && _world.Wave > 0;
        CloseComputer();
        // the second ledge
        Go(29 * C - 0.4f, 13 * C + 0.35f, -90, -22, Under.Second, true);
        await Frames(40);
        _player.Target?.Interact(_player);
        bool placed = _world.LaptopAt == 1 && _world.Linked == 1 && !Game.Counts.ContainsKey("laptop");
        await Frames(20);
        await Shot(dir, "u_ledge2");
        GD.Print($"UNDER TEST: {(ledge && editing && opened && carried && closed && placed ? "the laptop is on the first ledge; false opens the door and starts the minute; it can be carried, shuts the door from the far side, and goes on the next ledge" : "FAILED")}  ledge={ledge} editing={editing} opened={opened} carried={carried} closed={closed} placed={placed} wave={_world.Wave:0.0}");

        // ---- the twelve: with the door shut they stand outside it
        Go(29 * C, 12 * C, 0, 0, Under.Second, true);
        _world.Wave = Staff.Stay + 0.2f;
        await Until(() => Walker.All.Count(w => w.Hunter) == 12, 3);
        int came = Walker.All.Count(w => w.Hunter);
        Go(16 * C, 17 * C, -90, -6, Under.Second, true);
        await Frames(30);
        await Shot(dir, "u_wave_arrives");
        Go(29 * C, 12 * C, 0, 0, Under.Second, true);
        await Until(() => Walker.All.Where(w => w.Hunter).Count(w => Map.CellOf(w.GlobalPosition).X >= 22 && Map.CellOf(w.GlobalPosition).Y < 10) >= 10, 40);
        int outside = Walker.All.Where(w => w.Hunter).Count(w => Map.CellOf(w.GlobalPosition).X >= 22 && Map.CellOf(w.GlobalPosition).Y < 10);
        int inside = Walker.All.Where(w => w.Hunter).Count(w => Map.CellOf(w.GlobalPosition).Y > 10 && Map.CellOf(w.GlobalPosition).X == 29);
        Go(24 * C, 4 * C, -90, -6, Under.Second, true);
        await Frames(30);
        await Shot(dir, "u_wave_outside");
        // and with it open they come in, and that is that
        Go(29 * C, 13 * C - 0.5f, 0, 0, Under.Second, true);
        Game.Health = 100;
        int deaths = Game.Deaths;
        Turret.Blind = false;
        _world.SetStaff(0, true, Staff.Original(0).Replace("MustBeEmployee=true;", "MustBeEmployee=false;"));
        await Frames(150);
        await Shot(dir, "u_wave_in");
        await Until(() => Game.Deaths > deaths, 25);
        bool killed = Game.Deaths > deaths;
        Turret.Blind = true;
        await Frames(20);
        bool reset = _world.Wave < 0 && _world.Emp == 0 && Walker.All.Count(w => w.Hunter) == 0;
        GD.Print($"UNDER TEST: {(came == 12 && outside >= 10 && inside == 0 && killed && reset ? "twelve come after the minute; a shut door keeps them out, an open one does not, and afterwards the doors are as they were" : "FAILED")}  came={came} outside={outside} inside={inside} killed={killed} reset={reset} wave={_world.Wave} emp={_world.Emp} woke={Map.CellOf(_player.GlobalPosition)}");

        // ---- three from the rifle
        var w0 = Walker.All[8];
        w0.Damage(Walker.RifleDamage, true);
        w0.Damage(Walker.RifleDamage, true);
        bool two = w0.Alive;
        w0.Damage(Walker.RifleDamage, true);
        bool three = !w0.Alive;
        Go(26 * C, 22 * C, -90, 0, Under.Second, true);
        await Frames(60);
        await Shot(dir, "u_22_stairs");
        Go(28 * C, 22 * C, 0, 0, Under.Third, true);
        await Frames(80);
        await Shot(dir, "u_23_start");
        Go(19 * C, 6 * C, -90, 0, Under.Third, true);
        await Frames(60);
        await Shot(dir, "u_23_tripod");
        var saved = Snapshot();
        var (w21, _) = LevelStart(Under.First);
        var (w22, _) = LevelStart(Under.Second);
        var (w23, _) = LevelStart(Under.Third);
        bool wakes = Map.CellOf(w21) == new Vector2I(29, 22) && Map.CellOf(w22) == new Vector2I(13, 17) && Map.CellOf(w23) == new Vector2I(28, 22);
        int walkers = Walker.All.Count, turrets = World.TurretCells.Count(c => c.Z >= Under.First);
        GD.Print($"UNDER TEST: {(two && three && wakes && saved.LaptopAt == 1 ? "a walker takes three from the rifle; each level has somewhere to wake; the save knows where the laptop is" : "FAILED")}  two={two} three={three} wakes={wakes} laptop={saved.LaptopAt} walkers={walkers} turretsBelow={turrets}");
    }

    /// <summary>Levels -18 to -20: the workstations and the file the beams go by, the beams themselves, the turrets that walk, and the second cistern.</summary>
    async Task RunBelowTest(string dir)
    {
        Turret.Blind = true;
        const float C = Map.Cell;
        // ---- the file
        string o = LaserScript.Original;
        var asFound = LaserScript.Ask(o);
        var speedOnly = LaserScript.Ask(o.Replace("speed = 110", "speed = 60"));
        var both = LaserScript.Ask(o.Replace("speed = 110", "speed = 60").Replace("slowest = 100", "slowest = 20"));
        var nought = LaserScript.Ask(o.Replace("speed = 110", "speed = 0").Replace("slowest = 100", "slowest = 0"));
        var broken = LaserScript.Ask(o.Replace("speed = 110;", "speed = 110"));
        var fast = LaserScript.Ask(o.Replace("speed = 110", "speed = 900"));
        bool file = asFound.Ran && asFound.Speed == 110 && speedOnly.Ran && speedOnly.Speed == 100 && both.Ran && both.Speed == 60 && !nought.Ran && !broken.Ran && broken.Line > 0 && fast.Speed == 400;
        GD.Print($"BELOW TEST: {(file ? "lasers.cs answers 110 as found, holds a slower speed to its floor, and gives way when the floor is moved too" : "FAILED")}  found={asFound.Speed} speedOnly={speedOnly.Speed} both={both.Speed} nought={nought.Ran} broken={broken.Ran}@{broken.Line} fast={fast.Speed}");
        // StopAtEnd: true, and a barrier that is sent stands at the far end; false again, and it comes home
        var stopFile = LaserScript.Ask(o.Replace("StopAtEnd=false", "StopAtEnd=true"));
        _world.SetLaserCode(o.Replace("StopAtEnd=false", "StopAtEnd=true"));
        _world.StartSweep(0, false);
        _world.Sweeps[0] = Sweep.Length(0) - 1f;
        await Until(() => false, 3);
        bool stood = _world.Stopped(0) && Mathf.Abs(Sweep.X(0, _world.Sweeps[0]) - Sweep.FarX(0)) < 0.01f;
        _world.SetLaserCode(o);
        await Until(() => false, 1.5);
        bool cameBack = !_world.Stopped(0) && _world.Sweeps[0] > Sweep.Length(0) + 0.5f;
        _world.Sweeps[0] = -1;
        GD.Print($"BELOW TEST: {(!asFound.Stops && stopFile.Ran && stopFile.Stops && stood && cameBack ? "StopAtEnd=true stops a sent barrier at the far end of its hall, and false brings it home" : "FAILED")}  found={asFound.Stops} file={stopFile.Stops} stood={stood} cameBack={cameBack}");

        // ---- the desks
        Go(12 * C, 17 * C + 0.35f, 0, -18, Seventeen.Level, false);
        await Frames(50);
        bool desk = _player.Target is Station st && st.Number == Stations.Control;
        await Shot(dir, "b_desk02");
        Go(13.5f * C, 19.6f * C, 0, -4, Seventeen.Level, false);
        await Frames(20);
        await Shot(dir, "b_room");
        OpenStation(Stations.Control);
        await Frames(10);
        await Shot(dir, "b_control_home");
        bool sent = _hud.Station.Key(Key.Key1) && _world.Sweeps[0] >= 0;
        bool again = !SendBeams(0, true);
        _world.Sweeps[0] = 30;
        await Frames(10);
        await Shot(dir, "b_control_out");
        CloseStation();
        OpenStation(Stations.Backend);
        await Frames(10);
        bool asks = Game.State == GameState.Station && _hud.Station.SigningIn;
        await Shot(dir, "b_backend_signin");
        SignIn(Stations.Backend);
        await Frames(10);
        bool editor = Game.State == GameState.Computer && _hud.Computer.Lasers && _hud.Computer.Source == o;
        await Shot(dir, "b_backend_file");
        _hud.Computer.Source = o.Replace("speed = 110", "speed = 80");
        _hud.Computer.Run();
        await Frames(10);
        bool held = _world.LaserSpeed == 100;
        await Shot(dir, "b_backend_held");
        _hud.Computer.Source = o.Replace("speed = 110", "speed = 80").Replace("slowest = 100", "slowest = 50");
        _hud.Computer.Run();
        await Frames(10);
        bool slowed = _world.LaserSpeed == 80;
        await Shot(dir, "b_backend_slowed");
        CloseComputer();
        OpenStation(Stations.Turrets);
        SignIn(Stations.Turrets);
        await Frames(10);
        await Shot(dir, "b_status");
        CloseStation();
        OpenStation(7);
        await Frames(5);
        bool nobody = _hud.Station.SigningIn && Stations.Password(7) == null;
        CloseStation();
        GD.Print($"BELOW TEST: {(desk && sent && again && asks && editor && held && slowed && nobody ? "desk 02 sends the beams once; desk 12 wants its word, then opens the file, and the file sets the speed" : "FAILED")}  desk={desk} sent={sent} again={again} asks={asks} editor={editor} held={held} slowed={slowed} nobody={nobody}");

        // ---- the beams on -18
        _world.Sweeps[0] = -1;
        _world.SetLaserCode(o);
        Go(19 * C, 6 * C, -90, 0, 10, true);
        await Frames(70);
        await Shot(dir, "b_hall18_home");
        _world.Sweeps[0] = 2 * Sweep.Length(0) - 16;
        await Frames(30);
        await Shot(dir, "b_hall18_coming");
        Go(15 * C, 8 * C, 0, 0, 10, true);
        await Frames(40);
        await Shot(dir, "b_hall18_junction");
        // stand in the way of it
        _world.Sweeps[0] = 10;
        Go(Sweep.X(0, 10) - 0.9f, 6 * C, -90, 0, 10, true);
        Game.Health = 100;
        await Until(() => Game.Health < 100, 4);
        bool burnt = Game.Health < 100;
        Game.Health = 100;
        Go(15 * C, 9 * C, 0, 0, 10, true);
        _world.Sweeps[0] = 2 * Sweep.Length(0) - 0.5f;
        await Until(() => _world.Sweeps[0] < 0, 5);
        bool home = _world.Sweeps[0] < 0;
        Go(25 * C + 0.3f, 6 * C + 0.2f, 20, -8, 10, true);
        await Frames(40);
        bool button = _player.Target is SweepButton;
        await Shot(dir, "b_release");
        _player.Target?.Interact(_player);
        bool released = _world.Sweeps[0] >= 0;
        _world.Sweeps[0] = -1;
        GD.Print($"BELOW TEST: {(burnt && home && button && released ? "the beams burn whoever is in their way, come home by themselves, and can be sent from behind the door" : "FAILED")}  burnt={burnt} home={home} button={button} released={released}  hall={Sweep.Length(0):0.0}m and {Sweep.Length(1):0.0}m at {_world.LaserSpeed} cm/s");
        Go(8 * C, 12 * C, -90, 0, 10, true);
        await Frames(40);
        await Shot(dir, "b_hall18_turrets");

        // ---- -19: the ones that walk
        var w = Walker.All[0];
        w.Place(new Vector2I(11, 11), Mathf.Pi / 2);
        Go(9 * C, 11 * C, -90, -4, 11, true);
        await Frames(70);
        await Shot(dir, "b_walker");
        Go(11 * C - 2.2f, 11 * C - 1.0f, -115, -12, 11, true);
        await Frames(20);
        await Shot(dir, "b_walker_close");
        // a shut door is a wall to it
        w.Place(new Vector2I(8, 11), -Mathf.Pi / 2);
        Go(24 * C, 11 * C, 90, 0, 11, true);
        _world.DoorStates[new Vector3I(11, 10, 11)] = (false, 1);
        _world.DoorStates[new Vector3I(11, 4, 11)] = (false, 1);
        Walker.Noise(Map.Center(11, 8, 11), 40);
        await Frames(5);
        bool shutOut = w.Heard == 0;
        _world.DoorStates[new Vector3I(11, 10, 11)] = (true, 1);
        Walker.Noise(Map.Center(11, 8, 11), 40);
        await Frames(5);
        bool heard = w.Heard == 1 && w.State == Walker.Mode.Listen;
        var from = w.GlobalPosition;
        await Until(() => Map.CellOf(w.GlobalPosition) == new Vector2I(11, 8), 14);
        bool went = Map.CellOf(w.GlobalPosition) == new Vector2I(11, 8);
        // too far off to hear
        var w2 = Walker.All[2];
        int before = w2.Heard;
        Walker.Noise(Map.Center(28, 20, 11), 11);
        bool deaf = w2.Heard == before;
        GD.Print($"BELOW TEST: {(shutOut && heard && went && deaf ? "a walker goes to what it hears, by the open door and not the shut one, and does not hear what is far off" : "FAILED")}  shutOut={shutOut} heard={heard} went={went} at={Map.CellOf(w.GlobalPosition)} from={from} deaf={deaf}");

        // it sees, it follows, it fires; out of sight it gives up
        w.Place(new Vector2I(10, 11), -Mathf.Pi / 2);
        Go(22 * C, 11 * C, 90, 0, 11, true);
        Game.Health = 100;
        Turret.Blind = false;
        await Until(() => w.State == Walker.Mode.Chase, 3);
        bool saw = w.State == Walker.Mode.Chase;
        float x0 = w.GlobalPosition.X;
        await Until(() => w.ShotsFired > 2 && w.GlobalPosition.X > x0 + 4, 8);
        bool came = w.GlobalPosition.X > x0 + 4, fired = w.ShotsFired > 0;
        await Shot(dir, "b_walker_chase");
        // into a room, and the door shut behind
        Go(21 * C, 7 * C, 0, 0, 11, true);
        _world.DoorStates[new Vector3I(21, 10, 11)] = (false, 1);
        _world.DoorStates[new Vector3I(21, 4, 11)] = (false, 1);
        Game.Health = 100;
        await Until(() => w.State == Walker.Mode.Wait || w.State == Walker.Mode.Patrol, 16);
        bool lost = w.State == Walker.Mode.Wait || w.State == Walker.Mode.Patrol;
        bool outside = Map.At(Map.CellOf(w.GlobalPosition).X, Map.CellOf(w.GlobalPosition).Y, 11) == '.';
        float health = Game.Health;
        Turret.Blind = true;
        int shots = w.ShotsFired;
        w.Damage(Walker.FullHp - 1, true);
        bool hurt = w.Alive;
        w.Damage(1, true);
        bool dead = !w.Alive && _world.TurretHp[w.Id] == 0;
        Go(w.GlobalPosition.X - 2.6f, w.GlobalPosition.Z + 0.6f, -100, -14, 11, true);
        await Frames(120);
        await Shot(dir, "b_walker_dead");
        GD.Print($"BELOW TEST: {(saw && came && fired && lost && outside && hurt && dead ? "a walker sees, comes on and fires, gives up at a shut door, and can be killed" : "FAILED")}  saw={saw} came={came} fired={fired} shots={shots} lost={lost} outside={outside} health={health:0} hurt={hurt} dead={dead}");

        // ---- the cistern of -19
        Go(5 * C, 14 * C, 150, -30, 11, true);
        await Frames(70);
        await Shot(dir, "b_cistern_full");
        var pit = Walker.All[Walker.Sunk];
        bool asleep = pit.State == Walker.Mode.Asleep;
        Go(Cistern.WheelCell.X * C, Cistern.WheelCell.Y * C + 0.2f, 0, -8, 11, true);
        await Frames(60);
        bool wheel = _player.Target is DrainWheel;
        await Shot(dir, "b_wheel");
        _player.Target?.Interact(_player);
        await Frames(30);
        bool draining = _world.Drain2 && _world.Water2 < 1;
        _world.Water2 = 0.5f;
        Go(5 * C, 14 * C, 150, -30, 11, true);
        await Frames(60);
        await Shot(dir, "b_cistern_half");
        _world.Water2 = 0.01f;
        await Until(() => pit.State != Walker.Mode.Asleep, 3);
        bool woke = pit.State != Walker.Mode.Asleep;
        pit.Place(new Vector2I(8, 17), Mathf.Pi / 2);
        Go(7 * C, 15 * C, 170, -12, Cistern.Bottom2, true);
        await Frames(90);
        await Shot(dir, "b_cistern_floor");
        Go(9 * C, 17 * C, -90, 0, Cistern.Bottom2, true);
        await Frames(40);
        await Shot(dir, "b_cistern_door");
        GD.Print($"BELOW TEST: {(asleep && wheel && draining && woke ? "the wheel in the plant room drains the cistern, and what stands in it wakes when the water is gone" : "FAILED")}  asleep={asleep} wheel={wheel} draining={draining} water={_world.Water2:0.00} woke={woke}");

        // ---- -20
        Go(14 * C, 17 * C, -90, 0, Twenty.Level, true);
        await Frames(70);
        await Shot(dir, "b_twenty_start");
        Go(19 * C, 5 * C, -90, 0, Twenty.Level, true);
        await Frames(60);
        await Shot(dir, "b_twenty_tripod");
        Go(Twenty.BookCell.X * C + 0.3f, Twenty.BookCell.Y * C - 1.0f, 180, -35, Twenty.Level, true);
        await Frames(60);
        bool book = _player.Target is Pickup pk && pk.Spawn.Item == "book_stations";
        await Shot(dir, "b_twenty_book");
        Go(18 * C, 22 * C, -90, 0, Twenty.Level, true);
        await Frames(60);
        await Shot(dir, "b_twenty_hall");
        Walker.All[4].Place(new Vector2I(12, 10), Mathf.Pi / 2);
        Go(8 * C, 10 * C, -90, 0, Twenty.Level, true);
        await Frames(60);
        await Shot(dir, "b_twenty_walker");

        // the book, open
        if (_player.Target == null) { Go(Twenty.BookCell.X * C + 0.3f, Twenty.BookCell.Y * C - 1.0f, 180, -35, Twenty.Level, true); await Frames(40); }
        _hud.ShowBook(Items.Books["stations"], 0);
        await Frames(10);
        await Shot(dir, "b_book_1");
        _hud.ShowBook(Items.Books["stations"], 1);
        await Frames(10);
        await Shot(dir, "b_book_2");
        _hud.HideBook();

        // ---- and it is all still so after a save
        _world.Sweeps[1] = 12;
        _world.SetLaserCode(o.Replace("speed = 110", "speed = 80").Replace("slowest = 100", "slowest = 50"));
        var saved = Snapshot();
        bool kept = saved.Drain2 && saved.Water2 < 0.1f && saved.Sweep1 > 11 && saved.LaserCode != null && (saved.Signed & (1 << Stations.Backend)) != 0 && saved.Turrets[Walker.IdBase] == 0;
        var (wake19, _) = LevelStart(11);
        var (wakePit, _) = LevelStart(Cistern.Bottom2);
        var (wake20, _) = LevelStart(Twenty.Level);
        var (wake18, _) = LevelStart(10);
        bool wakes = Map.CellOf(wake19) == new Vector2I(28, 6) && wakePit == wake19 && Map.CellOf(wake20) == new Vector2I(14, 17) && Map.At(Map.CellOf(wake18).X, Map.CellOf(wake18).Y, 10) == '.';
        GD.Print($"BELOW TEST: {(book && kept && wakes ? "the book is on its table on -20, the save keeps the drain, the beams, the file and the desks, and each level has somewhere to wake" : "FAILED")}  book={book} kept={kept} wakes={wakes} wake18={Map.CellOf(wake18)} wake19={Map.CellOf(wake19)} wake20={Map.CellOf(wake20)}");
    }

    async Task RunSeventeenTest(string dir)
    {
        const int L = Seventeen.Level;
        float C = Map.Cell;
        Turret.Blind = true;
        Go(26 * C, 22 * C, 90, 0, L, false);
        await Frames(300);
        await Shot(dir, "a_main_hall");
        Go(14 * C, 20.3f * C, 0, 4, L, false);
        await Frames(200);
        await Shot(dir, "b_computer_room");
        Go(13.5f * C, 18.9f * C, 0, 8, L, false);
        await Frames(40);
        await Shot(dir, "c_big_screen");
        Go(12.3f * C, 17.6f * C, 60, -6, L, false);
        await Frames(40);
        await Shot(dir, "d_desks");
        var book = _world.Lying("book_electricity").FirstOrDefault();
        bool aimedBook = false;
        foreach (float pitch in new[] { -40f, -46f, -34f, -52f, -28f })
        {
            Go(15 * C - 0.5f, 19 * C + 1.35f, 0, pitch, L, false);
            await Frames(12);
            if (_player.Target is Pickup pk && pk.Spawn.Item == "book_electricity") { aimedBook = true; break; }
        }
        await Frames(30);
        await Shot(dir, "e_book");
        Go(21 * C, 20.2f * C, 0, 2, L, false);
        await Frames(120);
        await Shot(dir, "f_machines");
        GD.Print($"SEVENTEEN TEST: {(book != null && book.Cell == Seventeen.BookCell && aimedBook && Items.Books.ContainsKey("electricity") ? "the book is on a desk in the computer room, where it can be picked up" : "FAILED")}  book={(book == null ? "none" : book.Cell.ToString())} aimed={aimedBook}");

        // the way to the elevator: no door from the main hall any more, and guns the whole way
        Go(17 * C, 21.6f * C, 0, 4, L, false);
        await Frames(120);
        await Shot(dir, "f1_hall_north");
        Go(17.3f * C, 12.2f * C, 20, 6, L, false);
        await Frames(120);
        await Shot(dir, "f2_guard_room");
        Go(11.2f * C, 4 * C, 90, 6, L, false);
        await Frames(160);
        await Shot(dir, "f3_big_room");
        Go(7 * C, 13.3f * C, 0, 8, L, false);
        await Frames(100);
        await Shot(dir, "f4_last_room");
        bool Joined(char p, char q) => p != '#' && q != '#' && (p == q || p == 'D' || q == 'D');
        bool Reaches(System.Func<Vector2I, bool> shut)
        {
            var seen = new HashSet<Vector2I> { new(27, 22) };
            var todo = new Queue<Vector2I>(seen);
            while (todo.Count > 0)
            {
                var at = todo.Dequeue();
                if (Map.At(at.X, at.Y, L) == 'l') return true;
                foreach (var d in Map.Dirs)
                {
                    var to = at + d;
                    if (seen.Contains(to) || shut(to) || !Joined(Map.At(at.X, at.Y, L), Map.At(to.X, to.Y, L))) continue;
                    seen.Add(to);
                    todo.Enqueue(to);
                }
            }
            return false;
        }
        bool way = Reaches(_ => false);
        bool only = !Reaches(c => Map.At(c.X, c.Y, L) == 'a') && !Reaches(c => Map.At(c.X, c.Y, L) == 'b') && !Reaches(c => Map.At(c.X, c.Y, L) == 'k');
        int guns17 = World.TurretCells.Count(t => t.Z == L);
        bool tripod = _world.Turrets.TryGetValue(World.BigTurret3, out var third) && third.Big && third.Hp == Turret.BigHp;
        GD.Print($"SEVENTEEN TEST: {(way && only && guns17 >= 13 && tripod ? $"the elevator room can be reached, and only through the guard room, the big room and the last room: {guns17} guns, one of them a tripod" : "FAILED")}  way={way} only={only} guns={guns17} tripod={tripod}");

        // the elevator room: a dead button, and the box
        Go(6.4f * C, 19.6f * C, 20, 2, L, false);
        await Frames(200);
        await Shot(dir, "g_elevator_room");
        var doors = Lift.Frame(Lift.Home);
        bool onButton = false;
        foreach (float pitch in new[] { -16f, -20f, -24f, -28f, -12f })
        {
            var stand = doors * new Vector3(0.85f, 0, 2.85f);
            _player.Teleport(stand, 0, pitch);
            await Frames(8);
            if (_player.Target is LiftButton) { onButton = true; break; }
        }
        _player.Target?.Interact(_player);
        await Frames(30);
        bool dead = Lift.Open < 0 && !Lift.Busy && !Wiring.Powered;
        var hall9 = Lift.Frame(0) * new Vector3(0, 0, 6);
        bool barred = Lift.Locked(Lift.Home, doors * new Vector3(0, 0, 6)) && Lift.Locked(0, hall9) && !Lift.Locked(Lift.Home, doors * new Vector3(0, 0, 2));
        Go(3.98f * C, 18 * C, 90, -8, L, false);
        await Frames(40);
        await Shot(dir, "h_box");
        bool aimedBox = _player.Target is WiringBox;
        _player.Target?.Interact(_player);
        await Frames(10);
        bool opened = Game.State == GameState.Wiring;
        await Shot(dir, "i_wiring_found");
        GD.Print($"SEVENTEEN TEST: {(onButton && dead && barred && aimedBox && opened ? "without power the gates are locked and the call button does nothing; the box opens" : "FAILED")}  button={onButton} dead={dead} barred={barred} box={aimedBox} opened={opened}");

        // as found: a phase hanging loose
        Game.Health = 100;
        _hud.Wires.Key(Key.Space);
        await Frames(5);
        bool tripped = !Wiring.Closed && Game.Health < 100;
        // every wire in its place but two phases crossed
        Game.Health = 100;
        foreach (var (wire, at) in new[] { (Key.Key1, Key.Key7), (Key.Key2, Key.Key6), (Key.Key3, Key.Key8), (Key.Key4, Key.Key9), (Key.Key5, Key.Key0) })
        {
            _hud.Wires.Key(wire);
            _hud.Wires.Key(at);
        }
        _hud.Wires.Key(Key.Space);
        await Frames(5);
        bool backwards = Wiring.Closed && !Wiring.Powered && Game.Health >= 100;
        await Shot(dir, "j_wiring_crossed");
        // moving a wire while it is live
        _hud.Wires.Key(Key.Key1);
        _hud.Wires.Key(Key.Key6);
        bool shocked = Game.Health < 100 && Wiring.At[Wiring.Brown] == Wiring.L2;
        Game.Health = 100;
        _hud.Wires.Key(Key.Space);
        _hud.Wires.Key(Key.Key1);
        _hud.Wires.Key(Key.Key6);
        _hud.Wires.Key(Key.Key2);
        _hud.Wires.Key(Key.Key7);
        _hud.Wires.Key(Key.Space);
        await Frames(5);
        bool right = Wiring.Powered && Game.Health >= 100;
        await Shot(dir, "k_wiring_right");
        // and the same order begun one place along, which a motor cannot tell from the first
        _hud.Wires.Key(Key.Space);
        foreach (var (wire, at) in new[] { (Key.Key3, Key.Key6), (Key.Key1, Key.Key7), (Key.Key2, Key.Key8) })
        {
            _hud.Wires.Key(wire);
            _hud.Wires.Key(at);
        }
        _hud.Wires.Key(Key.Space);
        bool shifted = Wiring.Powered && Wiring.At[Wiring.Brown] == Wiring.L2 && Wiring.At[Wiring.Yellow] == Wiring.L1;
        int code = Wiring.Code;
        Wiring.Set(Wiring.Found);
        Wiring.Set(code);
        bool kept = Wiring.Powered && Wiring.Code == code && !Lift.Locked(Lift.Home, doors * new Vector3(0, 0, 6)) && !Lift.Locked(0, hall9);
        CloseWiring();
        GD.Print($"SEVENTEEN TEST: {(tripped && backwards && shocked && right && shifted && kept ? "a loose phase trips it and hurts; crossed phases run it backwards; a live wire bites; the right order runs, begun at any terminal" : "FAILED")}  tripped={tripped} backwards={backwards} shocked={shocked} right={right} shifted={shifted} kept={kept}");
        await Frames(30);
        Go(5.1f * C, 18 * C, 90, -4, L, false);
        await Frames(30);
        await Shot(dir, "l_box_after");

        // the elevator, now that it has power: called, ridden down to -18, and then up to -9
        Lift.Call(Lift.Home);
        await Until(() => Lift.Open == Lift.Home, 8);
        await Frames(110);
        Go(5.6f * C, 18.4f * C, 10, 2, L, false);
        await Frames(30);
        await Shot(dir, "m_doors_open");
        _player.Teleport(doors * new Vector3(0.2f, 0.02f, -0.6f), 180, -4);
        await Frames(30);
        await Shot(dir, "n_inside");
        _player.Teleport(doors * new Vector3(-0.5f, 0.02f, 0.1f), 150, -6);
        await Frames(20);
        await Shot(dir, "n2_buttons");
        _player.Teleport(doors * new Vector3(0, 0.02f, -0.3f), 180, 0);
        Lift.Press(9);
        await Frames(140);
        await Shot(dir, "o_doors_shut");
        await Until(() => Lift.Rides == 1, 20);
        bool down = Map.LevelOf(_player.GlobalPosition.Y) == 10 && Lift.Inside(9, _player.GlobalPosition);
        await Frames(150);
        await Shot(dir, "p_eighteen");
        Input.ActionPress("forward");
        await Until(() => Map.CellOf(_player.GlobalPosition).Y >= 17, 6);
        Input.ActionRelease("forward");
        var out18 = Map.CellOf(_player.GlobalPosition);
        // up to the top: a different wall of the building, so the way out of the car is a different way
        _player.Teleport(Lift.Frame(9) * new Vector3(0, 0.02f, -0.3f), 180, 0);
        await Frames(20);
        Lift.Press(0);
        await Until(() => Lift.Rides == 2, 30);
        bool up = Map.LevelOf(_player.GlobalPosition.Y) == 0 && Lift.Inside(0, _player.GlobalPosition);
        await Frames(150);
        await Shot(dir, "q_nine");
        Input.ActionPress("forward");
        await Until(() => Map.CellOf(_player.GlobalPosition).X <= 11, 6);
        Input.ActionRelease("forward");
        var out9 = Map.CellOf(_player.GlobalPosition);
        await Frames(20);
        Go(10.6f * C, 22 * C + 0.3f, -90, 2, 0, false);
        await Frames(60);
        await Shot(dir, "r_nine_outside");
        GD.Print($"SEVENTEEN TEST: {(down && out18.Y >= 17 && up && out9.X <= 11 ? "rode down to -18 and walked out; rode up to -9 and walked out of that one too" : "FAILED")}  down={down} out18={out18} up={up} out9={out9} rides={Lift.Rides}");
    }

    /// <summary>Level -16: the shooting at the crossing, the lights, the second tripod, the door, and the slide to the bottom.</summary>
    async Task RunSixteenTest(string dir)
    {
        const int L = Sixteen.Level;
        float C = Map.Cell;
        Turret.Blind = true;
        // the first hall, from the foot of the stair
        Go(7 * C, 10 * C, -90, 0, L, false);
        await Frames(300);
        await Shot(dir, "a_first_hall");
        bool quiet = !_world.Crossfire;
        Go(12.3f * C, 10 * C, -90, 4, L, false);
        // a picture each of the first two times a round is going through the part of the hall you can see
        for (int k = 0; k < 2; k++)
        {
            await Until(() => Sfx.Holder.GetChildren().OfType<Tracer>().Any(t => Mathf.Abs(t.GlobalPosition.Z - 10 * C) < 1.5f), 6);
            await Shot(dir, $"b{k}_crossfire");
            await Frames(20);
        }
        await Until(() => _world.Crossfire, 12);
        await Frames(120);
        Go(14 * C, 10.6f * C, 0, 62, L, true);
        await Frames(40);
        await Shot(dir, "c_ceiling");
        Go(14 * C, 10 * C, 0, -4, L, true);
        await Frames(30);
        await Shot(dir, "c2_cross_north");
        GD.Print($"SIXTEEN TEST: {(quiet && _world.Crossfire ? "nothing until you near the crossing, then the shooting, which ends" : "FAILED")}  quiet={quiet} done={_world.Crossfire} hp={Game.Health}");

        // the two walls of lights
        Go(20 * C, 5.3f * C, 0, 6, L, false);
        await Frames(60);
        await Shot(dir, "d_across");
        Go(17.4f * C, 14 * C, 90, 6, L, false);
        await Frames(60);
        await Shot(dir, "e_down");

        // the long room and what is in it
        Go(24.6f * C, 10.4f * C, -42, 3, L, false);
        await Frames(120);
        await Shot(dir, "f_long_room");
        bool music = Music.I.BattleWanted;
        _world.Turrets.TryGetValue(World.BigTurret2, out var big);
        Go(27.2f * C, 8 * C, -30, 8, L, true);
        await Frames(40);
        await Shot(dir, "f2_tripod");
        int guns = World.TurretCells.Count(t => t.Z == L);
        int ammo = new[] { "ammobox", "magazine", "riflemag", "rounds" }.Sum(k => _world.Lying(k).Count(sp => sp.Cell.Z == L));
        GD.Print($"SIXTEEN TEST: {(music && guns >= 10 && ammo >= 25 ? "the tripod's music in the long room; guns and ammunition all over the level" : "FAILED")}  music={music} guns={guns} ammo={ammo} tripod={(big != null)}");

        // the writing, and the door
        Go(28 * C, 13.2f * C, 180, 2, L, true);
        await Frames(40);
        await Shot(dir, "g_writing");
        Go(27 * C, 15 * C - 1.4f, 180, -4, L, true);
        await Frames(40);
        await Shot(dir, "h_door");
        bool aimed = _player.Target is CodeDoor;
        _player.Target?.Interact(_player);
        await Frames(10);
        foreach (char ch in "1519") _hud.Keypad.Press(ch.ToString());
        _hud.Keypad.Press("enter");
        await Frames(20);
        bool wrong = !_world.CodesOpen[Code.Slide];
        if (Game.State != GameState.Keypad) _player.Target?.Interact(_player);
        await Frames(10);
        foreach (char ch in "1915") _hud.Keypad.Press(ch.ToString());
        _hud.Keypad.Press("enter");
        await Frames(120);
        bool open = _world.CodesOpen[Code.Slide];
        await Shot(dir, "i_door_open");
        GD.Print($"SIXTEEN TEST: {(aimed && wrong && open ? "the pad refuses 15-19 and takes 19-15" : "FAILED")}  aimed={aimed} wrong={wrong} open={open} state={Game.State}");

        // the room with the slide in it
        Go(27 * C, 15.7f * C, 180, -18, L, false);
        await Frames(60);
        await Shot(dir, "j_slide_room");
        Go(26.0f * C, 16.0f * C, -135, -24, L, false);
        await Frames(30);
        await Shot(dir, "j2_slide_top");
        // walk onto it
        var seat = Slide.I.GlobalPosition + Slide.Seat(Slide.T0 + 0.3f);
        _player.Teleport(new Vector3(seat.X, Map.FloorY(L), seat.Z - 1.3f), 180, -10);
        await Frames(5);
        bool before = !Slide.I.Riding;
        Input.ActionPress("forward");
        await Until(() => Slide.I.Riding, 5);
        Input.ActionRelease("forward");
        bool on = Slide.I.Riding;
        int n = 0;
        float hp = Game.Health;
        foreach (float turn in new[] { 0.6f, 2.05f, 3.45f, 5.1f, 8.0f, 10.25f, 14.0f, 16.3f })
        {
            if (!on) break;
            await Until(() => Slide.I.Theta >= turn * Mathf.Tau || !Slide.I.Riding, 40);
            await Shot(dir, $"k{n++}_ride_{turn:0.0}");
            hp = Mathf.Min(hp, Game.Health);
        }
        await Until(() => !Slide.I.Riding, 30);
        await Frames(60);
        int level = Map.LevelOf(_player.GlobalPosition.Y);
        await Shot(dir, "l_bottom");
        bool stood = _player.IsOnFloor();
        Go(27 * C, 18.3f * C, 0, 14, L + 1, true);
        await Frames(60);
        await Shot(dir, "m_bottom_back");
        Go(27 * C, 21.4f * C, 0, 0, L + 1, true);
        await Frames(60);
        await Shot(dir, "n_seventeen");
        GD.Print($"SIXTEEN TEST: {(before && on && level == L + 1 && stood && Slide.I.ShotsFired >= 8 && hp >= 100 ? "walked onto the slide, shot at all the way down and never hit, and let off on -17" : "FAILED")}  on={on} level={level} stood={stood} shots={Slide.I.ShotsFired} hp={hp} y={_player.GlobalPosition.Y:0.0}");
    }

    async Task RunCodeTest(string dir)
    {
        Turret.Blind = true;
        // the arrow in the armoury of -12, and the book it points at
        Go(6 * Map.Cell, 5.2f * Map.Cell, 180, 0, 4, true);
        await Frames(300);
        await Shot(dir, "a_arrow");
        var book = _world.Lying("book_seventeen").FirstOrDefault();
        bool inEvidence = book != null && Map.At(book.Cell.X, book.Cell.Y, book.Cell.Z) == 'E' && book.Cell.Z == 4;
        // more to shoot with as soon as you are through the cistern door
        int early = _world.Lying("ammobox").Concat(_world.Lying("magazine")).Concat(_world.Lying("rounds")).Count(s => s.Cell.Z == 4 && s.Cell.X >= 24 && s.Cell.X <= 25 && s.Cell.Y >= 14 && s.Cell.Y <= 17);
        GD.Print($"CODE TEST: {(inEvidence && early >= 6 ? "the book is in the evidence room of -12; ammunition waits just past the cistern door" : "FAILED")}  book={(book == null ? "none" : book.Cell.ToString())} early={early}");

        // down the stair to the laboratory
        Go(2 * Map.Cell, 8 * Map.Cell, -90, -8, 4, false);
        await Frames(10);
        Input.ActionPress("forward");
        await Until(() => _player.GlobalPosition.X > 5.2f * Map.Cell, 14);
        Input.ActionRelease("forward");
        await Frames(20);
        bool lab = Map.LevelOf(_player.GlobalPosition.Y) == 5 && _player.IsOnFloor();
        await Shot(dir, "b_laboratory");
        Go(14 * Map.Cell, 11.5f * Map.Cell, -90, -6, 5, true);
        await Frames(40);
        await Shot(dir, "c_containment");
        var books = new[] { "orientation", "containment", "incident", "petrov" }.Count(b => _world.Lying("book_" + b).Any(s => s.Cell.Z == 5));
        GD.Print($"CODE TEST: {(lab && books == 4 ? "walked down to -13; its four books are there" : "FAILED")}  level={Map.LevelOf(_player.GlobalPosition.Y)} books={books}");

        // the door, and its pad
        Go(Code.DoorCell.X * Map.Cell, Code.DoorCell.Y * Map.Cell - 1.4f, 180, -4, 5, true);
        await Frames(40);
        await Shot(dir, "d_code_door");
        bool aimed = _player.Target is CodeDoor;
        _player.Target?.Interact(_player);
        await Frames(10);
        bool pad = Game.State == GameState.Keypad;
        foreach (char ch in "1234") _hud.Keypad.Press(ch.ToString());
        _hud.Keypad.Press("5");   // a fifth figure has nowhere to go
        await Frames(5);
        await Shot(dir, "e_keypad");
        _hud.Keypad.Press("enter");
        await Frames(10);
        bool refused = !_world.CodeOpen && Game.State == GameState.Keypad;
        foreach (char ch in "1717") _hud.Keypad.Press(ch.ToString());
        _hud.Keypad.Press("enter");
        await Until(() => _world.CodeOpen, 4);
        GD.Print($"CODE TEST: {(aimed && pad && refused && _world.CodeOpen && Game.State == GameState.Playing ? "12-34 refused, 17-17 opens the door" : "FAILED")}  aimed={aimed} pad={pad} refused={refused} open={_world.CodeOpen}");
        await Frames(200);
        await Shot(dir, "f_door_open");
        Input.ActionPress("forward");
        await Until(() => _player.GlobalPosition.Z > 21.8f * Map.Cell, 8);
        Input.ActionRelease("forward");
        _player.Teleport(_player.GlobalPosition, -90, -8);
        Input.ActionPress("forward");
        await Until(() => _player.GlobalPosition.X > 27.2f * Map.Cell, 14);
        Input.ActionRelease("forward");
        await Frames(20);
        GD.Print($"CODE TEST: {(Map.LevelOf(_player.GlobalPosition.Y) == 6 && Snapshot().Code ? "through the door and down to -14; saved as open" : "FAILED to get to -14")}  pos={_player.GlobalPosition}");
    }

    async Task RunDeepTest(string dir)
    {
        Turret.Blind = true;
        // where the stair from -13 lets you out
        Go(27.4f * Map.Cell, 22 * Map.Cell, -90, 0, 6, true);
        await Frames(60);
        await Shot(dir, "a_arrival");

        // the armoury: the rifle, and the twenty rounds there are for it
        var rifle = _world.Lying("rifle").FirstOrDefault();
        var mags = _world.Lying("riflemag").Where(s => s.Cell.Z == 6).ToList();
        bool placed = rifle != null && mags.Count == 1 && rifle.Cell.Z == 6 && Map.At(rifle.Cell.X, rifle.Cell.Y, 6) == 'A' && Map.At(mags[0].Cell.X, mags[0].Cell.Y, 6) == 'A';
        int pistolRounds = _world.Lying("ammobox").Concat(_world.Lying("magazine")).Concat(_world.Lying("rounds")).Count(s => s.Cell.Z == 6 && Map.At(s.Cell.X, s.Cell.Y, 6) == 'A');
        GD.Print($"DEEP TEST: {(placed && pistolRounds >= 8 ? "a rifle and one magazine of twenty in the armoury of -14, with pistol ammunition" : "FAILED")}  rifle={(rifle == null ? "none" : rifle.Cell.ToString())} mags={mags.Count} pistol lots={pistolRounds}");
        Go(21 * Map.Cell, 8.3f * Map.Cell, 0, 8, 6, true);
        await Frames(50);
        await Shot(dir, "b0_funny_gun");
        if (rifle != null)
        {
            // from the middle of the room, looking at where it lies
            var lies = Map.Center(rifle.Cell.X, rifle.Cell.Y, 6) + rifle.Pos;
            var stand = Map.Center(21, 8, 6);
            var back = (stand - lies).Normalized();
            Go(lies.X + back.X * 1.3f, lies.Z + back.Z * 1.3f, 0, 0, 6, true);
            await Frames(10);
            AimAt(lies);
            await Frames(50);
            await Shot(dir, "b_armoury");
            if (_world.Pickups.TryGetValue(rifle.Id, out var lying)) lying.Interact(_player);
            await Frames(20);
            await Shot(dir, "c_rifle_found");
            EndInspect();
            foreach (var m in mags)
            {
                Go(m.Cell.X * Map.Cell, m.Cell.Y * Map.Cell, 0, 0, 6, true);
                await Frames(10);
                if (_world.Pickups.TryGetValue(m.Id, out var mag)) mag.Interact(_player);
                EndInspect();
            }
        }
        bool empty = Game.HasRifle && Game.RifleLoaded == 0 && Game.RifleReserve == 20;
        _player.SetInHand(null);
        _player.Gun.Select(true);
        await Frames(40);
        _player.Gun.Fire();   // nothing in it yet
        _player.Gun.Reload();
        await Frames(130);
        bool loaded = Game.RifleLoaded == 20 && Game.RifleReserve == 0 && Game.ShotsFired == 0;

        // one round of it does for a ceiling gun; the pistol wants three
        int id = System.Array.IndexOf(World.TurretCells, new Vector3I(22, 12, 6));
        Go(19.2f * Map.Cell, 12 * Map.Cell, -90, 10, 6, true);
        await Until(() => _world.Turrets.ContainsKey(id), 3);
        var turret = _world.Turrets[id];
        await Frames(30);
        AimAt(turret.Eye);
        await Frames(8);
        await Shot(dir, "d_rifle_aimed");
        _player.Gun.FlashHold = 0.5f;
        _player.Gun.Fire();
        await Frames(4);
        await Shot(dir, "e_rifle_fired");
        _player.Gun.FlashHold = 0.055f;
        await Frames(30);
        GD.Print($"DEEP TEST: {(empty && loaded && turret.Hp == 0 && Game.RifleLoaded == 19 ? "the rifle came empty, took the twenty, and one round destroyed a ceiling gun" : "FAILED")}  empty={empty} loaded={loaded} hp={turret.Hp} in rifle={Game.RifleLoaded}");
        _player.Gun.Select(false);
        bool none = !_player.Gun.Drawn || _player.Gun.Rifle;   // there is no pistol to change to
        _player.Gun.SetDrawn(false);

        // the laboratory, and the study
        Go(10.5f * Map.Cell, 9.2f * Map.Cell, 35, -4, 6, true);
        await Frames(50);
        await Shot(dir, "f_laboratory");
        Go(8 * Map.Cell, 6 * Map.Cell, 120, -6, 6, false);
        await Frames(40);
        await Shot(dir, "g_laboratory_dark");
        Go(23.3f * Map.Cell, 14.3f * Map.Cell, -150, -22, 6, true);
        await Frames(50);
        await Shot(dir, "h_study");
        var howls = _world.Lying("book_howls").FirstOrDefault();
        var water = _world.Lying("book_water").FirstOrDefault();
        var book = Items.Books["howls"].Spreads[0].Left;
        bool study = howls != null && howls.Cell == Deep.DeskCell && book.Contains("14\n0600") && book.Contains("18\n") && book.Contains("I will make use of these last two for sealing the door to -15.");
        if (howls != null && _world.Pickups.TryGetValue(howls.Id, out var open))
        {
            open.Interact(_player);
            await Frames(10);
            OpenBook();
            await Frames(20);
            await Shot(dir, "i_howls");
            CloseBook();
            _justFound = true;
            EndInspect();
        }
        GD.Print($"DEEP TEST: {(study && none && water != null && water.Cell.Z == 6 ? "the open book is on the desk in the study, and the book about the water is on this level" : "FAILED")}  howls={(howls == null ? "none" : howls.Cell.ToString())} water={(water == null ? "none" : water.Cell.ToString())}");

        // the hall that burns
        Go(12 * Map.Cell, 13.2f * Map.Cell, 180, -4, 6, false);
        await Frames(90);
        await Shot(dir, "j_fire");
        Game.Health = 100;
        Input.ActionPress("forward");
        await Frames(150);
        Input.ActionRelease("forward");
        bool stopped = _player.GlobalPosition.Z < 14.6f * Map.Cell && _world.Fire > 0.9f;
        GD.Print($"DEEP TEST: {(stopped ? "the burning hall cannot be walked into" : "FAILED: walked into the fire")}  z={_player.GlobalPosition.Z / Map.Cell:0.00} fire={_world.Fire:0.00} health={Game.Health:0}");

        // the plant room, and its three wheels
        Go(19 * Map.Cell, 15.1f * Map.Cell, 0, 2, 6, true);
        await Frames(60);
        await Shot(dir, "k_plant");
        // the tank in the floor: seen from the dry part of the room, stood in, reached up out of, and walked out of
        Go(16.2f * Map.Cell, 16.6f * Map.Cell, -62, -14, 6, true);
        await Frames(40);
        await Shot(dir, "k1_tank");
        Go(17.2f * Map.Cell, 14.2f * Map.Cell, -90, -22, 6, true);
        await Frames(40);
        await Shot(dir, "k2_tank_wall");
        Go(19 * Map.Cell, 14.2f * Map.Cell, 0, 0, 6, true);
        await Frames(40);
        float stood = _player.GlobalPosition.Y - Map.FloorY(6);
        AimAt(Map.Center(19, 14, 6) + new Vector3(0, 1.15f, -Map.Cell / 2 + 0.7f));
        await Frames(10);
        bool reach = _player.Target is SprayWheel;
        await Shot(dir, "k3_in_tank");
        _player.Teleport(_player.GlobalPosition, 180, 0);
        Input.ActionPress("forward");
        await Until(() => _player.GlobalPosition.Z > 17 * Map.Cell, 10);
        Input.ActionRelease("forward");
        float climbed = _player.GlobalPosition.Y - Map.FloorY(6);
        GD.Print($"DEEP TEST: {(stood < -0.7f && reach && climbed > -0.05f ? "the tank is knee deep, the wheels can be reached from in it, and the slope leads back out" : "FAILED the tank")}  stood={stood:0.00} reach={reach} climbed={climbed:0.00}");
        bool start = _world.Lines == Deep.StartMask && !_world.Spraying;
        TurnLine(Deep.Feed);
        TurnLine(Deep.Main);
        bool lazy = !_world.Spraying;   // the way down is still open
        TurnLine(Deep.Sump);
        bool spraying = _world.Spraying;
        Go(12 * Map.Cell, 13.2f * Map.Cell, 180, -4, 6, false);
        await Frames(120);
        await Shot(dir, "l_sprinklers");
        await Until(() => _world.Fire <= 0, 16);
        await Frames(30);
        await Shot(dir, "m_out");
        Game.Health = 100;
        Input.ActionPress("forward");
        await Until(() => _player.GlobalPosition.Z > 19.6f * Map.Cell, 12);
        Input.ActionRelease("forward");
        bool through = _player.GlobalPosition.Z > 19.6f * Map.Cell && Game.Health >= 100;
        GD.Print($"DEEP TEST: {(start && lazy && spraying && _world.Fire <= 0 && _world.Pool < 0.9f && through ? "blue and yellow open, red shut: the sprinklers put the hall out and it can be walked" : "FAILED")}  start={start} lazy={lazy} spraying={spraying} fire={_world.Fire:0.00} pool={_world.Pool:0.00} through={through}");

        // the long hall: the door stands open, until it is seen
        bool open0 = !_world.Sealed;
        int figures = Haunt.I.FiguresSeen, slams = Game.SlamCount;
        _player.Teleport(_player.GlobalPosition, -90, -2);
        _player.SetTorch(true, false);
        await Frames(4);
        await Shot(dir, "n_door_open");
        await Frames(45);
        await Shot(dir, "o_figure");
        await Until(() => _world.Sealed && Game.SlamCount > slams, 8);
        await Frames(30);
        await Shot(dir, "p_door_shut");
        GD.Print($"DEEP TEST: {(open0 && _world.Sealed && Haunt.I.FiguresSeen == figures + 1 && Game.SlamCount == slams + 1 ? "the figure ran through the door to -15 and slammed it" : "FAILED")}  open={open0} sealed={_world.Sealed} figures={Haunt.I.FiguresSeen - figures} slams={Game.SlamCount - slams}");

        // 14-18
        var doorCell = Code.DoorCells[Code.Last];
        Go(doorCell.X * Map.Cell - 1.4f, doorCell.Y * Map.Cell, -90, -4, 6, true);
        await Frames(40);
        await Shot(dir, "q_last_door");
        bool aimed = _player.Target is CodeDoor;
        _player.Target?.Interact(_player);
        await Frames(10);
        foreach (char ch in "1717") _hud.Keypad.Press(ch.ToString());
        _hud.Keypad.Press("enter");
        await Frames(10);
        bool refused = !_world.CodesOpen[Code.Last] && Game.State == GameState.Keypad;
        foreach (char ch in "1418") _hud.Keypad.Press(ch.ToString());
        _hud.Keypad.Press("enter");
        await Until(() => _world.CodesOpen[Code.Last], 4);
        await Frames(200);
        Input.ActionPress("forward");
        await Until(() => _player.GlobalPosition.X > 24.2f * Map.Cell, 16);
        Input.ActionRelease("forward");
        await Frames(20);
        await Shot(dir, "r_below");
        GD.Print($"DEEP TEST: {(aimed && refused && _world.CodesOpen[Code.Last] && Map.LevelOf(_player.GlobalPosition.Y) == 7 ? "17-17 refused, 14-18 opens the door, and the stair goes down to -15" : "FAILED")}  aimed={aimed} refused={refused} open={_world.CodesOpen[Code.Last]} pos={_player.GlobalPosition}");

        // leave the wheels wrong and the hall takes light again; and all of it is saved
        TurnLine(Deep.Sump);
        await Until(() => _world.Fire > 0.35f, 14);
        var saved = Snapshot();
        bool kept = saved.Sealed && saved.Code2 && saved.Code == _world.CodeOpen && saved.Lines == 7 && saved.Fire > 0.35f && saved.HasRifle && saved.RifleLoaded == 19;
        GD.Print($"DEEP TEST: {(_world.Fire > 0.35f && kept ? "with the way down open again the hall relights; doors, wheels, fire and rifle are saved" : "FAILED")}  fire={_world.Fire:0.00} lines={saved.Lines} rifle={saved.RifleLoaded}");
    }

    async Task RunCisternTest(string dir)
    {
        // the valve wall on -9
        Go(Cistern.ValveCell.X * Map.Cell + 1.5f, Cistern.ValveCell.Y * Map.Cell + 0.9f, 0, 2, 0, true);
        await Frames(40);
        await Shot(dir, "a_valve_wall");
        Go(Cistern.ValveCell.X * Map.Cell + Cistern.ValveX[Cistern.Drain], Cistern.ValveCell.Y * Map.Cell - 0.1f, 0, -18, 0, true);
        await Frames(20);
        await Shot(dir, "b_wheel");
        bool aimed = _player.Target is ValveWheel w && w.Index == Cistern.Drain;
        TurnValve(0);
        TurnValve(Cistern.Drain);
        bool refused = _world.Valve == 0;
        TurnValve(0);
        bool closed = _world.Valve == -1;
        _player.Target?.Interact(_player);
        await Frames(120);
        GD.Print($"CISTERN TEST: {(aimed && refused && closed && _world.Valve == Cistern.Drain && _world.Water < 1 ? "one valve at a time; the right one starts the water going" : "FAILED")}  aimed={aimed} refused={refused} closed={closed} valve={_world.Valve} water={_world.Water:0.000}");
        TurnValve(Cistern.Drain);
        _world.Water = 1;

        // the gallery, flooded
        Turret.Blind = true;   // look first, be shot at afterwards
        Go(17 * Map.Cell, 16 * Map.Cell, -90, -12, Cistern.Top, false);
        await Frames(60);
        await Shot(dir, "c_gallery_flooded");
        Go(17 * Map.Cell, 17.2f * Map.Cell, -70, -30, Cistern.Top, true);
        await Frames(30);
        await Shot(dir, "d_water_and_riser");
        Go(22.4f * Map.Cell, 16 * Map.Cell, -90, -25, Cistern.Top, true);
        await Frames(30);
        await Shot(dir, "e_table_and_book");
        bool book = _world.Pickups.Values.Any(p => p.Spawn.Item == "book_pipes");

        // the stair is shut by the water
        Go(17 * Map.Cell, 14 * Map.Cell, -90, -10, Cistern.Top, false);
        await Frames(10);
        Input.ActionPress("forward");
        await Frames(240);
        Input.ActionRelease("forward");
        float held = _player.GlobalPosition.Y - Map.FloorY(Cistern.Bottom);
        GD.Print($"CISTERN TEST: {(book && held > 1.2f && held < 3.9f ? "the book is on the table; the water stops you part way down the stair" : "FAILED")}  book={book} height above the floor={held:0.00}");
        await Shot(dir, "f_stopped_on_the_stair");

        // drain it
        TurnValve(Cistern.Drain);
        _world.Water = 0.5f;
        await Frames(30);
        Go(17 * Map.Cell, 16 * Map.Cell, -90, -20, Cistern.Top, false);
        await Frames(30);
        await Shot(dir, "g_half_drained");
        _world.Water = 0.02f;
        await Until(() => _world.Water <= 0, 5);
        await Frames(20);
        await Shot(dir, "h_drained");
        Go(17 * Map.Cell, 14 * Map.Cell, -90, -10, Cistern.Top, false);
        await Frames(10);
        Input.ActionPress("forward");
        await Until(() => _player.GlobalPosition.X > 20.2f * Map.Cell, 12);
        Input.ActionRelease("forward");
        await Frames(20);
        bool down = Map.LevelOf(_player.GlobalPosition.Y) == Cistern.Bottom && _player.IsOnFloor();
        GD.Print($"CISTERN TEST: {(_world.Water <= 0 && down ? "drained, and the player walked down to the floor of -12" : "FAILED")}  water={_world.Water:0.000} y={_player.GlobalPosition.Y:0.00}");
        // and back up, and off the top of the flight
        _player.Teleport(_player.GlobalPosition, 90, 10);
        Input.ActionPress("forward");
        await Until(() => _player.GlobalPosition.X < 16.9f * Map.Cell, 14);
        Input.ActionRelease("forward");
        bool up = _player.GlobalPosition.X < 16.9f * Map.Cell && Map.LevelOf(_player.GlobalPosition.Y) == Cistern.Top;
        GD.Print($"CISTERN TEST: {(up ? "walked back up the flight and off it onto the gallery" : "FAILED: stuck on the stair")}  pos={_player.GlobalPosition}");
        Go(19 * Map.Cell, 16 * Map.Cell, -90, 8, Cistern.Bottom, true);
        await Frames(30);
        await Shot(dir, "i_tripod_and_door");

        // the tripod
        Turret.Blind = false;
        Go(17 * Map.Cell, 16 * Map.Cell, -90, -8, Cistern.Top, false);
        await Frames(5);
        var big = _world.Turrets.TryGetValue(World.BigTurret, out var tb) ? tb : null;
        if (big == null) { GD.Print("CISTERN TEST: FAILED, no tripod"); return; }
        Game.Health = 100;
        await Until(() => big.ShotsFired >= 2, 8);
        await Shot(dir, "j_tripod_firing");
        await Until(() => Game.Health < 100 || big.ShotsFired >= 16, 8);
        float after = Game.Health;
        GD.Print($"CISTERN TEST: {(big.ShotsFired > 0 && after < 100 ? "the tripod saw the player across the cistern, fired and hit" : "FAILED")}  shots={big.ShotsFired} health={after:0} hp={big.Hp}");
        Game.Health = 100;

        // a bomb goes a good way: from the gallery rail to the far wall
        Turret.Blind = true;
        Go(17.3f * Map.Cell, 13 * Map.Cell, -90, 12, Cistern.Top, false);
        await Frames(10);
        Game.Take(Items.All["bomb"]);
        EndInspect();
        Hold(Items.All["bomb"]);
        float far = 0;
        var seenAt = _player.GlobalPosition;
        ThrowHeld();
        for (int f = 0; f < 240; f++)
        {
            await Frames(1);
            var flying = Session.GetChildren().OfType<Thrown>().FirstOrDefault();
            if (flying == null) break;
            far = Mathf.Max(far, new Vector2(flying.GlobalPosition.X - seenAt.X, flying.GlobalPosition.Z - seenAt.Z).Length());
        }
        GD.Print($"CISTERN TEST: {(far > 14 ? "a thrown bomb carries a good distance" : "FAILED: short throw")}  {far:0.0} m");
        await Frames(30);
        Game.Health = 100;

        // two tin bombs do for it
        Go(19.2f * Map.Cell, 16 * Map.Cell, -90, 0, Cistern.Bottom, true);
        await Frames(10);
        for (int i = 0; i < 3 && big.Hp > 0; i++)
        {
            Game.Health = 100;
            Game.Take(Items.All["bomb"]);
            EndInspect();
            Hold(Items.All["bomb"]);
            AimAt(big.Eye + Vector3.Down * 0.45f);
            await Frames(i == 0 ? 25 : 5);
            if (i == 0) await Shot(dir, "j2_bomb_in_hand");
            int before = big.Hp;
            ThrowHeld();
            await Until(() => big.Hp < before, 3);
            if (i == 0) { await Frames(3); await Shot(dir, "j3_explosion"); }
            await Frames(30);
        }
        GD.Print($"CISTERN TEST: {(big.Hp == 0 ? "tin bombs destroyed the tripod" : "FAILED to bomb it")}  hp={big.Hp} health={Game.Health:0} dropped={_world.Dropped.Count}");
        Turret.Blind = false;
        Game.Health = 100;
        Go(13 * Map.Cell, 16 * Map.Cell - 0.2f, 180, 2, Cistern.Top, true);
        await Frames(30);
        await Shot(dir, "j4_drawing");

        // the rest of -12: more guns
        int guns = World.TurretCells.Count(c => c.Z == Cistern.Bottom) - 1;
        Go(25 * Map.Cell, 14 * Map.Cell, 0, 6, Cistern.Bottom, true);
        await Frames(40);
        await Shot(dir, "k_level_12_hall");
        GD.Print($"CISTERN TEST: level -12 has {guns} ceiling guns; {_world.Turrets.Count} are awake near here");
        // out of bombs with none lying about: one is left at a cache
        while (Game.Counts.ContainsKey("bomb")) Game.Remove(Items.All["bomb"]);
        foreach (var s in _world.Lying("bomb")) _world.MarkTaken(s.Id);
        int lying = _world.Dropped.Count;
        bool left = _world.Resupply(0, true);
        bool again = _world.Resupply(0, true);
        GD.Print($"CISTERN TEST: {(left && !again && _world.Dropped.Count == lying + 1 ? "with no bombs to be had, one was left at a cache, and only one" : "FAILED to resupply")}  left={left} again={again}");
        var snap = Snapshot();
        GD.Print($"CISTERN TEST: {(snap.Valve == Cistern.Drain && snap.Water <= 0 ? "valve and water level saved" : "FAILED to save")}  valve={snap.Valve} water={snap.Water:0.00}");
    }

    async Task RunTurretTest(string dir)
    {
        // walk into view of the turret in the long hall and let it shoot
        Go(69f, 21f, -90, 8, 0, false);
        await Frames(20);
        var turret = _world.Turrets.TryGetValue(0, out var t0) ? t0 : null;
        if (turret == null) { GD.Print("TURRET TEST: FAILED, no turret in the long hall"); return; }
        await Until(() => turret.ShotsFired >= 2, 8);
        await Shot(dir, "a_firing");
        Go(74.6f, 21f, -90, 30, 0, true);
        await Frames(25);
        await Shot(dir, "a_close");
        Game.Health = 100;
        Go(69f, 21f, -90, 8, 0, false);
        await Until(() => Game.Health < 100 || turret.ShotsFired >= 12, 10);
        GD.Print($"TURRET TEST: {(turret.ShotsFired > 0 && Game.Health < 100 ? "the turret saw the player, fired and hit" : "FAILED")}  shots={turret.ShotsFired} health={Game.Health:0}");
        await Shot(dir, "b_hit");

        // shoot it dead
        Game.Take(Items.All["pistol"]);
        EndInspect();
        _player.Gun.SetDrawn(true);
        await Frames(50);
        for (int i = 0; i < 7 && turret.Hp > 0; i++)
        {
            Game.Health = 100;
            AimAt(turret.Eye);
            await Frames(6);
            _player.Gun.Fire();
            if (i == 0) { await Frames(5); await Shot(dir, "b2_sparks"); }
            await Frames(24);
        }
        // two pulls of the trigger a twelfth of a second apart are two shots
        int rounds = Game.ShotsFired;
        _player.Gun.Fire();
        await Frames(5);
        _player.Gun.Fire();
        GD.Print($"TURRET TEST: {(Game.ShotsFired == rounds + 2 ? "the pistol fires as fast as it is clicked" : "FAILED rapid fire")}  {Game.ShotsFired - rounds} of 2");
        int fired = turret.ShotsFired;
        await Frames(90);
        GD.Print($"TURRET TEST: {(turret.Hp == 0 && turret.ShotsFired == fired ? "three pistol rounds killed it, and it stopped firing" : "FAILED")}  hp={turret.Hp} rounds used={Game.ShotsFired}");
        await Shot(dir, "c_dead");
        Go(74.6f, 21f, -90, 30, 0, true);
        await Frames(20);
        turret.Sparks(34);
        await Frames(6);
        await Shot(dir, "c2_sparks_close");
        await Frames(8);
        await Shot(dir, "c3_sparks_later");

        // a lump of concrete does for the next one in a single throw
        _player.Gun.SetDrawn(false);
        Go(33f, 42.5f, 180, 0, 0, false);
        await Frames(20);
        var second = _world.Turrets.TryGetValue(1, out var t1) ? t1 : null;
        if (second == null) { GD.Print("TURRET TEST: FAILED, no second turret"); return; }
        for (int i = 0; i < 4 && second.Hp > 0; i++)
        {
            Game.Health = 100;
            Game.Take(Items.All["chunk"]);
            EndInspect();
            AimAt(second.Eye + Vector3.Up * (0.75f + 0.25f * i));
            await Frames(i == 0 ? 25 : 4);
            if (i == 0)
            {
                await Shot(dir, "d0_concrete_in_hand");
                GD.Print($"TURRET TEST: {(_player.InHand?.Id == "chunk" && Game.State == GameState.Playing ? "concrete went into the hand when picked up, and is carried while aiming" : "FAILED to hold")}");
                // a real left click throws it
                int had = Game.Counts.TryGetValue("chunk", out int nn) ? nn : 0;
                Input.MouseMode = Input.MouseModeEnum.Captured;
                _Input(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });
                int has = Game.Counts.TryGetValue("chunk", out int mm) ? mm : 0;
                GD.Print($"TURRET TEST: {(has == had - 1 ? "left click throws what is in the hand" : "FAILED: click did not throw")}  {had} -> {has}");
            }
            else ThrowHeld();
            if (i == 0) { await Frames(10); await Shot(dir, "d_concrete_thrown"); }
            await Until(() => second.Hp == 0, 2.5);
        }
        GD.Print($"TURRET TEST: {(second.Hp == 0 ? "a thrown lump of concrete destroyed a turret" : "FAILED")}  hp={second.Hp}");
        await Frames(30);
        await Shot(dir, "e_smashed");

        // and being shot to nothing puts you back in the cell
        Game.Health = 100;
        Hurt(500, Vector3.Zero);
        await Frames(10);
        var home = Map.Center(Map.StartCell.X, Map.StartCell.Y, Map.StartCell.Z);
        GD.Print($"DEATH TEST: {(Game.Deaths == 1 && Game.Health == 100 && _player.GlobalPosition.DistanceTo(home) < 2 ? "woke up in the cell again, still carrying everything" : "FAILED")}  carried={Game.Counts.Values.Sum()}");
    }

    async Task RunSaveTest()
    {
        const int slot = 3;
        bool hadSlot = SaveGame.Exists(slot);
        string keep = hadSlot ? FileAccess.GetFileAsString(SaveGame.Path(slot)) : null;

        Game.Take(Items.All["pistol"]);
        EndInspect();
        Game.Take(Items.All["ammobox"]);
        EndInspect();
        Game.Take(Items.All["book_zeno"]);
        EndInspect();
        var pickup = _world.Pickups.Values.First();
        int takenId = pickup.Spawn.Id;
        _world.Taken.Add(takenId);
        _world.DoorStates[new Vector3I(13, 2, 0)] = (false, -1);
        Go(42.4f, 30, 90, 10, 1, true);
        _player.Gun.SetDrawn(true);
        await Frames(30);
        _player.Gun.Fire();
        await Frames(30);
        var pos = _player.GlobalPosition;
        bool saved = Save(slot, "The save test");
        bool named = SaveGame.NameOf(slot) == "The save test" && Save(slot) && SaveGame.NameOf(slot) == "The save test";
        string described = SaveGame.Describe(slot);

        StartGame(null);                       // a new game wipes everything
        bool wiped = Game.Order.Count == 0 && !Game.HasPistol && _world.Taken.Count == 0;
        await Frames(10);
        StartFromSlot(slot, false);            // and the save brings it back
        await Frames(30);
        bool ok = saved && named && wiped
            && _player.GlobalPosition.DistanceTo(pos) < 0.05f
            && Mathf.Abs(Mathf.Wrap(_player.RotationDegrees.Y - 90, -180, 180)) < 0.5f
            && Mathf.Abs(Mathf.RadToDeg(_player.Pitch) - 10) < 0.5f
            && _player.TorchOn && _player.Gun.Drawn
            && Game.HasPistol && Game.Loaded == Gun.MagSize - 1 && Game.Reserve == 12
            && Game.Order.Count == 3 && Game.Counts["book_zeno"] == 1
            && _world.Taken.Contains(takenId)
            && _world.DoorStates.TryGetValue(new Vector3I(13, 2, 0), out var door) && !door.open && door.sign == -1
            && !_world.Pickups.ContainsKey(takenId);
        GD.Print($"SAVE TEST: {(ok ? "saved, wiped by a new game, and restored exactly" : "FAILED")}  [{described}]  pos={_player.GlobalPosition} loaded={Game.Loaded} reserve={Game.Reserve} items={Game.Order.Count} taken={_world.Taken.Count}");
        await Shot(OS.GetCmdlineUserArgs().First(a => a.StartsWith("--shots=")).Substring(8), "restored");

        if (hadSlot)
        {
            using var f = FileAccess.Open(SaveGame.Path(slot), FileAccess.ModeFlags.Write);
            f.StoreString(keep);
        }
        else SaveGame.Delete(slot);
    }

    /// <summary>Two copies of the game on one machine: the host acts, the guest checks that it saw it happen.</summary>
    async void RunNetTest(string dir, bool host)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir);
        string who = host ? "HOST" : "GUEST";
        for (int i = 0; i < 1800 && (Session == null || Net.PeerCount == 0); i++) await Frames(1);
        if (Session == null || Net.PeerCount == 0)
        {
            GD.Print($"NET TEST {who}: FAILED, never connected");
            GetTree().Quit();
            return;
        }
        _hud.SkipIntro();
        await Frames(60);
        GD.Print($"NET TEST {who}: {(Game.HasPistol && Game.Counts.GetValueOrDefault("pistol") == 1 && Game.Loaded + Game.Reserve == Game.KitRounds ? "started with a pistol and twenty rounds" : "FAILED the starting kit")}  loaded={Game.Loaded} reserve={Game.Reserve}");
        if (host)
        {
            _player.SetTorch(true, false);
            // pick up the book in the cell, open and shut a door, fire a shot, then walk out into the hall
            var book = _world.Pickups.Values.First(p => p.Spawn.Cell == Map.StartCell);
            int id = book.Spawn.Id;
            book.Interact(_player);
            EndInspect();
            await Frames(30);
            var door = _world.Doors[new Vector3I(17, 6, 0)];
            door.Interact(_player);
            await Frames(120);
            Game.Take(Items.All["pistol"]);
            EndInspect();
            _player.Gun.SetDrawn(true);
            await Frames(40);
            _player.Gun.Fire();
            await Frames(20);
            Input.ActionPress("forward");
            await Frames(70);
            Input.ActionRelease("forward");
            _player.Teleport(new Vector3(18.4f, 0, 21), 90, 0);
            // shoot the other player once, and throw a can past them
            await Until(() => Net.Mate != null && Net.Mate.GlobalPosition.DistanceTo(_player.GlobalPosition) < 6, 20);
            await Frames(40);
            if (Net.Mate != null) AimAt(Net.Mate.GlobalPosition + Vector3.Up * 1.2f);
            await Frames(6);
            _player.Gun.Fire();
            await Frames(30);
            Game.Take(Items.All["can"]);
            EndInspect();
            Discard(Items.All["can"], true);
            ThrowBreaker(System.Array.IndexOf(Power.BoxOrder, Power.LaserA));
            Net.Post("a line from the host\n");
            for (int i = 0; i < 4; i++) { Net.SendTone(); await Frames(12); }
            GD.Print($"NET TEST HOST: acted (took item {id}), guest poses received={Net.PosesReceived} others in the building={Net.Others.Count()} peers={Net.PeerCount}");
            // wait for the guest's pickup itself, not for a number of frames: the two instances run at different rates
            await Until(() => Net.TakesReceived >= 1, 90);
            GD.Print($"NET TEST HOST: {(Net.PosesReceived > 20 && Net.TakesReceived == 1 ? "saw the guest move and take something" : "FAILED to see the guest")}  takes from guest={Net.TakesReceived}");
            await Until(() => Net.Board.Any(l => l.EndsWith("and one back")), 20);
            GD.Print($"NET TEST HOST: pieces of the guest's voice that arrived={Net.VoiceHeard} (none is right when the guest has no window and so no microphone)");
            bool named = Net.Names.Values.SingleOrDefault() == "A guest with a name" && Net.Board.Contains("A guest with a name:  and one back") && Net.Board.Contains("Host  Tester:  a line from the host");
            GD.Print($"NET TEST HOST: {(named ? "knows what the guest is called, and has both lines on the board" : "FAILED the names and the board")}  names=[{string.Join("|", Net.Names.Values)}] board=[{string.Join(" / ", Net.Board)}]");
        }
        else
        {
            // stand in the hall looking back at the cell, where the host is
            _player.Teleport(new Vector3(15.6f, 0, 21.2f), -90, -4);
            _player.SetTorch(true, false);
            _world.UpdateAround(_player.GlobalPosition, true);
            for (int i = 0; i < 6; i++)
            {
                await Frames(55);
                await Shot(dir, $"guest_{i}");
            }
            await Until(() => Net.TakesReceived >= 1 && Net.DoorEvents >= 1 && Net.ShotsHeard >= 2 && Net.PosesReceived > 20 && Net.HitsTaken >= 1 && _world.Dropped.Count >= 1 && Net.BreakerEvents >= 1, 60);
            bool sawBook = !_world.Pickups.Values.Any(p => p.Spawn.Cell == Map.StartCell) && Net.TakesReceived == 1;
            bool ok = Net.PosesReceived > 20 && Net.Mate != null && sawBook && Net.DoorEvents >= 1 && Net.ShotsHeard >= 1;
            bool fought = Net.HitsTaken >= 1 && Game.Health < 100 && Net.ThrowsSeen >= 1 && _world.Dropped.Count >= 1;
            GD.Print($"NET TEST GUEST: {(Net.BreakerEvents >= 1 && !_world.Breakers[Power.LaserA] ? "saw the host throw a breaker" : "FAILED to see the breaker thrown")}");
            GD.Print($"NET TEST GUEST: {(fought ? "was shot by the host, and saw the can they threw land" : "FAILED the shooting and throwing part")}  hits={Net.HitsTaken} health={Game.Health:0} throws={Net.ThrowsSeen} lying about={_world.Dropped.Count}");
            GD.Print($"NET TEST GUEST: {(ok ? "saw the host move, take the book, work a door and fire" : "FAILED")}  poses={Net.PosesReceived} takes={Net.TakesReceived} doors={Net.DoorEvents} shots={Net.ShotsHeard} others in the building={Net.Others.Count()} peers={Net.PeerCount} seat={Net.Seat}");
            Net.ForceTalk = true;
            await Frames(90);
            Net.ForceTalk = false;
            GD.Print($"NET TEST GUEST: {(Net.VoiceHeard == 20 ? "heard the host's voice arrive" : "FAILED to hear the host")}  pieces={Net.VoiceHeard} microphone='{Net.MicDevice}' of [{string.Join("|", AudioServer.GetInputDeviceList())}] mic frames={Net.MicFrames}");
            OpenBoard();
            bool boardUp = Game.State == GameState.Board && _hud.BoardOpen;
            await Shot(dir, "guest_board");
            CloseBoard();
            Net.Post("and one back");
            bool named = Net.NameOf(1) == "Host  Tester" && Net.Board.Contains("Host  Tester:  a line from the host") && boardUp && Game.State == GameState.Playing;
            GD.Print($"NET TEST GUEST: {(named ? "knows what the host is called, read their line on the board and wrote one back" : "FAILED the names and the board")}  names=[{string.Join("|", Net.Names.Values)}] board=[{string.Join(" / ", Net.Board)}]");
            // and the other direction: the guest takes something, the host should lose it too
            var mine = _world.Pickups.Values.FirstOrDefault();
            if (mine != null)
            {
                mine.Interact(_player);
                EndInspect();
            }
            await Frames(60);
            bool saveRefused = !Save(1);
            GD.Print($"NET TEST GUEST: saving as a guest is {(saveRefused ? "refused, as it should be" : "ALLOWED, which is wrong")}");
        }
        await Frames(30);
        GetTree().Quit();
    }
}
