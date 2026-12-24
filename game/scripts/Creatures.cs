using System.Collections.Generic;
using Godot;

namespace Nothing;

/// <summary>A big spider that crosses the floor in front of you and is gone under something.</summary>
public partial class Spider : Node3D
{
    public static readonly List<Spider> All = new();
    const float Size = 1.1f;

    public Vector3 From, To;
    readonly Node3D[] _legs = new Node3D[8];
    readonly float[] _yaw = new float[8];
    Node3D _body;
    float _t, _length, _speed = 4.2f, _pause, _pauseAt, _phase, _dead = -1, _age;

    public override void _Ready()
    {
        All.Add(this);
        Scale = Vector3.One * Size;
        _body = new Node3D();
        AddChild(_body);
        var mesh = Kit.Make("spider_body");
        mesh.Layers = World.BothLayers;
        _body.AddChild(mesh);
        float[] angles = { 38, 72, 106, 142 };
        float[] reach = { 1.12f, 0.95f, 0.92f, 1.10f };
        for (int i = 0; i < 8; i++)
        {
            int k = i / 2;
            float side = i % 2 == 0 ? 1 : -1;
            _yaw[i] = -side * Mathf.DegToRad(angles[k]);
            var leg = new Node3D { Position = new Vector3(0.078f - k * 0.027f, 0.066f * reach[k], side * 0.034f), Scale = Vector3.One * reach[k] };
            var lm = Kit.Make("spider_leg");
            lm.Layers = World.BothLayers;
            leg.AddChild(lm);
            _body.AddChild(leg);
            _legs[i] = leg;
        }
        var d = To - From;
        _length = d.Length();
        Position = From;
        Rotation = new Vector3(0, Mathf.Atan2(-d.Z, d.X), 0);
        _pauseAt = GD.Randf() < 0.45f ? (float)GD.RandRange(0.35, 0.6) : 2f;
        Pose(0);
        Sfx.At(From.Lerp(To, 0.4f) + Vector3.Up * 0.1f, Sfx.Pick("skitter", 2), -5f, (float)GD.RandRange(0.9, 1.1), 4f, 9000f);
    }

    public override void _ExitTree() => All.Remove(this);

    void Pose(float curl)
    {
        for (int i = 0; i < 8; i++)
        {
            float ph = _phase + ((i / 2 + i % 2) % 2 == 0 ? 0 : Mathf.Pi);
            float swing = Mathf.Sin(ph) * 0.34f * (1 - curl);
            float lift = Mathf.Max(0, Mathf.Cos(ph)) * 0.22f * (1 - curl) + curl * 1.15f;
            _legs[i].Basis = (new Basis(Vector3.Up, _yaw[i] + swing) * new Basis(Vector3.Back, lift)).Scaled(_legs[i].Scale);
        }
    }

    public void Kill()
    {
        if (_dead >= 0) return;
        _dead = 0;
        Sfx.At(GlobalPosition + Vector3.Up * 0.1f, "spider_hit", -2f, (float)GD.RandRange(0.9, 1.1), 5f, 9000f);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        if (_dead >= 0)
        {
            // on its back, legs drawn in. It stays there for a while. Then it does not.
            _dead += dt;
            float k = Mathf.Clamp(_dead / 0.35f, 0, 1);
            _body.Rotation = new Vector3(Mathf.Pi * k, 0, 0);
            _body.Position = new Vector3(0, 0.16f * Mathf.Sin(Mathf.Pi * k) + 0.15f * k, 0);
            _phase += dt * 60f * (1 - k);
            Pose(k);
            if (_dead > 25f) QueueFree();
            return;
        }
        if (_pause > 0)
        {
            _pause -= dt;
            return;
        }
        _t += _speed * dt / _length;
        if (_t >= _pauseAt)
        {
            _pauseAt = 2f;
            _pause = (float)GD.RandRange(0.12, 0.3);   // it stops. It has noticed you.
        }
        _phase += dt * 62f;
        float u = Mathf.Clamp(_t, 0, 1);
        var side = (To - From).Normalized().Cross(Vector3.Up);
        Position = From.Lerp(To, u) + side * Mathf.Sin(u * 9f) * 0.07f;
        float squeeze = Mathf.Clamp(Mathf.Min(_age / 0.08f, (1 - u) * _length / 0.25f), 0.05f, 1);
        Scale = Vector3.One * Size * squeeze;
        _body.Position = new Vector3(0, Mathf.Abs(Mathf.Sin(_phase)) * 0.006f, 0);
        Pose(0);
        if (_t >= 1) QueueFree();
    }
}

