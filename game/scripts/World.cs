using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Nothing;

public class Spawn
{
    public int Id;
    public Vector3I Cell;   // x, y, level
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
/// behind them. Each level is lit only by its own lamps: level -9 draws on render layer 1,
/// level -10 on layer 3, and the stairwells on both.
/// </summary>
public partial class World : Node3D
{
    public static World I;
    public const int Radius = 12;
    public const uint BothLayers = 5;
    /// <summary>What the player holds draws on its own layer: every lamp lights it, the torch beside it does not.</summary>
    public const uint HandLayer = 8;
    const float Half = Map.Cell / 2;

    readonly Dictionary<Vector3I, Node3D> _cells = new();
    readonly List<Vector3I> _pending = new();
    Vector3I _center = new(int.MinValue, 0, 0);
    uint _layer = 1;   // render layer of the cell being built

    public readonly Dictionary<Vector3I, (bool open, int sign)> DoorStates = new();
    public readonly HashSet<int> Taken = new();
    /// <summary>The doors and pickups that currently exist as nodes, so a network message can find them.</summary>
    public readonly Dictionary<Vector3I, Door> Doors = new();
    public readonly Dictionary<int, Pickup> Pickups = new();
    readonly Dictionary<Vector3I, List<Spawn>> _spawns = new();

    public static uint LayerOf(int level) => level == 0 ? 1u : 4u;

    public override void _Ready()
    {
        I = this;
        BuildSpawns();
    }

    // ------------------------------------------------------------------ streaming
    static bool NearStair(Vector3I k, Vector2I player, int reach)
    {
        foreach (var s in Map.StairTops)
        {
            if (Math.Max(Math.Abs(player.X - s.X), Math.Abs(player.Y - s.Y)) > reach) continue;
            if (k.X >= s.X - 3 && k.X <= s.X + 5 && Math.Abs(k.Y - s.Y) <= 3) return true;
        }
        return false;
    }

    public void UpdateAround(Vector3 pos, bool immediate = false)
    {
        var c2 = Map.CellOf(pos);
        int level = Map.LevelOf(pos.Y);
        var c = new Vector3I(c2.X, c2.Y, level);
        if (c == _center && !immediate) return;
        _center = c;
        _pending.Clear();
        for (int dy = -Radius; dy <= Radius; dy++)
            for (int dx = -Radius; dx <= Radius; dx++)
            {
                var key = new Vector3I(c.X + dx, c.Y + dy, level);
                if (Map.InBounds(key.X, key.Y) && !_cells.ContainsKey(key)) _pending.Add(key);
            }
        // the other level exists only around a staircase the player is near
        for (int other = 0; other < Map.LevelCount; other++)
        {
            if (other == level) continue;
            foreach (var s in Map.StairTops)
                for (int dy = -3; dy <= 3; dy++)
                    for (int dx = -3; dx <= 5; dx++)
                    {
                        var key = new Vector3I(s.X + dx, s.Y + dy, other);
                        if (Map.InBounds(key.X, key.Y) && NearStair(key, c2, 9) && !_cells.ContainsKey(key)) _pending.Add(key);
                    }
        }
        _pending.Sort((a, b) => Dist(b, c).CompareTo(Dist(a, c)));   // nearest last
        foreach (var key in _cells.Keys.Where(k => k.Z == level ? Dist(k, c) > Radius + 2 : !NearStair(k, c2, 11)).ToList())
        {
            _cells[key].QueueFree();
            _cells.Remove(key);
        }
        if (immediate) BuildPending(int.MaxValue);
    }

    static int Dist(Vector3I a, Vector3I b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) + (a.Z == b.Z ? 0 : 2);

    public override void _Process(double delta) => BuildPending(6);

