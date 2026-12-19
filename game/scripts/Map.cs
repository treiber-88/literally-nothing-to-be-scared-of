using System.Collections.Generic;
using Godot;

namespace Nothing;

/// <summary>
/// The hand-designed floor plans: two levels, one above the other, joined by two staircases.
/// The building has edges now. It only feels as though it does not.
///
///   #  solid concrete           .  hallway
///   D  doorway (a short passage with a steel door across it)
///   c  jail cell (barred on the side that faces a hallway)
///   v  stairs going down (always two cells, descending toward the east)
///   ^  the same two cells seen from the level below
///   other letters: rooms. Touching cells with the same letter form one room.
/// </summary>
public static class Map
{
    public const float Cell = 3f;
    /// <summary>Metres from one floor to the floor below: 3 m of room and 1 m of slab.</summary>
    public const float Drop = 4f;

    static readonly string[] Level9 =
    {
        //         1111111111222222222233
        //1234567890123456789012345678901
        "################################", //  0
        "#..............................#", //  1  ring corridor
        "#.ccccccccc.#D###D##.####D####.#", //  2  north cells / stores, infirmary / mess
        "#.#RRR#OOO#.SSS#IIII.#MMMMMMM#.#", //  3  office, warden
        "#.DRRR#OOOD.SSS#IIII.DMMMMMMM#.#", //  4
        "#.#RRR#OOO#.SSS#IIII.#MMMMMMM#.#", //  5
        "#.ccccccccc.#####D##.#########.#", //  6  the cell you wake up in is in this row
        "#..............................#", //  7  the long hall
        "#.ccccccccc.########.##D######.#", //  8
        "#.#NNN#NNN#.###AAAA#.#WWWW#TT#.#", //  9  interview rooms / armoury / barracks, duty room
        "#.DNNN#NNND.vv#AAAAD.#WWWW#TTD.#", // 10  west stair
        "#.#NNN#NNN#.###AAAA#.#WWWW#TT#.#", // 11
        "#.ccccccccc.########.#########.#", // 12
        "#..............................#", // 13
        "#.####D####.cccccccc.#########.#", // 14
        "###LLLLLLL#.########.####XXXXX##", // 15  records room / stores
        "###LLLLLLL#.DVVV#UUD.vv##XXXXX##", // 16  east stair
        "###LLLLLLL#.########.####XXXXX##", // 17
        "#.#########.cccccccc.######D##.#", // 18
        "#..............................#", // 19
        "#.##D###D##.cccccccc.###D#####.#", // 20
        "#.#YYY#QQQ#.########.#EEEEEEE#.#", // 21  the collapsed room, visiting room / evidence
        "#.#YYY#QQQ#.########.#EEEEEEE#.#", // 22
        "#.#########.cccccccc.#########.#", // 23
        "#..............................#", // 24
        "################################", // 25
    };

    static readonly string[] Level10 =
    {
        "################################", //  0
        "######RRRR##########UUUU########", //  1
        "########D#############D#########", //  2
        "###..........................###", //  3
        "###.cccccccccc.########.####.###", //  4  the old cells
        "###.##########.#BBBBBB#.c##c.###", //  5  boiler room
        "###.#KKKKKK###.#BBBBBB#.c##c.#S#", //  6  kennels
        "###.DKKKKKK###.DBBBBBB#.c##c.DS#", //  7
        "###.#KKKKKK###.#BBBBBB#.c##c.#S#", //  8
        "###.##########.####D###.c##c.###", //  9
        "###.########^^.#PPPPPP#.c##c.###", // 10  foot of the west stair / pump room
        "###.cccccc####.####D###.####.###", // 11
        "###..........................###", // 12
        "#######D######.########.####.###", // 13
        "#####GGGGGG#S#.#YYYY###.#ZZ#.###", // 14  morgue / collapsed / the keeper's room
        "#####GGGGGG#SD.DYYYY###.DZZ#.###", // 15
        "#W#.#GGGGGG#S#.#YYYY#^^.#ZZ#.###", // 16  foot of the east stair
        "#WD.##########.########.####.###", // 17
        "#W#.#HHHHHHHH#.########.c##c.###", // 18  the archive
        "###.#HHHHHHHHD.#FFFFFF#.c##c.###", // 19  flooded stores
        "###.#HHHHHHHH#.#FFFFFFD.c##c.###", // 20
        "###.##########.########.####.###", // 21
        "###..........................###", // 22
        "############D###################", // 23
        "##########EEEEE#################", // 24
        "################################", // 25
    };