/// <summary>Someone tall, running across the far end of the hall you are looking down. Never toward you.</summary>
public partial class Figure : Node3D
{
    public Vector3 From, To;
    /// <summary>More than one leg: it runs through each of these in turn. (Otherwise From and To.)</summary>
    public Vector3[] Path;
    /// <summary>Not running: thrown, backwards, from From to To, and gone when it lands.</summary>
    public bool Flung;
    /// <summary>Not going anywhere: standing at From, facing To, and hitting whoever is there. Lead: how far through the exchange it starts (0 to 1).</summary>
    public bool Fighting;
    public float Lead;
    /// <summary>Fighting, but not yet: it stands back and shifts its weight.</summary>
    public bool Waiting;
    bool _struck;
    int _leg;
    const float Speed = 6.4f;
    Node3D _chest, _hipL, _hipR, _kneeL, _kneeR, _armL, _armR, _rig;
    float _t, _length, _phase, _stepIn;

    static MeshInstance3D Part(Node3D parent, Mesh mesh, Vector3 pos, Material mat)
    {
        var m = new MeshInstance3D { Mesh = mesh, Position = pos, MaterialOverride = mat, Layers = World.BothLayers };
        parent.AddChild(m);
        return m;
    }

    public override void _Ready()
    {
        var mat = new StandardMaterial3D { AlbedoColor = new Color(0.006f, 0.006f, 0.008f), Roughness = 1f, MetallicSpecular = 0f };
        _rig = new Node3D { Scale = Vector3.One * 1.12f };
        AddChild(_rig);
        _chest = new Node3D { Position = new Vector3(0, 0.95f, 0), Rotation = new Vector3(-0.34f, 0, 0) };
        _rig.AddChild(_chest);
        Part(_chest, new CapsuleMesh { Radius = 0.15f, Height = 0.66f }, new Vector3(0, 0.33f, 0), mat);
        Part(_chest, new SphereMesh { Radius = 0.105f, Height = 0.27f }, new Vector3(0, 0.80f, -0.03f), mat);
        Part(_chest, new CapsuleMesh { Radius = 0.05f, Height = 0.2f }, new Vector3(0, 0.66f, 0), mat);

        Node3D Limb(Node3D parent, Vector3 at, float radius, float length)
        {
            var pivot = new Node3D { Position = at };
            parent.AddChild(pivot);
            Part(pivot, new CapsuleMesh { Radius = radius, Height = length }, new Vector3(0, -length / 2 + radius, 0), mat);
            return pivot;
        }

        _armL = Limb(_chest, new Vector3(-0.21f, 0.58f, 0), 0.042f, 0.86f);    // the arms are too long
        _armR = Limb(_chest, new Vector3(0.21f, 0.58f, 0), 0.042f, 0.86f);
        _hipL = Limb(_rig, new Vector3(-0.09f, 0.95f, 0), 0.068f, 0.52f);
        _hipR = Limb(_rig, new Vector3(0.09f, 0.95f, 0), 0.068f, 0.52f);
        _kneeL = Limb(_hipL, new Vector3(0, -0.46f, 0), 0.055f, 0.54f);
        _kneeR = Limb(_hipR, new Vector3(0, -0.46f, 0), 0.055f, 0.54f);

        if (Path != null) { From = Path[0]; To = Path[1]; }
        Face();
        _phase = Lead * Mathf.Tau;
        if (Flung) Rotation += new Vector3(0, Mathf.Pi, 0);
    }

