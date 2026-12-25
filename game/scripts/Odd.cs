using Godot;

namespace Nothing;

/// <summary>
/// Level -15, where it stops making sense: a very long hall, somebody punched out of one doorway and into
/// another, a door that says DO NOT ENTER with its number written on the wall beside it, the rabbit behind
/// that door, and a white room with pictures on the walls.
/// </summary>
public static class Odd
{
    public const int Level = 7;
    /// <summary>The doorway he lands in: a frame with no door in it.</summary>
    public static readonly Vector3I Doorway = new(26, 11, Level);
    /// <summary>The small room behind the pad: where the rabbit stands, the desk, and the one lamp.</summary>
    public static readonly Vector3I GuardCell = new(22, 11, Level), DeskCell = new(22, 10, Level), LampCell = new(23, 10, Level);
    /// <summary>The tables down the middle of the white room.</summary>
    public static readonly Vector3I[] Tables = { new(12, 7, Level), new(15, 7, Level), new(18, 7, Level) };
    public const int HallX = 25;

    /// <summary>The white room is lit properly, so that the walls can be read: eight lamps, all of them working.</summary>
    public static bool WhiteLamp(int x, int y) => x % 3 == 0 && (y == 6 || y == 9);
}

/// <summary>
/// Half way along the first hall of -15 there is the sound of somebody being hit, several times, and then
/// he comes out of the doorway on the left, crosses the hall without touching it, and goes in at the one
/// on the right. The door he came out of shuts.
/// </summary>
public partial class PunchWatch : Node
{
    static readonly float[] Hits = { 0f, 0.38f, 0.72f, 1.2f, 1.62f };
    float _t = -1;
    int _hits;
    Figure _thrown;

    public override void _Process(double delta)
    {
        var world = World.I;
        var player = Player.I;
        if (world == null || player == null || world.Punched) return;
        var door = Code.DoorCells[Code.Joke];
        var at = Map.Center(door.X, door.Y, door.Z);
        if (_t < 0)
        {
            if (Game.State != GameState.Playing || Map.LevelOf(player.GlobalPosition.Y) != door.Z) return;
            var cell = Map.CellOf(player.GlobalPosition);
            if (cell.X != Odd.HallX || cell.Y > door.Y + 5) return;
            if (cell.Y < door.Y)
            {
                // they are already past it somehow: the door simply goes
                Game.Main.Punch();
                return;
            }
            _t = 0;
            Ambience.I?.Startle();
        }
        _t += (float)delta;
        var inside = at + new Vector3(-1.8f, 1.2f, 0);
        while (_hits < Hits.Length && _t >= Hits[_hits])
        {
            bool last = _hits == Hits.Length - 1;
            Sfx.At(inside, Sfx.Pick("punch", 3), last ? 7f : 3f, (float)GD.RandRange(0.9, 1.1), 14f, 7000f);
            if (_hits == 2 || last) Sfx.At(inside, Sfx.Pick("hurt", 2), 1f, 0.8f, 12f);
            _hits++;
            if (!last) continue;
            var landing = Map.Center(28, door.Y, door.Z) + new Vector3(0, 0, -0.4f);
            _thrown = new Figure { Flung = true, From = at + new Vector3(-2.2f, 0, 0.1f), To = landing };
            GetParent().AddChild(_thrown);
        }
        if (_thrown != null && (!IsInstanceValid(_thrown) || _thrown.GlobalPosition.X > Odd.HallX * Map.Cell + 1.2f)) Game.Main.Punch();
    }
}

/// <summary>
/// What is in the room behind the DO NOT ENTER door: the rabbit off the wall of the white room, upright, as
/// tall as a man with its ears, and holding a pistol. It is facing the door, and when it can see you it takes
/// a moment, and then it shoots. One round stops it. (The body is the Blender-built rabbit_* pieces.)
/// </summary>
public partial class Guard : Node3D
{
    public static Guard I;
    const float Notice = 1.3f, Between = 0.7f, Damage = 60f, Reach = 11f;

    Node3D _turn, _tilt, _head, _arm;
    OmniLight3D _muzzle;
    float _seen, _cool, _fall = -1, _yaw = -Mathf.Pi / 2, _raise, _pitch, _flash, _age;   // it starts out facing east, at the door