    public static readonly string[][] Levels = { Level9, Level10 };
    public static readonly string[] Names = { "LEVEL  \u22129", "LEVEL  \u221210" };
    public const int W = 32, H = 26;
    public static int LevelCount => Levels.Length;

    /// <summary>Where the player wakes up: a cell facing the long hall. (x, y, level)</summary>
    public static readonly Vector3I StartCell = new(6, 6, 0);

    /// <summary>The first (western, upper) cell of each staircase, on the upper level.</summary>
    public static readonly List<Vector2I> StairTops = new();

    public static readonly Vector2I[] Dirs = { new(0, -1), new(1, 0), new(0, 1), new(-1, 0) }; // N E S W

    static Map()
    {
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (At(x, y, 0) == 'v' && At(x - 1, y, 0) != 'v') StairTops.Add(new Vector2I(x, y));
    }

    public static int Mod3(int a) => ((a % 3) + 3) % 3;
    public static bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;
    public static char At(int x, int y, int l) => InBounds(x, y) && l >= 0 && l < Levels.Length ? Levels[l][y][x] : '#';
    public static bool Solid(char c) => c == '#';
    public static bool Hall(char c) => c == '.';
    public static bool Stair(char c) => c == 'v' || c == '^';
    public static bool Room(char c) => c != '#' && c != '.' && c != 'D' && c != 'c' && !Stair(c);

    public static float FloorY(int l) => -l * Drop;
    public static int LevelOf(float y) => Mathf.Clamp(Mathf.FloorToInt((-y + Drop / 2) / Drop), 0, Levels.Length - 1);
    public static Vector3 Center(int x, int y, int l) => new(x * Cell, FloorY(l), y * Cell);
    public static Vector2I CellOf(Vector3 p) => new(Mathf.FloorToInt(p.X / Cell + 0.5f), Mathf.FloorToInt(p.Z / Cell + 0.5f));

    /// <summary>Deterministic per-cell randomness.</summary>
    public static uint Hash(int x, int y, int l, int salt)
    {
        unchecked
        {
            uint h = (uint)(x + 64) * 374761393u + (uint)(y + 64) * 668265263u + (uint)(salt + l * 977) * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            h *= 2654435761u;
            return h ^ (h >> 15);
        }
    }

    public static float Rand(int x, int y, int l, int salt) => (Hash(x, y, l, salt) & 0xFFFFFF) / (float)0x1000000;

    public static bool DoorAxisNS(int x, int y, int l) => !Solid(At(x, y - 1, l)) && !Solid(At(x, y + 1, l));

    /// <summary>The side of a jail cell that gets bars: the first neighbouring hallway (S, N, E, W).</summary>
    public static int JailFront(int x, int y, int l)
    {
        foreach (int d in new[] { 2, 0, 1, 3 })
            if (Hall(At(x + Dirs[d].X, y + Dirs[d].Y, l))) return d;
        return -1;
    }

    public enum Edge { None, Wall, Bars }

    /// <summary>What stands on the boundary between cell (x,y) and its neighbour in direction dir.</summary>
    public static Edge EdgeBetween(int x, int y, int l, int dir)
    {
        int nx = x + Dirs[dir].X, ny = y + Dirs[dir].Y;
        char a = At(x, y, l), b = At(nx, ny, l);
        if (Solid(a) && Solid(b)) return Edge.None;
        if (Solid(a) || Solid(b)) return Edge.Wall;
        bool edgeIsNS = dir % 2 == 0;
        if (Stair(a) || Stair(b))
        {
            if (Stair(a) && Stair(b)) return Edge.None;
            if (edgeIsNS) return Edge.Wall;
            char west = dir == 1 ? a : b, east = dir == 1 ? b : a;
            // you step onto a flight from the west at the top, and off it to the east at the bottom
            return (east == 'v' && !Stair(west)) || (west == '^' && !Stair(east)) ? Edge.None : Edge.Wall;
        }
        if (a == 'D' || b == 'D')
        {
            if (a == 'D' && DoorAxisNS(x, y, l) != edgeIsNS) return Edge.Wall;
            if (b == 'D' && DoorAxisNS(nx, ny, l) != edgeIsNS) return Edge.Wall;
            return Edge.None;
        }
        if (a == 'c' || b == 'c')
        {
            if (a == 'c' && Hall(b) && JailFront(x, y, l) == dir) return Edge.Bars;
            if (b == 'c' && Hall(a) && JailFront(nx, ny, l) == (dir + 2) % 4) return Edge.Bars;
            return Edge.Wall;
        }
        return a == b ? Edge.None : Edge.Wall;
    }
}
