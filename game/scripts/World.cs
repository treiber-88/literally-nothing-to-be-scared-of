using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Nothing;

public class Spawn
{
    public int Id;
    public Vector2I Cell;   // wrapped map cell
    public Vector3 Pos;     // relative to the cell centre
    public float Yaw;
    public string Item;
}

public struct Prop
{
    public string Name;
    public Vector3 Pos;
    public float Yaw;
    public Vector3 Box;
}

/// <summary>
/// Builds the building around the player out of kit pieces, cell by cell, and tears it down
/// behind them. Because the map wraps, this goes on forever in every direction.
/// </summary>
public partial class World : Node3D
{
    public static World I;
    public const int Radius = 12;
    const float Half = Map.Cell / 2;

    readonly Dictionary<Vector2I, Node3D> _cells = new();
    readonly List<Vector2I> _pending = new();
    Vector2I _center = new(int.MinValue, 0);

    public readonly Dictionary<Vector2I, (bool open, int sign)> DoorStates = new();
    public readonly HashSet<int> Taken = new();
    readonly Dictionary<Vector2I, List<Spawn>> _spawns = new();

    public override void _Ready()
    {
        I = this;
        var floor = new StaticBody3D();
        floor.AddChild(new CollisionShape3D { Shape = new WorldBoundaryShape3D() });
        AddChild(floor);
        BuildSpawns();
    }

    // ------------------------------------------------------------------ streaming
    public void UpdateAround(Vector3 pos, bool immediate = false)
    {
        var c = Map.CellOf(pos);
        if (c == _center && !immediate) return;
        _center = c;
        _pending.Clear();
        for (int dy = -Radius; dy <= Radius; dy++)
            for (int dx = -Radius; dx <= Radius; dx++)
            {
                var key = new Vector2I(c.X + dx, c.Y + dy);
                if (!_cells.ContainsKey(key)) _pending.Add(key);
            }
        _pending.Sort((a, b) => Dist(b, c).CompareTo(Dist(a, c)));   // nearest last
        foreach (var key in _cells.Keys.Where(k => Dist(k, c) > Radius + 2).ToList())
        {
            _cells[key].QueueFree();
            _cells.Remove(key);
        }
        if (immediate) BuildPending(int.MaxValue);
    }