    public bool Dead => _fall >= 0;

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
        I = this;
        _turn = new Node3D { Rotation = new Vector3(0, _yaw, 0) };
        AddChild(_turn);
        _tilt = new Node3D();
        _turn.AddChild(_tilt);
        Joint(_tilt, "rabbit_body", Vector3.Zero);
        _head = Joint(_tilt, "rabbit_head", new Vector3(0, 1.05f, 0));
        _arm = Joint(_tilt, "rabbit_arm", new Vector3(0.205f, 0.905f, -0.015f));
        // the pistol lies along the arm, in the paw
        var pistol = Kit.Make("pistol", false);
        pistol.Layers = World.BothLayers;
        pistol.Transform = new Transform3D(new Basis(Vector3.Right, -Mathf.Pi / 2) * new Basis(Vector3.Up, Mathf.Pi / 2), new Vector3(0, -0.495f, -0.085f));
        _arm.AddChild(pistol);
        _muzzle = new OmniLight3D
        {
            Position = new Vector3(0, -0.74f, -0.11f), LightColor = new Color(1.0f, 0.78f, 0.45f), LightEnergy = 6f,
            OmniRange = 11f, LightCullMask = World.BothLayers | World.HandLayer, Visible = false,
        };
        _arm.AddChild(_muzzle);
        if (World.I != null && World.I.GuardDead) _fall = 10;
        Pose();
    }

    public override void _ExitTree()
    {
        if (I == this) I = null;
    }

    /// <summary>Standing, aiming, or on its back on the floor, by however much it has fallen.</summary>
    void Pose()
    {
        float k = Mathf.Clamp(_fall / 0.5f, 0, 1);
        k = k * k * (3 - 2 * k);
        _tilt.Rotation = new Vector3(Mathf.Pi / 2 * k, 0, 0);
        _tilt.Position = new Vector3(0, 0.26f * k, 0);
        _tilt.Scale = new Vector3(1, 1 + 0.008f * Mathf.Sin(_age * 2.2f) * (1 - k), 1);   // it breathes
        _arm.Rotation = new Vector3(Mathf.Lerp(Mathf.Lerp(0.22f, Mathf.Pi / 2 + _pitch, _raise), -0.5f, k), 0, 0.25f * k);
        _head.Rotation = new Vector3(Mathf.Clamp(_pitch, -0.6f, 0.6f) * 0.7f * (1 - k) - 0.35f * k, 0, 0.05f * Mathf.Sin(_age * 0.9f) * (1 - k));
    }

    /// <summary>mine: this machine's player did it, so the other machine has to be told.</summary>
    public void Shot(bool mine)
    {
        if (Dead) return;
        _fall = 0;
        _muzzle.Visible = false;
        Sfx.At(GlobalPosition + Vector3.Up * 1.2f, Sfx.Pick("hurt", 2), 2f, 1.7f, 10f);   // higher than a man
        GetTree().CreateTimer(0.42).Timeout += () =>
        {
            if (IsInstanceValid(this)) Sfx.At(GlobalPosition + Vector3.Up * 0.2f, Sfx.Pick("thud", 2), 4f, 0.9f, 10f);
        };
        if (mine) Game.Main.GuardDown();
    }

    /// <summary>The achievement is for laying eyes on it: it has to be on the screen, with nothing between it and the player.</summary>
    void Noticed()
    {
        if (Achievements.Has(Achievements.Rabbit) || Player.I == null || Game.State != GameState.Playing) return;
        var cam = GetViewport().GetCamera3D();
        if (cam == null) return;
        var body = GlobalPosition + Vector3.Up * (Dead ? 0.35f : 1.1f);
        var from = cam.GlobalPosition;
        if (from.DistanceTo(body) > Reach || !cam.IsPositionInFrustum(body)) return;
        if (GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, body, 1)).Count > 0) return;
        Achievements.Unlock(Achievements.Rabbit);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        Noticed();
        if (Dead)
        {
            if (_fall < 1)
            {
                _fall += dt;
                Pose();
            }
            return;
        }
        if (_flash > 0 && (_flash -= dt) <= 0) _muzzle.Visible = false;
        var player = Player.I;
        if (player == null || Game.State != GameState.Playing)
        {
            Pose();
            return;
        }
        _cool -= dt;
        var eye = GlobalPosition + Vector3.Up * 1.25f;
        var chest = player.GlobalPosition + Vector3.Up * 1.2f;
        var to = chest - eye;
        bool sees = Mathf.Abs(player.GlobalPosition.Y - GlobalPosition.Y) < 1.5f && to.Length() < Reach
            && GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(eye, chest, 1)).Count == 0;
        float k = 1 - Mathf.Exp(-dt * 9f);
        _seen = sees ? _seen + dt : Mathf.Max(0, _seen - dt * 0.5f);
        _yaw = Mathf.LerpAngle(_yaw, sees ? Mathf.Atan2(-to.X, -to.Z) : -Mathf.Pi / 2, sees ? k : k * 0.3f);
        _turn.Rotation = new Vector3(0, _yaw, 0);
        _pitch = Mathf.Lerp(_pitch, sees ? Mathf.Atan2(to.Y, new Vector2(to.X, to.Z).Length()) : 0, k);
        _raise = Mathf.MoveToward(_raise, _seen > 0 ? 1 : 0, dt * 4.5f);
        Pose();
        if (!sees || _seen < Notice || _cool > 0) return;
        _cool = Between;
        Sfx.At(eye, Sfx.Pick("shot", 3), 6f, (float)GD.RandRange(0.96, 1.04), 22f, 6000f);
        _muzzle.Visible = true;
        _flash = 0.06f;
        Ambience.I?.Startle();
        Game.Main.Hurt(Damage, eye);
    }
}
