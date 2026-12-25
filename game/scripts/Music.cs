using Godot;

namespace Nothing;

/// <summary>
/// The pieces of music, and when each is heard. The title music plays whenever you are not in the building
/// (the title screen and every page off it). The tripod's music plays while you are on its level and it is alive.
/// The third is a few seconds of drums, heard while the thing that runs is on its way to the door to -15.
/// And the song, "The Stairs Only Go Down", from the cage leaving -25 to the end of the credits.
/// </summary>
public partial class Music : Node
{
    public static Music I;

    /// <summary>Test runs: everything is decided as usual, and nothing is played.</summary>
    public bool Mute;

    AudioStreamPlayer _title, _battle, _chase, _run, _song;
    float _titleLevel, _battleLevel, _runLevel, _songLevel;

    /// <summary>The credits are on the screen (after the end, or asked for from the title screen).</summary>
    public bool Credits;
    /// <summary>"The Stairs Only Go Down": all the way up in the cage, what happens at the top, and the credits.</summary>
    public bool SongWanted { get; private set; }

    public bool TitleWanted { get; private set; }
    public bool BattleWanted { get; private set; }
    public bool ChasePlayed { get; private set; }
    /// <summary>The eight doors of -25, with it somewhere behind.</summary>
    public bool RunWanted { get; private set; }

    const float TitleDb = -4f, BattleDb = -5f, ChaseDb = -3f, RunDb = -7f, SongDb = -4f;

    public override void _Ready()
    {
        I = this;
        ProcessMode = ProcessModeEnum.Always;
        _title = new AudioStreamPlayer();
        _battle = new AudioStreamPlayer();
        _chase = new AudioStreamPlayer { VolumeDb = ChaseDb };
        AddChild(_title);
        AddChild(_battle);
        AddChild(_chase);
        _run = new AudioStreamPlayer();
        AddChild(_run);
        _song = new AudioStreamPlayer();
        AddChild(_song);
    }

    /// <summary>It has gone through and the door is shut: the music goes with it.</summary>
    public void EndChase()
    {
        if (!_chase.Playing) return;
        var fade = CreateTween();
        fade.TweenProperty(_chase, "volume_db", -50f, 0.5f);
        fade.TweenCallback(Callable.From(() => _chase.Stop()));
    }

    /// <summary>The thing that runs has come out and is making for the door. Heard only while it can be seen.</summary>
    public void Chase()
    {
        ChasePlayed = true;
        if (Mute || _chase.Playing) return;
        _chase.Stream ??= Sfx.Get("chase_music");
        _chase.VolumeDb = ChaseDb;
        _chase.Play();
    }

    /// <summary>Is the player where a tripod is, and is it alive: the cistern (gallery or floor), or the long room of -16?</summary>
    static bool WithTripod()
    {
        var player = Player.I;
        var world = World.I;
        if (player == null || world == null) return false;
        // the second one, in the long room of -16
        bool second = !(world.TurretHp.TryGetValue(World.BigTurret2, out int hp2) && hp2 <= 0);
        if (second && Sixteen.InLongRoom(player.GlobalPosition)) return true;
        // the three below that
        int under = Under.RoomOf(player.GlobalPosition);
        if (under >= 0 && !(world.TurretHp.TryGetValue(System.Array.IndexOf(World.TurretCells, Under.Tripods[under]), out int hpu) && hpu <= 0)) return true;
        // the two on -20, each in a room of its own
        if (!(world.TurretHp.TryGetValue(World.BigTurret4, out int hp4) && hp4 <= 0) && Twenty.InRoom(player.GlobalPosition, 0)) return true;
        if (!(world.TurretHp.TryGetValue(World.BigTurret5, out int hp5) && hp5 <= 0) && Twenty.InRoom(player.GlobalPosition, 1)) return true;
        // the third, in the big room of -17
        if (!(world.TurretHp.TryGetValue(World.BigTurret3, out int hp3) && hp3 <= 0) && Seventeen.InBigRoom(player.GlobalPosition)) return true;
        if (world.TurretHp.TryGetValue(World.BigTurret, out int hp) && hp <= 0) return false;
        int level = Map.LevelOf(player.GlobalPosition.Y);
        if (level == Cistern.Top) return true;
        if (level != Cistern.Bottom) return false;
        var c = Map.CellOf(player.GlobalPosition);
        return c.X >= 16 && c.X <= 24 && c.Y >= 12 && c.Y <= 20;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool menu = Game.State == GameState.Menu;
        if (!menu) Credits = false;
        TitleWanted = menu && !Credits;
        SongWanted = menu ? Credits : Game.Main.Away;
        BattleWanted = !menu && WithTripod();
        var w = World.I;
        RunWanted = !menu && w != null && Player.I != null && w.Chase >= 0 && !w.Gone && !w.Caught && !Game.Main.Away && Last.Here(Player.I.GlobalPosition);
        if (menu && _chase.Playing) _chase.Stop();
        if (Mute) return;

        // the title music comes in at once and goes out slowly as you go in; it starts from the top each time, and goes round
        _titleLevel = Mathf.MoveToward(_titleLevel, TitleWanted ? 1 : 0, dt * (TitleWanted ? 4f : 0.4f));
        Run(_title, "intro_music", _titleLevel, TitleDb, false);
        // the tripod's music arrives quickly and leaves over a few seconds when it dies or you get away from it
        _battleLevel = Mathf.MoveToward(_battleLevel, BattleWanted ? 1 : 0, dt * (BattleWanted ? 1.2f : 0.3f));
        Run(_battle, "battle_music", _battleLevel, BattleDb, true);
        // and the one for the eight doors: there from the first step into the hall, gone the moment it is over either way
        _runLevel = Mathf.MoveToward(_runLevel, RunWanted ? 1 : 0, dt * (RunWanted ? 2.5f : 1.5f));
        Run(_run, "run_music", _runLevel, RunDb, true);
        // the song begins as the cage does, and is not interrupted by anything until the credits are left
        _songLevel = Mathf.MoveToward(_songLevel, SongWanted ? 1 : 0, dt * (SongWanted ? 1.5f : 0.6f));
        Run(_song, "stairs_song", _songLevel, SongDb, true);
    }

    static void Run(AudioStreamPlayer p, string name, float level, float db, bool loop)
    {
        if (level <= 0)
        {
            if (p.Playing) p.Stop();
            return;
        }
        if (!p.Playing)
        {
            p.Stream ??= loop ? Sfx.Loop(name) : Sfx.Get(name);
            p.Play();
        }
        p.VolumeDb = Mathf.Lerp(-45f, db, Mathf.Sqrt(level));
    }
}