    static int Dist(Vector2I a, Vector2I b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    public override void _Process(double delta) => BuildPending(6);

    void BuildPending(int max)
    {
        for (int i = 0; i < max && _pending.Count > 0; i++)
        {
            var key = _pending[^1];
            _pending.RemoveAt(_pending.Count - 1);
            if (_cells.ContainsKey(key)) continue;
            var node = BuildCell(key.X, key.Y);
            AddChild(node);
            _cells[key] = node;
        }
    }

    // ------------------------------------------------------------------ one cell
    static void AddBox(StaticBody3D body, Vector3 size, Vector3 pos, float yaw = 0)
    {
        body.AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = size },
            Position = pos,
            Rotation = new Vector3(0, yaw, 0),
        });
    }

    static MeshInstance3D Place(Node3D parent, string piece, Vector3 pos, float yaw = 0, bool shadows = true)
    {
        var m = Kit.Make(piece, shadows);
        m.Position = pos;
        m.Rotation = new Vector3(0, yaw, 0);
        parent.AddChild(m);
        return m;
    }

    Node3D BuildCell(int cx, int cy)
    {
        char c = Map.At(cx, cy);
        var node = new Node3D { Position = Map.Center(cx, cy) };
        var body = new StaticBody3D();
        node.AddChild(body);

        if (!Map.Solid(c))
        {
            Place(node, "floor", Vector3.Zero, (Map.Hash(cx, cy, 1) % 4) * Mathf.Pi / 2, false);
            Place(node, "ceiling", Vector3.Zero, 0, false);
        }

        BuildEdge(node, body, cx, cy, 0);
        BuildEdge(node, body, cx, cy, 3);

        if (Map.EdgeBetween(cx, cy, 0) != Map.Edge.None || Map.EdgeBetween(cx - 1, cy, 0) != Map.Edge.None ||
            Map.EdgeBetween(cx, cy, 3) != Map.Edge.None || Map.EdgeBetween(cx, cy - 1, 3) != Map.Edge.None)
        {
            Place(node, "pillar", new Vector3(-Half, 0, -Half));
            AddBox(body, new Vector3(0.38f, 3, 0.38f), new Vector3(-Half, 1.5f, -Half));
        }

        if (!Map.Solid(c)) Furnish(node, body, cx, cy, c);
        return node;
    }

    /// <summary>dir 0 = this cell's north edge, dir 3 = its west edge.</summary>
    void BuildEdge(Node3D node, StaticBody3D body, int cx, int cy, int dir)
    {
        var kind = Map.EdgeBetween(cx, cy, dir);
        if (kind == Map.Edge.None) return;
        var pos = dir == 0 ? new Vector3(0, 0, -Half) : new Vector3(-Half, 0, 0);
        float yaw = dir == 0 ? 0 : Mathf.Pi / 2;
        char a = Map.At(cx, cy);
        char b = Map.At(cx + Map.Dirs[dir].X, cy + Map.Dirs[dir].Y);

        if (kind == Map.Edge.Wall)
        {
            float r = Map.Rand(cx, cy, 11 + dir);
            string v = r < 0.42f ? "wall_a" : r < 0.68f ? "wall_b" : r < 0.86f ? "wall_c" : "wall_d";
            bool flip = Map.Rand(cx, cy, 15 + dir) < 0.5f;
            Place(node, v, pos, yaw + (flip ? Mathf.Pi : 0));
            AddBox(body, new Vector3(3, 3, 0.24f), pos + Vector3.Up * 1.5f, yaw);
            if (Map.Hall(a) && !Map.Hall(b)) Place(node, "conduit", pos, yaw, false);
            return;
        }

        // bars: a jail cell front with its gate
        Place(node, "bars", pos, yaw);
        var basis = new Basis(Vector3.Up, yaw);
        foreach (float sx in new[] { -1f, 1f })
            AddBox(body, new Vector3(1.03f, 3, 0.08f), pos + basis * new Vector3(sx * 0.985f, 1.5f, 0), yaw);

        bool cellIsA = a == 'c';
        var cell = Map.Wrap(cellIsA ? new Vector2I(cx, cy) : new Vector2I(cx + Map.Dirs[dir].X, cy + Map.Dirs[dir].Y));
        bool open = cell == Map.StartCell || Map.Rand(cell.X, cell.Y, 7) < 0.68f;
        float swing = open ? (cellIsA ? 1 : -1) * Mathf.DegToRad(72 + 40 * Map.Rand(cell.X, cell.Y, 8)) : 0;
        var hinge = new Node3D { Position = pos + basis * new Vector3(-0.45f, 0, 0), Rotation = new Vector3(0, yaw + swing, 0) };
        node.AddChild(hinge);
        hinge.AddChild(Kit.Make("bars_gate"));
        var gateBody = new InteractBody { CollisionLayer = open ? 1u : 3u };
        gateBody.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.9f, 2.05f, 0.07f) }, Position = new Vector3(0.45f, 1.03f, 0) });
        if (!open) gateBody.Target = new LockedGate(gateBody);
        hinge.AddChild(gateBody);
    }

    // ------------------------------------------------------------------ contents
    void Furnish(Node3D node, StaticBody3D body, int cx, int cy, char c)
    {
        int mx = Map.Mod(cx, Map.W), my = Map.Mod(cy, Map.H);
        var key = new Vector2I(mx, my);

        if (c == 'D')
        {
            bool ns = Map.DoorAxisNS(cx, cy);
            float yaw = ns ? 0 : Mathf.Pi / 2;
            Place(node, "doorwall", Vector3.Zero, yaw);
            var basis = new Basis(Vector3.Up, yaw);
            foreach (float sx in new[] { -1f, 1f })
                AddBox(body, new Vector3(0.95f, 3, 0.24f), basis * new Vector3(sx * 1.025f, 1.5f, 0), yaw);
            node.AddChild(new Door { Key = key, Rotation = new Vector3(0, yaw, 0) });
        }
        else if (Map.Hall(c))
        {
            if (Map.Mod(mx + 2 * my, 3) == 0)
            {
                float r = Map.Rand(mx, my, 3);
                int state = r < 0.55f ? 0 : r < 0.70f ? 1 : 2;
                if (key == new Vector2I(Map.StartCell.X, Map.StartCell.Y + 1)) state = 1;   // the lamp outside your cell stutters
                bool alongX = !Map.Solid(Map.At(cx - 1, cy)) || !Map.Solid(Map.At(cx + 1, cy));
                node.AddChild(new Lamp { State = state, Position = new Vector3(0, 3, 0), Rotation = new Vector3(0, alongX ? 0 : Mathf.Pi / 2, 0) });
            }
            float l = Map.Rand(mx, my, 31);
            var jitter = new Vector3(Map.Rand(mx, my, 32) - 0.5f, 0, Map.Rand(mx, my, 33) - 0.5f) * 1.6f;
            float spin = Map.Rand(mx, my, 34) * Mathf.Tau;
            if (l < 0.08f) Place(node, "papers", jitter * 0.5f, spin, false);
            else if (l < 0.15f) Place(node, "casings", jitter, spin, false);
            else if (l < 0.21f)
            {
                for (int d = 0; d < 4; d++)
                {
                    if (Map.EdgeBetween(cx, cy, d) != Map.Edge.Wall) continue;
                    var toWall = new Vector3(Map.Dirs[d].X, 0, Map.Dirs[d].Y);
                    if (l < 0.18f) Place(node, "rubble", toWall * 0.85f, spin);
                    else
                    {
                        Place(node, "barrel", toWall * 0.98f + jitter * 0.2f, spin);
                        AddBox(body, new Vector3(0.56f, 0.9f, 0.56f), toWall * 0.98f + jitter * 0.2f + Vector3.Up * 0.45f);
                    }
                    break;
                }
            }
        }
        else if (c == 'c')
        {
            float frame = JailFrame(cx, cy);
            var basis = new Basis(Vector3.Up, frame);
            if (HasBunk(mx, my))
            {
                Place(node, "bunk", basis * new Vector3(-0.95f, 0, 0.36f), frame + Mathf.Pi / 2);
                AddBox(body, new Vector3(0.78f, 0.5f, 1.95f), basis * new Vector3(-0.95f, 0.25f, 0.36f), frame);
            }
            else Place(node, "rubble", basis * new Vector3(-0.7f, 0, 0.6f), frame);
            Place(node, "toilet", basis * new Vector3(0.95f, 0, 1.36f), frame);
            AddBox(body, new Vector3(0.46f, 0.95f, 0.5f), basis * new Vector3(0.95f, 0.475f, 1.11f), frame);
            float l = Map.Rand(mx, my, 35);
            if (l < 0.18f) Place(node, "papers", basis * new Vector3(0.3f, 0, -0.5f), l * 40, false);
            else if (l < 0.30f) Place(node, "casings", basis * new Vector3(0.2f, 0, -0.2f), l * 40, false);
        }
        else
        {
            if ((mx + my) % 2 == 0)
            {
                float r = Map.Rand(mx, my, 3);
                node.AddChild(new Lamp { State = r < 0.42f ? 0 : r < 0.60f ? 1 : 2, Position = new Vector3(0, 3, 0) });
            }
            if (PropFor(mx, my) is Prop p)
            {
                Place(node, p.Name, p.Pos, p.Yaw);
                if (p.Box != Vector3.Zero) AddBox(body, p.Box, p.Pos + Vector3.Up * (p.Box.Y / 2), p.Yaw);
            }
            if (Map.Rand(mx, my, 36) < 0.12f) Place(node, "papers", Vector3.Zero, mx + my, false);
        }

        if (_spawns.TryGetValue(key, out var list))
            foreach (var s in list)
                if (!Taken.Contains(s.Id))
                    node.AddChild(new Pickup { Spawn = s });
    }

    /// <summary>Rotation of a jail cell's furniture frame: local -Z points at the bars.</summary>
    static float JailFrame(int x, int y)
    {
        int f = Map.JailFront(x, y);
        if (f < 0) return 0;
        return Mathf.Atan2(-Map.Dirs[f].X, -Map.Dirs[f].Y);
    }

    static bool HasBunk(int mx, int my) => Map.Rand(mx, my, 5) > 0.12f;

    static readonly Dictionary<char, string[]> RoomProps = new()
    {
        ['R'] = new[] { "desk", "locker", "locker_open", "shelf" },
        ['S'] = new[] { "barrel", "shelf", "barrel", "rubble" },
        ['T'] = new[] { "desk", "shelf", "locker" },
        ['U'] = new[] { "barrel", "rubble" },
        ['M'] = new[] { "desk", "desk", "barrel", "shelf" },
        ['A'] = new[] { "locker", "locker_open", "shelf", "locker", "desk" },
        ['L'] = new[] { "bookshelf", "bookshelf", "bookshelf", "desk" },
        ['V'] = new[] { "bunk", "locker" },
        ['W'] = new[] { "bunk", "bunk", "locker" },
        ['X'] = new[] { "shelf", "locker_open", "desk", "barrel" },
        ['Y'] = new[] { "rubble", "barrel", "rubble" },
    };

    static readonly Dictionary<string, Vector3> PropBox = new()
    {
        ["desk"] = new Vector3(1.4f, 0.78f, 0.70f),
        ["locker"] = new Vector3(0.45f, 1.85f, 0.50f),
        ["locker_open"] = new Vector3(0.45f, 1.85f, 0.50f),
        ["shelf"] = new Vector3(1.2f, 1.9f, 0.40f),
        ["bookshelf"] = new Vector3(1.2f, 1.9f, 0.40f),
        ["barrel"] = new Vector3(0.58f, 0.9f, 0.58f),
        ["bunk"] = new Vector3(1.95f, 0.5f, 0.78f),
        ["rubble"] = new Vector3(0, 0, 0.8f),
    };

    /// <summary>The piece of furniture standing against a wall of this room cell, if any.</summary>
    public static Prop? PropFor(int mx, int my)
    {
        char c = Map.At(mx, my);
        if (!RoomProps.TryGetValue(c, out var options)) return null;
        if (Map.Rand(mx, my, 41) > 0.82f) return null;
        int start = (int)(Map.Hash(mx, my, 42) % 4);
        for (int i = 0; i < 4; i++)
        {
            int d = (start + i) % 4;
            if (Map.EdgeBetween(mx, my, d) != Map.Edge.Wall) continue;
            string name = options[Map.Hash(mx, my, 43) % options.Length];
            var box = PropBox[name];
            var toWall = new Vector3(Map.Dirs[d].X, 0, Map.Dirs[d].Y);
            var along = new Vector3(-toWall.Z, 0, toWall.X);
            float slack = (2.5f - box.X) / 2;
            var pos = toWall * (Half - 0.12f - box.Z / 2 - 0.03f) + along * ((Map.Rand(mx, my, 44) - 0.5f) * 2 * Mathf.Max(0, slack));
            var p = new Prop { Name = name, Pos = pos, Yaw = Mathf.Atan2(-toWall.X, -toWall.Z), Box = name == "rubble" ? Vector3.Zero : box };
            return p;
        }
        return null;
    }

    // ------------------------------------------------------------------ things to find
    class Slot
    {
        public Vector2I Cell;
        public Vector3 Pos;
        public char Zone;
        public string Kind;   // floor, bunk, desk
        public bool Used;
    }

    void BuildSpawns()
    {
        var rng = new Random(4242);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var slots = new List<Slot>();
        for (int y = 0; y < Map.H; y++)
            for (int x = 0; x < Map.W; x++)
            {
                char c = Map.At(x, y);
                var cell = new Vector2I(x, y);
                if (Map.Solid(c) || c == 'D') continue;
                if (c == 'c')
                {
                    var basis = new Basis(Vector3.Up, JailFrame(x, y));
                    if (HasBunk(x, y)) slots.Add(new Slot { Cell = cell, Zone = c, Kind = "bunk", Pos = basis * new Vector3(-0.95f + R(-0.1f, 0.1f), 0.535f, 0.55f + R(-0.3f, 0.5f)) });
                    slots.Add(new Slot { Cell = cell, Zone = c, Kind = "floor", Pos = basis * new Vector3(R(0.1f, 0.7f), 0, R(-0.8f, 0.3f)) });
                }
                else if (Map.Hall(c))
                {
                    slots.Add(new Slot { Cell = cell, Zone = c, Kind = "floor", Pos = new Vector3(R(-0.9f, 0.9f), 0, R(-0.9f, 0.9f)) });
                }
                else
                {
                    if (PropFor(x, y) is Prop p && p.Name == "desk")
                    {
                        var basis = new Basis(Vector3.Up, p.Yaw);
                        slots.Add(new Slot { Cell = cell, Zone = c, Kind = "desk", Pos = p.Pos + basis * new Vector3(R(-0.5f, 0.2f), 0.765f, R(-0.15f, 0.15f)) });
                    }
                    slots.Add(new Slot { Cell = cell, Zone = c, Kind = "floor", Pos = new Vector3(R(-0.5f, 0.5f), 0, R(-0.5f, 0.5f)) });
                }
            }

        int id = 0;
        void Put(string item, Func<Slot, bool> prefer)
        {
            var pool = slots.Where(s => !s.Used && prefer(s)).ToList();
            if (pool.Count == 0) pool = slots.Where(s => !s.Used).ToList();
            var s = pool[rng.Next(pool.Count)];
            s.Used = true;
            if (!_spawns.TryGetValue(s.Cell, out var list)) _spawns[s.Cell] = list = new List<Spawn>();
            list.Add(new Spawn { Id = id++, Cell = s.Cell, Pos = s.Pos, Yaw = R(0, Mathf.Tau), Item = item });
        }

        bool Jail(Slot s) => s.Zone == 'c';
        bool HallS(Slot s) => s.Zone == '.';

        // the first thing you see when you wake up
        Put("book_door", s => s.Cell == Map.StartCell && s.Kind == "floor");
        Put("book_liar", s => s.Zone == 'R' || (s.Zone == 'L' && s.Kind == "desk"));
        Put("book_catalogue", s => s.Zone == 'L');
        Put("book_zeno", s => HallS(s) && s.Cell.Y == 2);
        Put("book_visitors", s => Jail(s) && s.Kind == "bunk" && s.Cell.Y == 13);

        Put("pistol", s => s.Zone == 'A');
        Put("pistol", s => Jail(s) && s.Kind == "floor" && s.Cell.Y == 7);
        Put("pistol", s => s.Kind == "desk" && s.Zone != 'A');
        for (int i = 0; i < 3; i++) Put("ammobox", s => s.Zone == 'A');
        Put("ammobox", s => s.Kind == "desk");
        Put("ammobox", s => s.Zone == 'S');
        Put("ammobox", s => Jail(s));
        for (int i = 0; i < 2; i++) Put("magazine", s => s.Zone == 'A');
        Put("magazine", s => Jail(s));
        for (int i = 0; i < 2; i++) Put("magazine", HallS);
        for (int i = 0; i < 4; i++) Put("rounds", HallS);
        for (int i = 0; i < 3; i++) Put("rounds", Jail);
        for (int i = 0; i < 2; i++) Put("rounds", s => Map.Room(s.Zone));
        for (int i = 0; i < 5; i++) Put("can", Jail);
        for (int i = 0; i < 2; i++) Put("can", s => s.Zone == 'S' || s.Zone == 'U');
        for (int i = 0; i < 3; i++) Put("can", s => s.Zone == 'M');
        for (int i = 0; i < 2; i++) Put("can", HallS);
        GD.Print($"World: {id} things to find");
    }
}