    void BuildPending(int max)
    {
        for (int i = 0; i < max && _pending.Count > 0; i++)
        {
            var key = _pending[^1];
            _pending.RemoveAt(_pending.Count - 1);
            if (_cells.ContainsKey(key)) continue;
            var node = BuildCell(key.X, key.Y, key.Z);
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

    MeshInstance3D Place(Node3D parent, string piece, Vector3 pos, float yaw = 0, bool shadows = true)
    {
        var m = Kit.Make(piece, shadows);
        m.Position = pos;
        m.Rotation = new Vector3(0, yaw, 0);
        m.Layers = _layer;
        parent.AddChild(m);
        return m;
    }

    Node3D BuildCell(int cx, int cy, int l)
    {
        char c = Map.At(cx, cy, l);
        var node = new Node3D { Position = Map.Center(cx, cy, l) };
        var body = new StaticBody3D();
        node.AddChild(body);
        uint own = Map.Stair(c) ? BothLayers : LayerOf(l);
        _layer = own;

        if (!Map.Solid(c))
        {
            if (!Map.Stair(c)) Place(node, "floor", Vector3.Zero, (Map.Hash(cx, cy, l, 1) % 4) * Mathf.Pi / 2, false);
            if (c != 'v') AddBox(body, new Vector3(3, 0.5f, 3), new Vector3(0, -0.25f, 0));
            if (c != '^') Place(node, "ceiling", Vector3.Zero, 0, false);
        }
        if (c == 'v' && Map.At(cx - 1, cy, l) != 'v') BuildStairs(node, body);

        BuildEdge(node, body, cx, cy, l, 0);
        BuildEdge(node, body, cx, cy, l, 3);

        if (Map.EdgeBetween(cx, cy, l, 0) != Map.Edge.None || Map.EdgeBetween(cx - 1, cy, l, 0) != Map.Edge.None ||
            Map.EdgeBetween(cx, cy, l, 3) != Map.Edge.None || Map.EdgeBetween(cx, cy - 1, l, 3) != Map.Edge.None)
        {
            bool nearStair = Map.Stair(c) || Map.Stair(Map.At(cx - 1, cy, l)) || Map.Stair(Map.At(cx, cy - 1, l)) || Map.Stair(Map.At(cx - 1, cy - 1, l));
            _layer = nearStair ? BothLayers : LayerOf(l);
            Place(node, "pillar", new Vector3(-Half, 0, -Half));
            AddBox(body, new Vector3(0.38f, 3, 0.38f), new Vector3(-Half, 1.5f, -Half));
        }

        _layer = own;
        if (!Map.Solid(c) && !Map.Stair(c)) Furnish(node, body, cx, cy, l, c);
        return node;
    }

    /// <summary>The flight itself, built once from the upper of its two cells.</summary>
    void BuildStairs(Node3D node, StaticBody3D body)
    {
        Place(node, "stairs", Vector3.Zero);
        float slope = Mathf.Atan2(Map.Drop, 2 * Map.Cell);
        float length = Mathf.Sqrt(Map.Drop * Map.Drop + 4 * Map.Cell * Map.Cell);
        var normal = new Vector3(Mathf.Sin(slope), Mathf.Cos(slope), 0);
        body.AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(length, 0.3f, 2.76f) },
            Position = new Vector3(Half, -Map.Drop / 2, 0) - normal * 0.15f,
            Rotation = new Vector3(0, 0, -slope),
        });
        // the metre of slab the shaft cuts through
        for (int i = 0; i < 2; i++)
            foreach (float side in new[] { -1f, 1f })
            {
                var p = new Vector3(i * Map.Cell, -1, side * Half);
                Place(node, "wall_low", p);
                AddBox(body, new Vector3(3, 1, 0.24f), p + Vector3.Up * 0.5f);
            }
        Place(node, "wall_low", new Vector3(Half + Map.Cell, -1, 0), Mathf.Pi / 2);
        node.AddChild(new Lamp { State = 1, Mask = BothLayers, Position = new Vector3(0.4f, 3, 0) });
    }

