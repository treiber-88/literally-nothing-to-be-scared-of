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
    /// <summary>Rounds in it, for something that was dropped; -1 means as found.</summary>
    public int Charge = -1;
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
    /// <summary>Every level's layer at once (the name is from when there were two).</summary>
    public const uint BothLayers = 1048565;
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
    /// <summary>Things the players have put down or thrown, by id (1000 and up).</summary>
    public readonly Dictionary<int, Spawn> Dropped = new();
    /// <summary>Where the ceiling guns are: x, y, level. The number of each is its place in this list.</summary>
    public static readonly Vector3I[] TurretCells =
    {
        new(26, 7, 0), new(11, 16, 0), new(20, 21, 0), new(14, 7, 1), new(23, 18, 1), new(9, 12, 1), new(20, 3, 1), new(22, 14, 2),
        // the tripod in the cistern, then the ceiling guns of level -12
        new(21, 16, 4),
        new(25, 8, 4), new(25, 20, 4), new(14, 11, 4), new(8, 11, 4), new(2, 6, 4), new(2, 17, 4), new(14, 5, 4), new(14, 18, 4),
        new(20, 21, 4), new(8, 2, 4), new(20, 2, 4), new(29, 12, 4), new(8, 23, 4), new(22, 23, 4), new(20, 11, 4),
        // the laboratory
        new(15, 8, 5), new(20, 14, 5), new(9, 18, 5),
        // level -14
        new(28, 16, 6), new(28, 7, 6), new(22, 12, 6), new(16, 7, 6), new(4, 7, 6), new(10, 3, 6), new(8, 12, 6), new(22, 3, 6),
        // level -15, past the long hall
        new(20, 2, 7), new(10, 2, 7), new(6, 6, 7), new(6, 12, 7), new(13, 14, 7),
        // level -16: the halls, two of the rooms, and last the second tripod
        new(14, 4, 8), new(14, 16, 8), new(19, 2, 8), new(23, 6, 8), new(23, 14, 8), new(19, 18, 8), new(19, 10, 8), new(18, 6, 8), new(18, 14, 8),
        new(28, 6, 8),
        // level -17, between the main hall and the elevator: two in the hall north, three in the guard room, two round the corner,
        // two over the big room, one in the hall south, two in the last room; and last the third tripod
        new(17, 19, 9), new(17, 15, 9), new(15, 10, 9), new(21, 10, 9), new(19, 9, 9), new(18, 5, 9), new(14, 4, 9),
        new(7, 2, 9), new(7, 6, 9), new(7, 9, 9), new(5, 12, 9), new(9, 13, 9),
        new(4, 4, 9),
        // level -18: three in the long hall, the rest in the halls round it and two of the rooms
        new(9, 6, 10), new(18, 6, 10), new(22, 6, 10), new(15, 9, 10), new(15, 14, 10), new(13, 17, 10), new(8, 10, 10), new(8, 14, 10), new(12, 12, 10),
        new(10, 20, 10), new(18, 20, 10), new(23, 20, 10), new(19, 16, 10), new(19, 10, 10),
        // level -20: three on the ceilings, and the fourth and fifth tripods
        new(16, 13, 13), new(10, 3, 13), new(28, 10, 13),
        new(25, 6, 13), new(19, 13, 13),
        // level -21: six on the ceilings and a tripod
        new(6, 8, 14), new(18, 7, 14), new(30, 8, 14), new(14, 12, 14), new(27, 12, 14), new(20, 22, 14), new(15, 8, 14),
        // level -22: the same, and three more on the way round to the doors
        new(18, 8, 15), new(18, 21, 15), new(12, 3, 15), new(4, 7, 15), new(4, 16, 15), new(13, 22, 15), new(22, 8, 15), new(26, 4, 15), new(29, 7, 15), new(15, 6, 15),
        // level -23: six and a tripod
        new(4, 8, 16), new(16, 7, 16), new(29, 8, 16), new(10, 3, 16), new(23, 12, 16), new(10, 22, 16), new(26, 8, 16),
        // level -24: eleven on the ceilings, and the three tripods of the test hall
        new(15, 9, 17), new(4, 9, 17), new(28, 9, 17), new(22, 5, 17), new(10, 12, 17), new(15, 16, 17), new(4, 16, 17), new(28, 16, 17), new(22, 19, 17), new(18, 24, 17), new(8, 3, 17),
        new(14, 0, 17), new(16, 2, 17), new(18, 1, 17),
    };
    public const int BigTurret = 8;
    /// <summary>The tripod in the long room of -16. It is the same machine, made to fit under a ceiling.</summary>
    public static readonly int BigTurret2 = Array.IndexOf(TurretCells, Sixteen.TripodCell);
    /// <summary>And the one in the big room of -17, between anybody and the elevator.</summary>
    public static readonly int BigTurret3 = Array.IndexOf(TurretCells, Seventeen.TripodCell);
    /// <summary>And the two on -20, one at the end of each of its long rooms.</summary>
    public static readonly int BigTurret4 = Array.IndexOf(TurretCells, Twenty.Tripods[0]), BigTurret5 = Array.IndexOf(TurretCells, Twenty.Tripods[1]);
    public static bool IsBig(int turret) => (turret >= 0 && turret < TurretCells.Length && (Array.IndexOf(Under.Tripods, TurretCells[turret]) >= 0 || Array.IndexOf(Tall.Tripods, TurretCells[turret]) >= 0)) || turret == BigTurret || turret == BigTurret2 || turret == BigTurret3 || turret == BigTurret4 || turret == BigTurret5;
    /// <summary>Where somebody has scratched the tripod on a wall: the cell, and which of its sides (N E S W).</summary>
    public static readonly (Vector3I cell, int dir, string picture)[] Drawings =
    {
        (new(18, 16, 0), 2, "tripod_signed"), (new(20, 23, 1), 3, "tripod"), (new(10, 15, 2), 3, "tripod_signed"), (new(14, 15, 3), 1, "tripod"),
        (new(13, 16, 3), 2, "tripod_signed"), (new(24, 16, 4), 0, "tripod"),
        // in the armoury of -12, facing you as you come in: an arrow toward the evidence room
        (new(6, 6, 4), 2, "arrow"),
        // on the back wall of the armoury of -14: the talk somebody gave about the rifle
        (new(21, 5, 6), 0, "funny"),
        // -15: the number, on the wall beside the door it opens, and the three pictures in the white room
        (new(25, 12, 7), 3, "code"), (new(11, 10, 7), 2, "chimera"), (new(15, 10, 7), 2, "ifshot"), (new(19, 10, 7), 2, "rabbit"),
        // -16: what the door to the slide wants, on the wall beside it
        (new(28, 14, 8), 2, "sum"),
    };
    /// <summary>How big each of those is on its wall, and how high its middle is.</summary>
    static (float size, float height) DrawingPlace(string picture) => picture switch
    {
        "funny" => (2.7f, 1.55f), "arrow" => (2.4f, 2.15f), "ifshot" => (2.9f, 1.5f), "chimera" or "rabbit" => (2.6f, 1.55f), "code" => (1.9f, 1.5f), "sum" => (1.45f, 2.0f),
        _ => (1.5f, 1.45f),
    };
    /// <summary>The coded doors that have been given their numbers: the one to -14, and the one to -15.</summary>
    public readonly bool[] CodesOpen = new bool[Code.DoorCells.Length];
    public bool CodeOpen { get => CodesOpen[0]; set => CodesOpen[0] = value; }
    /// <summary>The figure has gone through the door to -15 and shut it behind itself.</summary>
    public bool Sealed;
    /// <summary>On -15: the man has been thrown out of the DO NOT ENTER door and it has shut; and the one behind it has been shot.</summary>
    public bool Punched, GuardDead;
    /// <summary>On -16: whoever was shooting across the first hall has done it, and gone.</summary>
    public bool Crossfire;
    /// <summary>The file on the computer by the door to -16, as whoever was last at the keyboard left it.</summary>
    public string Script = DoorScript.Original;
    /// <summary>The three lines in the plant room of -14 (one bit each, set is open), how much of the hall is alight, and how full the room is.</summary>
    public int Lines = Deep.StartMask;
    public float Fire = 1f, Pool = 1f;
    public bool Spraying => Lines == Deep.SprayMask;

    public void SetLines(int mask, bool effects)
    {
        if (Lines == mask) return;
        Lines = mask;
        if (!effects || Player.I == null) return;
        var at = Map.Center(Deep.ManifoldCell.X, Deep.ManifoldCell.Y, Deep.ManifoldCell.Z) + new Vector3(0, 1.2f, -0.9f);
        Sfx.At(at, "valve_turn", 0f, (float)GD.RandRange(0.92, 1.06), 6f);
        if (Spraying) Sfx.At(at, "pipe_knock", 2f, 1f, 10f);
    }
    /// <summary>Which line of the valve wall is open (-1: none), and how full the cistern is (1 full, 0 empty).</summary>
    public int Valve = -1;
    public float Water = 1f;
    public bool WaterMoving => (Valve == Cistern.Drain && Water > 0) || (Valve == Cistern.Fill && Water < 1);
    /// <summary>The cistern under -19: whether its drain is open, and how full it is.</summary>
    public bool Drain2;
    public float Water2 = 1f;
    /// <summary>The travelling beams of -18 and -20: how far each has gone since it was sent (out and back), or -1 when it is home.</summary>
    public readonly float[] Sweeps = { -1f, -1f };
    /// <summary>The file on the laser backend in the computer room of -17, and the speed it gives, in centimetres a second.</summary>
    public string LaserCode = LaserScript.Original;
    public int LaserSpeed = LaserScript.Default;
    /// <summary>What that file says a barrier does at the far end of its hall: stands there (true), or turns and comes back.</summary>
    public bool LaserStops;
    /// <summary>Is this barrier standing at the far end, held there by the file?</summary>
    public bool Stopped(int i) => LaserStops && Sweeps[i] >= Sweep.Length(i) && Sweeps[i] <= Sweep.Length(i) + 0.001f;
    /// <summary>The workstations of -17 that somebody has given the right password to: one bit each.</summary>
    public int Signed;

    public void SetLaserCode(string code)
    {
        LaserCode = code ?? LaserScript.Original;
        var v = LaserScript.Ask(LaserCode);
        LaserSpeed = v.Ran ? v.Speed : LaserScript.Default;
        LaserStops = v.Ran && v.Stops;
    }

    public void SetDrain(bool open, bool effects)
    {
        if (Drain2 == open) return;
        Drain2 = open;
        if (!effects || Player.I == null) return;
        var at = Map.Center(Cistern.WheelCell.X, Cistern.WheelCell.Y, Cistern.WheelCell.Z) + new Vector3(0, 1.2f, -0.9f);
        Sfx.At(at, "valve_turn", 0f, (float)GD.RandRange(0.92, 1.06), 6f);
    }

    /// <summary>Sends the beams of one hall off down it. False if they are already out.</summary>
    public bool StartSweep(int i, bool effects = true)
    {
        if (Sweeps[i] >= 0) return false;
        Sweeps[i] = 0;
        if (effects) LaserRun.Sent(i);
        return true;
    }

    /// <summary>Is the door in this doorway standing open? (A door that nobody has touched is as the building left it.)</summary>
    public bool DoorOpen(Vector3I key) => Last.IndexOf(key) is int last and >= 0 ? LastOpen(last) : Gates.IndexOf(key) is int gate and >= 0 ? GateOpen(gate) : DoorStates.TryGetValue(key, out var st) ? st.open : Map.Rand(key.X, key.Y, key.Z, 21) < 0.74f;

    public void SetValve(int valve, bool effects)
    {
        if (Valve == valve) return;
        Valve = valve;
        if (!effects || Player.I == null) return;
        var at = Map.Center(Cistern.ValveCell.X, Cistern.ValveCell.Y, Cistern.ValveCell.Z) + new Vector3(1.5f, 1.2f, -0.9f);
        Sfx.At(at, "valve_turn", 0f, (float)GD.RandRange(0.92, 1.06), 6f);
        if (valve == 2) Sfx.At(at, "pipe_knock", 2f, 1f, 10f);
    }
    /// <summary>Turrets that have been hit: how much is left of them. Missing means untouched.</summary>
    public readonly Dictionary<int, int> TurretHp = new();
    public readonly Dictionary<int, Turret> Turrets = new();
    /// <summary>The six circuits of the breaker box (see Power): true is on.</summary>
    public readonly bool[] Breakers = { true, true, true, true, true, true };
    public BreakerBox Box;
    public LaserGate Gate;
    /// <summary>For each cell a cable passes through: which circuit, and the sides it comes in and leaves by (-1: it starts or ends here).</summary>
    readonly Dictionary<Vector3I, List<(int circuit, int from, int to)>> _cables = new();

    public int BreakerMask
    {
        get
        {
            int m = 0;
            for (int i = 0; i < Power.Count; i++) if (Breakers[i]) m |= 1 << i;
            return m;
        }
    }

    /// <summary>Sets every circuit at once (a saved game, or what the other player did).</summary>
    public void ApplyBreakers(int mask, bool effects)
    {
        for (int i = 0; i < Power.Count; i++) SetBreaker(i, (mask & (1 << i)) != 0, effects);
    }

    public void SetBreaker(int circuit, bool on, bool effects)
    {
        if (Breakers[circuit] == on) return;
        Breakers[circuit] = on;
        if (Box != null && IsInstanceValid(Box)) Box.Refresh();
        if (Gate != null && IsInstanceValid(Gate)) Gate.Refresh();
        if (circuit == Power.Lights)
            foreach (var lamp in Lamp.All) lamp.Power();
        if (!effects || Player.I == null || Map.LevelOf(Player.I.GlobalPosition.Y) != Power.BoxCell.Z) return;
        var end = Power.Ends[circuit];
        var at = Map.Center(end.X, end.Y, end.Z) + Vector3.Up * 1.5f;
        if (circuit == Power.Lights && !on) Sfx.Flat("powerdown", -8f);
        else if (circuit == Power.Pumps || ((circuit == Power.LaserA || circuit == Power.LaserB) && !on)) Sfx.At(at, "powerdown", 2f, on ? 1.5f : 1f, 20f, 3000f);
        else if (circuit == Power.Kennels)
        {
            Sfx.At(at, "gate_rattle", 4f, 0.9f, 22f, 4000f);
            if (!on) Sfx.At(at, Sfx.Pick("howl", 2), 6f, 1f, 30f, 3000f);
        }
    }

    /// <summary>Lays the six cables: shortest way through the halls from the box to whatever each one feeds.</summary>
    void RouteCables()
    {
        var from = new Dictionary<Vector3I, int>();
        var queue = new Queue<Vector3I>();
        from[Power.BoxCell] = -1;
        queue.Enqueue(Power.BoxCell);
        while (queue.Count > 0)
        {
            var k = queue.Dequeue();
            for (int d = 0; d < 4; d++)
            {
                var n = new Vector3I(k.X + Map.Dirs[d].X, k.Y + Map.Dirs[d].Y, k.Z);
                char c = Map.At(n.X, n.Y, n.Z);
                if (from.ContainsKey(n) || Map.Solid(c) || Map.Stair(c) || c == 'c' || Map.EdgeBetween(k.X, k.Y, k.Z, d) != Map.Edge.None) continue;
                from[n] = (d + 2) % 4;   // the side of n that faces back toward the box
                queue.Enqueue(n);
            }
        }
        for (int circuit = 0; circuit < Power.Count; circuit++)
        {
            var k = Power.Ends[circuit];
            if (!from.ContainsKey(k)) continue;
            int leave = -1;
            while (true)
            {
                int back = from[k];
                if (!_cables.TryGetValue(k, out var list)) _cables[k] = list = new List<(int, int, int)>();
                list.Add((circuit, back, leave));
                if (back < 0) break;
                k = new Vector3I(k.X + Map.Dirs[back].X, k.Y + Map.Dirs[back].Y, k.Z);
                leave = (back + 2) % 4;
            }
        }
    }

    void BuildCables(Node3D node, Vector3I key, List<(int circuit, int from, int to)> runs, uint layer)
    {
        const float y = Power.CableY;
        Vector3 Edge(int dir, float o) => dir switch
        {
            0 => new Vector3(o, y, -Half), 2 => new Vector3(o, y, Half), 1 => new Vector3(Half, y, o), _ => new Vector3(-Half, y, o),
        };
        // a hanger for the bundle
        Power.Wire(node, Power.Count, new Vector3(-0.19f, y + 0.024f, -0.19f), new Vector3(0.19f, y + 0.024f, 0.19f), layer, 0.012f);
        Power.Wire(node, Power.Count, new Vector3(0, y + 0.024f, 0), new Vector3(0, 3, 0), layer, 0.007f);
        foreach (var (circuit, from, to) in runs)
        {
            float o = Power.Lane(circuit);
            var mid = new Vector3(o, y, o);
            if (from >= 0) Power.Wire(node, circuit, mid, Edge(from, o), layer);
            else
            {
                // out of the top of the box on the north wall, and up
                var gland = new Vector3(-o * 0.5f, 1.92f, -1.30f);
                Power.Wire(node, circuit, gland, new Vector3(gland.X, y, gland.Z), layer);
                Power.Wire(node, circuit, new Vector3(gland.X, y, gland.Z), mid, layer);
            }
            if (to >= 0)
            {
                Power.Wire(node, circuit, mid, Edge(to, o), layer);
                if (circuit == Power.Lights && HallLamp(key.X, key.Y, key.Z) >= 0) Power.Wire(node, circuit, mid, new Vector3(0, 2.96f, 0), layer);
                continue;
            }
            // where it ends
            if (circuit == Power.LaserA || circuit == Power.LaserB)
                Power.Wire(node, circuit, mid, new Vector3(1.42f, 2.70f, circuit == Power.LaserA ? -1.33f : 1.33f), layer);
            else if (circuit == Power.Lights) Power.Wire(node, circuit, mid, new Vector3(0, 2.96f, 0), layer);
            else if (circuit == Power.Turrets) Power.Wire(node, circuit, mid, new Vector3(0.1f, 2.96f, HallLamp(key.X, key.Y, key.Z) >= 0 ? 0.95f : 0.1f), layer);
            else
            {
                var corner = new Vector3(1.28f, y, 1.28f);
                Power.Wire(node, circuit, mid, corner, layer);
                Power.Wire(node, circuit, corner, new Vector3(corner.X, 0.02f, corner.Z), layer);
            }
        }
    }
    /// <summary>What the player has seen of each level, for the map: one flag per cell.</summary>
    public readonly bool[][] Seen = Enumerable.Range(0, Map.LevelCount).Select(_ => new bool[Map.W * Map.H]).ToArray();
    Vector3I _sawFrom = new(int.MinValue, 0, 0);
    int _dropCount;

    // ------------------------------------------------------------------ things put down again
    /// <summary>Every player numbers their own, with their seat in the low part, so no two ever collide.</summary>
    const int DropStride = 4096;
    public int NextDropId() => 1000 + DropStride * _dropCount++ + Game.Main.Net.Seat;

    public static Vector3I KeyOf(Vector3 pos)
    {
        var c = Map.CellOf(pos);
        return new Vector3I(c.X, c.Y, Map.LevelOf(pos.Y));
    }

    /// <summary>The most people there have been in this game at once. Each one after the first has a rifle of their own
    /// in the armoury of -14, and a fifth again of the ammunition that lies in rooms.</summary>
    public int Crowd { get; private set; } = 1;
    public const int MostCrowd = 8;
    Spawn _firstRifle;
    List<Spawn> _roomAmmo = new();

    /// <summary>Somebody else has come in (or a game is being loaded that somebody else was once in). It never goes down.</summary>
    public void SetCrowd(int players)
    {
        players = Math.Clamp(players, 1, MostCrowd);
        while (Crowd < players) AddFor(++Crowd);
    }

    /// <summary>What there is more of for the player with this number (2 and up). The same things, in the same places, on every machine.</summary>
    void AddFor(int player)
    {
        int k = 0;
        if (_firstRifle != null)
        {
            // laid beside the first, the same way round: one each side, then the next pair further out
            int n = player - 1;
            float off = 0.10f * ((n + 1) / 2) * (n % 2 == 1 ? 1 : -1);
            Extra(_firstRifle, player, k, _firstRifle.Pos + new Basis(Vector3.Up, _firstRifle.Yaw) * new Vector3(off, 0.004f * n, 0), _firstRifle.Yaw);
        }
        k++;
        // every fifth thing, and a different fifth for each of them
        for (int i = 0; i < _roomAmmo.Count; i++)
        {
            if (i % 5 != (player - 2) % 5) continue;
            var of = _roomAmmo[i];
            float a = player * 2.4f + i * 1.3f, r = of.Pos.Y > 0.1f ? 0.16f : 0.30f;   // closer in on a table than on a floor
            var pos = of.Pos + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            pos = new Vector3(Mathf.Clamp(pos.X, -1.25f, 1.25f), pos.Y, Mathf.Clamp(pos.Z, -1.25f, 1.25f));
            Extra(of, player, k++, pos, a * 1.7f);
        }
    }

    void Extra(Spawn of, int player, int k, Vector3 pos, float yaw)
    {
        // (numbered below nought, so that nothing that was already lying anywhere changes its number)
        var s = new Spawn { Id = -(player * 1000 + k) - 1, Cell = of.Cell, Pos = pos, Yaw = yaw, Item = of.Item };
        if (!_spawns.TryGetValue(s.Cell, out var list)) _spawns[s.Cell] = list = new List<Spawn>();
        list.Add(s);
        if (!Taken.Contains(s.Id) && _cells.TryGetValue(s.Cell, out var node) && IsInstanceValid(node))
            node.AddChild(new Pickup { Spawn = s, Layer = MaskOr(StairMask(s.Cell.X, s.Cell.Y, s.Cell.Z), s.Cell.Z) });
    }

    public void AddDropped(Spawn s)
    {
        Dropped[s.Id] = s;
        _dropCount = Math.Max(_dropCount, (s.Id - 1000) / DropStride + 1);
        if (!_spawns.TryGetValue(s.Cell, out var list)) _spawns[s.Cell] = list = new List<Spawn>();
        list.Add(s);
        if (_cells.TryGetValue(s.Cell, out var node) && IsInstanceValid(node))
        {
            uint layer = MaskOr(StairMask(s.Cell.X, s.Cell.Y, s.Cell.Z), s.Cell.Z);
            node.AddChild(new Pickup { Spawn = s, Layer = layer });
        }
    }

    /// <summary>Puts an item down at a place in the world, where it stays until someone takes it.</summary>
    public Spawn DropAt(string item, Vector3 at, float yaw, int charge, int id = -1)
    {
        var key = KeyOf(at);
        if (Map.Solid(Map.At(key.X, key.Y, key.Z)) && Player.I != null)
        {
            at = Player.I.GlobalPosition;
            key = KeyOf(at);
        }
        var s = new Spawn { Id = id >= 0 ? id : NextDropId(), Cell = key, Pos = at - Map.Center(key.X, key.Y, key.Z), Yaw = yaw, Item = item, Charge = charge };
        AddDropped(s);
        return s;
    }

    /// <summary>Someone picked it up: an original is remembered as gone, a dropped thing simply stops being there.</summary>
    public void MarkTaken(int id)
    {
        if (Dropped.Remove(id, out var s))
        {
            if (_spawns.TryGetValue(s.Cell, out var list)) list.Remove(s);
        }
        else Taken.Add(id);
    }

    // ------------------------------------------------------------------ what has been seen, for the map
    void Mark(int x, int y, int l)
    {
        if (Map.InBounds(x, y)) Seen[l][y * Map.W + x] = true;
    }

    /// <summary>Call as the player moves: where they stand, the room they are in, and a little way down each open hall.</summary>
    public void See(Vector3 pos)
    {
        var key = KeyOf(pos);
        if (key == _sawFrom) return;
        _sawFrom = key;
        int l = key.Z;
        char here = Map.At(key.X, key.Y, l);
        if (Map.Solid(here)) return;
        var queue = new Queue<Vector2I>();
        queue.Enqueue(new Vector2I(key.X, key.Y));
        Mark(key.X, key.Y, l);
        // the whole of a room is taken in at a glance
        while (Map.Room(here) && queue.Count > 0)
        {
            var q = queue.Dequeue();
            foreach (var d in Map.Dirs)
            {
                int nx = q.X + d.X, ny = q.Y + d.Y;
                if (!Map.InBounds(nx, ny) || Seen[l][ny * Map.W + nx] || Map.Fold(Map.At(nx, ny, l)) != Map.Fold(here)) continue;
                Mark(nx, ny, l);
                queue.Enqueue(new Vector2I(nx, ny));
            }
        }
        // and three cells along anything open (or barred: you can see through bars)
        for (int d = 0; d < 4; d++)
        {
            int x = key.X, y = key.Y;
            for (int step = 0; step < 3; step++)
            {
                if (Map.EdgeBetween(x, y, l, d) == Map.Edge.Wall) break;
                x += Map.Dirs[d].X;
                y += Map.Dirs[d].Y;
                if (Map.Solid(Map.At(x, y, l))) break;
                Mark(x, y, l);
                // the cells either side of a hall show their bars as you pass
                for (int side = 1; side < 4; side += 2)
                {
                    int sd = (d + side) % 4;
                    if (Map.EdgeBetween(x, y, l, sd) == Map.Edge.Bars) Mark(x + Map.Dirs[sd].X, y + Map.Dirs[sd].Y, l);
                }
                if (Map.At(x, y, l) == 'c') break;
            }
        }
    }

    public static uint LayerOf(int level) => level == 0 ? 1u : level == 1 ? 4u : level == 2 ? 16u : level == 3 ? 32u : level == 4 ? 64u : level == 5 ? 128u : level == 6 ? 256u : level == 7 ? 512u : level <= 9 ? 1024u : level == 10 ? 2048u : level == 11 ? 4096u : level == 12 ? 8192u : level == 13 ? 16384u : level == 14 ? 32768u : level == 15 ? 65536u : level == 16 ? 131072u : level == 17 ? 262144u : 524288u;

    /// <summary>A stair cell is lit from the two levels it joins; anything else gives 0.</summary>
    public static uint StairMask(int x, int y, int l)
    {
        char c = Map.At(x, y, l);
        // the cistern is lit from the gallery, so its two halves share their light as a stairwell does
        return c == 'v' || c == 'j' ? LayerOf(l) | LayerOf(l + 1) : c == '^' || c == 'o' ? LayerOf(l - 1) | LayerOf(l) : 0;
    }

    static uint MaskOr(uint stair, int l) => stair != 0 ? stair : LayerOf(l);

    public override void _Ready()
    {
        I = this;
        BuildSpawns();
        var found = _spawns.Values.SelectMany(list => list).OrderBy(s => s.Id).ToList();
        _firstRifle = found.FirstOrDefault(s => s.Item == "rifle" && s.Cell.Z == 6);
        _roomAmmo = found.Where(s => s.Item is "ammobox" or "magazine" or "riflemag" or "rounds" && Map.Room(Map.At(s.Cell.X, s.Cell.Y, s.Cell.Z))).ToList();
        RouteCables();
        AddChild(new Slide());
        AddChild(new LiftControl());
        for (int i = 0; i < Sweep.Count; i++) AddChild(new LaserRun { Index = i });
        Walker.All.Clear();
        for (int i = 0; i < Walker.Posts.Length; i++) AddChild(new Walker { Index = i });
        AddChild(new Robot());
        AddChild(new Grid());
        ResetLast(false);
    }

    // ------------------------------------------------------------------ streaming
    /// <summary>Is cell k part of the far end of a staircase the player (on `level`) is close to?</summary>
    static bool NearStair(Vector3I k, Vector2I player, int level, int reach)
    {
        foreach (var s in Map.StairTops)
        {
            if (!((k.Z == s.Z && level == s.Z + 1) || (k.Z == s.Z + 1 && level == s.Z))) continue;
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
        foreach (var s in Map.StairTops)
        {
            int other = level == s.Z ? s.Z + 1 : level == s.Z + 1 ? s.Z : -1;
            if (other < 0) continue;
            for (int dy = -3; dy <= 3; dy++)
                for (int dx = -3; dx <= 5; dx++)
                {
                    var key = new Vector3I(s.X + dx, s.Y + dy, other);
                    if (Map.InBounds(key.X, key.Y) && NearStair(key, c2, level, 9) && !_cells.ContainsKey(key) && !_pending.Contains(key)) _pending.Add(key);
                }
        }
        // and the other half of the cistern
        foreach (var pit in Cistern.Centres)
        {
            if (level != pit.Z && level != pit.Z - 1) continue;
            int other = level == pit.Z ? pit.Z - 1 : pit.Z;
            for (int y = pit.Y - 4; y <= pit.Y + 4; y++)
                for (int x = pit.X - 4; x <= pit.X + 4; x++)
                {
                    var key = new Vector3I(x, y, other);
                    if (Cistern.Near(key, c2, level, 12) && !_cells.ContainsKey(key) && !_pending.Contains(key)) _pending.Add(key);
                }
        }
        // and, most of the way down the slide, the place it comes out
        bool landing = Slide.I != null && level == Sixteen.Level && Slide.I.NearBottom(pos);
        if (landing)
            for (int dy = -6; dy <= 6; dy++)
                for (int dx = -6; dx <= 6; dx++)
                {
                    var key = new Vector3I(Slide.BottomCell.X + dx, Slide.BottomCell.Y + dy, Slide.BottomCell.Z);
                    if (Map.InBounds(key.X, key.Y) && !_cells.ContainsKey(key) && !_pending.Contains(key)) _pending.Add(key);
                }
        _pending.Sort((a, b) => Dist(b, c).CompareTo(Dist(a, c)));   // nearest last
        foreach (var key in _cells.Keys.Where(k => k.Z == level ? Dist(k, c) > Radius + 2 : !(NearStair(k, c2, level, 11) || Cistern.Near(k, c2, level, 14) || (landing && k.Z == Slide.BottomCell.Z))).ToList())
        {
            _cells[key].QueueFree();
            _cells.Remove(key);
        }
        if (immediate) BuildPending(int.MaxValue);
    }

    static int Dist(Vector3I a, Vector3I b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) + (a.Z == b.Z ? 0 : 2);

    public override void _Process(double delta)
    {
        BuildPending(6);
        if (Game.State == GameState.Paused && Game.Main.Net.PeerCount == 0) return;
        Resupply((float)delta);
        float step = (float)delta / Cistern.DrainTime;
        if (Valve == Cistern.Drain) Water = Mathf.Max(0, Water - step);
        else if (Valve == Cistern.Fill) Water = Mathf.Min(1, Water + step);
        if (Drain2) Water2 = Mathf.Max(0, Water2 - step);
        for (int i = 0; i < Sweep.Count; i++)
        {
            if (Sweeps[i] < 0) continue;
            float was = Sweeps[i], end = Sweep.Length(i);
            Sweeps[i] += LaserSpeed * 0.01f * Sweep.Gear[i] * (float)delta;
            // told to stop at the end, it stands there for as long as the file goes on saying so
            if (LaserStops && was <= end && Sweeps[i] >= end)
            {
                if (was < end) LaserRun.Home(i);
                Sweeps[i] = end;
                continue;
            }
            if (Sweeps[i] >= 2 * Sweep.Length(i))
            {
                Sweeps[i] = -1;
                LaserRun.Home(i);
            }
        }
        RunWave((float)delta);
        RunTall((float)delta);
        RunLast((float)delta);
        // the hall on -14 goes out under the sprinklers, and takes light again without them
        Fire = Mathf.MoveToward(Fire, Spraying ? 0 : 1, (float)delta / (Spraying ? 12f : 30f));
        Pool = Mathf.MoveToward(Pool, Spraying ? 0 : 1, (float)delta / 35f);
    }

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
        var key3 = new Vector3I(cx, cy, l);
        var node = new Node3D { Position = Map.Center(cx, cy, l) };
        var body = new StaticBody3D();
        node.AddChild(body);
        uint own = MaskOr(StairMask(cx, cy, l), l);
        _layer = own;

        bool cistern = c == 'j';   // the air over the cistern: no floor here, the one 4 m down belongs to the level below
        bool pit = cistern || c == 'z';   // nor in the room the slide leaves from: its floor is the slab the shaft goes through
        if (!Map.Solid(c))
        {
            bool tank = Deep.TankCell(cx, cy, l), ramp = Deep.RampCell(cx, cy, l);
            if (ramp)
            {
                // the floor tips down northwards into the tank: its south edge stays where the room's floor is
                float tilt = -Mathf.Atan(Deep.PoolDepth / Map.Cell), stretch = Mathf.Sqrt(Map.Cell * Map.Cell + Deep.PoolDepth * Deep.PoolDepth) / Map.Cell;
                var slab = Place(node, "floor", new Vector3(0, -Deep.PoolDepth / 2, 0), 0, false);
                slab.Rotation = new Vector3(tilt, 0, 0);
                slab.Scale = new Vector3(1, 1, stretch);
                var up = new Vector3(0, Mathf.Cos(tilt), Mathf.Sin(tilt));
                body.AddChild(new CollisionShape3D
                {
                    Shape = new BoxShape3D { Size = new Vector3(3, 0.5f, Map.Cell * stretch) },
                    Position = new Vector3(0, -Deep.PoolDepth / 2, 0) - up * 0.25f,
                    Rotation = new Vector3(tilt, 0, 0),
                });
            }
            else
            {
                float sunk = tank ? Deep.PoolDepth : 0;
                if (!Map.Stair(c) && !pit) Place(node, "floor", new Vector3(0, -sunk, 0), (Map.Hash(cx, cy, l, 1) % 4) * Mathf.Pi / 2, false);
                if (c != 'v' && !pit) AddBox(body, new Vector3(3, 0.5f, 3), new Vector3(0, -0.25f - sunk, 0));
            }
            if (c != '^' && c != 'o' && c != 'u' && !Tall.Inside(cx, cy, l) && !Tall.Raised(cx, cy, l) && key3 != Tall.StairCell) Place(node, "ceiling", Vector3.Zero, 0, false);
        }
        if (cistern) BuildPit(node, body, cx, cy, l);
        if (c == 'v' && Map.At(cx - 1, cy, l) != 'v') BuildStairs(node, body);

        BuildEdge(node, body, cx, cy, l, 0);
        BuildEdge(node, body, cx, cy, l, 3);

        if (Map.EdgeBetween(cx, cy, l, 0) != Map.Edge.None || Map.EdgeBetween(cx - 1, cy, l, 0) != Map.Edge.None ||
            Map.EdgeBetween(cx, cy, l, 3) != Map.Edge.None || Map.EdgeBetween(cx, cy - 1, l, 3) != Map.Edge.None)
        if (!(Tall.Raised(cx, cy, l) || Tall.Raised(cx - 1, cy, l) || Tall.Raised(cx, cy - 1, l) || Tall.Raised(cx - 1, cy - 1, l)))
        {
            _layer = MaskOr(StairMask(cx, cy, l) | StairMask(cx - 1, cy, l) | StairMask(cx, cy - 1, l) | StairMask(cx - 1, cy - 1, l), l);
            Place(node, "pillar", new Vector3(-Half, 0, -Half));
            AddBox(body, new Vector3(0.38f, 3, 0.38f), new Vector3(-Half, 1.5f, -Half));
        }

        _layer = own;
        if (!Map.Solid(c) && !Map.Stair(c)) Furnish(node, body, cx, cy, l, c);
        return node;
    }

    /// <summary>Where a tin bomb may turn up when you have run out: a few places on every level.</summary>
    static readonly Vector3I[] Caches =
    {
        new(18, 16, 0), new(11, 7, 0), new(20, 13, 0), new(20, 23, 1), new(14, 12, 1), new(23, 12, 1), new(10, 15, 2), new(28, 14, 2), new(15, 6, 2),
        new(15, 16, 3), new(23, 13, 3), new(25, 16, 4), new(14, 11, 4), new(2, 11, 4), new(25, 2, 4), new(14, 23, 4),
        new(9, 8, 5), new(20, 8, 5), new(20, 20, 5), new(9, 20, 5), new(28, 22, 6),
        new(28, 12, 6), new(16, 3, 6), new(4, 12, 6), new(16, 12, 6),
        new(25, 16, 7), new(25, 5, 7), new(12, 2, 7), new(6, 10, 7), new(18, 14, 7),
        new(14, 2, 8), new(23, 2, 8), new(14, 18, 8), new(23, 18, 8), new(9, 10, 8), new(21, 10, 8),
        new(17, 22, 9), new(18, 4, 9), new(7, 9, 9),
        new(5, 19, 10), new(15, 12, 10), new(8, 7, 10), new(20, 20, 10), new(15, 19, 10),
        new(28, 4, 11), new(17, 11, 11), new(6, 8, 11), new(17, 22, 11), new(28, 20, 11),
        new(15, 17, 13), new(16, 10, 13), new(4, 10, 13), new(28, 3, 13), new(4, 20, 13),
        new(30, 14, 14), new(6, 14, 14), new(18, 12, 14), new(4, 12, 15), new(18, 12, 15), new(29, 12, 15), new(4, 14, 16), new(29, 16, 16), new(16, 12, 16),
    };
    /// <summary>Every one of these still waiting to be picked up, anywhere.</summary>
    public List<Spawn> Lying(string item) => _spawns.Values.SelectMany(list => list).Where(s => s.Item == item && !Taken.Contains(s.Id)).ToList();
    public const float ResupplyEvery = 100f;
    float _bombClock;

    /// <summary>
    /// Nobody is left stuck for want of a bomb: every so often, if you carry none and none is lying
    /// anywhere on your level, one is left at the nearest cache you are not standing at.
    /// In a multiplayer game the host does this for everyone.
    /// </summary>
    public bool Resupply(float dt, bool now = false)
    {
        var player = Player.I;
        if (player == null || Game.Main.Net.Joined) return false;
        _bombClock += dt;
        if (!now && _bombClock < ResupplyEvery) return false;
        _bombClock = 0;
        if (Game.Counts.ContainsKey("bomb")) return false;
        static int Group(int level) => Cistern.Group(level);   // a cistern's two halves count as one
        int here = Group(Map.LevelOf(player.GlobalPosition.Y));
        if (_spawns.Values.Any(list => list.Any(s => s.Item == "bomb" && Group(s.Cell.Z) == here && !Taken.Contains(s.Id)))) return false;
        Vector3I best = default;
        float nearest = float.MaxValue;
        foreach (var c in Caches)
        {
            if (Group(c.Z) != here) continue;
            float d = Map.Center(c.X, c.Y, c.Z).DistanceTo(player.GlobalPosition);
            if (d < 7f || d >= nearest) continue;   // never where you could watch it arrive
            nearest = d;
            best = c;
        }
        if (nearest == float.MaxValue) return false;
        var at = Map.Center(best.X, best.Y, best.Z) + new Vector3((float)GD.RandRange(-0.7, 0.7), 0, (float)GD.RandRange(-0.7, 0.7));
        var spawn = DropAt("bomb", at, (float)GD.RandRange(0, Mathf.Tau), -1);
        Game.Main.Net.SendDropped(spawn);
        Game.Hud?.Flash("Something has been set down for you. Not far.");
        return true;
    }

    /// <summary>The edge of the gallery: the metre of slab under it, the railing on it, and the one flight down.</summary>
    void BuildPit(Node3D node, StaticBody3D body, int cx, int cy, int l)
    {
        var key = new Vector3I(cx, cy, l);
        var rails = new StaticBody3D { CollisionLayer = 16, CollisionMask = 0 };   // they stop people, not bullets
        node.AddChild(rails);
        for (int d = 0; d < 4; d++)
        {
            if (Map.At(cx + Map.Dirs[d].X, cy + Map.Dirs[d].Y, l) != 'J') continue;
            var pos = new Vector3(Map.Dirs[d].X, 0, Map.Dirs[d].Y) * Half;
            float yaw = d % 2 == 0 ? 0 : Mathf.Pi / 2;
            bool head = Cistern.IsStairTop(key) && d == 3;   // where the flight leaves the gallery
            Place(node, "wall_low", pos + Vector3.Down * (head ? 1.12f : 1f), yaw);
            // (no slab to walk into at the head of the stair: its top edge stood 8 cm proud of the first step)
            if (!head) AddBox(body, new Vector3(3, 1, 0.24f), pos + Vector3.Down * 0.5f, yaw);
            if (head) continue;
            Place(node, "rail", pos, yaw);
            AddBox(rails, new Vector3(3, 1.15f, 0.10f), pos + Vector3.Up * 0.575f, yaw);
        }
        if (!Cistern.IsStairTop(key)) return;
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
        // nobody walks in under it, and nobody steps off its open side
        AddBox(body, new Vector3(2, 2.4f, 2.76f), new Vector3(-0.5f, -2.8f, 0));
        AddBox(body, new Vector3(2, 1.1f, 2.76f), new Vector3(1.5f, -3.45f, 0));
        rails.AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(length, 1.2f, 0.10f) },
            Position = new Vector3(Half, -Map.Drop / 2 + 0.6f, 1.33f),
            Rotation = new Vector3(0, 0, -slope),
        });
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
        node.AddChild(new Lamp { State = 1, Mask = _layer, Position = new Vector3(0.4f, 3, 0) });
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
        _layer = MaskOr(StairMask(cx, cy, l) | StairMask(cx + Map.Dirs[dir].X, cy + Map.Dirs[dir].Y, l), l);

        if (Tall.Raised(cx, cy, l) || Tall.Raised(cx + Map.Dirs[dir].X, cy + Map.Dirs[dir].Y, l)) return;   // the control room on -24 stands a metre and a half up, and builds its own walls
        if (kind == Map.Edge.Wall)
        {
            float r = Map.Rand(cx, cy, l, 11 + dir);
            string v = r < 0.42f ? "wall_a" : r < 0.68f ? "wall_b" : r < 0.86f ? "wall_c" : l == 0 ? "wall_d" : l == 1 ? "wall_e" : "wall_b";
            if (l > 0 && v == "wall_a" && r < 0.20f) v = "wall_b";   // the lower level is in worse repair
            bool flip = Map.Rand(cx, cy, l, 15 + dir) < 0.5f;
            // the room with the pictures in it is white, and so is the wall on -14 with the talk about the rifle on it
            bool white = a == 'w' || b == 'w' || (l == Deep.Level && dir == 0 && cy == 5 && a == 'A');
            var wall = Place(node, white ? "wall_a" : v, pos, yaw + (flip ? Mathf.Pi : 0));
            if (white) wall.MaterialOverride = Whitewash();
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

    static StandardMaterial3D _whitewash;

    /// <summary>Paint over the concrete: the wall keeps its shape and loses its colour.</summary>
    static Material Whitewash()
    {
        if (_whitewash != null) return _whitewash;
        _whitewash = new StandardMaterial3D { AlbedoColor = new Color(0.84f, 0.84f, 0.80f), Roughness = 0.92f };
        if (Kit.Mesh("wall_a").SurfaceGetMaterial(0) is BaseMaterial3D m && m.NormalTexture != null)
        {
            _whitewash.NormalEnabled = true;
            _whitewash.NormalTexture = m.NormalTexture;
            _whitewash.NormalScale = 0.6f;
        }
        return _whitewash;
    }

    // ------------------------------------------------------------------ contents
    /// <summary>0 lit, 1 failing, 2 dead, -1 no lamp in this hall cell.</summary>
    public static int HallLamp(int x, int y, int l)
    {
        if (!Map.Hall(Map.At(x, y, l))) return -1;
        // the long hall to the door of -15: one good lamp by the door, so that it can be seen from the far end
        if (l == Deep.Level && y == 20 && x >= 12) return x == 18 ? 0 : x == 14 ? 1 : -1;
        if (Deep.Burning(x, y, l)) return -1;   // the sprinkler main is where a lamp would be
        // the first hall of -15: light where you arrive and light at the two doorways, and not much between
        if (l == Odd.Level && x == Odd.HallX && y >= 3) return y == 19 || y == 10 ? 0 : y == 13 || y == 4 ? 1 : -1;
        // the hall to the door of -16: one lamp on the way, a bad one at the door, and the screen does the rest
        if (l == Odd.Level && x <= 5) return x == 4 ? 0 : x == 1 && y == 10 ? 1 : -1;
        // the crossing on -16 is lit, so that what happens there can be seen from down the hall
        if (l == Sixteen.Level && x == Sixteen.Cross.X && y == Sixteen.Cross.Y) return 0;
        // the halls to the elevator on -17 are lit: what is in them is meant to be seen coming
        if (l == Seventeen.Level && y < 22 && x < 19) return Map.Mod3(x + 2 * y) != 0 ? -1 : Map.Rand(x, y, l, 3) < 0.6f ? 0 : 1;
        // and so are the halls the beams travel: they are meant to be seen coming too
        if (Sweep.HallOf(x, y, l) >= 0) return Map.Mod3(x + 2 * y) != 0 ? -1 : Map.Rand(x, y, l, 3) < 0.55f ? 0 : 1;
        if (l == Last.Level) return Map.Mod3(x + 2 * y) != 0 ? -1 : Map.Rand(x, y, l, 3) < 0.7f ? 0 : 1;   // every stretch of the last hall has a lamp that works, more or less
        if (Map.Mod3(x + 2 * y) != 0) return -1;
        if (l == Map.StartCell.Z && x == Map.StartCell.X && y == Map.StartCell.Y + 1) return 1;   // the lamp outside your cell stutters
        float r = Map.Rand(x, y, l, 3);
        return l == 0 ? (r < 0.55f ? 0 : r < 0.70f ? 1 : 2) : (r < 0.30f ? 0 : r < 0.50f ? 1 : 2);
    }

    void Furnish(Node3D node, StaticBody3D body, int cx, int cy, int l, char c)
    {
        var key = new Vector3I(cx, cy, l);
        uint layer = MaskOr(StairMask(cx, cy, l), l);

        if (c == 'D')
        {
            if (Lift.Doorway(key)) return;   // the recess in front of the elevator: its doors belong to the car
            bool ns = Map.DoorAxisNS(cx, cy, l);
            float yaw = ns ? 0 : Mathf.Pi / 2;
            Place(node, "doorwall", Vector3.Zero, yaw);
            var basis = new Basis(Vector3.Up, yaw);
            foreach (float sx in new[] { -1f, 1f })
                AddBox(body, new Vector3(0.95f, 3, 0.24f), basis * new Vector3(sx * 1.025f, 1.5f, 0), yaw);
            // and the wall over the door, or a gun on the ceiling near one sees over the top of it and shoots through
            AddBox(body, new Vector3(1.12f, 0.86f, 0.24f), new Vector3(0, 2.57f, 0), yaw);
            int coded = Array.IndexOf(Code.DoorCells, key);
            if (Last.IndexOf(key) >= 0) node.AddChild(new LastDoor { Index = Last.IndexOf(key), Layer = layer, Rotation = new Vector3(0, yaw, 0) });
            else if (Gates.IndexOf(key) >= 0) node.AddChild(new PowerDoor { Index = Gates.IndexOf(key), Layer = layer, Rotation = new Vector3(0, yaw, 0) });
            else if (coded >= 0) node.AddChild(new CodeDoor { Index = coded, Layer = layer, Rotation = new Vector3(0, yaw, 0) });
            else if (key != Odd.Doorway && key != Last.CageDoorway) node.AddChild(new Door { Key = key, Layer = layer, Rotation = new Vector3(0, yaw, 0) });
        }
        else if (Map.Hall(c))
        {
            int state = HallLamp(cx, cy, l);
            if (state >= 0)
            {
                bool alongX = !Map.Solid(Map.At(cx - 1, cy, l)) || !Map.Solid(Map.At(cx + 1, cy, l));
                node.AddChild(new Lamp { State = state, Mask = layer, Position = new Vector3(0, 3, 0), Rotation = new Vector3(0, alongX ? 0 : Mathf.Pi / 2, 0) });
            }
            float h = (l == Odd.Level && cx <= 2) || Sweep.HallOf(cx, cy, l) >= 0 || key == Tall.StairCell ? 1 : Map.Rand(cx, cy, l, 31);   // nothing is left lying in front of that door, or where the beams run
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
            bool gallery = Map.Fold(c) == 'J';
            bool study = c == 'y';   // one lamp, over the desk, and it works
            // (the room at the top of the slide has one lamp, over the way onto it; the room at the bottom has no ceiling to hang one from)
            bool hall24 = l == Tall.Level && (c == 't' || c == 'n');   // the test hall and its control room are lit and furnished by FurnishTall
            bool lamp = hall24 || c == 'u' || c == 'e' || c == 'm' || c == 's' || c == 'l' ? false : c == 'z' ? key == Slide.TopCell + new Vector3I(0, -1, 0)
                : study ? key == Deep.DeskCell : c == 'g' ? key == Odd.LampCell : c == 'w' ? Odd.WhiteLamp(cx, cy) : c != 'h' && ((cx + cy) % 2 == 0 || interview);
            if (lamp && c != 'o' && Array.IndexOf(Seventeen.Columns, key) < 0 && Array.IndexOf(Twenty.Columns, key) < 0 && Array.IndexOf(Under.Columns, key) < 0)
            {
                float r = Map.Rand(cx, cy, l, 3);
                int state = l == 0 ? (r < 0.42f ? 0 : r < 0.60f ? 1 : 2) : (r < 0.22f ? 0 : r < 0.42f ? 1 : 2);
                if (c == 'p' || c == 'f' || c == 'q' || c == 'a' || c == 'b' || c == 'k' || c == 'C' || c == 'r' || (l == Cistern.Top2 && c == 'P')) state = r < 0.45f ? 0 : r < 0.75f ? 1 : 2;   // the long room is lit well enough to be shot in
                if (study || c == 'g' || c == 'w' || c == 'z') state = 0;
                if (interview) state = Math.Min(state, 1);   // the one lamp over the table always works, more or less
                if (gallery) state = (cx + cy) % 4 != 0 ? 2 : c == 'J' ? 0 : 1;   // a few lamps still work in the cistern. Something wants to see.
                node.AddChild(new Lamp { State = state, Mask = LayerOf(l), Position = new Vector3(0, 3, 0) });
            }
            if ((c == 'J' && Cistern.Corner(key)) || Array.IndexOf(Sixteen.Columns, key) >= 0 || Array.IndexOf(Seventeen.Columns, key) >= 0 || Array.IndexOf(Twenty.Columns, key) >= 0 || Array.IndexOf(Under.Columns, key) >= 0)
            {
                // a column at each corner of the gallery: the only cover there is
                Place(node, "pillar", Vector3.Zero);
                AddBox(body, new Vector3(0.38f, 3, 0.38f), new Vector3(0, 1.5f, 0));
            }
            bool valves = (l == Cistern.ValveCell.Z && c == 'U') || key == Deep.ManifoldCell || hall24;   // the valve room is kept clear
            foreach (var p in valves ? new List<Prop>() : PropsFor(cx, cy, l))
            {
                Place(node, p.Name, p.Pos, p.Yaw);
                if (p.Box != Vector3.Zero) AddBox(body, p.Box, p.Pos + Vector3.Up * (p.Box.Y / 2), p.Yaw);
            }
            if (Map.Rand(cx, cy, l, 36) < 0.12f && c != 'j') Place(node, "papers", new Vector3(0.9f, 0, -0.9f), cx + cy, false);
        }

        if (_cables.TryGetValue(key, out var runs)) BuildCables(node, key, runs, layer);
        if (key == Power.BoxCell)
            node.AddChild(new BreakerBox { Layer = layer, Position = new Vector3(0, 1.45f, -1.38f), Rotation = new Vector3(0, Mathf.Pi, 0) });
        if (key == Power.GateCell)
            node.AddChild(new LaserGate { Layer = layer | LayerOf(l + 1), Position = new Vector3(1.42f, 0, 0) });

        if (key == Cistern.ValveCell)
            node.AddChild(new ValveWall { Layer = layer, Position = new Vector3(0, 0, -Half + 0.12f) });
        if (key == Cistern.Centre) node.AddChild(new Water { Layer = layer });
        if (key == Cistern.Centre2) node.AddChild(new Water { Layer = layer, Index = 1 });
        if (key == Cistern.GrateCell || key == Cistern.GrateCell2) Place(node, "drain_grate", Vector3.Zero, 0, false);
        if (key == Cistern.WheelCell) node.AddChild(new DrainWheel { Layer = layer, Position = new Vector3(0, 0, -Half + 0.12f) });
        FurnishLasers(node, body, key, layer);
        FurnishUnder(node, body, key, layer);
        FurnishTall(node, body, key, layer);
        FurnishLast(node, body, key, layer);
        if (key == Twenty.BookCell)
        {
            Place(node, "table", new Vector3(0, 0, 0.6f), 0);
            AddBox(body, PropBox["table"], new Vector3(0, PropBox["table"].Y / 2, 0.6f), 0);
        }
        if (key == Cistern.PipeCell)
        {
            // the riser against the west wall of the pit, with the same band of paint as its valve
            Place(node, "cistern_pipe", new Vector3(-Half + 0.12f, 0, 0), Mathf.Pi / 2);
            AddBox(body, new Vector3(0.5f, 7, 0.5f), new Vector3(-Half + 0.38f, 3.5f, 0));
            int green = Cistern.Colour[Cistern.Drain];
            foreach (float h in new[] { 1.2f, 5.25f })
                Power.Wire(node, green, new Vector3(-Half + 0.38f, h, 0), new Vector3(-Half + 0.38f, h + 0.22f, 0), layer, 0.176f);
        }
        if (key == Cistern.TableCell)
        {
            Place(node, "table", new Vector3(0.85f, 0, 0), Mathf.Pi / 2);
            AddBox(body, PropBox["table"], new Vector3(0.85f, PropBox["table"].Y / 2, 0), Mathf.Pi / 2);
        }

        if (key == Deep.DeskCell)
        {
            // the study: a desk against the south wall, and the chair he pushed back from it
            Place(node, "desk", new Vector3(0, 0, 0.98f), Mathf.Pi);
            AddBox(body, PropBox["desk"], new Vector3(0, PropBox["desk"].Y / 2, 0.98f), Mathf.Pi);
            Place(node, "chair", new Vector3(0.2f, 0, 0.12f), Mathf.Pi + 0.45f);
            AddBox(body, PropBox["chair"], new Vector3(0.2f, PropBox["chair"].Y / 2, 0.12f), 0.45f);
        }
        if (key == Odd.DeskCell)
        {
            // behind the DO NOT ENTER door: a desk against the west wall, and a chair
            Place(node, "desk", new Vector3(-0.98f, 0, 0), Mathf.Pi / 2);
            AddBox(body, PropBox["desk"], new Vector3(-0.98f, PropBox["desk"].Y / 2, 0), Mathf.Pi / 2);
            Place(node, "chair", new Vector3(-0.15f, 0, 0.2f), Mathf.Pi / 2 + 0.5f);
            AddBox(body, PropBox["chair"], new Vector3(-0.15f, PropBox["chair"].Y / 2, 0.2f), 0.5f);
        }
        if (key == Terminal.Cell)
        {
            // against the end wall of the recess, facing whoever comes round the corner
            node.AddChild(new Terminal { Layer = layer, Position = new Vector3(0, 0, Half - 0.12f), Rotation = new Vector3(0, Mathf.Pi, 0) });
            Power.Wire(node, Power.Count, new Vector3(-0.16f, 2.72f, Half - 0.14f), new Vector3(-0.16f, 2.72f, -Half), layer, 0.008f);
        }
        if (key == Terminal.Cell + new Vector3I(0, -1, 0))
        {
            Power.Wire(node, Power.Count, new Vector3(-0.16f, 2.72f, Half), new Vector3(-0.16f, 2.72f, 0), layer, 0.008f);
            Power.Wire(node, Power.Count, new Vector3(-0.16f, 2.72f, 0), new Vector3(Half, 2.72f, 0), layer, 0.008f);
        }
        if (key == Code.DoorCells[Code.Script])
        {
            // the same cable, to the frame of the door it holds shut
            Power.Wire(node, Power.Count, new Vector3(-Half, 2.72f, 0), new Vector3(-0.135f, 2.72f, 0), layer, 0.008f);
            Power.Wire(node, Power.Count, new Vector3(-0.135f, 2.72f, 0), new Vector3(-0.135f, 2.14f, 0), layer, 0.008f);
        }
        if (key == Odd.GuardCell) node.AddChild(new Guard { Position = new Vector3(0.9f, 0, -0.3f) });
        if (Array.IndexOf(Odd.Tables, key) >= 0)
        {
            Place(node, "table", Vector3.Zero, Mathf.Pi / 2);
            AddBox(body, PropBox["table"], new Vector3(0, PropBox["table"].Y / 2, 0), Mathf.Pi / 2);
        }
        if (key == Deep.FireCell) node.AddChild(new Blaze { Layer = layer });
        FurnishDeep(node, body, cx, cy, l, c, layer);
        // -16: the two walls of lights, and what was done to the ceiling over the crossing
        if (key == Sixteen.Across.cell) node.AddChild(new LightWall { Layer = layer, Position = new Vector3(0, 0, -Half + 0.12f) });
        if (key == Sixteen.Down.cell) node.AddChild(new LightWall { Down = true, Layer = layer, Position = new Vector3(-Half + 0.12f, 0, 0), Rotation = new Vector3(0, Mathf.Pi / 2, 0) });
        if (key == Sixteen.Cross && Crossfire) Sixteen.BuildHoles(node, layer);
        if (l == Sixteen.Level && cx == Sixteen.Cross.X && (cy == Sixteen.North + 1 || cy == Sixteen.South - 1))
            Place(node, "casings", new Vector3(0.4f, 0, cy < 10 ? -0.6f : 0.6f), cy, false);
        if (key == Deep.PoolCell) node.AddChild(new Pool { Layer = layer, Position = new Vector3(Half, 0, Half) });
        if (key == Deep.ManifoldCell) node.AddChild(new Manifold { Layer = layer, Position = new Vector3(0, 0, -Half + 0.12f) });
        if (l == Deep.Level && c == 'I') Scorch(node, cx, cy, l, layer);

        foreach (var (cell, dir, picture) in Drawings)
        {
            if (cell != key) continue;
            var toWall = new Vector3(Map.Dirs[dir].X, 0, Map.Dirs[dir].Y);
            var n = -toWall;   // out of the wall, into the room
            var (size, height) = DrawingPlace(picture);
            node.AddChild(new Decal
            {
                Size = new Vector3(size, 0.3f, size), TextureAlbedo = GD.Load<Texture2D>($"res://assets/ui/drawing_{picture}.png"),
                CullMask = layer, NormalFade = 0.3f, DistanceFadeEnabled = true, DistanceFadeBegin = 18f, DistanceFadeLength = 6f,
                Transform = new Transform3D(new Basis(n.Cross(Vector3.Down), n, Vector3.Down), toWall * (Half - 0.12f) + Vector3.Up * height),
            });
        }

        int turret = Array.IndexOf(TurretCells, key);
        if (Tall.TripodOf(turret) >= 0)
            node.AddChild(new Turret { Id = turret, Layer = layer, Rotation = new Vector3(0, Tall.Facing[Tall.TripodOf(turret)], 0) });   // full size: there is room for them here
        else if (turret == BigTurret)
            node.AddChild(new Turret { Id = turret, Layer = layer, Rotation = new Vector3(0, Mathf.Pi / 2, 0) });   // it faces the way you come in
        else if (turret == BigTurret2)
            node.AddChild(new Turret { Id = turret, Layer = layer, Rotation = new Vector3(0, Mathf.Pi * 0.75f, 0), Scale = Vector3.One * 0.74f });   // three-quarters the size: there is a ceiling
        else if (turret == BigTurret3 || turret == BigTurret5)
            node.AddChild(new Turret { Id = turret, Layer = layer, Rotation = new Vector3(0, -Mathf.Pi / 2, 0), Scale = Vector3.One * 0.74f });   // it looks east, down the room, at the door
        else if (turret == BigTurret4 || (turret >= 0 && Array.IndexOf(Under.Tripods, key) >= 0))
            node.AddChild(new Turret { Id = turret, Layer = layer, Rotation = new Vector3(0, Mathf.Pi / 2, 0), Scale = Vector3.One * 0.74f });   // and this one west
        else if (turret >= 0)
            node.AddChild(new Turret { Id = turret, Layer = layer, Position = new Vector3(0, 3, HallLamp(cx, cy, l) >= 0 ? 0.95f : 0) });

        if (_spawns.TryGetValue(key, out var list))
            foreach (var s in list)
                if (!Taken.Contains(s.Id))
                    node.AddChild(new Pickup { Spawn = s, Layer = layer });
    }

    /// <summary>The laboratory of -14: whatever was done in here was done with fire first, and then with guns.</summary>
    void Scorch(Node3D node, int cx, int cy, int l, uint layer)
    {
        var burn = GD.Load<Texture2D>("res://assets/ui/burn.png");
        var hole = GD.Load<Texture2D>("res://assets/ui/bullet_hole.png");
        int salt = 70;
        float R() => Map.Rand(cx, cy, l, salt++);
        for (int d = 0; d < 4; d++)
        {
            if (Map.EdgeBetween(cx, cy, l, d) != Map.Edge.Wall) continue;
            var toWall = new Vector3(Map.Dirs[d].X, 0, Map.Dirs[d].Y);
            var along = new Vector3(-toWall.Z, 0, toWall.X);
            var n = -toWall;
            var basis = new Basis(n.Cross(Vector3.Down), n, Vector3.Down);
            if (R() < 0.7f)
            {
                float s = 1.5f + 1.3f * R();
                node.AddChild(new Decal
                {
                    Size = new Vector3(s, 0.3f, s * 1.25f), TextureAlbedo = burn, CullMask = layer, NormalFade = 0.3f,
                    DistanceFadeEnabled = true, DistanceFadeBegin = 22f, DistanceFadeLength = 6f,
                    Transform = new Transform3D(basis, toWall * (Half - 0.12f) + along * (R() - 0.5f) * 1.4f + Vector3.Up * (0.6f + 1.2f * R())),
                });
            }
            int holes = (int)(R() * 7);
            var centre = along * (R() - 0.5f) * 1.6f + Vector3.Up * (1.0f + 0.8f * R());
            for (int i = 0; i < holes; i++)
            {
                float hs = 0.11f + 0.06f * R();
                node.AddChild(new Decal
                {
                    Size = new Vector3(hs, 0.16f, hs), TextureAlbedo = hole, CullMask = layer, NormalFade = 0.4f,
                    DistanceFadeEnabled = true, DistanceFadeBegin = 30f, DistanceFadeLength = 8f,
                    Transform = new Transform3D(basis.Rotated(n, R() * Mathf.Tau), toWall * (Half - 0.12f) + centre + along * (R() - 0.5f) * 0.9f + Vector3.Up * (R() - 0.5f) * 0.7f),
                });
            }
        }
        if (R() < 0.6f)
        {
            float s = 1.6f + 1.2f * R();
            node.AddChild(new Decal
            {
                Size = new Vector3(s, 0.4f, s), TextureAlbedo = burn, CullMask = layer, NormalFade = 0.3f,
                DistanceFadeEnabled = true, DistanceFadeBegin = 22f, DistanceFadeLength = 6f,
                Transform = new Transform3D(new Basis(Vector3.Up, R() * Mathf.Tau), new Vector3((R() - 0.5f) * 1.6f, 0.05f, (R() - 0.5f) * 1.6f)),
            });
        }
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
        if (!RoomProps.TryGetValue(c, out var options) || Nothing.Deep.Sunk(x, y, l) || Sixteen.KeptClear(x, y, l)) return result;   // nothing stands in the tank, or in front of the lights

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
        void AddSlots(int l)
        {
            for (int y = 0; y < Map.H; y++)
                for (int x = 0; x < Map.W; x++)
                {
                    char c = Map.At(x, y, l);
                    var cell = new Vector3I(x, y, l);
                    if (Map.Solid(c) || c == 'D' || Map.Stair(c) || c == 'z' || c == 'e') continue;   // (z has no floor to leave anything on)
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
        }

        AddSlots(0);
        AddSlots(1);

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
        // heavy things to throw, where the building is already coming apart
        bool Floor(Slot s) => s.Kind == "floor";
        for (int i = 0; i < 3; i++) Put("chunk", s => Up(s) && In(s, "YSUX") && Floor(s));
        for (int i = 0; i < 3; i++) Put("chunk", s => Up(s) && HallS(s));
        for (int i = 0; i < 3; i++) Put("chunk", s => Down(s) && In(s, "YFSP") && Floor(s));
        for (int i = 0; i < 3; i++) Put("chunk", s => Down(s) && HallS(s));
        const int MinPistols = 4;
        int Pistols() => _spawns.Values.Sum(list => list.Count(sp => sp.Item == "pistol"));
        while (Pistols() < MinPistols) Put("pistol", s => Map.Room(s.Zone));
        // level -11, added after everything else so that nothing above moves
        AddSlots(2);
        bool Deep(Slot s) => s.Cell.Z == 2;
        Put("ammobox", s => Deep(s) && s.Zone == 'B');
        Put("ammobox", s => Deep(s) && s.Zone == 'H');
        for (int i = 0; i < 2; i++) Put("magazine", s => Deep(s) && Jail(s));
        for (int i = 0; i < 3; i++) Put("rounds", s => Deep(s) && HallS(s));
        for (int i = 0; i < 2; i++) Put("can", s => Deep(s) && s.Zone == 'K');
        for (int i = 0; i < 3; i++) Put("can", s => Deep(s) && Jail(s));
        for (int i = 0; i < 2; i++) Put("chunk", s => Deep(s) && HallS(s));
        // the cistern and level -12, after everything else again
        void Fixed(string item, Vector3I cell, Vector3 pos)
        {
            if (!_spawns.TryGetValue(cell, out var list)) _spawns[cell] = list = new List<Spawn>();
            list.Add(new Spawn { Id = id++, Cell = cell, Pos = pos, Yaw = R(0, Mathf.Tau), Item = item });
        }
        Fixed("book_pipes", Cistern.TableCell, new Vector3(0.88f, 0.762f, 0.12f));
        Fixed("chunk", new Vector3I(17, 18, 3), new Vector3(-0.6f, 0, 0.4f));
        Fixed("chunk", new Vector3I(20, 13, 3), new Vector3(0.3f, 0, -0.7f));
        Fixed("chunk", new Vector3I(20, 19, 3), new Vector3(-0.4f, 0, 0.6f));
        Fixed("chunk", new Vector3I(17, 14, 3), new Vector3(-0.7f, 0, -0.5f));
        Fixed("rounds", new Vector3I(14, 14, 3), new Vector3(0.5f, 0, 0.2f));
        // what the water was keeping
        Fixed("ammobox", new Vector3I(19, 15, 4), new Vector3(0.4f, 0, 0.3f));
        Fixed("magazine", new Vector3I(20, 17, 4), new Vector3(-0.5f, 0, 0.6f));
        Fixed("ammobox", new Vector3I(22, 18, 4), new Vector3(0.6f, 0, 0.5f));
        AddSlots(4);
        bool Low(Slot s) => s.Cell.Z == 4 && s.Zone != 'o';
        for (int i = 0; i < 2; i++) Put("ammobox", s => Low(s) && s.Zone == 'A');
        for (int i = 0; i < 2; i++) Put("ammobox", s => Low(s) && s.Zone == 'M');
        Put("ammobox", s => Low(s) && s.Zone == 'E');
        Put("ammobox", s => Low(s) && s.Zone == 'S');
        Put("pistol", s => Low(s) && s.Zone == 'A');
        for (int i = 0; i < 3; i++) Put("magazine", s => Low(s) && In(s, "AM"));
        for (int i = 0; i < 3; i++) Put("magazine", s => Low(s) && Jail(s));
        for (int i = 0; i < 2; i++) Put("magazine", s => Low(s) && In(s, "TKX"));
        for (int i = 0; i < 7; i++) Put("rounds", s => Low(s) && HallS(s));
        for (int i = 0; i < 4; i++) Put("rounds", s => Low(s) && Jail(s));
        for (int i = 0; i < 4; i++) Put("rounds", s => Low(s) && Map.Room(s.Zone));
        for (int i = 0; i < 4; i++) Put("can", s => Low(s) && In(s, "KXW"));
        for (int i = 0; i < 5; i++) Put("chunk", s => Low(s) && HallS(s));
        // ammunition as soon as you are through the door at the bottom of the cistern, and on the gallery above it
        Fixed("ammobox", new Vector3I(24, 16, 4), new Vector3(0.3f, 0, 0.8f));
        Fixed("magazine", new Vector3I(24, 16, 4), new Vector3(-0.5f, 0, -0.8f));
        Fixed("rounds", new Vector3I(25, 16, 4), new Vector3(0.7f, 0, 0.2f));
        Fixed("magazine", new Vector3I(25, 15, 4), new Vector3(-0.6f, 0, 0.1f));
        Fixed("ammobox", new Vector3I(25, 17, 4), new Vector3(0.6f, 0, 0.4f));
        Fixed("rounds", new Vector3I(25, 14, 4), new Vector3(0.2f, 0, -0.5f));
        Fixed("magazine", new Vector3I(17, 16, 3), new Vector3(-0.8f, 0, 0.9f));
        Fixed("rounds", new Vector3I(17, 15, 3), new Vector3(-0.7f, 0, 0.2f));
        Fixed("ammobox", new Vector3I(23, 16, 3), new Vector3(0.7f, 0, -1.0f));
        // tin bombs, where whoever made them left them
        Fixed("bomb", new Vector3I(10, 15, 2), new Vector3(0.5f, 0, 0.3f));
        Fixed("bomb", new Vector3I(15, 16, 3), new Vector3(0.2f, 0, -0.8f));
        Fixed("bomb", new Vector3I(15, 16, 3), new Vector3(0.45f, 0, -0.95f));
        Fixed("bomb", new Vector3I(23, 13, 3), new Vector3(0.7f, 0, -0.7f));
        Fixed("bomb", new Vector3I(18, 16, 0), new Vector3(0.6f, 0, 0.9f));
        Fixed("bomb", new Vector3I(20, 23, 1), new Vector3(-0.6f, 0, 0.2f));
        for (int i = 0; i < 3; i++) Put("bomb", s => Low(s) && In(s, "AM"));
        for (int i = 0; i < 3; i++) Put("bomb", s => Low(s) && (HallS(s) || Jail(s)));
        Put("bomb", s => Up(s) && s.Zone == 'A');
        Put("bomb", s => Down(s) && In(s, "ZP"));
        // the laboratory, and the book upstairs that has the number in it
        Put("book_seventeen", s => Low(s) && s.Zone == 'E');
        AddSlots(5);
        bool Lab(Slot s) => s.Cell.Z == 5;
        Put("book_orientation", s => Lab(s) && s.Zone == 'R');
        Put("book_containment", s => Lab(s) && s.Zone == 'K');
        Put("book_incident", s => Lab(s) && s.Zone == 'L');
        Put("book_petrov", s => Lab(s) && s.Zone == 'Z');
        for (int i = 0; i < 2; i++) Put("ammobox", s => Lab(s) && In(s, "EI"));
        for (int i = 0; i < 3; i++) Put("magazine", s => Lab(s) && In(s, "RZG"));
        for (int i = 0; i < 6; i++) Put("rounds", s => Lab(s) && (HallS(s) || s.Zone == 'K'));
        for (int i = 0; i < 2; i++) Put("bomb", s => Lab(s) && In(s, "EK"));
        for (int i = 0; i < 2; i++) Put("can", s => Lab(s) && In(s, "IG"));
        // level -14: the armoury with the rifle in it, the study, and the book about the water
        AddSlots(6);
        bool Deepest(Slot s) => s.Cell.Z == 6 && !Nothing.Deep.Burning(s.Cell.X, s.Cell.Y, 6);
        bool Bench(Slot s) => Deepest(s) && s.Zone == 'A' && s.Kind == "top";
        bool Racks(Slot s) => Deepest(s) && s.Zone == 'A';
        bool any = slots.Any(s => !s.Used && Bench(s));
        Put("rifle", any ? (Func<Slot, bool>)Bench : Racks);
        Put("riflemag", slots.Any(s => !s.Used && Bench(s)) ? (Func<Slot, bool>)Bench : Racks);
        Put("book_water", s => Deepest(s) && s.Zone == 'P');
        Fixed("book_howls", Nothing.Deep.DeskCell, new Vector3(-0.12f, 0.765f, 0.98f));
        for (int i = 0; i < 3; i++) Put("ammobox", Racks);
        for (int i = 0; i < 4; i++) Put("magazine", Racks);
        for (int i = 0; i < 3; i++) Put("rounds", Racks);
        for (int i = 0; i < 2; i++) Put("magazine", s => Deepest(s) && Jail(s));
        for (int i = 0; i < 4; i++) Put("rounds", s => Deepest(s) && (HallS(s) || s.Zone == 'I'));
        for (int i = 0; i < 2; i++) Put("bomb", s => Deepest(s) && In(s, "AI"));
        Put("bomb", s => Deepest(s) && s.Zone == 'P');
        for (int i = 0; i < 2; i++) Put("can", s => Deepest(s) && In(s, "IF") && !Nothing.Deep.Sunk(s.Cell.X, s.Cell.Y, s.Cell.Z));
        for (int i = 0; i < 2; i++) Put("chunk", s => Deepest(s) && HallS(s));
        // level -15: the book nobody is to read, the court record, another rifle, and what the white room has on its tables
        AddSlots(7);
        bool Odder(Slot s) => s.Cell.Z == 7;
        bool Gallery(Slot s) => Odder(s) && s.Zone == 'w';
        Fixed("book_dontread", Odd.DeskCell, new Vector3(-0.98f, 0.765f, 0.1f));
        Fixed("book_trial", Odd.Tables[1], new Vector3(0.05f, 0.762f, 0.1f));
        Fixed("magazine", Odd.Tables[1], new Vector3(-0.1f, 0.762f, -0.5f));
        Fixed("rifle", Odd.Tables[2], new Vector3(0, 0.762f, 0));
        Fixed("riflemag", Odd.Tables[2], new Vector3(0.15f, 0.762f, -0.5f));
        Fixed("riflemag", Odd.Tables[0], new Vector3(-0.1f, 0.762f, 0.4f));
        Fixed("ammobox", Odd.Tables[0], new Vector3(0.1f, 0.762f, -0.47f));
        Fixed("book_csharp", Odd.Tables[0], new Vector3(0.02f, 0.762f, -0.02f));
        for (int i = 0; i < 2; i++) Put("riflemag", Gallery);
        for (int i = 0; i < 2; i++) Put("ammobox", Gallery);
        for (int i = 0; i < 2; i++) Put("magazine", Gallery);
        for (int i = 0; i < 2; i++) Put("rounds", Gallery);
        for (int i = 0; i < 3; i++) Put("rounds", s => Odder(s) && HallS(s) && s.Cell.X != Odd.HallX);
        for (int i = 0; i < 2; i++) Put("magazine", s => Odder(s) && In(s, "SE"));
        Put("ammobox", s => Odder(s) && s.Zone == 'E');
        for (int i = 0; i < 2; i++) Put("bomb", s => Odder(s) && In(s, "SE"));
        Put("can", s => Odder(s) && Jail(s));
        Put("chunk", s => Odder(s) && HallS(s) && s.Cell.X != Odd.HallX);
        // level -16: more of everything, because there is more up there to use it on
        AddSlots(8);
        bool Six(Slot s) => s.Cell.Z == 8;
        for (int i = 0; i < 4; i++) Put("ammobox", s => Six(s) && s.Zone == 'A');
        for (int i = 0; i < 3; i++) Put("magazine", s => Six(s) && s.Zone == 'A');
        for (int i = 0; i < 3; i++) Put("riflemag", s => Six(s) && s.Zone == 'A');
        Put("pistol", s => Six(s) && s.Zone == 'A');
        for (int i = 0; i < 3; i++) Put("ammobox", s => Six(s) && In(s, "SM"));
        for (int i = 0; i < 3; i++) Put("magazine", s => Six(s) && In(s, "SMB"));
        for (int i = 0; i < 2; i++) Put("riflemag", s => Six(s) && In(s, "SK"));
        for (int i = 0; i < 9; i++) Put("rounds", s => Six(s) && HallS(s));
        for (int i = 0; i < 4; i++) Put("rounds", s => Six(s) && Jail(s));
        for (int i = 0; i < 3; i++) Put("magazine", s => Six(s) && Jail(s));
        for (int i = 0; i < 3; i++) Put("bomb", s => Six(s) && In(s, "AS"));
        for (int i = 0; i < 2; i++) Put("bomb", s => Six(s) && (Jail(s) || s.Zone == 'B'));
        for (int i = 0; i < 2; i++) Put("can", s => Six(s) && In(s, "MK"));
        for (int i = 0; i < 3; i++) Put("chunk", s => Six(s) && HallS(s));
        // by the door of the long room, and in its corners for whoever gets that far
        Fixed("bomb", new Vector3I(23, 9, 8), new Vector3(-0.7f, 0, 0.5f));
        Fixed("bomb", new Vector3I(23, 9, 8), new Vector3(-0.45f, 0, 0.7f));
        Fixed("ammobox", new Vector3I(23, 11, 8), new Vector3(0.6f, 0, -0.4f));
        Fixed("riflemag", new Vector3I(23, 11, 8), new Vector3(0.3f, 0, 0.1f));
        Fixed("ammobox", new Vector3I(25, 14, 8), new Vector3(-0.8f, 0, 0.8f));
        Fixed("riflemag", new Vector3I(30, 14, 8), new Vector3(0.8f, 0, 0.8f));
        Fixed("magazine", new Vector3I(25, 10, 8), new Vector3(-0.3f, 0, -0.9f));
        Fixed("bomb", new Vector3I(30, 13, 8), new Vector3(0.7f, 0, 0.2f));
        // and at the foot of the slide
        Fixed("ammobox", new Vector3I(26, 18, 9), new Vector3(-0.7f, 0, 0.7f));
        Fixed("rounds", new Vector3I(28, 18, 9), new Vector3(0.6f, 0, 0.8f));
        // -17: the book that says how the elevator's box should be, on a desk in the computer room; and a little to shoot with
        Fixed("book_electricity", Seventeen.BookCell, Seventeen.BookAt);
        Fixed("ammobox", new Vector3I(22, 20, 9), new Vector3(0.7f, 0, 0.8f));
        Fixed("magazine", new Vector3I(4, 20, 9), new Vector3(-0.7f, 0, 0.7f));
        Fixed("rounds", new Vector3I(10, 22, 9), new Vector3(0.3f, 0, 0.6f));
        Fixed("bomb", new Vector3I(20, 22, 9), new Vector3(-0.2f, 0, -0.7f));
        Fixed("rounds", new Vector3I(5, 19, 10), new Vector3(0.6f, 0, 0.2f));
        // and for the way to the elevator, which is paid for
        Fixed("ammobox", new Vector3I(17, 21, 9), new Vector3(0.8f, 0, 0.3f));
        Fixed("bomb", new Vector3I(17, 17, 9), new Vector3(-0.7f, 0, 0.2f));
        Fixed("riflemag", new Vector3I(15, 12, 9), new Vector3(-0.6f, 0, 0.8f));
        Fixed("magazine", new Vector3I(21, 12, 9), new Vector3(0.7f, 0, 0.7f));
        Fixed("bomb", new Vector3I(18, 7, 9), new Vector3(0.6f, 0, 0.5f));
        Fixed("bomb", new Vector3I(16, 4, 9), new Vector3(0.2f, 0, -0.8f));
        Fixed("ammobox", new Vector3I(11, 6, 9), new Vector3(0.7f, 0, 0.8f));
        Fixed("riflemag", new Vector3I(3, 2, 9), new Vector3(-0.7f, 0, -0.7f));
        Fixed("rounds", new Vector3I(7, 10, 9), new Vector3(0.6f, 0, 0.4f));
        Fixed("magazine", new Vector3I(9, 12, 9), new Vector3(0.7f, 0, -0.6f));
        // -18: an armoury with something in it, and enough lying about to get down the long hall with
        Fixed("ammobox", new Vector3I(10, 2, 10), new Vector3(-0.6f, 0, -0.5f));
        Fixed("ammobox", new Vector3I(13, 2, 10), new Vector3(0.5f, 0, -0.6f));
        Fixed("riflemag", new Vector3I(11, 3, 10), new Vector3(0.2f, 0, 0.4f));
        Fixed("riflemag", new Vector3I(13, 4, 10), new Vector3(0.7f, 0, 0.5f));
        Fixed("magazine", new Vector3I(10, 4, 10), new Vector3(-0.7f, 0, 0.6f));
        Fixed("bomb", new Vector3I(12, 2, 10), new Vector3(0.1f, 0, -0.8f));
        Fixed("bomb", new Vector3I(12, 2, 10), new Vector3(0.4f, 0, -0.9f));
        Fixed("magazine", new Vector3I(20, 3, 10), new Vector3(0.3f, 0, 0.2f));
        Fixed("rounds", new Vector3I(22, 2, 10), new Vector3(0.6f, 0, -0.5f));
        Fixed("ammobox", new Vector3I(11, 9, 10), new Vector3(-0.4f, 0, 0.3f));
        Fixed("bomb", new Vector3I(13, 10, 10), new Vector3(0.6f, 0, 0.6f));
        Fixed("riflemag", new Vector3I(12, 14, 10), new Vector3(0.2f, 0, -0.3f));
        Fixed("magazine", new Vector3I(18, 11, 10), new Vector3(-0.5f, 0, 0.4f));
        Fixed("ammobox", new Vector3I(21, 18, 10), new Vector3(0.7f, 0, 0.7f));
        Fixed("bomb", new Vector3I(24, 16, 10), new Vector3(0.2f, 0, 0.3f));
        Fixed("riflemag", new Vector3I(26, 17, 10), new Vector3(0.6f, 0, 0.2f));
        Fixed("ammobox", new Vector3I(9, 22, 10), new Vector3(-0.3f, 0, 0.5f));
        Fixed("rounds", new Vector3I(12, 23, 10), new Vector3(0.5f, 0, 0.5f));
        Fixed("rounds", new Vector3I(8, 12, 10), new Vector3(-0.6f, 0, 0.3f));
        Fixed("magazine", new Vector3I(15, 20, 10), new Vector3(0.7f, 0, 0.6f));
        Fixed("rounds", new Vector3I(6, 6, 10), new Vector3(0.2f, 0, 0.8f));
        Fixed("chunk", new Vector3I(14, 17, 10), new Vector3(0.8f, 0, -0.7f));
        Fixed("can", new Vector3I(10, 19, 10), new Vector3(0.3f, 0, -0.2f));
        // -19: the walking ones take more killing, and there are things here to throw for them to go and look at
        Fixed("ammobox", new Vector3I(28, 5, 11), new Vector3(0.8f, 0, -0.5f));
        Fixed("can", new Vector3I(28, 7, 11), new Vector3(-0.8f, 0, 0.6f));
        Fixed("can", new Vector3I(26, 3, 11), new Vector3(0.3f, 0, -0.8f));
        Fixed("riflemag", new Vector3I(20, 6, 11), new Vector3(-0.5f, 0, 0.4f));
        Fixed("bomb", new Vector3I(23, 8, 11), new Vector3(0.6f, 0, 0.5f));
        Fixed("bomb", new Vector3I(23, 8, 11), new Vector3(0.3f, 0, 0.75f));
        Fixed("ammobox", new Vector3I(9, 6, 11), new Vector3(-0.6f, 0, -0.4f));
        Fixed("magazine", new Vector3I(14, 8, 11), new Vector3(0.5f, 0, 0.6f));
        Fixed("riflemag", new Vector3I(21, 14, 11), new Vector3(-0.7f, 0, -0.6f));
        Fixed("ammobox", new Vector3I(25, 17, 11), new Vector3(0.7f, 0, 0.6f));
        Fixed("bomb", new Vector3I(24, 13, 11), new Vector3(0.8f, 0, -0.7f));
        Fixed("magazine", new Vector3I(13, 15, 11), new Vector3(-0.3f, 0, 0.2f));
        Fixed("riflemag", new Vector3I(14, 18, 11), new Vector3(0.6f, 0, 0.5f));
        Fixed("bomb", new Vector3I(12, 19, 11), new Vector3(-0.6f, 0, 0.6f));
        Fixed("can", new Vector3I(17, 13, 11), new Vector3(0.8f, 0, 0.2f));
        Fixed("chunk", new Vector3I(6, 9, 11), new Vector3(-0.8f, 0, 0.3f));
        Fixed("rounds", new Vector3I(13, 22, 11), new Vector3(-0.4f, 0, 0.5f));
        Fixed("ammobox", new Vector3I(4, 20, 11), new Vector3(-0.6f, 0, 0.7f));
        Fixed("riflemag", new Vector3I(10, 14, 11), new Vector3(0.7f, 0, -0.7f));
        Fixed("magazine", new Vector3I(9, 19, 12), new Vector3(0.7f, 0, 0.7f));
        Fixed("ammobox", new Vector3I(11, 17, 12), new Vector3(0.2f, 0, 0.8f));
        // -21: most of it is behind the beams, in the room they are across the way to
        foreach (var (item, x, y, px, pz) in new[]
        {
            ("riflemag", 21, 17, 0.4f, 0.5f), ("riflemag", 23, 19, -0.6f, 0.2f), ("riflemag", 27, 17, 0.5f, -0.6f), ("ammobox", 25, 18, 0.2f, 0.7f), ("ammobox", 21, 20, -0.5f, -0.3f),
            ("bomb", 26, 20, 0.6f, 0.4f), ("bomb", 27, 20, -0.2f, 0.6f), ("bomb", 22, 16, 0.7f, -0.6f), ("magazine", 28, 19, 0.3f, 0.3f),
            ("ammobox", 30, 21, 0.8f, 0.3f), ("riflemag", 30, 13, -0.8f, 0.4f), ("magazine", 18, 12, 0.8f, 0.8f), ("rounds", 6, 12, -0.7f, 0.5f), ("riflemag", 20, 6, -0.6f, -0.7f),
            ("chunk", 30, 17, 0.7f, -0.2f), ("can", 12, 14, 0.3f, 0.4f), ("ammobox", 10, 17, 0.3f, 0.9f),
        })
            Fixed(item, new Vector3I(x, y, 14), new Vector3(px, 0, pz));
        // -22
        foreach (var (item, x, y, px, pz) in new[]
        {
            ("ammobox", 14, 17, 0.5f, 0.8f), ("riflemag", 15, 17, -0.3f, -0.8f), ("bomb", 13, 17, 0.6f, 0.7f), ("riflemag", 8, 13, 0.4f, 0.4f), ("ammobox", 14, 14, -0.5f, 0.3f),
            ("magazine", 9, 19, 0.6f, -0.4f), ("riflemag", 15, 20, -0.4f, 0.5f), ("bomb", 12, 20, 0.2f, 0.6f), ("riflemag", 20, 12, 0.3f, 0.8f), ("ammobox", 21, 12, -0.4f, -0.8f),
            ("bomb", 22, 12, 0.7f, 0.7f), ("riflemag", 29, 12, -0.7f, 0.3f), ("ammobox", 29, 16, 0.7f, -0.2f), ("chunk", 22, 10, -0.8f, 0.2f), ("riflemag", 9, 7, 0.4f, -0.5f),
        })
            Fixed(item, new Vector3I(x, y, 15), new Vector3(px, 0, pz));
        // -23
        foreach (var (item, x, y, px, pz) in new[]
        {
            ("ammobox", 28, 22, 0.4f, 0.8f), ("riflemag", 29, 21, 0.8f, 0.2f), ("bomb", 29, 20, -0.8f, 0.4f), ("riflemag", 8, 6, 0.4f, 0.3f), ("riflemag", 12, 9, -0.5f, 0.5f),
            ("ammobox", 7, 9, 0.5f, -0.4f), ("bomb", 13, 6, 0.3f, 0.6f), ("magazine", 9, 16, -0.4f, 0.4f), ("riflemag", 12, 19, 0.6f, 0.2f), ("ammobox", 22, 17, -0.3f, 0.5f),
            ("riflemag", 25, 15, 0.5f, -0.5f), ("bomb", 20, 18, 0.2f, 0.2f), ("rounds", 16, 12, 0.8f, 0.8f), ("riflemag", 20, 6, -0.6f, 0.6f),
            // more for the rifle than any level has had: in the armoury, along the halls, outside the door with the skull on it, and behind it
            ("riflemag", 10, 7, 0.3f, -0.6f), ("riflemag", 13, 9, 0.6f, 0.5f), ("riflemag", 6, 5, -0.5f, -0.5f), ("riflemag", 14, 10, 0.4f, 0.6f), ("riflemag", 4, 18, -0.8f, 0.3f),
            ("riflemag", 29, 14, 0.8f, -0.4f), ("riflemag", 22, 22, 0.3f, 0.8f), ("riflemag", 12, 3, -0.2f, -0.8f), ("riflemag", 19, 16, 0.5f, 0.6f), ("riflemag", 26, 18, -0.4f, 0.4f),
            ("riflemag", 16, 15, 0.8f, 0.2f), ("riflemag", 16, 19, 0.8f, -0.3f), ("ammobox", 16, 18, 0.85f, 0.5f), ("bomb", 16, 20, 0.7f, 0.6f), ("bomb", 16, 14, -0.8f, 0.5f),
            ("riflemag", 14, 14, 0.7f, -0.7f), ("riflemag", 7, 20, -0.4f, 0.6f), ("ammobox", 13, 20, 0.6f, 0.7f),
        })
            Fixed(item, new Vector3I(x, y, 16), new Vector3(px, 0, pz));
        // -24: more again, most of it in the four rooms
        foreach (var (item, x, y, px, pz) in new[]
        {
            ("riflemag", 9, 24, 0.4f, 0.8f), ("ammobox", 12, 24, -0.3f, -0.8f), ("riflemag", 22, 24, 0.5f, 0.8f), ("bomb", 28, 22, 0.8f, 0.2f),
            ("riflemag", 7, 8, 0.4f, 0.3f), ("riflemag", 9, 9, -0.5f, 0.5f), ("riflemag", 12, 10, 0.6f, -0.4f), ("ammobox", 11, 8, 0.2f, 0.6f), ("ammobox", 13, 10, 0.7f, 0.7f),
            ("bomb", 6, 10, -0.6f, 0.5f), ("bomb", 10, 7, 0.3f, -0.6f), ("magazine", 8, 10, 0.5f, 0.5f), ("riflemag", 13, 7, 0.6f, -0.5f),
            ("riflemag", 18, 8, 0.3f, 0.4f), ("riflemag", 21, 9, -0.4f, 0.6f), ("riflemag", 24, 10, 0.5f, -0.3f), ("ammobox", 23, 7, 0.6f, 0.2f), ("bomb", 19, 10, -0.5f, -0.5f),
            ("riflemag", 25, 8, 0.7f, 0.6f), ("rounds", 17, 10, -0.7f, 0.7f),
            ("riflemag", 7, 15, 0.4f, -0.4f), ("riflemag", 10, 16, -0.3f, 0.5f), ("ammobox", 12, 14, 0.5f, 0.5f), ("bomb", 13, 17, 0.6f, 0.6f), ("magazine", 6, 17, -0.6f, 0.6f),
            ("riflemag", 9, 14, 0.2f, -0.7f), ("can", 11, 17, 0.4f, 0.3f),
            ("riflemag", 18, 15, 0.3f, 0.3f), ("riflemag", 22, 16, -0.5f, -0.4f), ("riflemag", 25, 17, 0.6f, 0.6f), ("ammobox", 20, 17, 0.4f, 0.7f), ("ammobox", 24, 14, -0.6f, -0.6f),
            ("bomb", 17, 17, -0.7f, 0.7f), ("chunk", 21, 14, 0.5f, -0.5f),
            ("riflemag", 4, 12, -0.8f, 0.3f), ("riflemag", 28, 12, 0.8f, -0.3f), ("riflemag", 15, 19, 0.8f, 0.5f), ("ammobox", 4, 19, -0.8f, 0.6f), ("riflemag", 8, 5, 0.5f, -0.8f),
            ("riflemag", 6, 7, -0.5f, -0.5f), ("riflemag", 11, 10, -0.4f, 0.7f), ("riflemag", 20, 7, 0.6f, -0.6f), ("riflemag", 23, 10, 0.3f, 0.7f), ("riflemag", 8, 17, 0.5f, 0.6f),
            ("riflemag", 12, 15, -0.6f, -0.3f), ("riflemag", 19, 14, 0.4f, -0.6f), ("riflemag", 24, 16, 0.5f, 0.4f), ("riflemag", 28, 19, 0.8f, 0.5f), ("riflemag", 4, 5, -0.7f, -0.7f),
            ("ammobox", 9, 16, 0.7f, -0.6f), ("ammobox", 22, 9, -0.6f, 0.2f),
            ("ammobox", 15, 5, 0.8f, -0.8f), ("riflemag", 8, 2, -0.8f, 0.4f), ("bomb", 8, 1, -0.8f, -0.8f), ("riflemag", 12, 4, 0.8f, 0.4f),
        })
            Fixed(item, new Vector3I(x, y, 17), new Vector3(px, 0, pz));
        // -20: the book, on a table behind the first tripod; and the most there has been of everything
        Fixed("book_stations", Twenty.BookCell, new Vector3(0.05f, 0.762f, 0.62f));
        Fixed("riflemag", Twenty.BookCell, new Vector3(-0.4f, 0.762f, 0.55f));
        Fixed("ammobox", new Vector3I(15, 17, 13), new Vector3(0.6f, 0, 0.8f));
        Fixed("bomb", new Vector3I(14, 17, 13), new Vector3(0.3f, 0, -0.8f));
        Fixed("bomb", new Vector3I(14, 17, 13), new Vector3(0.6f, 0, -0.9f));
        Fixed("riflemag", new Vector3I(7, 5, 13), new Vector3(-0.5f, 0, -0.6f));
        Fixed("riflemag", new Vector3I(12, 6, 13), new Vector3(0.4f, 0, 0.3f));
        Fixed("riflemag", new Vector3I(9, 8, 13), new Vector3(0.2f, 0, 0.7f));
        Fixed("ammobox", new Vector3I(6, 7, 13), new Vector3(-0.7f, 0, 0.2f));
        Fixed("ammobox", new Vector3I(14, 5, 13), new Vector3(0.7f, 0, -0.6f));
        Fixed("magazine", new Vector3I(11, 5, 13), new Vector3(0.1f, 0, -0.7f));
        Fixed("magazine", new Vector3I(13, 8, 13), new Vector3(0.6f, 0, 0.6f));
        Fixed("bomb", new Vector3I(8, 6, 13), new Vector3(-0.2f, 0, 0.3f));
        Fixed("bomb", new Vector3I(10, 7, 13), new Vector3(0.5f, 0, -0.2f));
        Fixed("bomb", new Vector3I(13, 6, 13), new Vector3(-0.4f, 0, 0.5f));
        Fixed("ammobox", new Vector3I(7, 13, 13), new Vector3(0.3f, 0, 0.4f));
        Fixed("magazine", new Vector3I(10, 15, 13), new Vector3(0.6f, 0, 0.6f));
        Fixed("bomb", new Vector3I(19, 5, 13), new Vector3(-0.8f, 0, -0.8f));
        Fixed("riflemag", new Vector3I(18, 8, 13), new Vector3(-0.7f, 0, 0.7f));
        Fixed("ammobox", new Vector3I(26, 12, 13), new Vector3(0.8f, 0, -0.7f));
        Fixed("riflemag", new Vector3I(26, 15, 13), new Vector3(0.7f, 0, 0.7f));
        Fixed("bomb", new Vector3I(25, 12, 13), new Vector3(0.2f, 0, -0.8f));
        Fixed("riflemag", new Vector3I(8, 19, 13), new Vector3(-0.3f, 0, 0.3f));
        Fixed("ammobox", new Vector3I(12, 20, 13), new Vector3(0.5f, 0, 0.5f));
        Fixed("bomb", new Vector3I(14, 19, 13), new Vector3(0.7f, 0, -0.5f));
        Fixed("can", new Vector3I(16, 5, 13), new Vector3(0.9f, 0, 0.3f));
        Fixed("can", new Vector3I(28, 14, 13), new Vector3(-0.8f, 0, 0.5f));
        Fixed("can", new Vector3I(4, 15, 13), new Vector3(0.8f, 0, -0.3f));
        Fixed("rounds", new Vector3I(20, 17, 13), new Vector3(0.4f, 0, 0.8f));
        Fixed("rounds", new Vector3I(29, 22, 14), new Vector3(0.5f, 0, 0.7f));
        Fixed("book_eight", Last.BookCell, new Vector3(0.05f, 0.762f, -0.35f));
        // -25: what the seventeen left in their drawers. Enough to put a bullet through four boxes, and to argue with what walks the halls.
        Fixed("ammobox", new Vector3I(24, 3, 18), new Vector3(-0.8f, 0, 0.2f));
        Fixed("magazine", new Vector3I(26, 2, 18), new Vector3(0.3f, 0, 0.9f));
        Fixed("magazine", new Vector3I(30, 2, 18), new Vector3(0.9f, 0, -0.3f));
        Fixed("rounds", new Vector3I(29, 3, 18), new Vector3(-0.2f, 0, 0.2f));
        Fixed("riflemag", new Vector3I(25, 3, 18), new Vector3(0.6f, 0, 0.3f));
        Fixed("riflemag", new Vector3I(28, 2, 18), new Vector3(-0.5f, 0, 0.8f));
        Fixed("riflemag", new Vector3I(30, 4, 18), new Vector3(0.8f, 0, -0.2f));
        // -9: a pistol on the floor of the west interview room. Last of all, so that no number above moves.
        Fixed("pistol", new Vector3I(4, 10, 0), new Vector3(1.0f, 0, -0.9f));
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
    public static readonly List<Lamp> All = new();
    public int State;   // 0 lit, 1 flickering, 2 dead
    public uint Mask = 1;
    MeshInstance3D _mesh;
    int _surface;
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
        _mesh = mesh;
        _surface = surface;
        All.Add(this);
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
            Power();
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
        Power();
    }

    public override void _ExitTree() => All.Remove(this);

    /// <summary>The lamps of level -10 are on a breaker. (Stair lamps and the other levels are not.)</summary>
    bool Cut => Mask == World.LayerOf(Nothing.Power.BoxCell.Z) && World.I != null && !World.I.Breakers[Nothing.Power.Lights];

    public void Power()
    {
        if (_light == null) return;
        bool cut = Cut;
        _light.Visible = !cut;
        _mesh.SetSurfaceOverrideMaterial(_surface, cut ? Kit.TubeOff : _tube);
        if (_buzz != null) _buzz.StreamPaused = cut;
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
