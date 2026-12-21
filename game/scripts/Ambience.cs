using Godot;

namespace Nothing;

/// <summary>
/// The sounds nobody made: doors slamming somewhere else in the building, boots crossing the
/// floor above, someone walking the corridor on the other side of the wall.
/// </summary>
public partial class Ambience : Node
{
    public static Ambience I;
    float _slamIn = 14f;
    float _stepsIn = 7f;
    float _voicesIn = 28f;
    float _howlIn = 55f;
    AudioStreamPlayer3D _voices;
    Vector3 _voicesAt;

    // the current invisible walker
    bool _walking;
    Vector3 _pos, _dir;
    float _speed, _interval, _timer, _db, _unit, _cutoff;
    int _stepsLeft;
    string _set;
    bool _stopsAbove;

    public override void _Ready()
    {
        I = this;
        var bed = new AudioStreamPlayer { Stream = Sfx.Loop("ambience_loop"), VolumeDb = -9f };
        AddChild(bed);
        bed.Play();
    }

    static float R(double a, double b) => (float)GD.RandRange(a, b);

    /// <summary>A shot was fired. Whoever was talking stops.</summary>
    public void Startle()
    {
        if (_voices != null && IsInstanceValid(_voices)) _voices.QueueFree();
        _voices = null;
        _voicesIn = Mathf.Max(_voicesIn, 40f);
    }

    void UpdateVoices(Player player, float dt)
    {
        if (_voices != null)
        {
            // they stop when you come close enough to make out a word
            if (!IsInstanceValid(_voices)) _voices = null;
            else if (player.GlobalPosition.DistanceTo(_voicesAt) < 4.2f)
            {
                _voices.QueueFree();
                _voices = null;
            }
            return;
        }
        _voicesIn -= dt;
        if (_voicesIn > 0) return;
        _voicesIn = R(40, 95);
        float a = R(0, Mathf.Tau);
        _voicesAt = player.GlobalPosition + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R(8, 13) + Vector3.Up * 1.4f;
        _voices = Sfx.At(_voicesAt, Sfx.Pick("voices", 3), R(-1, 3), R(0.94, 1.04), 8f, 1100f);
    }

    void UpdateHowl(Player player, float dt)
    {
        _howlIn -= dt;
        if (_howlIn > 0) return;
        int level = Map.LevelOf(player.GlobalPosition.Y);
        _howlIn = level == 0 ? R(80, 170) : R(50, 110);
        float a = R(0, Mathf.Tau);
        var at = player.GlobalPosition + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R(30, 48);
        // it lives on the lower level, in or near the kennels
        if (level == 0) at.Y = Map.FloorY(1) + 1f;
        else at = Map.Center(7, 7, 1) + new Vector3(R(-6, 6), 1f, R(-3, 3));
        Sfx.At(at, Sfx.Pick("howl", 2), level == 0 ? R(-5, -1) : R(0, 4), R(0.9, 1.05), 30f, level == 0 ? 1500f : 2600f);
    }

    public override void _Process(double delta)
    {
        var player = Player.I;
        if (player == null || Game.State == GameState.Paused) return;
        float dt = (float)delta;

        _slamIn -= dt;
        if (_slamIn <= 0)
        {
            _slamIn = R(22, 70);
            float a = R(0, Mathf.Tau);
            var at = player.GlobalPosition + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R(16, 42) + Vector3.Up * R(0.5, 3.5);
            if (GD.Randf() < 0.14f) Sfx.At(at, "gate_rattle", R(-6, 0), R(0.8, 1.0), 16f, 2200f);
            else Sfx.At(at, Sfx.Pick("slam_far", 3), R(-3, 3), R(0.86, 1.06), 24f, 2600f);
        }

        UpdateVoices(player, dt);
        UpdateHowl(player, dt);

        if (!_walking)
        {
            _stepsIn -= dt;
            if (_stepsIn <= 0)
            {
                _stepsIn = R(6.7f, 18.3f);
                if (GD.Randf() < 0.5f || !StartHallWalker(player)) StartOverheadWalker(player);
            }
            return;
        }

        _timer -= dt;
        _pos += _dir * _speed * dt;
        if (_timer > 0) return;
        _timer = _interval * R(0.93, 1.07);
        Sfx.At(_pos, Sfx.Pick(_set, 6), _db, R(0.93, 1.07), _unit, _cutoff);
        _stepsLeft--;
        var flat = _pos - player.GlobalPosition;
        flat.Y = 0;
        // sometimes it stops directly above you, and does not start again
        if (_stepsLeft <= 0 || (_stopsAbove && flat.Length() < 1.2f)) _walking = false;
    }

    void StartOverheadWalker(Player player)
    {
        float a = R(0, Mathf.Tau);
        _dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
        var side = new Vector3(-_dir.Z, 0, _dir.X);
        bool hurry = GD.Randf() < 0.25f;
        _speed = hurry ? 2.7f : 1.25f;
        _interval = hurry ? 0.33f : 0.58f;
        _stopsAbove = GD.Randf() < 0.3f;
        _pos = player.GlobalPosition - _dir * R(6, 10) + side * (_stopsAbove ? 0 : R(-1.8, 1.8)) + Vector3.Up * 4.4f;
        _stepsLeft = GD.RandRange(10, 24);
        _set = "step_muffled";
        _db = 3f;
        _unit = 11f;
        _cutoff = 3000f;
        _timer = 0;
        _walking = true;
    }

    /// <summary>Finds a hallway on the far side of a wall from the player and walks something along it.</summary>
    bool StartHallWalker(Player player)
    {
        var pc = Map.CellOf(player.GlobalPosition);
        int l = Map.LevelOf(player.GlobalPosition.Y);
        int first = GD.RandRange(0, 3);
        for (int i = 0; i < 4; i++)
        {
            int d = (first + i) % 4;
            var n1 = pc + Map.Dirs[d];
            var n2 = n1 + Map.Dirs[d];
            Vector2I hall;
            if (Map.EdgeBetween(pc.X, pc.Y, l, d) == Map.Edge.Wall && Map.Hall(Map.At(n1.X, n1.Y, l))) hall = n1;
            else if (Map.Solid(Map.At(n1.X, n1.Y, l)) && Map.Hall(Map.At(n2.X, n2.Y, l))) hall = n2;
            else continue;

            var along = Map.Dirs[(d + 1) % 4];
            int back = 0, fwd = 0;
            while (back < 5 && Map.Hall(Map.At(hall.X - along.X * (back + 1), hall.Y - along.Y * (back + 1), l))) back++;
            while (fwd < 5 && Map.Hall(Map.At(hall.X + along.X * (fwd + 1), hall.Y + along.Y * (fwd + 1), l))) fwd++;
            if (back + fwd < 3) continue;

            var a = Map.Center(hall.X - along.X * back, hall.Y - along.Y * back, l);
            var b = Map.Center(hall.X + along.X * fwd, hall.Y + along.Y * fwd, l);
            if (GD.Randf() < 0.5f) (a, b) = (b, a);
            _pos = a + Vector3.Up * 0.3f;
            _dir = (b - a).Normalized();
            _speed = 1.3f;
            _interval = 0.56f;
            _stepsLeft = Mathf.Max(6, (int)(a.DistanceTo(b) / (_speed * _interval)));
            _stopsAbove = false;
            _set = "step_hall";
            _db = -2f;
            _unit = 6f;
            _cutoff = 1800f;
            _timer = 0;
            _walking = true;
            return true;
        }
        return false;
    }
}
