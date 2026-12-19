using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Nothing;

public enum GameState { Playing, Inspecting, Inventory, Reading, Paused }

public static class Game
{
    public static GameState State = GameState.Playing;
    public static Main Main;
    public static Hud Hud;
    public static readonly List<ItemDef> Order = new();
    public static readonly Dictionary<string, int> Counts = new();
    public static bool ForceSlam;   // test hook: every doorway slams
    public static int SlamCount;

    public static void Take(ItemDef def)
    {
        if (!Counts.ContainsKey(def.Id))
        {
            Counts[def.Id] = 0;
            Order.Add(def);
        }
        Counts[def.Id]++;
        Main.BeginInspect(def, true);
    }
}

public partial class Main : Node3D
{
    Player _player;
    Hud _hud;
    World _world;
    ItemDef _inspecting;
    bool _justFound;
    Book _book;
    int _spread;
    bool _testing;

    public override void _Ready()
    {
        Game.Main = this;
        Game.State = GameState.Playing;
        SetupInput();
        SetupAudio();
        Kit.Load();
        Sfx.Holder = new Node { Name = "Sounds" };
        AddChild(Sfx.Holder);
        AddChild(new WorldEnvironment { Environment = MakeEnvironment() });

        string shots = null;
        foreach (var arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--shots=")) shots = arg.Substring(8);

        _world = new World();
        AddChild(_world);
        if (shots != null) _world.DoorStates[new Vector2I(7, 3)] = (true, 1);

        _player = new Player();
        AddChild(_player);
        _player.Teleport(Map.Center(Map.StartCell.X, Map.StartCell.Y) + new Vector3(-0.2f, 0, 0.5f), 180);
        _world.UpdateAround(_player.GlobalPosition, true);

        _hud = new Hud();
        AddChild(_hud);
        AddChild(new Ambience());

        Input.MouseMode = shots != null ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
        if (shots != null) RunShots(shots);
        else DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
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
        if (ev is not InputEventKey k || !k.Pressed || k.Echo) return;
        var key = k.PhysicalKeycode;
        bool handled = true;

        if (key == Key.F11)
        {
            bool full = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
            DisplayServer.WindowSetMode(full ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
        }
        else switch (Game.State)
        {
            case GameState.Playing:
                if (key == Key.Escape) { Game.State = GameState.Paused; Input.MouseMode = Input.MouseModeEnum.Visible; }
                else if (key == Key.E) _player.Target?.Interact(_player);
                else if (key == Key.Tab || key == Key.I) OpenInventory();
                else if (key == Key.F) _player.SetTorch(!_player.TorchOn);
                else handled = false;
                break;
            case GameState.Paused:
                if (key == Key.Escape) { Game.State = GameState.Playing; Input.MouseMode = Input.MouseModeEnum.Captured; }
                else if (key == Key.Q) GetTree().Quit();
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

    async Task Shot(string dir, string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png");
        GD.Print($"SHOT {name}  fps={Engine.GetFramesPerSecond():0}");
    }

    async void RunShots(string dir)
    {
        _testing = true;
        DirAccess.MakeDirRecursiveAbsolute(dir);
        _hud.SkipIntro();
        await Frames(90);
        if (dir.EndsWith("perf"))
        {
            // frame-rate probe, no screenshots: torch-lit doorway, then the examine view
            _player.SetTorch(true, false);
            _player.Teleport(new Vector3(21, 0, 11.4f), 0, -3);
            _world.UpdateAround(_player.GlobalPosition, true);
            await Frames(240);
            GD.Print($"PERF doorway+torch fps={Engine.GetFramesPerSecond():0}");
            Game.Take(Items.All["pistol"]);
            await Frames(240);
            GD.Print($"PERF examine fps={Engine.GetFramesPerSecond():0}");
            EndInspect();
            _player.Teleport(new Vector3(9, 0, 6), -90);
            _world.UpdateAround(_player.GlobalPosition, true);
            await Frames(240);
            GD.Print($"PERF long hall+torch fps={Engine.GetFramesPerSecond():0}");
            GetTree().Quit();
            return;
        }
        var views = new (float x, float z, float yaw, float pitch, bool torch, string name)[]
        {
            (Map.StartCell.X * 3 - 0.2f, Map.StartCell.Y * 3 + 0.6f, 180, -4, false, "01_cell"),
            (9, 6, -90, 0, false, "02_long_hall"),
            (30, 18, 90, -3, true, "03_cellblock_torch"),
            (21, 6.3f, 180, -4, false, "04_door"),
            (39, 45, 60, -5, true, "05_records_torch"),
            (40, 29, 120, -8, true, "06_armoury_torch"),
            (15, 28.5f, 200, -6, false, "07_mess"),
            (3, 30, 0, 0, false, "08_ns_hall"),
            (16.5f, 21, 0, -25, true, "09_cell_inside_torch"),
        };
        foreach (var v in views)
        {
            _player.Teleport(new Vector3(v.x, 0, v.z), v.yaw, v.pitch);
            _player.SetTorch(v.torch, false);
            _world.UpdateAround(_player.GlobalPosition, true);
            await Frames(110);
            await Shot(dir, v.name);
        }

        // door self-test: walk through door (7,3) from north to south with slams forced on
        Game.ForceSlam = true;
        _player.SetTorch(true, false);
        _player.Teleport(new Vector3(21, 0, 8.3f), 180);
        _world.UpdateAround(_player.GlobalPosition, true);
        await Frames(10);
        _player.Teleport(new Vector3(21, 0, 9.6f), 0);
        await Frames(3);
        _player.Teleport(new Vector3(21, 0, 11.4f), 0, -3);
        int before = Game.SlamCount;
        for (int i = 0; i < 240 && Game.SlamCount == before; i++)
        {
            await Frames(1);
            if (i % 6 == 0 && i > 12 && i < 80) await Shot(dir, $"10_slam_{i:000}");
        }
        GD.Print($"SLAM TEST: {(Game.SlamCount > before ? "door slammed behind the player" : "FAILED, door never closed")}");
        await Frames(20);
        await Shot(dir, "11_door_shut");
        Game.ForceSlam = false;

        Game.Take(Items.All["pistol"]);
        await Frames(40);
        await Shot(dir, "12_inspect_pistol");
        EndInspect();
        Game.Take(Items.All["can"]);
        await Frames(40);
        await Shot(dir, "13_inspect_can");
        EndInspect();
        Game.Take(Items.All["book_door"]);
        await Frames(40);
        await Shot(dir, "14_inspect_book");
        OpenBook();
        await Frames(10);
        await Shot(dir, "15_book_p1");
        TurnPage(1);
        await Frames(10);
        await Shot(dir, "16_book_p2");
        CloseBook();
        EndInspect();
        OpenInventory();
        await Frames(10);
        await Shot(dir, "17_inventory");
        GD.Print("SHOTS DONE");
        GetTree().Quit();
    }
}
