using Godot;

namespace Nothing;

/// <summary>
/// The hand-designed floor plan. It wraps on both axes: walk off the east edge and you
/// are on the west edge, so the building never ends.
///
///   #  solid concrete           .  hallway
///   D  doorway (a short passage with a steel door across it)
///   c  jail cell (barred on the side that faces a hallway)
///   other letters: rooms. Touching cells with the same letter form one room.
/// </summary>
public static class Map
{
    public const float Cell = 3f;

    public static readonly string[] Rows =
    {
        //         1111111111222
        //1234567890123456789012 3
        "#.#RRRR#SSS#.#TTTTT#UU##", //  0  offices / stores
        "#.##D####D##.###D####D##", //  1
        "........................", //  2  the long hall (wraps: it has no ends)
        "#.#####D####.##D########", //  3
        "#......................#", //  4  second hall, one wall away from the first
        "#.#cccccccc#.#cccccccc.#", //  5  cell block, north row
        "#......................#", //  6  cell block hall
        "#.#cccccccc###cccccccc.#", //  7  cell block, south row
        "#.####################.#", //  8
        "#.#MMMMMM###AAAA######.#", //  9  mess hall, armoury
        "#.DMMMMMM###AAAAD......#", // 10
        "#.####D###############.#", // 11
        "#......................#", // 12
        "#.#cccccc####D######.#.#", // 13  isolation cells
        "#.#########LLLLLL###.#.#", // 14  records room
        "#.#VVV#####LLLLLL###.#.#", // 15
        "#.##D######LLLLLL###.#.#", // 16
        "#......................#", // 17
        "#.###D#######D#####D####", // 18
        "#.#WWWWW###XXXXX#YYYY###", // 19  barracks, stores, the collapsed room
    };

    public static int W => Rows[0].Length;
    public static int H => Rows.Length;

    /// <summary>Where the player wakes up: a cell in the north row, facing its bars.</summary>
    public static readonly Vector2I StartCell = new(6, 5);

    public static readonly Vector2I[] Dirs = { new(0, -1), new(1, 0), new(0, 1), new(-1, 0) }; // N E S W

    public static int Mod(int a, int n) => ((a % n) + n) % n;
    public static char At(int x, int y) => Rows[Mod(y, H)][Mod(x, W)];
    public static bool Solid(char c) => c == '#';
    public static bool Hall(char c) => c == '.';
    public static bool Room(char c) => c != '#' && c != '.' && c != 'D' && c != 'c';

    public static Vector3 Center(int x, int y) => new(x * Cell, 0, y * Cell);
    public static Vector2I CellOf(Vector3 p) => new(Mathf.FloorToInt(p.X / Cell + 0.5f), Mathf.FloorToInt(p.Z / Cell + 0.5f));
    public static Vector2I Wrap(Vector2I c) => new(Mod(c.X, W), Mod(c.Y, H));

    /// <summary>Deterministic per-cell randomness, identical for every repeat of the map.</summary>
    public static uint Hash(int x, int y, int salt)
    {
        unchecked
        {
            uint h = (uint)Mod(x, W) * 374761393u + (uint)Mod(y, H) * 668265263u + (uint)salt * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            h *= 2654435761u;
            return h ^ (h >> 15);
        }
    }

    public static float Rand(int x, int y, int salt) => (Hash(x, y, salt) & 0xFFFFFF) / (float)0x1000000;

    public static bool DoorAxisNS(int x, int y) => !Solid(At(x, y - 1)) && !Solid(At(x, y + 1));

    /// <summary>The side of a jail cell that gets bars: the first neighbouring hallway (S, N, E, W).</summary>
    public static int JailFront(int x, int y)
    {
        foreach (int d in new[] { 2, 0, 1, 3 })
            if (Hall(At(x + Dirs[d].X, y + Dirs[d].Y))) return d;
        return -1;
    }

    public enum Edge { None, Wall, Bars }

    /// <summary>What stands on the boundary between cell (x,y) and its neighbour in direction dir.</summary>
    public static Edge EdgeBetween(int x, int y, int dir)
    {
        int nx = x + Dirs[dir].X, ny = y + Dirs[dir].Y;
        char a = At(x, y), b = At(nx, ny);
        if (Solid(a) && Solid(b)) return Edge.None;
        if (Solid(a) || Solid(b)) return Edge.Wall;
        bool edgeIsNS = dir % 2 == 0;
        if (a == 'D' || b == 'D')
        {
            if (a == 'D' && DoorAxisNS(x, y) != edgeIsNS) return Edge.Wall;
            if (b == 'D' && DoorAxisNS(nx, ny) != edgeIsNS) return Edge.Wall;
            return Edge.None;
        }
        if (a == 'c' || b == 'c')
        {
            if (a == 'c' && Hall(b) && JailFront(x, y) == dir) return Edge.Bars;
            if (b == 'c' && Hall(a) && JailFront(nx, ny) == (dir + 2) % 4) return Edge.Bars;
            return Edge.Wall;
        }
        return a == b ? Edge.None : Edge.Wall;
    }
}