    void Face()
    {
        var d = To - From;
        _length = d.Length();
        Position = From;
        Rotation = new Vector3(0, Mathf.Atan2(-d.X, -d.Z), 0);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (Fighting)
        {
            Fight(dt);
            return;
        }
        if (Flung)
        {
            _t += 11f * dt / _length;
            if (_t >= 1)
            {
                Sfx.At(To + Vector3.Up * 0.3f, Sfx.Pick("thud", 2), 6f, 0.8f, 12f);
                QueueFree();
                return;
            }
            Position = From.Lerp(To, _t) + Vector3.Up * (0.5f + 0.45f * Mathf.Sin(Mathf.Pi * _t) - 0.45f * _t);
            _rig.Rotation = new Vector3(0.8f + 1.7f * _t, 0, 0.25f);
            _hipL.Rotation = new Vector3(-1.0f, 0, 0.2f);
            _hipR.Rotation = new Vector3(-0.5f, 0, -0.25f);
            _kneeL.Rotation = new Vector3(0.7f, 0, 0);
            _kneeR.Rotation = new Vector3(0.4f, 0, 0);
            _armL.Rotation = new Vector3(-2.3f, 0, 0.6f);
            _armR.Rotation = new Vector3(-1.9f, 0, -0.7f);
            return;
        }
        _t += Speed * dt / _length;
        if (_t >= 1)
        {
            if (Path == null || ++_leg + 1 >= Path.Length)
            {
                QueueFree();
                return;
            }
            From = Path[_leg];
            To = Path[_leg + 1];
            _t = 0;
            Face();
        }
        _phase += dt * 21f;
        float s = Mathf.Sin(_phase), c = Mathf.Cos(_phase);
        Position = From.Lerp(To, _t) + Vector3.Up * Mathf.Abs(c) * 0.07f;
        _hipL.Rotation = new Vector3(0.85f * s, 0, 0);
        _hipR.Rotation = new Vector3(-0.85f * s, 0, 0);
        _kneeL.Rotation = new Vector3(-(0.25f + 1.1f * Mathf.Max(0, -c)), 0, 0);
        _kneeR.Rotation = new Vector3(-(0.25f + 1.1f * Mathf.Max(0, c)), 0, 0);
        _armL.Rotation = new Vector3(-0.8f * s + 0.3f, 0, 0.1f);
        _armR.Rotation = new Vector3(0.8f * s + 0.3f, 0, -0.1f);
        _stepIn -= dt;
        if (_stepIn <= 0)
        {
            _stepIn = 0.15f;
            Sfx.At(GlobalPosition, Sfx.Pick("step_hall", 6), -9f, (float)GD.RandRange(1.3, 1.5), 7f, 2500f);
        }
    }