    /// <summary>dir 0 = this cell's north edge, dir 3 = its west edge.</summary>
    void BuildEdge(Node3D node, StaticBody3D body, int cx, int cy, int l, int dir)
    {
        var kind = Map.EdgeBetween(cx, cy, l, dir);
        if (kind == Map.Edge.None) return;
        var pos = dir == 0 ? new Vector3(0, 0, -Half) : new Vector3(-Half, 0, 0);
        float yaw = dir == 0 ? 0 : Mathf.Pi / 2;
        char a = Map.At(cx, cy, l);
        char b = Map.At(cx + Map.Dirs[dir].X, cy + Map.Dirs[dir].Y, l);
        _layer = Map.Stair(a) || Map.Stair(b) ? BothLayers : LayerOf(l);

        if (kind == Map.Edge.Wall)
        {
            float r = Map.Rand(cx, cy, l, 11 + dir);
            string v = r < 0.42f ? "wall_a" : r < 0.68f ? "wall_b" : r < 0.86f ? "wall_c" : l == 0 ? "wall_d" : "wall_e";
            if (l > 0 && v == "wall_a" && r < 0.20f) v = "wall_b";   // the lower level is in worse repair
            bool flip = Map.Rand(cx, cy, l, 15 + dir) < 0.5f;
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
        var cell = cellIsA ? new Vector3I(cx, cy, l) : new Vector3I(cx + Map.Dirs[dir].X, cy + Map.Dirs[dir].Y, l);
        bool open = cell == Map.StartCell || Map.Rand(cell.X, cell.Y, l, 7) < 0.68f;
        float swing = open ? (cellIsA ? 1 : -1) * Mathf.DegToRad(72 + 40 * Map.Rand(cell.X, cell.Y, l, 8)) : 0;
        var hinge = new Node3D { Position = pos + basis * new Vector3(-0.45f, 0, 0), Rotation = new Vector3(0, yaw + swing, 0) };
        node.AddChild(hinge);
        var gate = Kit.Make("bars_gate");
        gate.Layers = _layer;
        hinge.AddChild(gate);
        var gateBody = new InteractBody { CollisionLayer = open ? 1u : 3u };
        gateBody.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.9f, 2.05f, 0.07f) }, Position = new Vector3(0.45f, 1.03f, 0) });
        if (!open) gateBody.Target = new LockedGate(gateBody);
        hinge.AddChild(gateBody);
    }

    // ------------------------------------------------------------------ contents
    /// <summary>0 lit, 1 failing, 2 dead, -1 no lamp in this hall cell.</summary>
    public static int HallLamp(int x, int y, int l)
    {
        if (!Map.Hall(Map.At(x, y, l)) || Map.Mod3(x + 2 * y) != 0) return -1;
        if (l == Map.StartCell.Z && x == Map.StartCell.X && y == Map.StartCell.Y + 1) return 1;   // the lamp outside your cell stutters
        float r = Map.Rand(x, y, l, 3);
        return l == 0 ? (r < 0.55f ? 0 : r < 0.70f ? 1 : 2) : (r < 0.30f ? 0 : r < 0.50f ? 1 : 2);
    }

    void Furnish(Node3D node, StaticBody3D body, int cx, int cy, int l, char c)
    {
        var key = new Vector3I(cx, cy, l);
        uint layer = LayerOf(l);

        if (c == 'D')
        {
            bool ns = Map.DoorAxisNS(cx, cy, l);
            float yaw = ns ? 0 : Mathf.Pi / 2;
            Place(node, "doorwall", Vector3.Zero, yaw);
            var basis = new Basis(Vector3.Up, yaw);
            foreach (float sx in new[] { -1f, 1f })
                AddBox(body, new Vector3(0.95f, 3, 0.24f), basis * new Vector3(sx * 1.025f, 1.5f, 0), yaw);
            node.AddChild(new Door { Key = key, Layer = layer, Rotation = new Vector3(0, yaw, 0) });
        }
        else if (Map.Hall(c))
        {
            int state = HallLamp(cx, cy, l);
            if (state >= 0)
            {
                bool alongX = !Map.Solid(Map.At(cx - 1, cy, l)) || !Map.Solid(Map.At(cx + 1, cy, l));
                node.AddChild(new Lamp { State = state, Mask = layer, Position = new Vector3(0, 3, 0), Rotation = new Vector3(0, alongX ? 0 : Mathf.Pi / 2, 0) });
            }
            float h = Map.Rand(cx, cy, l, 31);
            var jitter = new Vector3(Map.Rand(cx, cy, l, 32) - 0.5f, 0, Map.Rand(cx, cy, l, 33) - 0.5f) * 1.6f;
            float spin = Map.Rand(cx, cy, l, 34) * Mathf.Tau;
            if (h < 0.08f) Place(node, "papers", jitter * 0.5f, spin, false);
            else if (h < 0.15f) Place(node, "casings", jitter, spin, false);
            else if (h < (l == 0 ? 0.21f : 0.27f))
            {
                for (int d = 0; d < 4; d++)
                {
                    if (Map.EdgeBetween(cx, cy, l, d) != Map.Edge.Wall) continue;
                    var toWall = new Vector3(Map.Dirs[d].X, 0, Map.Dirs[d].Y);
                    if (h < 0.18f || h > 0.24f) Place(node, "rubble", toWall * 0.85f, spin);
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
            float frame = JailFrame(cx, cy, l);
            var basis = new Basis(Vector3.Up, frame);
            if (HasBunk(cx, cy, l))
            {
                Place(node, "bunk", basis * new Vector3(-0.95f, 0, 0.36f), frame + Mathf.Pi / 2);
                AddBox(body, new Vector3(0.78f, 0.5f, 1.95f), basis * new Vector3(-0.95f, 0.25f, 0.36f), frame);
            }
            else Place(node, "rubble", basis * new Vector3(-0.7f, 0, 0.6f), frame);
            Place(node, "toilet", basis * new Vector3(0.95f, 0, 1.36f), frame);
            AddBox(body, new Vector3(0.46f, 0.95f, 0.5f), basis * new Vector3(0.95f, 0.475f, 1.11f), frame);
            float h = Map.Rand(cx, cy, l, 35);
            if (h < 0.18f) Place(node, "papers", basis * new Vector3(0.3f, 0, -0.5f), h * 40, false);
            else if (h < 0.30f) Place(node, "casings", basis * new Vector3(0.2f, 0, -0.2f), h * 40, false);
        }
        else
        {
            bool centre = IsCentre(cx, cy, l);
            bool interview = c == 'N' && centre;
            if ((cx + cy) % 2 == 0 || interview)
            {
                float r = Map.Rand(cx, cy, l, 3);
                int state = l == 0 ? (r < 0.42f ? 0 : r < 0.60f ? 1 : 2) : (r < 0.22f ? 0 : r < 0.42f ? 1 : 2);
                if (interview) state = Math.Min(state, 1);   // the one lamp over the table always works, more or less
                node.AddChild(new Lamp { State = state, Mask = layer, Position = new Vector3(0, 3, 0) });
            }
            foreach (var p in PropsFor(cx, cy, l))
            {
                Place(node, p.Name, p.Pos, p.Yaw);
                if (p.Box != Vector3.Zero) AddBox(body, p.Box, p.Pos + Vector3.Up * (p.Box.Y / 2), p.Yaw);
            }
            if (Map.Rand(cx, cy, l, 36) < 0.12f) Place(node, "papers", new Vector3(0.9f, 0, -0.9f), cx + cy, false);
        }

        if (_spawns.TryGetValue(key, out var list))
            foreach (var s in list)
                if (!Taken.Contains(s.Id))
                    node.AddChild(new Pickup { Spawn = s, Layer = layer });
    }

    /// <summary>Rotation of a jail cell's furniture frame: local -Z points at the bars.</summary>
    static float JailFrame(int x, int y, int l)
    {
        int f = Map.JailFront(x, y, l);
        if (f < 0) return 0;
        return Mathf.Atan2(-Map.Dirs[f].X, -Map.Dirs[f].Y);
    }

    static bool HasBunk(int x, int y, int l) => Map.Rand(x, y, l, 5) > 0.12f;

    static bool IsCentre(int x, int y, int l)
    {
        for (int d = 0; d < 4; d++)
            if (Map.EdgeBetween(x, y, l, d) != Map.Edge.None) return false;
        return true;
    }

    // what stands against the walls of each kind of room
    static readonly Dictionary<char, string[]> RoomProps = new()
    {
        ['R'] = new[] { "desk", "locker", "locker_open", "shelf", "chair" },
        ['O'] = new[] { "desk", "bookshelf", "locker", "bookshelf", "chair" },
        ['S'] = new[] { "barrel", "shelf", "barrel", "rubble" },
        ['I'] = new[] { "gurney", "shelf", "locker_open", "gurney" },
        ['M'] = new[] { "shelf", "barrel", "chair", "locker" },
        ['N'] = new[] { "chair" },
        ['A'] = new[] { "locker", "locker_open", "shelf", "locker", "desk" },
        ['W'] = new[] { "bunk", "bunk", "locker" },
        ['T'] = new[] { "desk", "shelf", "locker" },
        ['L'] = new[] { "bookshelf", "bookshelf", "bookshelf", "desk" },
        ['V'] = new[] { "bunk", "locker" },
        ['U'] = new[] { "barrel", "rubble" },
        ['X'] = new[] { "shelf", "locker_open", "desk", "barrel" },
        ['Y'] = new[] { "rubble", "barrel", "rubble" },
        ['Q'] = new[] { "chair", "chair", "bookshelf" },
        ['E'] = new[] { "shelf", "shelf", "locker", "desk" },
        ['K'] = new[] { "cage", "cage", "cage", "barrel" },
        ['B'] = new[] { "pipes", "pipes", "barrel", "boiler" },
        ['P'] = new[] { "pipes", "pipes", "barrel" },
        ['G'] = new[] { "gurney", "locker", "gurney", "shelf" },
        ['H'] = new[] { "bookshelf", "bookshelf", "bookshelf", "desk" },
        ['F'] = new[] { "barrel", "shelf", "rubble", "barrel" },
        ['Z'] = new[] { "bunk", "desk", "bookshelf" },
    };

    // and what stands in the middle of the floor
    static readonly Dictionary<char, string> CentreProps = new()
    {
        ['M'] = "table", ['N'] = "table", ['Q'] = "table", ['I'] = "gurney", ['G'] = "gurney", ['K'] = "cage",
        ['B'] = "boiler", ['L'] = "bookshelf", ['H'] = "bookshelf", ['E'] = "shelf", ['X'] = "shelf", ['F'] = "barrel",
    };

    static readonly Dictionary<string, Vector3> PropBox = new()
    {
        ["desk"] = new Vector3(1.4f, 0.78f, 0.70f),
        ["table"] = new Vector3(1.3f, 0.76f, 0.75f),
        ["chair"] = new Vector3(0.42f, 0.95f, 0.42f),
        ["locker"] = new Vector3(0.45f, 1.85f, 0.50f),
        ["locker_open"] = new Vector3(0.45f, 1.85f, 0.50f),
        ["shelf"] = new Vector3(1.2f, 1.9f, 0.40f),
        ["bookshelf"] = new Vector3(1.2f, 1.9f, 0.40f),
        ["barrel"] = new Vector3(0.58f, 0.9f, 0.58f),
        ["bunk"] = new Vector3(1.95f, 0.5f, 0.78f),
        ["gurney"] = new Vector3(1.9f, 0.9f, 0.62f),
        ["cage"] = new Vector3(1.1f, 0.87f, 0.75f),
        ["boiler"] = new Vector3(1.95f, 1.36f, 1.1f),
        ["pipes"] = new Vector3(0.95f, 3.0f, 0.30f),
        ["rubble"] = new Vector3(0, 0, 0.8f),
    };

    /// <summary>Things you can find something lying on, and how high their tops are.</summary>
    static readonly Dictionary<string, float> Surfaces = new() { ["desk"] = 0.765f, ["table"] = 0.762f, ["gurney"] = 0.878f };

    /// <summary>The furniture in this room cell: one piece against a wall, or a group in the middle of the floor.</summary>
    public static List<Prop> PropsFor(int x, int y, int l)
    {
        var result = new List<Prop>();
        char c = Map.At(x, y, l);
        if (!RoomProps.TryGetValue(c, out var options)) return result;

        if (IsCentre(x, y, l))
        {
            if (!CentreProps.TryGetValue(c, out var name) || Map.Rand(x, y, l, 45) > 0.78f) return result;
            float yaw = (Map.Hash(x, y, l, 46) % 2) * Mathf.Pi / 2 + (Map.Rand(x, y, l, 47) - 0.5f) * 0.16f;
            if (name == "bookshelf" || name == "shelf") yaw = Mathf.Pi / 2;   // stacks run in rows
            result.Add(new Prop { Name = name, Pos = Vector3.Zero, Yaw = yaw, Box = PropBox[name] });
            if (name == "table")
            {
                var basis = new Basis(Vector3.Up, yaw);
                int n = 0;
                foreach (var (sx, sz) in new[] { (-0.3f, 0.72f), (0.32f, -0.74f), (0.3f, 0.76f), (-0.32f, -0.7f) })
                {
                    if (Map.Rand(x, y, l, 50 + n++) < (c == 'N' ? (n <= 2 ? 0f : 1f) : 0.35f)) continue;
                    float turn = yaw + (sz > 0 ? Mathf.Pi : 0) + (Map.Rand(x, y, l, 60 + n) - 0.5f) * 0.7f;
                    result.Add(new Prop { Name = "chair", Pos = basis * new Vector3(sx, 0, sz), Yaw = turn, Box = PropBox["chair"] });
                }
            }
            return result;
        }

        if (Map.Rand(x, y, l, 41) > 0.82f) return result;
        int start = (int)(Map.Hash(x, y, l, 42) % 4);
        for (int i = 0; i < 4; i++)
        {
            int d = (start + i) % 4;
            if (Map.EdgeBetween(x, y, l, d) != Map.Edge.Wall) continue;
            string name = options[Map.Hash(x, y, l, 43) % options.Length];
            var box = PropBox[name];
            var toWall = new Vector3(Map.Dirs[d].X, 0, Map.Dirs[d].Y);
            var along = new Vector3(-toWall.Z, 0, toWall.X);
            float slack = (2.5f - box.X) / 2;
            var pos = toWall * (Half - 0.12f - box.Z / 2 - 0.03f) + along * ((Map.Rand(x, y, l, 44) - 0.5f) * 2 * Mathf.Max(0, slack));
            result.Add(new Prop { Name = name, Pos = pos, Yaw = Mathf.Atan2(-toWall.X, -toWall.Z), Box = name == "rubble" ? Vector3.Zero : box });
            break;
        }
        return result;
    }

    // ------------------------------------------------------------------ things to find
    class Slot
    {
        public Vector3I Cell;
        public Vector3 Pos;
        public char Zone;
        public string Kind;   // floor, bunk, top (of a desk, table or gurney)
        public bool Used;
    }

    void BuildSpawns()
    {
        var rng = new Random(4242);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var slots = new List<Slot>();
        for (int l = 0; l < Map.LevelCount; l++)
            for (int y = 0; y < Map.H; y++)
                for (int x = 0; x < Map.W; x++)
                {
                    char c = Map.At(x, y, l);
                    var cell = new Vector3I(x, y, l);
                    if (Map.Solid(c) || c == 'D' || Map.Stair(c)) continue;
                    if (c == 'c')
                    {
                        var basis = new Basis(Vector3.Up, JailFrame(x, y, l));
                        if (HasBunk(x, y, l)) slots.Add(new Slot { Cell = cell, Zone = c, Kind = "bunk", Pos = basis * new Vector3(-0.95f + R(-0.1f, 0.1f), 0.535f, 0.55f + R(-0.3f, 0.5f)) });
                        slots.Add(new Slot { Cell = cell, Zone = c, Kind = "floor", Pos = basis * new Vector3(R(0.1f, 0.7f), 0, R(-0.8f, 0.3f)) });
                    }
                    else if (Map.Hall(c))
                    {
                        slots.Add(new Slot { Cell = cell, Zone = c, Kind = "floor", Pos = new Vector3(R(-0.9f, 0.9f), 0, R(-0.9f, 0.9f)) });
                    }
                    else
                    {
                        bool top = false;
                        foreach (var p in PropsFor(x, y, l))
                        {
                            if (!Surfaces.TryGetValue(p.Name, out float h)) continue;
                            var basis = new Basis(Vector3.Up, p.Yaw);
                            slots.Add(new Slot { Cell = cell, Zone = c, Kind = "top", Pos = p.Pos + basis * new Vector3(R(-0.45f, 0.2f), h, R(-0.15f, 0.15f)) });
                            top = true;
                        }
                        // on the floor, clear of whatever stands in the middle
                        var at = top || IsCentre(x, y, l) ? new Vector3(R(0.9f, 1.2f), 0, R(-1.2f, -0.9f)) : new Vector3(R(-0.5f, 0.5f), 0, R(-0.5f, 0.5f));
                        slots.Add(new Slot { Cell = cell, Zone = c, Kind = "floor", Pos = at });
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
        bool Up(Slot s) => s.Cell.Z == 0;
        bool Down(Slot s) => s.Cell.Z == 1;
        bool In(Slot s, string zones) => zones.IndexOf(s.Zone) >= 0;

        // the first thing you see when you wake up
        Put("book_door", s => s.Cell == Map.StartCell && s.Kind == "floor");
        Put("book_liar", s => Up(s) && In(s, "RT") && s.Kind == "top");
        Put("book_catalogue", s => Up(s) && s.Zone == 'L');
        Put("book_zeno", s => Up(s) && HallS(s) && s.Cell.Y == 7);
        Put("book_visitors", s => Up(s) && Jail(s) && s.Kind == "bunk" && s.Cell.Y >= 18);
        Put("book_ship", s => Up(s) && s.Zone == 'O');
        Put("book_minutes", s => Up(s) && s.Zone == 'N' && s.Kind == "top");
        Put("book_round", s => Up(s) && s.Zone == 'A');
        Put("book_stairs", s => Down(s) && HallS(s) && s.Cell.X == 14 && s.Cell.Y >= 9 && s.Cell.Y <= 11);
        Put("book_kennel", s => Down(s) && s.Zone == 'K');

        Put("pistol", s => Up(s) && s.Zone == 'A' && s.Kind == "top");
        Put("pistol", s => Up(s) && Jail(s) && s.Kind == "floor" && s.Cell.Y == 8);
        Put("pistol", s => Down(s) && s.Zone == 'Z');
        for (int i = 0; i < 2; i++) Put("ammobox", s => Up(s) && s.Zone == 'A');
        Put("ammobox", s => Up(s) && In(s, "EX"));
        Put("ammobox", s => Down(s) && In(s, "ZF"));
        Put("ammobox", s => Down(s) && Jail(s));
        Put("magazine", s => Up(s) && s.Zone == 'A');
        Put("magazine", s => Up(s) && In(s, "WT"));
        Put("magazine", s => Up(s) && Jail(s));
        Put("magazine", s => Down(s) && In(s, "KG"));
        Put("magazine", s => Down(s) && HallS(s));
        for (int i = 0; i < 4; i++) Put("rounds", s => Up(s) && HallS(s));
        for (int i = 0; i < 3; i++) Put("rounds", s => Up(s) && Jail(s));
        for (int i = 0; i < 2; i++) Put("rounds", s => Up(s) && Map.Room(s.Zone));
        for (int i = 0; i < 4; i++) Put("rounds", s => Down(s));
        for (int i = 0; i < 6; i++) Put("can", s => Up(s) && Jail(s));
        for (int i = 0; i < 3; i++) Put("can", s => Up(s) && In(s, "SUY"));
        for (int i = 0; i < 3; i++) Put("can", s => Up(s) && s.Zone == 'M');
        for (int i = 0; i < 2; i++) Put("can", s => Up(s) && HallS(s));
        for (int i = 0; i < 3; i++) Put("can", s => Down(s) && In(s, "KGB"));
        for (int i = 0; i < 4; i++) Put("can", Down);
        // Added last, so the numbers of everything above (which saved games remember) stay as they were.
        Put("pistol", s => Down(s) && Jail(s) && s.Kind == "bunk");
        const int MinPistols = 4;
        int Pistols() => _spawns.Values.Sum(list => list.Count(sp => sp.Item == "pistol"));
        while (Pistols() < MinPistols) Put("pistol", s => Map.Room(s.Zone));
        GD.Print($"World: {id} things to find, {Pistols()} of them pistols");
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
    public uint Mask = 1;
    const float Energy = 2.5f;
    OmniLight3D _light;
    BaseMaterial3D _tube;
    AudioStreamPlayer3D _buzz;
    float _timer;
    bool _lit = true;

    public override void _Ready()
    {
        var mesh = Kit.Make("lamp", false);
        mesh.Layers = Mask;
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
            LightCullMask = Mask | World.HandLayer,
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
