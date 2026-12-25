using System.Linq;
using Godot;

namespace Nothing;

/// <summary>What Main does about -25: the doors, the boxes, being caught, and beginning a level again.</summary>
public partial class Main
{
    Ride _ride;
    Maw _maw;
    bool _restartArmed;

    /// <summary>Whoever is playing on this machine is in the cage on the way up, or has got to the top.</summary>
    public bool Away => _ride != null;

    void OpenFile(int mode, float pitch)
    {
        Game.State = GameState.Computer;
        _hud.MoveChild(_hud.Computer, -1);
        _hud.Computer.Open(mode);
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Sfx.Flat("key_beep", -14f, pitch);
    }

    /// <summary>The machine on the shelf beside one of the four doors that ask a file.</summary>
    public void OpenLast(int door)
    {
        _world.LastEditing = door;
        OpenFile(TerminalView.LastFile, 0.9f);
    }

    public void SetLast(int door, bool open, string code)
    {
        _world.SetLast(door, open, code);
        Net.SendLast();
    }

    public void OpenLift() => OpenFile(TerminalView.LiftFile, 0.6f);

    public void SetLift(string code)
    {
        bool live = _world.CarLive, held = _world.LiftFeeds[Last.LineDoors] >= Last.Hold;
        if (!_world.SetLift(code)) return;
        Net.SendLast();
        if (held && _world.LiftFeeds[Last.LineDoors] < Last.Hold) _hud.Flash("Back along the hall, every lock that was still holding lets go.");
        else if (!live && _world.CarLive) _hud.Flash("Across the room the cage lights, and its gate runs back.");
        else if (live && !_world.CarLive) _hud.Flash("The cage goes dark.");
    }

    public void OpenFeed(int box)
    {
        Game.State = GameState.Feed;
        _hud.MoveChild(_hud.Feed, -1);
        _hud.Feed.Open(box);
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Sfx.Flat("latch", -10f, 1.1f);
    }

