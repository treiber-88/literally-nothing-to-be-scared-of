using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Nothing;

public enum GameState { Menu, Playing, Inspecting, Inventory, Reading, Paused }

public static class Game
{
    public static GameState State = GameState.Menu;
    public static Main Main;
    public static Hud Hud;
    public static readonly List<ItemDef> Order = new();
    public static readonly Dictionary<string, int> Counts = new();
    public static bool ForceSlam;   // test hook: every doorway slams
    public static int SlamCount;
    public static bool HasPistol;
    public static int Loaded, Reserve, ShotsFired;

    public static void Take(ItemDef def)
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
            if (!HasPistol) { HasPistol = true; Loaded = Gun.MagSize; }
            else Reserve += Gun.MagSize;
        }
        Reserve += def.Rounds;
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
    bool _guest;        // playing in someone else's building: cannot save
    int _slot = 1;      // the slot F5 writes to
    Environment _env;
    int _level;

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
        if (!_testing) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);

        if (shots != null && shots.EndsWith("menu")) ShotMenu(shots);
        else if (shots != null)
        {
            StartGame(null);
            RunShots(shots);
        }
        else if (host) HostGame(0);
        else if (join != null) JoinGame(join);
        else ToMenu("");
        if (mptest != null) RunNetTest(mptest, host);
    }

    // ------------------------------------------------------------------ starting and leaving a game
    void EndSession()
    {
        if (Session != null) Session.QueueFree();
        Session = null;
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
        Game.Order.Clear();
        Game.Counts.Clear();
        Game.HasPistol = false;
        Game.Loaded = Game.Reserve = Game.ShotsFired = 0;
        _guest = guest;

        Session = new Node3D { Name = "Session" };
        AddChild(Session);
        _world = new World();
        Session.AddChild(_world);
        if (data != null)
        {
            foreach (int id in data.Taken) _world.Taken.Add(id);
            foreach (var (key, open, sign) in data.Doors) _world.DoorStates[key] = (open, sign);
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
        }
        else
        {
            var offset = guest ? new Vector3(0.45f, 0, 0.2f) : new Vector3(-0.2f, 0, 0.5f);
            _player.Teleport(Map.Center(Map.StartCell.X, Map.StartCell.Y, Map.StartCell.Z) + offset, 180);
        }
        _level = Map.LevelOf(_player.GlobalPosition.Y);
        _world.UpdateAround(_player.GlobalPosition, true);

        _hud = new Hud();
        Session.AddChild(_hud);
        Session.AddChild(new Ambience());
        Session.AddChild(new Haunt());
        if (resume)
        {
            _hud.SkipIntro();
            _player.SetTorch(data.Torch, false);
            if (data.Drawn) _player.Gun.SetDrawn(true);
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
        _hud?.Flash($"Hosting at {Net.LocalAddress()}. Waiting for the other player.");
    }

    public void JoinGame(string address)
    {
        var err = Net.Join(address);
        _menu.SetStatus(err == Error.Ok ? $"Looking for a game at {address} \u2026" : $"That address cannot be used ({err}).");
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
            When = Time.GetDatetimeStringFromSystem(false, true).Substring(0, 16),
        };
        foreach (var def in Game.Order) d.Order.Add(def.Id);
        foreach (var kv in Game.Counts) d.Counts[kv.Key] = kv.Value;
        d.Taken.AddRange(_world.Taken);
        foreach (var kv in _world.DoorStates) d.Doors.Add((kv.Key, kv.Value.open, kv.Value.sign));
        return d;
    }

    public bool Save(int slot)
    {
        if (_player == null) return false;
        if (_guest)
        {
            _hud.Flash("Only the host can save. This is their building.");
            return false;
        }
        if (!_player.IsOnFloor())
        {
            _hud.Flash("Not while falling.");
            return false;
        }
        bool ok = SaveGame.Write(slot, Snapshot());
        if (ok) _slot = slot;
        _hud.Flash(ok ? $"Saved to slot {slot}." : "The save could not be written.");
        return ok;
    }

    string PauseText()
    {
        string t = "Paused\n\nEsc   resume";
        if (_guest) t += "\n\n(Only the host can save.)";
        else
            for (int i = 1; i <= SaveGame.Slots; i++)
                t += $"\n{i}   save to slot {i}   ({SaveGame.Describe(i)})";
        t += "\n\nQ   leave to the main menu";
        if (Net.Hosting) t += $"\n\nHosting at {Net.LocalAddress()}, port {Net.Port}. " + (Net.PeerCount > 0 ? "The other player is here." : "Nobody has joined yet.");
        else if (Net.Joined) t += "\n\nPlaying in the host's building.";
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
        // the lower level is darker and the air is thicker
        float depth = Mathf.Clamp(-_player.GlobalPosition.Y / Map.Drop, 0, 1);
        _env.AmbientLightEnergy = Mathf.Lerp(0.085f, 0.055f, depth);
        _env.FogDensity = Mathf.Lerp(0.020f, 0.030f, depth);
        _env.VolumetricFogDensity = Mathf.Lerp(0.024f, 0.036f, depth);

        int level = Map.LevelOf(_player.GlobalPosition.Y);
        if (level != _level && Mathf.Abs(_player.GlobalPosition.Y - Map.FloorY(level)) < 0.4f)
        {
            _level = level;
            _hud.ShowTitle(Map.Names[level]);
        }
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
        if (ev is InputEventMouseButton click)
        {
            if (click.Pressed && click.ButtonIndex == MouseButton.Left && Game.State == GameState.Playing && Input.MouseMode == Input.MouseModeEnum.Captured)
                _player.Gun.Fire();
            return;
        }
        if (ev is not InputEventKey k || !k.Pressed || k.Echo) return;
        var key = k.PhysicalKeycode;
        bool handled = true;

        switch (Game.State)
        {
            case GameState.Playing:
                if (key == Key.Escape) { Game.State = GameState.Paused; _hud.SetPauseText(PauseText()); Input.MouseMode = Input.MouseModeEnum.Visible; }
                else if (key == Key.F5) Save(_slot);
                else if (key == Key.E) _player.Target?.Interact(_player);
                else if (key == Key.Tab || key == Key.I) OpenInventory();
                else if (key == Key.F) _player.SetTorch(!_player.TorchOn);
                else if (key == Key.Q || key == Key.Key1)
                {
                    if (Game.HasPistol) _player.Gun.SetDrawn(!_player.Gun.Drawn);
                    else _hud.Flash("You have nothing to draw.");
                }
                else if (key == Key.R) _player.Gun.Reload();
                else handled = false;
                break;
            case GameState.Paused:
                if (key == Key.Escape) { Game.State = GameState.Playing; Input.MouseMode = Input.MouseModeEnum.Captured; }
                else if (key >= Key.Key1 && key <= Key.Key3)
                {
                    if (Save((int)(key - Key.Key1) + 1)) _hud.SetPauseText(PauseText());
                }
                else if (key == Key.Q)
                {
                    Net.Close();
                    ToMenu("");
                }
                else handled = false;
                break;
            case GameState.Inspecting:
                if (key == Key.E || key == Key.Escape || key == Key.Tab) EndInspect();
                else if (key == Key.R) OpenBook();
                else handled = false;
                break;
            case GameState.Inventory:
                if (key == Key.Tab || key == Key.Escape || key == Key.I) CloseInventory();
                else if (key == Key.E || key == Key.Enter) InspectSelected();
                else handled = false;
                break;
            case GameState.Reading:
                if (key == Key.A || key == Key.Left) TurnPage(-1);
                else if (key == Key.D || key == Key.Right) TurnPage(1);
                else if (key == Key.R || key == Key.E || key == Key.Escape) CloseBook();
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
        GetTree().Quit();
    }

    /// <summary>Save, change everything, load, and check that what comes back is what was saved.</summary>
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
        bool saved = Save(slot);
        string described = SaveGame.Describe(slot);

        StartGame(null);                       // a new game wipes everything
        bool wiped = Game.Order.Count == 0 && !Game.HasPistol && _world.Taken.Count == 0;
        await Frames(10);
        StartFromSlot(slot, false);            // and the save brings it back
        await Frames(30);
        bool ok = saved && wiped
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
            GD.Print($"NET TEST HOST: acted (took item {id}), guest poses received={Net.PosesReceived} mate={(Net.Mate != null)}");
            // wait for the guest's pickup itself, not for a number of frames: the two instances run at different rates
            await Until(() => Net.TakesReceived >= 1, 90);
            GD.Print($"NET TEST HOST: {(Net.PosesReceived > 20 && Net.TakesReceived == 1 ? "saw the guest move and take something" : "FAILED to see the guest")}  takes from guest={Net.TakesReceived}");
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
            await Until(() => Net.TakesReceived >= 1 && Net.DoorEvents >= 1 && Net.ShotsHeard >= 1 && Net.PosesReceived > 20, 60);
            bool sawBook = !_world.Pickups.Values.Any(p => p.Spawn.Cell == Map.StartCell) && Net.TakesReceived == 1;
            bool ok = Net.PosesReceived > 20 && Net.Mate != null && sawBook && Net.DoorEvents >= 1 && Net.ShotsHeard == 1;
            GD.Print($"NET TEST GUEST: {(ok ? "saw the host move, take the book, work a door and fire" : "FAILED")}  poses={Net.PosesReceived} takes={Net.TakesReceived} doors={Net.DoorEvents} shots={Net.ShotsHeard} mate={(Net.Mate != null)}");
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
