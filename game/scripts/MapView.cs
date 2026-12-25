using System.Collections.Generic;
using Godot;

namespace Nothing;

/// <summary>
/// The map the player draws as they go: only what they have walked through or looked into is on
/// it. Ink on paper, one level at a time.
/// </summary>
public partial class MapView : Control
{
    public int Level;

    static readonly Dictionary<char, string>[] Labels =
    {
        new()
        {
            ['R'] = "Office", ['O'] = "Warden", ['S'] = "Stores", ['I'] = "Infirmary", ['M'] = "Mess", ['N'] = "Interview",
            ['A'] = "Armoury", ['W'] = "Barracks", ['T'] = "Duty", ['L'] = "Records", ['X'] = "Stores", ['Y'] = "Collapsed",
            ['Q'] = "Visiting", ['E'] = "Evidence",
        },
        new()
        {
            ['K'] = "Kennels", ['B'] = "Boilers", ['P'] = "Pumps", ['G'] = "Morgue", ['Y'] = "Collapsed", ['Z'] = "Keeper",
            ['H'] = "Archive", ['F'] = "Flooded",
        },
        new() { ['K'] = "Kennels", ['G'] = "Morgue", ['N'] = "Interview", ['H'] = "Archive", ['B'] = "Generators" },
        new() { ['j'] = "Cistern" },
        new()
        {
            ['o'] = "Cistern", ['A'] = "Armoury", ['M'] = "Magazine", ['E'] = "Evidence", ['T'] = "Duty", ['K'] = "Kennels",
            ['X'] = "Stores", ['W'] = "Barracks", ['S'] = "Stores",
        },
        new()
        {
            ['K'] = "Containment", ['R'] = "Observation", ['I'] = "Examination", ['E'] = "Specimens", ['L'] = "Records",
            ['Z'] = "Petrov", ['G'] = "Morgue",
        },
        new()
        {
            ['I'] = "Laboratory", ['A'] = "Armoury", ['F'] = "Plant", ['P'] = "Pumps", ['y'] = "Study",
        },
        new() { ['w'] = "The white room", ['g'] = "Do not enter", ['S'] = "Stores", ['E'] = "Evidence" },
        new() { ['A'] = "Armoury", ['M'] = "Mess", ['S'] = "Stores", ['B'] = "Boilers", ['K'] = "Kennels", ['q'] = "The long room", ['z'] = "The slide" },
        new() { ['u'] = "The slide", ['m'] = "Computer room", ['s'] = "Machines", ['l'] = "Elevator room", ['e'] = "Elevator", ['a'] = "Guard room", ['b'] = "The big room", ['k'] = "Post" },
        new() { ['e'] = "Elevator", ['A'] = "Armoury", ['W'] = "Barracks", ['S'] = "Stores", ['T'] = "Duty", ['K'] = "Kennels", ['B'] = "Boilers", ['X'] = "Stores", ['M'] = "Mess" },
        new() { ['j'] = "Cistern", ['L'] = "Records", ['G'] = "Morgue", ['P'] = "Plant", ['X'] = "Stores" },
        new() { ['o'] = "Cistern" },
        new() { ['q'] = "The first gun", ['b'] = "The second gun", ['A'] = "Armoury", ['I'] = "Infirmary", ['S'] = "Stores" },
        new() { ['q'] = "The gun", ['C'] = "Control room", ['M'] = "Mess", ['X'] = "Store A", ['Y'] = "Store B", ['A'] = "Armoury" },
        new() { ['q'] = "The gun", ['W'] = "Barracks", ['S'] = "Stores" },
        new() { ['q'] = "The gun", ['A'] = "Armoury", ['r'] = "The assistant", ['M'] = "Mess" },
        new() { ['t'] = "Test hall", ['n'] = "Control room", ['A'] = "Armoury", ['S'] = "Stores", ['M'] = "Mess", ['W'] = "Barracks" },
        new() { ['p'] = "Computer room", ['f'] = "Elevator room", ['e'] = "Elevator" },
    };

    static readonly Color Ink = new(0.15f, 0.10f, 0.06f);
    static readonly Color Red = new(0.50f, 0.07f, 0.04f);
    readonly Font _font = Hud.Serif;
    readonly Texture2D _paper = GD.Load<Texture2D>("res://assets/ui/paper.png");

    public override void _Process(double delta)
    {
        if (Visible) QueueRedraw();
    }