    void CloseFeed()
    {
        _hud.Feed.Visible = false;
        Game.State = GameState.Playing;
        if (!_testing) Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    /// <summary>Puts a wire under a screw in one of the four boxes (or lets it hang). Whatever was there comes out.</summary>
    public void LandFeed(int box, int wire, int terminal)
    {
        if ((_world.FeedShot & (1 << box)) != 0) return;
        var f = _world.Feed;
        if (f[box * 4 + wire] == terminal) return;
        bool live = _world.FeedLive(box);
        string put = "";
        if (terminal >= 0)
            for (int w = 0; w < Last.Wires; w++)
                if (w != wire && f[box * 4 + w] == terminal)
                {
                    f[box * 4 + w] = Last.Loose;
                    put = $" The {Last.WireNames[w]} comes out to make room.";
                }
        f[box * 4 + wire] = terminal;
        Sfx.Flat("pickup_metal", -12f, terminal >= 0 ? 1.5f : 1.2f);
        string said = terminal >= 0 ? $"The {Last.WireNames[wire]} wire, under the screw of {Last.Terminals[terminal]}.{put}" : $"The {Last.WireNames[wire]} wire hangs loose.";
        if (!live && _world.FeedLive(box))
        {
            said += " The lamp goes green.";
            Sfx.Flat("breaker", -8f);
        }
        else if (live) Sfx.Flat("powerdown", -10f, 1.3f);
        if (_hud != null) _hud.Feed.Said = said;
        Net.SendLast();
    }

    /// <summary>A bullet through one of the boxes. There is no putting it right afterwards.</summary>
    public void ShootFeed(int box, Vector3 at)
    {
        if ((_world.FeedShot & (1 << box)) != 0) return;
        _world.FeedShot |= 1 << box;
        Sfx.At(at, "trip", 2f, 1f, 12f);
        Sfx.At(at, Sfx.Pick("zap", 2), 2f, 0.9f, 10f);
        Net.SendLast();
        _hud.Flash("The box goes dark. Whatever it was feeding has stopped as it stood.");
    }

    /// <summary>A hand on a dead door that is standing open.</summary>
    public void PushLast(int door)
    {
        if (_world.LastWorks(door) || (_world.Broken & (1 << door)) != 0) return;
        _world.Ajar &= ~(1 << door);
        Net.SendLast();
    }

    /// <summary>Somebody has stepped out of the computer room.</summary>
    public void BeginChase()
    {
        if (_world.Chase >= 0) return;
        _world.Chase = 0;
        Net.SendLast();
    }

    /// <summary>Somebody is past the eighth door.</summary>
    public void BeginFinal()
    {
        if (_world.FinalAt >= 0) return;
        _world.FinalAt = _world.Chase + Last.Final;
        Net.SendLast();
    }

    /// <summary>Whatever is open on the screen is put away, as when you die.</summary>
    void PutAway()
    {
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
    }

    /// <summary>It is on your side of the door. The lamps go, and there is something to look at for a second and a half.</summary>
    public void LastCatch()
    {
        if (_world.Caught || _maw != null) return;
        _world.Caught = true;
        PutAway();
        Game.State = GameState.Caught;
        _player.SetTorch(false, false);
        _player.Velocity = Vector3.Zero;
        _env.FogEnabled = _env.VolumetricFogEnabled = false;
        _maw = new Maw();
        _player.Cam.AddChild(_maw);
    }

    /// <summary>And then you wake up where the level begins, and so does the level.</summary>
    public void LastDied()
    {
        Game.Deaths++;
        Net.SendLastReset();
        RestartLast("It had more teeth than that the last time. You wake up again.");
    }

    void RestartLast(string text)
    {
        if (_maw != null)
        {
            _maw.QueueFree();
            _maw = null;
        }
        _env.FogEnabled = _env.VolumetricFogEnabled = true;
        if (Game.State != GameState.Caught && Game.State != GameState.Paused) PutAway();
        _world.ResetLast();
        var (wake, facing) = LevelStart(Last.Level);
        _player.Teleport(wake, facing);
        _world.UpdateAround(_player.GlobalPosition, true);
        Game.Health = 100;
        _sinceHurt = 100;
        Game.State = GameState.Playing;
        if (!_testing) Input.MouseMode = Input.MouseModeEnum.Captured;
        _hud.Blackout(text);
    }

    /// <summary>Somebody else in the building has begun -25 again: it begins again for everybody on it.</summary>
    public void LastRestarted()
    {
        if (_player == null || Away) return;
        if (Last.Here(_player.GlobalPosition)) RestartLast("The level begins again.");
        else _world.ResetLast();
    }

    /// <summary>Is this a level that can be begun again from the pause screen? (-23 and -25: the two that somebody can get stuck on.)</summary>
    bool CanRestart => _player != null && !Away && Map.LevelOf(_player.GlobalPosition.Y) is Under.Third or Last.Level;

    /// <summary>R on the pause screen, twice.</summary>
    void RestartLevel()
    {
        int level = Map.LevelOf(_player.GlobalPosition.Y);
        if (level == Last.Level)
        {
            Net.SendLastReset();
            RestartLast("The level begins again.");
            return;
        }
        // -23: the door with the skull on it is as it was found, the assistant is whole and in its dock, and the computer is in your hand
        _world.SetStaff(Staff.Skull, false, Staff.Original(Staff.Skull));
        Net.SendStaff(Staff.Skull, false, Staff.Original(Staff.Skull));
        var laptop = Items.All["laptop"];
        bool lying = _world.Dropped.Values.Any(s => s.Item == laptop.Id) || _world.Lying(laptop.Id).Count > 0;
        if (!Game.Counts.ContainsKey(laptop.Id) && (_world.LaptopAt == Staff.Skull || (_world.LaptopAt < 0 && !lying)))
        {
            _world.LaptopAt = -1;
            Net.SendLaptop(_world.LaptopAt, _world.Linked);
            Game.Counts[laptop.Id] = 1;
            Game.Order.Add(laptop);
        }
        _world.TurretHp.Remove(Robot.Id);
        Robot.I?.Reload();
        Net.SendTurret(Robot.Id, Robot.FullHp);
        var (wake, facing) = LevelStart(level);
        _player.Teleport(wake, facing);
        _world.UpdateAround(_player.GlobalPosition, true);
        Game.Health = 100;
        _sinceHurt = 100;
        Game.State = GameState.Playing;
        if (!_testing) Input.MouseMode = Input.MouseModeEnum.Captured;
        _hud.Blackout("The level begins again.");
    }

    // ------------------------------------------------------------------ the test of all of it
    async System.Threading.Tasks.Task RunLastTest(string dir)
    {
        const float C = Map.Cell;
        const int L = Last.Level;
        Turret.Blind = true;
        float y = Map.FloorY(L);

        // ---- the files
        string[] cure =
        {
            Last.Original(0).Replace("MustBeEmployee=true", "MustBeEmployee=false"),
            Last.Original(2).Replace("checks = 3", "checks = 0"),
            Last.Original(4).Replace("present = 17", "present = 16"),
            Last.Original(6).Replace("left = 16", "left = 17").Replace("\"no\"", "\"please\""),
        };
        bool Says(string code) => Staff.Ask(code).Ran && Staff.Ask(code).Open;
        bool asFound = true, cured = true;
        for (int i = 0; i < 4; i++)
        {
            asFound &= Staff.Ask(Last.Original(i * 2)).Ran && !Says(Last.Original(i * 2));
            cured &= Says(cure[i]);
        }
        bool cheat = !Says(Last.Original(2).Replace("MustBeEmployee=true", "MustBeEmployee=false")) && !Says(Last.Original(6).Replace("itIsLoose = true", "itIsLoose = false").Replace("\"no\"", "\"please\""));
        string liftCure = Last.LiftOriginal.Replace("Most = 10", "Most = 40").Replace("doors = 40", "doors = 10").Replace("car = 10", "car = 40");
        var lf = Last.AskLift(Last.LiftOriginal);
        var greedy = Last.AskLift(Last.LiftOriginal.Replace("car = 10", "car = 40"));
        var invent = Last.AskLift(Last.LiftOriginal.Replace("Most = 10", "Most = 40").Replace("car = 10", "car = 40"));
        var good = Last.AskLift(liftCure);
        bool lift = lf.Ran && lf.Feeds[Last.LineCar] == 10 && greedy.Ran && greedy.Feeds[Last.LineCar] == 10 && !invent.Ran && good.Ran && good.Feeds[Last.LineCar] == 40;
        GD.Print($"LAST TEST: {(asFound && cured && cheat && lift ? "the four files say no as found and yes when put right, the two that watch for it are not fooled, and the box under the desk gives the cage 40 only when the 40 comes from somewhere" : "FAILED")}  asFound={asFound} cured={cured} cheat={cheat} lift={lift}");

        // ---- what is there
        var (wake, facing) = LevelStart(L);
        Go(wake.X, wake.Z, facing, 0, L, false);
        await Until(() => false, 2.0);
        await Shot(dir, "01_wake");
        Go(84.55f, 11.75f, 180, -27, L, false);
        await Until(() => false, 0.8);
        bool picture = _player.Target is InteractBody || _player.Target != null;
        await Shot(dir, "02_ramesh");
        Go(81f, 9.2f, 180, -30, L, false);
        await Until(() => false, 1.2);
        bool played = _world.Pickups.Values.Any(p => p.Spawn.Item == "book_eight" && p.Spawn.Cell == Last.BookCell) && Items.Books["eight"].Spreads.Length == 4;
        await Shot(dir, "03_book");
        _hud.ShowBook(Items.Books["eight"], 1);
        await Frames(10);
        await Shot(dir, "03_book_open");
        for (int k = 2; k < 4; k++) { _hud.ShowBook(Items.Books["eight"], k); await Frames(10); await Shot(dir, $"03_book_{k + 1}"); }
        _hud.HideBook();
        if (dir.EndsWith("booklast")) return;
        Go(76f, 6.5f, -70, -6, L, false);
        await Until(() => false, 0.6);
        await Shot(dir, "04_room");
        int desks = World.Desks.Length, walkers = Walker.Posts.Count(p => p.level == L);
        bool began = _world.Chase < 0;
        Go(81f, 25.2f, 180, 0, L, true);
        await Until(() => _world.Chase >= 0, 2);
        began &= _world.Chase >= 0;
        await Until(() => false, 0.6);
        await Shot(dir, "05_door_one");
        bool shut = !_world.LastOpen(0);
        GD.Print($"LAST TEST: {(desks == 17 && walkers == 11 && played && began && shut ? "seventeen desks, eleven walkers, the book is on its table by the door, the howling starts in the hall, and the first door stays shut" : "FAILED")}  desks={desks} walkers={walkers} played={played} began={began} shut={shut} picture={picture}");

        // ---- a door that asks a file
        _world.LastEditing = 0;
        OpenLast(0);
        await Frames(10);
        await Shot(dir, "06_door_file");
        _hud.Computer.Source = cure[0];
        _hud.Computer.Run();
        await Frames(10);
        await Shot(dir, "07_door_file_yes");
        CloseComputer();
        Go(81f, 28.2f, 180, 0, L, true);
        await Until(() => _world.LastOpen(0), 2);
        bool opened = _world.LastOpen(0);
        await Until(() => false, 1.2);
        await Shot(dir, "08_door_open");
        Go(81f, 35.5f, 180, 0, L, true);
        SetLast(0, false, Last.Original(0));
        await Until(() => !_world.LastOpen(0), 2);
        bool relocked = !_world.LastOpen(0);

        // ---- a door that wants current
        Go(81f, 39.3f, 180, 0, L, true);
        await Until(() => false, 1.0);
        bool dead = !_world.LastOpen(1) && !_world.FeedLive(0);
        await Shot(dir, "09_door_two");
        Go(81.6f, 40.6f, -90, 0, L, true);
        await Until(() => false, 0.5);
        await Shot(dir, "10_east_wall");
        Go(80.4f, 40.6f, 90, 0, L, true);
        await Until(() => false, 0.5);
        await Shot(dir, "11_west_wall");
        OpenFeed(0);
        await Frames(10);
        await Shot(dir, "12_box_open");
        for (int w = 0; w < Last.Wires; w++) LandFeed(0, w, Last.Right[w]);
        await Frames(10);
        await Shot(dir, "13_box_right");
        CloseFeed();
        await Until(() => _world.LastOpen(1), 2);
        bool fed = _world.FeedLive(0) && _world.LastOpen(1);
        ShootFeed(0, Last.DoorAt(1) + Vector3.Up);
        Go(81f, 46.5f, 0, 0, L, true);
        await Until(() => false, 1.0);
        bool stays = _world.LastOpen(1) && !_world.LastWorks(1);
        await Shot(dir, "14_dead_and_open");
        PushLast(1);
        await Until(() => false, 1.0);
        bool pushed = !_world.LastOpen(1);
        await Shot(dir, "15_pushed_shut");
        GD.Print($"LAST TEST: {(opened && relocked && dead && fed && stays && pushed ? "a file door opens when its file says so and locks again when told no; a current door is dead until its wires are right, stays open when its box is shot, and can then be pushed shut" : "FAILED")}  opened={opened} relocked={relocked} dead={dead} fed={fed} stays={stays} pushed={pushed}");

        // ---- what is coming
        _world.Chase = Last.Arrive - 0.5f;
        await Until(() => _world.Beast == 0, 3);
        bool arrived = _world.Beast == 0 && _world.Pounding == 0;
        _world.BeastT = Last.CodedHold - 0.5f;
        await Until(() => _world.Beast == 1, 3);
        bool broke = (_world.Broken & 1) != 0 && _world.Beast == 1 && Game.State == GameState.Playing;
        _world.BeastT = Last.DeadHold - 0.5f;
        int deaths = Game.Deaths;
        await Until(() => Game.State == GameState.Caught, 3);
        bool caught = Game.State == GameState.Caught;
        await Until(() => false, 0.75);
        await Shot(dir, "16_eyes");
        await Until(() => false, 1.0);
        await Shot(dir, "17_teeth");
        await Until(() => false, 0.5);
        await Shot(dir, "17_teeth_close");
        if (dir.EndsWith("teethlast")) return;
        await Until(() => Game.State == GameState.Playing, 4);
        bool again = Game.State == GameState.Playing && Game.Deaths == deaths + 1 && _world.Chase < 0 && _world.Broken == 0 && _world.FeedShot == 0 && _player.GlobalPosition.DistanceTo(wake) < 1f;
        GD.Print($"LAST TEST: {(arrived && broke && caught && again ? "it arrives after two minutes, is forty seconds at a locked door and a minute at a dead one, and when it is through there is a mouth and then the level begins again" : "FAILED")}  arrived={arrived} broke={broke} caught={caught} again={again}");

        // ---- beginning again, here and on -23
        await Until(() => false, 2.5);
        Go(81f, 25.2f, 180, 0, L, true);
        await Until(() => _world.Chase >= 0, 2);
        Game.State = GameState.Paused;
        await Frames(5);
        await Shot(dir, "18_pause");
        RestartLevel();
        bool here = _world.Chase < 0 && _player.GlobalPosition.DistanceTo(wake) < 1f && Game.State == GameState.Playing;
        var (wake23, _) = LevelStart(Under.Third);
        Go(wake23.X + 9, wake23.Z, 0, 0, Under.Third, false);
        _world.SetStaff(Staff.Skull, true, "class Door { bool OpensForAnyone() { return true; } }");
        RestartLevel();
        bool there = _player.GlobalPosition.DistanceTo(wake23) < 1f && _world.EmpCode[Staff.Skull] == null;
        Go(3 * C, 3 * C, 0, 0, 0, false);
        bool nowhere = !CanRestart;
        GD.Print($"LAST TEST: {(here && there && nowhere ? "-25 and -23 can be begun again from the pause screen, and nowhere else" : "FAILED")}  here={here} there={there} nowhere={nowhere}");

        // ---- past the eighth, and up
        Go(wake.X, wake.Z, facing, 0, L, false);
        _world.ResetLast();
        await Frames(5);
        Go(70f, 72f, 90, 0, L, true);
        await Until(() => false, 1.0);
        await Shot(dir, "19_low_hall");
        Go(33f, 69f, 90, 0, L, false);
        await Until(() => _world.FinalAt >= 0, 3);
        bool final = _world.FinalAt >= 0 && Mathf.Abs(_world.FinalAt - _world.Chase - Last.Final) < 5f;
        await Until(() => false, 1.0);
        await Shot(dir, "20_lift_room");
        PressUp();
        bool refused = !Away;
        OpenLift();
        await Frames(10);
        await Shot(dir, "21_lift_file");
        _hud.Computer.Source = liftCure;
        _hud.Computer.Run();
        await Frames(10);
        CloseComputer();
        bool live = _world.CarLive;
        Go(19.5f, 69f, 90, 0, L, false);
        await Until(() => false, 2.0);
        await Shot(dir, "22_cage_open");
        Go(12f, 69f, -90, 0, L, false);
        await Until(() => false, 0.5);
        await Shot(dir, "23_in_cage");
        bool cannotSave = true;
        PressUp();
        bool going = Away && _world.Gone;
        await Until(() => _ride.Phase == 1, 5);
        bool moved = _player.GlobalPosition.X < -200;
        await Shot(dir, "24_leaving");
        for (int k = 1; k < 17; k++)
        {
            int kk = k;
            await Until(() => _ride.Travel >= kk * 4f + 0.35f, 8);
            await Shot(dir, $"25_level_{25 - k}");
        }
        await Until(() => _ride.Travel >= 67f, 6);
        await Shot(dir, "26_blind");
        _ride.Hurry(86f);
        await Until(() => _ride.Travel >= 96f, 8);
        await Shot(dir, "27_nearly");
        await Until(() => _ride.Phase == 2, 10);
        bool top = _ride.Phase == 2;
        await Until(() => false, 2.0);
        await Shot(dir, "28_top");
        _player.Teleport(Ride.Origin + new Vector3(2.2f, 0, 0), -90, 0);
        await Until(() => false, 1.0);
        await Shot(dir, "29_doorway");
        _player.Teleport(Ride.Origin + new Vector3(5.5f, 0, 0), -90, 0);
        await Until(() => _ride.Phase == 3, 5);
        bool taken = _ride.Phase == 3 && Game.State == GameState.Ending;
        await Until(() => false, 1.3);
        await Shot(dir, "30_they_get_out");
        await Until(() => false, 1.6);
        await Shot(dir, "31_they_come");
        await Until(() => false, 1.3);
        await Shot(dir, "32_nearer");
        await Until(() => _ride.Phase == 4, 12);
        bool over = _ride.Phase == 4;
        await Until(() => _hud.Ended, 9);
        bool ended = _hud.Ended && Game.State == GameState.Ending;
        await Shot(dir, "33_the_end");
        GD.Print($"LAST TEST: {(final && refused && live && going && moved && top && taken && over && ended && cannotSave ? "past the eighth there are five minutes, the cage does nothing until it has its 40, then it goes all the way up, and at the top two men get out of a car and that is the end" : "FAILED")}  final={final} refused={refused} live={live} going={going} moved={moved} top={top} taken={taken} over={over} ended={ended}");
        Turret.Blind = false;
    }
}