/// <summary>A cell gate that will not open. It rattles.</summary>
public class LockedGate : IInteractable
{
    readonly Node3D _at;
    public LockedGate(Node3D at) => _at = at;
    public string Prompt => "Try the gate";

    public void Interact(Player player)
    {
        Sfx.At(_at.GlobalPosition + Vector3.Up, "gate_rattle", -3f, (float)GD.RandRange(0.92, 1.08));
        Game.Hud.Flash("Locked. From the inside.");
    }
}

/// <summary>Fluorescent batten: lit, failing, or dead.</summary>
public partial class Lamp : Node3D
{
    public int State;   // 0 lit, 1 flickering, 2 dead
    const float Energy = 2.5f;
    OmniLight3D _light;
    BaseMaterial3D _tube;
    AudioStreamPlayer3D _buzz;
    float _timer;
    bool _lit = true;

    public override void _Ready()
    {
        var mesh = Kit.Make("lamp", false);
        AddChild(mesh);
        int surface = Kit.SurfaceOf("lamp", "tube");
        if (State == 2)
        {
            mesh.SetSurfaceOverrideMaterial(surface, Kit.TubeOff);
            SetProcess(false);
            return;
        }
        _light = new OmniLight3D
        {
            Position = new Vector3(0, -0.32f, 0),
            LightColor = new Color(0.80f, 0.96f, 0.82f),
            LightEnergy = Energy,
            OmniRange = 11f,
            OmniAttenuation = 1.25f,
            ShadowEnabled = true,
            ShadowBias = 0.06f,
            LightVolumetricFogEnergy = 1.3f,
            DistanceFadeEnabled = true,
            DistanceFadeBegin = 26f,
            DistanceFadeLength = 8f,
            DistanceFadeShadow = 22f,
        };
        AddChild(_light);
        if (State == 0)
        {
            SetProcess(false);
            return;
        }
        _tube = (BaseMaterial3D)mesh.Mesh.SurfaceGetMaterial(surface).Duplicate();
        mesh.SetSurfaceOverrideMaterial(surface, _tube);
        _buzz = new AudioStreamPlayer3D
        {
            Stream = Sfx.Loop("buzz_loop"), VolumeDb = -16f, UnitSize = 2.5f, MaxDistance = 14f, Bus = "World",
            PitchScale = (float)GD.RandRange(0.97, 1.03),
        };
        AddChild(_buzz);
        _buzz.Play((float)GD.RandRange(0.0, 1.5));
    }

    public override void _Process(double delta)
    {
        _timer -= (float)delta;
        if (_timer > 0) return;
        _lit = !_lit;
        float r = GD.Randf();
        if (_lit) _timer = r < 0.35f ? (float)GD.RandRange(0.03, 0.12) : (float)GD.RandRange(0.3, 3.5);
        else _timer = r < 0.8f ? (float)GD.RandRange(0.02, 0.14) : (float)GD.RandRange(0.4, 2.2);
        float level = _lit ? (float)GD.RandRange(0.75, 1.0) : 0.03f;
        _light.LightEnergy = Energy * level;
        _tube.EmissionEnergyMultiplier = 3.2f * level;
        _buzz.VolumeDb = _lit ? -16f : -30f;
    }
}