    /// <summary>
    /// An exchange takes a little over a second: for the first part of it this one swings, and half an exchange
    /// later it is the other one's turn and this one is hit. Neither of them stops, and neither of them looks round.
    /// </summary>
    void Fight(float dt)
    {
        _phase += dt * Mathf.Tau / 1.15f;
        float u = Mathf.PosMod(_phase / Mathf.Tau, 1f);
        var fwd = (To - From).Normalized();
        if (Waiting)
        {
            float w = Mathf.Sin(_phase * 0.6f);
            Position = From + Vector3.Up * Mathf.Abs(w) * 0.02f;
            _chest.Rotation = new Vector3(-0.22f + 0.05f * w, 0.25f * w, 0);
            _hipL.Rotation = new Vector3(0.12f * w, 0, 0.06f);
            _hipR.Rotation = new Vector3(-0.12f * w, 0, -0.06f);
            _kneeL.Rotation = new Vector3(-0.12f, 0, 0);
            _kneeR.Rotation = new Vector3(-0.12f, 0, 0);
            _armL.Rotation = new Vector3(1.1f + 0.2f * w, 0, -0.5f);
            _armR.Rotation = new Vector3(1.2f - 0.2f * w, 0, 0.5f);
            return;
        }
        // 0 to 0.3: winding up and letting go. 0.5 to 0.8: being on the other end of it.
        float swing = u < 0.3f ? Mathf.Sin(u / 0.3f * Mathf.Pi) : 0;
        float hit = u > 0.5f && u < 0.85f ? Mathf.Sin((u - 0.5f) / 0.35f * Mathf.Pi) : 0;
        bool right = Mathf.PosMod(Mathf.Floor(_phase / Mathf.Tau), 2f) < 1f;
        Position = From + fwd * (0.22f * swing - 0.20f * hit) + Vector3.Up * 0.03f * Mathf.Abs(Mathf.Sin(_phase * 2));
        _rig.Rotation = new Vector3(0, (right ? -1 : 1) * 0.5f * swing, 0.12f * hit * (right ? 1 : -1));
        _chest.Rotation = new Vector3(-0.30f - 0.35f * swing + 0.55f * hit, 0, 0);
        _hipL.Rotation = new Vector3(0.55f + 0.2f * swing, 0, 0.08f);
        _hipR.Rotation = new Vector3(-0.45f - 0.2f * hit, 0, -0.08f);
        _kneeL.Rotation = new Vector3(-0.55f, 0, 0);
        _kneeR.Rotation = new Vector3(-0.35f - 0.3f * hit, 0, 0);
        float guard = 1.25f, thrown = 1.75f;
        _armR.Rotation = new Vector3(right ? Mathf.Lerp(guard, thrown, swing) - 1.4f * hit : guard - 1.6f * hit, 0, right ? 0.35f * (1 - swing) : 0.45f);
        _armL.Rotation = new Vector3(!right ? Mathf.Lerp(guard, thrown, swing) - 1.4f * hit : guard - 1.6f * hit, 0, !right ? -0.35f * (1 - swing) : -0.45f);
        // the sound of it landing, for anyone near enough to hear
        if (u > 0.15f && u < 0.3f && !_struck)
        {
            _struck = true;
            var player = Player.I;
            if (player != null && player.GlobalPosition.DistanceTo(GlobalPosition) < 26f)
                Sfx.At(GlobalPosition + Vector3.Up * 1.3f, Sfx.Pick("punch", 3), 2f, (float)GD.RandRange(0.85, 1.1), 11f, 6000f);
        }
        else if (u > 0.4f) _struck = false;
    }
}

/// <summary>Decides when the spider and the figure show themselves.</summary>
public partial class Haunt : Node
{
    public static Haunt I;
    public int SpidersSeen, FiguresSeen;

    Vector3I _lastCell = new(-99, 0, 0);
    char _lastZone = '#';
    float _spiderRest = 25f;      // seconds before the next one may appear
    float _figureRest = 45f;
    float _figureCheck;

    public override void _Ready() => I = this;

    public override void _Process(double delta)
    {
        var player = Player.I;
        if (player == null || Game.State != GameState.Playing) return;
        float dt = (float)delta;
        _spiderRest -= dt;
        _figureRest -= dt;

        var c2 = Map.CellOf(player.GlobalPosition);
        var cell = new Vector3I(c2.X, c2.Y, Map.LevelOf(player.GlobalPosition.Y));
        if (cell != _lastCell)
        {
            char zone = Map.At(cell.X, cell.Y, cell.Z);
            bool entered = Map.Room(zone) && zone != _lastZone;
            _lastCell = cell;
            _lastZone = zone;
            if (entered && _spiderRest <= 0 && GD.Randf() < 0.34f) TrySpider(player);
        }

        _figureCheck -= dt;
        // the one that runs across the hall is kept on -23. From there down it is not out in the halls, and once it is scrap it is not anywhere.
        if (cell.Z >= Under.Third || World.I.RobotDead) return;
        if (_figureRest <= 0 && _figureCheck <= 0)
        {
            _figureCheck = 0.4f;
            TryFigure(player);
        }
    }