    public override void _Draw()
    {
        var world = World.I;
        var player = Player.I;
        if (world == null || player == null) return;
        var size = Size;
        DrawRect(new Rect2(Vector2.Zero, size), new Color(0, 0, 0, 0.80f));
        float cs = Mathf.Floor(Mathf.Min(size.X * 0.74f / Map.W, size.Y * 0.74f / Map.H));
        var origin = new Vector2((size.X - cs * Map.W) / 2, (size.Y - cs * Map.H) / 2);
        var sheet = new Rect2(origin - new Vector2(cs * 2.2f, cs * 2.6f), new Vector2(cs * (Map.W + 4.4f), cs * (Map.H + 4.6f)));
        DrawTextureRect(_paper, sheet, false);

        Vector2 Corner(int x, int y) => origin + new Vector2(x * cs, y * cs);
        Vector2 At(Vector3 p) => origin + new Vector2((p.X / Map.Cell + 0.5f) * cs, (p.Z / Map.Cell + 0.5f) * cs);
        void Words(string text, Vector2 centre, int px, Color color, float width = 0)
        {
            if (width <= 0) width = cs * 8;
            DrawString(_font, centre + new Vector2(-width / 2, px * 0.35f), text, HorizontalAlignment.Center, width, px, color);
        }

        bool[] seen = world.Seen[Level];
        bool any = false;
        float thick = Mathf.Max(2f, cs * 0.13f);
        for (int y = 0; y < Map.H; y++)
            for (int x = 0; x < Map.W; x++)
            {
                if (!seen[y * Map.W + x]) continue;
                any = true;
                char c = Map.At(x, y, Level);
                var a = Corner(x, y);
                var cell = new Rect2(a, new Vector2(cs, cs));
                if (c == 'c') DrawRect(cell, new Color(Ink, 0.13f));
                else if (Map.Room(c)) DrawRect(cell, new Color(Ink, 0.06f));
                else if (Map.Stair(c))
                {
                    DrawRect(cell, new Color(Ink, 0.10f));
                    for (int i = 1; i < 5; i++)
                        DrawLine(a + new Vector2(cs * i / 5f, cs * 0.12f), a + new Vector2(cs * i / 5f, cs * 0.88f), new Color(Ink, 0.8f), 1.2f);
                }
                else if (c == 'D')
                {
                    // the door itself, across the passage
                    bool ns = Map.DoorAxisNS(x, y, Level);
                    var m = a + new Vector2(cs / 2, cs / 2);
                    var half = ns ? new Vector2(cs * 0.5f, 0) : new Vector2(0, cs * 0.5f);
                    DrawLine(m - half, m + half, Red, thick);
                }
                for (int d = 0; d < 4; d++)
                {
                    var e = Map.EdgeBetween(x, y, Level, d);
                    if (e == Map.Edge.None) continue;
                    Vector2 p0 = d switch { 0 => a, 1 => a + new Vector2(cs, 0), 2 => a + new Vector2(0, cs), _ => a };
                    Vector2 p1 = d switch { 0 => a + new Vector2(cs, 0), 1 => a + new Vector2(cs, cs), 2 => a + new Vector2(cs, cs), _ => a + new Vector2(0, cs) };
                    if (e == Map.Edge.Wall) DrawLine(p0, p1, Ink, thick);
                    else DrawDashedLine(p0, p1, Ink, Mathf.Max(1.5f, cs * 0.08f), cs * 0.13f);
                }
            }

        // names, written in the middle of each room that has been seen
        var done = new bool[Map.W * Map.H];
        int px = (int)Mathf.Clamp(cs * 0.52f, 10, 19);
        for (int y = 0; y < Map.H; y++)
            for (int x = 0; x < Map.W; x++)
            {
                char c = Map.At(x, y, Level);
                if (done[y * Map.W + x] || !seen[y * Map.W + x]) continue;
                if (Map.Stair(c) && !Map.Stair(Map.At(x - 1, y, Level)))
                {
                    Words(c == 'v' ? "down" : "up", Corner(x, y) + new Vector2(cs, -cs * 0.42f), px, Red, cs * 4);
                    continue;
                }
                if (!Map.Room(c)) continue;
                var queue = new Queue<Vector2I>();
                queue.Enqueue(new Vector2I(x, y));
                done[y * Map.W + x] = true;
                Vector2 sum = Vector2.Zero;
                int n = 0;
                while (queue.Count > 0)
                {
                    var q = queue.Dequeue();
                    if (seen[q.Y * Map.W + q.X])
                    {
                        // the name goes over the part of the room that has been seen
                        sum += new Vector2(q.X + 0.5f, q.Y + 0.5f);
                        n++;
                    }
                    foreach (var dir in Map.Dirs)
                    {
                        int nx = q.X + dir.X, ny = q.Y + dir.Y;
                        if (!Map.InBounds(nx, ny) || done[ny * Map.W + nx] || Map.At(nx, ny, Level) != c) continue;
                        done[ny * Map.W + nx] = true;
                        queue.Enqueue(new Vector2I(nx, ny));
                    }
                }
                if (Labels[Level].TryGetValue(c, out string name) || (c == 'e' && (name = "Elevator") != null)) Words(name, origin + sum / n * cs, px, new Color(Ink, 0.85f));
            }

        if (!any) Words("You have not been there.", origin + new Vector2(Map.W, Map.H) * cs / 2, px + 6, new Color(Ink, 0.8f), cs * 20);

        // the other players, then you
        foreach (var mate in Game.Main.Net.Others)
            if (Map.LevelOf(mate.GlobalPosition.Y) == Level)
                DrawArc(At(mate.GlobalPosition), cs * 0.26f, 0, Mathf.Tau, 20, Red, 2f);
        if (Map.LevelOf(player.GlobalPosition.Y) == Level)
        {
            var p = At(player.GlobalPosition);
            float yaw = player.Rotation.Y;
            var f = new Vector2(-Mathf.Sin(yaw), -Mathf.Cos(yaw));
            var side = new Vector2(-f.Y, f.X);
            float r = cs * 0.42f;
            DrawColoredPolygon(new[] { p + f * r, p - f * r * 0.7f + side * r * 0.6f, p - f * r * 0.25f, p - f * r * 0.7f - side * r * 0.6f }, Red);
        }

        Words(Map.Names[Level], new Vector2(size.X / 2, sheet.Position.Y + cs * 1.25f), px + 10, Ink, cs * 20);
        Words("M  put it away      \u00b7      Page Up / Page Down  the other level", new Vector2(size.X / 2, sheet.End.Y + cs * 0.9f), 16, new Color(0.55f, 0.57f, 0.52f), size.X);
    }
}