    static float RayLength(Player player, Vector3 from, Vector3 dir, float max)
    {
        var hit = player.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, from + dir * max, 1));
        return hit.Count > 0 ? from.DistanceTo(hit["position"].AsVector3()) : max;
    }

    /// <summary>Runs a spider from one wall to the other across the player's path.</summary>
    public bool TrySpider(Player player)
    {
        var fwd = -player.GlobalBasis.Z;
        fwd.Y = 0;
        fwd = fwd.Normalized();
        float floor = Map.FloorY(Map.LevelOf(player.GlobalPosition.Y));
        var origin = new Vector3(player.GlobalPosition.X, floor + 0.12f, player.GlobalPosition.Z);
        float ahead = Mathf.Min(RayLength(player, origin, fwd, 3.6f) - 0.55f, 2.5f);
        if (ahead < 1.1f) return false;
        var mid = origin + fwd * ahead;
        var side = new Vector3(-fwd.Z, 0, fwd.X) * (GD.Randf() < 0.5f ? 1 : -1);
        float a = RayLength(player, mid, -side, 4.5f) - 0.06f;
        float b = RayLength(player, mid, side, 4.5f) - 0.06f;
        if (a + b < 1.6f) return false;
        var from = mid - side * a;
        var to = mid + side * b;
        from.Y = to.Y = floor;
        GetParent().AddChild(new Spider { From = from, To = to });
        _spiderRest = (float)GD.RandRange(35, 90);
        SpidersSeen++;
        return true;
    }

    /// <summary>
    /// If the player is looking down a hall that another hall crosses some way off, something
    /// runs across the crossing. It needs light behind it or the torch on it to be seen at all.
    /// </summary>
    public bool TryFigure(Player player, bool force = false)
    {
        var look = -player.Cam.GlobalBasis.Z;
        look.Y = 0;
        if (look.Length() < 0.5f) return false;
        look = look.Normalized();
        int dir = -1;
        for (int d = 0; d < 4; d++)
            if (look.Dot(new Vector3(Map.Dirs[d].X, 0, Map.Dirs[d].Y)) > 0.92f) dir = d;
        if (dir < 0) return false;

        int l = Map.LevelOf(player.GlobalPosition.Y);
        var pc = Map.CellOf(player.GlobalPosition);
        if (!Map.Hall(Map.At(pc.X, pc.Y, l))) return false;
        var step = Map.Dirs[dir];
        var left = Map.Dirs[(dir + 3) % 4];
        var options = new List<Vector2I>();
        for (int k = 1; k <= 11; k++)
        {
            var c = pc + step * k;
            if (!Map.Hall(Map.At(c.X, c.Y, l))) break;
            if (k < 4) continue;
            if (!Map.Hall(Map.At(c.X + left.X, c.Y + left.Y, l)) || !Map.Hall(Map.At(c.X - left.X, c.Y - left.Y, l))) continue;
            bool lit = false;
            for (int j = -1; j <= 3; j++)
            {
                int state = World.HallLamp(c.X + step.X * j, c.Y + step.Y * j, l);
                if (state == 0 || state == 1) lit = true;
            }
            if (lit || (player.TorchOn && k <= 6) || force) options.Add(c);
        }
        if (options.Count == 0) return false;

        var at = options[GD.RandRange(0, options.Count - 1)];
        var centre = Map.Center(at.X, at.Y, l);
        var across = new Vector3(left.X, 0, left.Y) * (GD.Randf() < 0.5f ? 1 : -1);
        var along = new Vector3(step.X, 0, step.Y) * (float)GD.RandRange(-0.5, 0.6);
        GetParent().AddChild(new Figure { From = centre + across * 3.9f + along, To = centre - across * 3.9f + along });
        _figureRest = (float)GD.RandRange(70, 160);
        FiguresSeen++;
        return true;
    }
}
