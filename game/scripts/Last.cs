using System;
using System.Collections.Generic;
using Godot;

namespace Nothing;

/// <summary>
/// Level -25, the last. The stair comes down into a room of seventeen desks. Out of that room goes one hall, and
/// across the hall there are eight doors. Every one of them is automatic: when it is working it opens for whatever
/// comes up to it, and it does not care what that is.
///
/// Four of them ask a file whether they are to open (the odd ones, counting from the first), and four are simply
/// worked by current (the even ones): no current, and the door stays however it was left.
///
/// The moment anybody steps into the hall, what has been howling since -9 starts down. It is two minutes away. A door
/// that opens for it does not slow it at all. A door that asks a file and is told no takes it forty seconds; a dead door
/// that has been pushed shut takes it a minute. Past the eighth there are five minutes, and an elevator with no power.
/// </summary>
public static class Last
{
    public const int Level = 18, Count = 8;
    public static readonly Vector3I[] Doors =
    {
        new(27, 10, Level), new(27, 14, Level), new(27, 18, Level), new(27, 22, Level),
        new(24, 24, Level), new(20, 24, Level), new(16, 24, Level), new(12, 24, Level),
    };
    public static readonly Vector3I RoomDoor = new(27, 5, Level), CageCell = new(4, 23, Level), CageDoorway = new(5, 23, Level);
    /// <summary>Where the cage stands, and which way: its gate is toward the room.</summary>
    public static Transform3D CageFrame => new(new Basis(Vector3.Up, Mathf.Pi / 2), Map.Center(CageCell.X, CageCell.Y, Level));
    public static readonly Vector3I RameshCell = new(28, 4, Level), ScreenCell = new(27, 4, Level), LiftDeskCell = new(8, 22, Level);
    /// <summary>Seconds: until it gets here, to get through a door that has been told no, through a dead one that is shut, and what there is past the eighth.</summary>
    public const float Arrive = 120f, CodedHold = 40f, DeadHold = 60f, Final = 300f, Stride = 2.5f;
    public const float Reach = 2.7f;

    public static bool Coded(int door) => door % 2 == 0;
    public static int IndexOf(Vector3I key) => Array.IndexOf(Doors, key);
    public static Vector3 DoorAt(int door) => Map.Center(Doors[door].X, Doors[door].Y, Level);

    /// <summary>How far along the hall a place is, in metres from the door of the computer room. Less than nothing: still in that room.</summary>
    public static float Along(Vector3 p)
    {
        if (p.Z < 13.5f) return -1;
        if (p.X > 79f && p.Z < 70.5f) return p.Z - 15f;
        return 57f + (81f - p.X);
    }

    static float AlongDoor(int door) => Along(DoorAt(door));

    /// <summary>How many of the eight doors are behind somebody standing there.</summary>
    public static int Segment(Vector3 p)
    {
        float s = Along(p);
        int n = 0;
        for (int i = 0; i < Count; i++) if (AlongDoor(i) < s) n++;
        return n;
    }

    public static bool Here(Vector3 p) => Map.LevelOf(p.Y) == Level && Mathf.Abs(p.Y - Map.FloorY(Level)) < 3f && p.X > 0 && p.X < 96f && p.Z > -2f;

    // ---- the four that ask a file
    public static string FileName(int door) => $"door25_{door + 1}.cs";

    static readonly string[] Files =
    {
@"// door25_1.cs
// Door 1 of 8, level -25.
//
// It opens by itself for whoever it is allowed to
// open for. It was only ever allowed to open for
// employees, and there are none.

class Door
{
    bool MustBeEmployee=true;

    bool OpensForAnyone()
    {
        return MustBeEmployee == false;
    }
}
",
@"// door25_3.cs
// Door 3 of 8, level -25.
//
// This one has been told to notice when
// somebody has been at its file.

class Door
{
    bool MustBeEmployee=true;
    int checks = 3;              // how many times it looks at a badge

    bool Tampered()
    {
        return MustBeEmployee == false;
    }

    bool OpensForAnyone()
    {
        if (Tampered())
        {
            return false;
        }
        return checks == 0;
    }
}
",
@"// door25_5.cs
// Door 5 of 8, level -25.
//
// It lets the level out two at a time, and it
// opens when there is nobody left to let out.
// There were seventeen.

class Door
{
    int present = 17;
    int pair = 2;

    int Remaining()
    {
        int n = present;
        while (n > 0)
        {
            n = n - pair;
        }
        return n;
    }

    bool OpensForAnyone()
    {
        return Remaining() == 0;
    }
}
",
@"// door25_7.cs
// Door 7 of 8, level -25.                  J. Petrov
//
// The last one that I could reach. I have shut it
// the way I shut the one upstairs, and for the same
// reason. If you are reading this, I am sorry.

class Door
{
    const int Staff = 17;
    int left = 16;
    bool itIsLoose = true;       // it is. The door checks.
    string word = ""no"";

    bool Empty()
    {
        return Staff - left == 0;
    }

    bool Asked()
    {
        return word == ""please"";
    }

    bool Safe()
    {
        if (itIsLoose)
        {
            return Empty();
        }
        return false;            // anybody who says it is not loose has been at this file
    }

    bool OpensForAnyone()
    {
        if (Asked() == false)
        {
            return false;
        }
        return Safe();
    }
}
",
    };

    public static string Original(int door) => Files[door / 2];

    // ---- the four that are worked by current
    public const int Wires = 4, Loose = -1;
    public static readonly string[] WireNames = { "red", "yellow", "blue", "white" };
    public static readonly string[] Terminals = { "A", "B", "C", "D" };
    public static readonly Color[] WireColours = { new(0.72f, 0.05f, 0.03f), new(0.90f, 0.72f, 0.06f), new(0.06f, 0.22f, 0.78f), new(0.82f, 0.82f, 0.78f) };
    /// <summary>Where each wire has to go. It is painted on the wall opposite every one of the four boxes.</summary>
    public static readonly int[] Right = { 2, 0, 3, 1 };
    /// <summary>How each of the four boxes was left.</summary>
    public static readonly int[][] Found = { new[] { Loose, Loose, Loose, Loose }, new[] { 0, 1, 2, 3 }, new[] { Loose, 2, Loose, 0 }, new[] { 3, Loose, 1, Loose } };
    public const string Writing = "RED  \u2192  C\nYELLOW  \u2192  A\nBLUE  \u2192  D\nWHITE  \u2192  B";

    // ---- the elevator's current
    public const int Supply = 80, Hold = 10, CarNeeds = 40;
    public const int LineDoors = 0, LinePumps = 1, LineCar = 2, Lines = 3;
    public static readonly string[] LineNames = { "hall doors", "sump pumps", "elevator" };
    public static readonly string[] Methods = { "ToDoors", "ToPumps", "ToCar" };
    public static readonly int[] Rated = { 40, 30, 40 }, LinesFound = { 40, 30, 10 };
    public const string LiftFile = "lift.cs";

    public const string LiftOriginal =
@"// lift.cs
// CRUC: Contemplative Recognisable Usable Code.
// Plant control, level -25. The way up.
//
// The box under this desk takes in 80 amperes and sends
// every one of them somewhere. This file says where.
//
// A lock or a pump HOLDS while it is fed 10 or more.
// The elevator is not a lock. It has twenty-five levels
// of cable to wind in, and it wants 40 before it will
// so much as open its gate.
//
// The box will not close on a file that loses current
// or invents it: what goes out must be what comes in.
// And no line will carry more than it is rated for.
//
//    line           rated
//    hall doors       40
//    sump pumps       30
//    elevator         40

class Lift
{
    const int Most = 10;      // nobody goes up. Nothing goes up.

    int doors = 40;
    int pumps = 30;
    int car = 10;

    int ToDoors()
    {
        return doors;
    }

    int ToPumps()
    {
        return pumps;
    }

    int ToCar()
    {
        if (car > Most)
        {
            return Most;
        }
        return car;
    }
}
";

    public readonly record struct Verdict(bool Ran, int[] Feeds, int Line, string Message);

    public static Verdict AskLift(string source)
    {
        var feeds = new int[Lines];
        int sum = 0;
        for (int i = 0; i < Lines; i++)
        {
            var a = DoorScript.AskFor(source, Methods[i], "int");
            if (!a.Ran) return new Verdict(false, null, a.Line, a.Message);
            feeds[i] = (int)a.Value;
            sum += feeds[i];
        }
        for (int i = 0; i < Lines; i++)
        {
            if (feeds[i] < 0) return new Verdict(false, null, 0, $"{Methods[i]}() answers {feeds[i]}. A line cannot carry less than nothing. The box stays as it was.");
            if (feeds[i] > Rated[i]) return new Verdict(false, null, 0, $"{Methods[i]}() answers {feeds[i]}, and that line is rated for {Rated[i]}. The box will not close on it, and stays as it was.");
        }
        if (sum != Supply) return new Verdict(false, null, 0, $"{sum} amperes go out. {Supply} come in. The box will not close on a file that {(sum < Supply ? "loses" : "invents")} {Math.Abs(Supply - sum)}, and stays as it was.");
        return new Verdict(true, feeds, 0, "");
    }
}

/// <summary>Something a bullet does more to than leave a hole in.</summary>
public interface IShootable
{
    void Shot();
}

public partial class World
{
    // ---- how -25 stands. None of it is saved: the level begins again whenever it is come back to.
    /// <summary>The files of the four doors that ask one (null: as found), and which of the eight are, as things stand, working: told yes, or fed.</summary>
    public readonly string[] LastCode = new string[4];
    public int LastYes;
    /// <summary>Where each wire is landed in each of the four boxes, and which boxes have had a bullet through them.</summary>
    public readonly int[] Feed = new int[16];
    public int FeedShot;
    /// <summary>Which of the eight stand open, and which have been broken down.</summary>
    public int Ajar, Broken;
    /// <summary>Seconds since somebody stepped into the hall (less than nothing: nobody has).</summary>
    public float Chase = -1;
    /// <summary>How many of the doors it is through (-1: it is not here yet), and how long it has been at the next.</summary>
    public int Beast = -1;
    public float BeastT;
    /// <summary>When, by the same clock as Chase, the five minutes past the eighth door run out (less than nothing: nobody is past it).</summary>
    public float FinalAt = -1;
    public string LiftCode = Last.LiftOriginal;
    public readonly int[] LiftFeeds = (int[])Last.LinesFound.Clone();
    /// <summary>Somebody has gone up. Whatever was coming has nobody to come for.</summary>
    public bool Gone;
    /// <summary>It has got to whoever is playing on this machine, and the rest is a matter of seconds.</summary>
    public bool Caught;
    public int LastEditing;
    float _howl = 0.2f, _pound;

    public bool CarLive => LiftFeeds[Last.LineCar] >= Last.CarNeeds;

    public bool FeedRight(int box)
    {
        for (int w = 0; w < Last.Wires; w++) if (Feed[box * 4 + w] != Last.Right[w]) return false;
        return true;
    }

    public bool FeedLive(int box) => (FeedShot & (1 << box)) == 0 && FeedRight(box);

    /// <summary>Is this door working: would it open for whatever came up to it?</summary>
    public bool LastWorks(int door) => Last.Coded(door) ? (LastYes & (1 << door)) != 0 : FeedLive(door / 2);
    public bool LastOpen(int door) => ((Ajar | Broken) & (1 << door)) != 0;
    /// <summary>The door it is at now, if it is having to break it (otherwise -1).</summary>
    public int Pounding => Beast >= 0 && Beast < Last.Count && Chase >= 0 && !Gone && !LastOpen(Beast) && !LastWorks(Beast) ? Beast : -1;

    public void ResetLast(bool walkers = true)
    {
        for (int i = 0; i < 4; i++) LastCode[i] = null;
        for (int b = 0; b < 4; b++) Last.Found[b].CopyTo(Feed, b * 4);
        LastYes = FeedShot = Ajar = Broken = 0;
        Chase = FinalAt = -1;
        Beast = -1;
        BeastT = 0;
        Caught = Gone = false;
        LiftCode = Last.LiftOriginal;
        Last.LinesFound.CopyTo(LiftFeeds, 0);
        _howl = 0.2f;
        if (!walkers) return;
        // and the machines that walk it are put back on their feet
        for (int i = 0; i < Walker.Posts.Length; i++)
        {
            if (Walker.Posts[i].level != Last.Level) continue;
            TurretHp.Remove(Walker.IdBase + i);
            foreach (var w in Walker.All.ToArray())
                if (w.Index == i && IsInstanceValid(w))
                {
                    Walker.All.Remove(w);
                    w.QueueFree();
                }
            AddChild(new Walker { Index = i });
        }
        Walker.All.Sort((a, b) => a.Index.CompareTo(b.Index));   // their damage is told to the others by their place in this list
    }

    public void SetLast(int door, bool open, string code)
    {
        LastCode[door / 2] = code == Last.Original(door) ? null : code;
        LastYes = open ? LastYes | (1 << door) : LastYes & ~(1 << door);
    }

    public bool SetLift(string code)
    {
        var v = Last.AskLift(code ?? Last.LiftOriginal);
        if (!v.Ran) return false;
        LiftCode = code ?? Last.LiftOriginal;
        v.Feeds.CopyTo(LiftFeeds, 0);
        return true;
    }

    bool Near(int door)
    {
        var at = Last.DoorAt(door);
        bool Close(Vector3 p) => Mathf.Abs(p.Y - at.Y) < 2.5f && new Vector2(p.X - at.X, p.Z - at.Z).Length() < Last.Reach;
        if (Player.I != null && Close(Player.I.GlobalPosition)) return true;
        foreach (var mate in Game.Main.Net.Others) if (Close(mate.GlobalPosition)) return true;
        foreach (var w in Walker.All) if (w.Alive && Close(w.GlobalPosition)) return true;
        return Beast == door && Chase >= 0 && !Gone;
    }

    /// <summary>Where the howling is coming from now.</summary>
    public Vector3 BeastPlace => Beast < 0 ? Map.Center(24, 1, Last.Level) + Vector3.Up * 2.5f : Beast >= Last.Count ? Last.DoorAt(Last.Count - 1) + Vector3.Up * 1.5f
        : Last.DoorAt(Beast) + Vector3.Up * 1.5f - DoorWay(Beast) * 1.4f;

    /// <summary>The way the hall runs through a door, from the side it is come to first.</summary>
    public static Vector3 DoorWay(int door) => door < 4 ? Vector3.Back : Vector3.Left;

    void RunLast(float dt)
    {
        var player = Player.I;
        if (player == null || (Game.State == GameState.Paused && Game.Main.Net.PeerCount == 0)) return;
        bool here = Last.Here(player.GlobalPosition) && !Game.Main.Away;

        // the doors: one that works opens for whatever is near it, and shuts when nothing is
        for (int i = 0; i < Last.Count; i++)
        {
            int bit = 1 << i;
            if ((Broken & bit) != 0) continue;
            if (LastWorks(i)) Ajar = Near(i) ? Ajar | bit : Ajar & ~bit;
            else if (Last.Coded(i)) Ajar &= ~bit;
        }
        // the lock line of the elevator's box is these doors' locks too
        if (LiftFeeds[Last.LineDoors] < Last.Hold && Chase >= 0 && FinalAt > Chase) FinalAt = Chase;

        if (Chase < 0)
        {
            if (here && Last.Along(player.GlobalPosition) > 1.2f && Game.State != GameState.Menu) Game.Main.BeginChase();
            return;
        }
        if (Gone || Caught) return;
        Chase += dt;
        if (here && FinalAt < 0 && Last.Segment(player.GlobalPosition) >= Last.Count) Game.Main.BeginFinal();

        if (Beast < 0)
        {
            if (Chase >= Last.Arrive)
            {
                Beast = 0;
                BeastT = 0;
            }
        }
        else if (Beast < Last.Count)
        {
            BeastT += dt;
            int bit = 1 << Beast;
            bool open = LastOpen(Beast) || LastWorks(Beast);
            float need = open ? Last.Stride : Last.Coded(Beast) ? Last.CodedHold : Last.DeadHold;
            bool through = BeastT >= need;
            // past the eighth there are five minutes, whatever state the eighth was left in
            if (Beast == Last.Count - 1 && FinalAt >= 0) through = Chase >= FinalAt;
            if (through)
            {
                if (!open || (Beast == Last.Count - 1 && FinalAt >= 0 && !LastOpen(Beast)))
                {
                    Broken |= bit;
                    if (here) Sfx.At(Last.DoorAt(Beast) + Vector3.Up * 1.2f, Sfx.Pick("slam_near", 3), 10f, 0.6f, 30f, 9000f);
                    if (here) player.Shake(0.5f);
                }
                Beast++;
                BeastT = 0;
            }
        }

        if (!here) return;
        // it howls, and goes on howling: nearer each time
        _howl -= dt;
        if (_howl <= 0)
        {
            float far = BeastPlace.DistanceTo(player.GlobalPosition);
            _howl = (float)GD.RandRange(2.8, 5.0);
            float db = Beast < 0 ? Mathf.Lerp(-9f, 3f, Mathf.Clamp(Chase / Last.Arrive, 0, 1)) : Mathf.Clamp(9f - far * 0.12f, 0f, 9f);
            Sfx.At(BeastPlace, Sfx.Pick("howl", 2), db, (float)GD.RandRange(0.92, 1.12), 34f, Beast < 0 ? 2200f : 5000f);
        }
        int at = Pounding;
        if (at >= 0)
        {
            _pound -= dt;
            if (_pound <= 0)
            {
                _pound = (float)GD.RandRange(0.7, 1.5);
                Sfx.At(Last.DoorAt(at) + Vector3.Up * 1.2f, Sfx.Pick("thud", 2), 8f, (float)GD.RandRange(0.6, 0.8), 22f, 6000f);
            }
        }
        // and when it is on the same side of the same door as you, that is all
        if (Beast >= 0 && Beast >= Last.Segment(player.GlobalPosition)) Game.Main.LastCatch();
    }

    /// <summary>A place on a wall of the cell being built: the floor at the wall face, +Z out into the room.</summary>
    static Transform3D OnWall(int d, float along = 0)
    {
        var n = new Vector3(-Map.Dirs[d].X, 0, -Map.Dirs[d].Y);
        var basis = new Basis(Vector3.Up, Mathf.Atan2(n.X, n.Z));
        return new Transform3D(basis, -n * (Half - 0.12f) + basis.X * along);
    }

    /// <summary>Everything on -25 that is not a wall.</summary>
    void FurnishLast(Node3D node, StaticBody3D body, Vector3I key, uint layer)
    {
        if (key.Z != Last.Level) return;
        var amber = new Color(0.66f, 0.56f, 0.16f);
        var chalk = new Color(0.78f, 0.76f, 0.70f);
        Label3D Paint(string text, int dir, float height, float pixel, Color colour, float along = 0)
        {
            var t = OnWall(dir, along);
            var label = new Label3D { Text = text, FontSize = 64, PixelSize = pixel, LineSpacing = -4, Modulate = colour, OutlineSize = 0, Layers = layer, Font = Hud.Serif, Transform = t.TranslatedLocal(new Vector3(0, height, 0.006f)) };
            node.AddChild(label);
            return label;
        }

        // ---- the hall: beside each door, what works it
        for (int i = 0; i < Last.Count; i++)
        {
            var d = Last.Doors[i];
            var way = i < 4 ? new Vector3I(0, 1, 0) : new Vector3I(-1, 0, 0);
            int wall = i < 4 ? 1 : 0, other = i < 4 ? 3 : 2;   // the walls the hall has there: east and west, or north and south
            float toDoor = i < 4 ? -0.55f : 0.55f;             // along the wall, toward the door
            if (Last.Coded(i))
            {
                if (key == d - way) node.AddChild(new DoorPad { Door = i, Layer = layer, Transform = OnWall(wall, toDoor) });
                if (key == d + way) node.AddChild(new DoorPad { Door = i, Layer = layer, Transform = OnWall(wall, -toDoor) });
            }
            else if (key == d - way)
            {
                node.AddChild(new FeedBox { Box = i / 2, Layer = layer, Transform = OnWall(wall, toDoor) });
                AddBox(body, new Vector3(0.80f, 1.25f, 0.26f), OnWall(wall, toDoor) * new Vector3(0, 1.40f, 0.13f), wall % 2 == 0 ? 0 : Mathf.Pi / 2);
                Paint(Last.Writing, other, 1.55f, 0.0021f, chalk).Font = Terminal.Mono;
            }
        }

        if (key == Last.ScreenCell) node.AddChild(new Briefing { Layer = layer, Position = new Vector3(0, 0, -0.35f), Rotation = new Vector3(0, Mathf.Pi, 0) });
        if (key == Last.RoomDoor + new Vector3I(0, 1, 0)) Paint("EIGHT  DOORS\n\u2193", 3, 1.8f, 0.0018f, amber);
        if (key == Last.Doors[7] + new Vector3I(-1, 0, 0)) Paint("\u2190  ELEVATOR", 0, 1.9f, 0.0018f, amber);

        // ---- the computer room
        char c = Map.At(key.X, key.Y, key.Z);
        if (c == 'p')
        {
            foreach (var (x, z, yaw) in Desks)
            {
                if (Mathf.FloorToInt(x / Map.Cell + 0.5f) != key.X || Mathf.FloorToInt(z / Map.Cell + 0.5f) != key.Y) continue;
                var local = new Vector3(x - key.X * Map.Cell, 0, z - key.Y * Map.Cell);
                int n = Array.IndexOf(Desks, (x, z, yaw));
                node.AddChild(new OfficeDesk { Number = n, Layer = layer, Position = local, Rotation = new Vector3(0, yaw, 0) });
                var basis = new Basis(Vector3.Up, yaw);
                AddBox(body, new Vector3(1.6f, 0.76f, 0.75f), local + basis * new Vector3(0, 0.38f, 0.375f), yaw);
            }
        }

        // ---- the room at the far end
        if (key == Last.LiftDeskCell)
        {
            node.AddChild(new LiftDesk { Layer = layer, Transform = OnWall(0, 0.2f) });
            AddBox(body, new Vector3(1.6f, 0.76f, 0.75f), new Vector3(0.2f, 0.38f, -Half + 0.12f + 0.375f));
            Paint("POWER", 0, 1.95f, 0.0016f, amber, 0.2f);
        }
        if (key == Last.CageCell) node.AddChild(new Cage { Layer = layer, Rotation = new Vector3(0, Mathf.Pi / 2, 0) });
        if (key == Last.CageDoorway + new Vector3I(1, 0, 0)) Paint("ELEVATOR\nTO  THE  SURFACE", 3, 2.35f, 0.0016f, amber);
    }

    /// <summary>The seventeen desks: where the middle of the back edge of each is, and which way it faces. The last is Ramesh's.</summary>
    public static readonly (float x, float z, float yaw)[] Desks =
    {
        (73.2f, -1.38f, 0), (75.9f, -1.38f, 0), (78.6f, -1.38f, 0), (81.3f, -1.38f, 0), (84.0f, -1.38f, 0), (86.7f, -1.38f, 0),
        (73.2f, 4.3f, 0), (75.9f, 4.3f, 0), (78.6f, 4.3f, 0), (81.3f, 4.3f, 0), (84.0f, 4.3f, 0), (86.7f, 4.3f, 0),
        (72.6f, 13.38f, Mathf.Pi), (75.2f, 13.38f, Mathf.Pi), (77.8f, 13.38f, Mathf.Pi), (86.8f, 13.38f, Mathf.Pi), (84.2f, 13.38f, Mathf.Pi),
    };
}

/// <summary>One of the eight. Nobody opens it by pushing: it opens when it is working and something is near, and stays as it was left when it is not.</summary>
public partial class LastDoor : Node3D, IInteractable
{
    public int Index;
    public uint Layer = 524288;
    Node3D _pivot;
    float _angle, _shake;
    bool _wasOpen, _wasBroken;
    int _shown = -1;
    readonly List<(MeshInstance3D lamp, OmniLight3D light)> _lamps = new();
    StandardMaterial3D _red, _green, _dark;

    static World W => World.I;
    bool Open => W.LastOpen(Index);
    bool Works => W.LastWorks(Index);
    bool Dead => !Last.Coded(Index) && !Works;

    public string Prompt => W == null || (W.Broken & (1 << Index)) != 0 ? "" : Dead && Open ? "Push the door shut" : !Works ? "Try the door" : "";

    public override void _Ready()
    {
        _pivot = new Node3D { Position = new Vector3(-0.5f, 0, 0) };
        AddChild(_pivot);
        var leaf = Kit.Make("door");
        leaf.Layers = Layer;
        _pivot.AddChild(leaf);
        _red = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.03f, 0.02f), EmissionEnabled = true, Emission = new Color(1, 0.08f, 0.04f), EmissionEnergyMultiplier = 3f };
        _green = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.4f, 0.1f), EmissionEnabled = true, Emission = new Color(0.2f, 1f, 0.35f), EmissionEnergyMultiplier = 3f };
        _dark = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.04f, 0.04f), Roughness = 0.3f };
        var steel = new StandardMaterial3D { AlbedoColor = new Color(0.07f, 0.07f, 0.075f), Metallic = 0.8f, Roughness = 0.4f };
        foreach (float side in new[] { -1f, 1f })
        {
            _pivot.AddChild(new Label3D
            {
                Text = (Index + 1).ToString(), FontSize = 160, PixelSize = 0.0026f, Modulate = new Color(0.80f, 0.76f, 0.60f), OutlineSize = 0, Layers = Layer, Font = Hud.Serif,
                Position = new Vector3(0.5f, 1.62f, side * 0.046f), Rotation = new Vector3(0, side > 0 ? 0 : Mathf.Pi, 0),
            });
            _pivot.AddChild(new Label3D
            {
                Text = Last.Coded(Index) ? "AUTOMATIC\nASKS  ITS  FILE" : "AUTOMATIC\nWORKED  BY  CURRENT", FontSize = 48, PixelSize = 0.0013f, LineSpacing = -4, Modulate = new Color(0.66f, 0.56f, 0.16f), OutlineSize = 0,
                Layers = Layer, Font = Hud.Serif, Position = new Vector3(0.5f, 1.22f, side * 0.046f), Rotation = new Vector3(0, side > 0 ? 0 : Mathf.Pi, 0),
            });
            _pivot.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.14f, 0.22f, 0.05f), Material = steel }, Layers = Layer, Position = new Vector3(0.90f, 1.08f, side * 0.06f) });
            var lamp = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.016f, Height = 0.032f, RadialSegments = 10, Rings = 5 }, Layers = Layer, Position = new Vector3(0.90f, 1.15f, side * 0.088f) };
            _pivot.AddChild(lamp);
            var light = new OmniLight3D { Position = new Vector3(0.90f, 1.15f, side * 0.16f), LightEnergy = 0.12f, OmniRange = 1.4f, LightCullMask = Layer | World.HandLayer };
            _pivot.AddChild(light);
            _lamps.Add((lamp, light));
        }
        var body = new InteractBody { Target = this, CollisionLayer = 3 };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.0f, 2.1f, 0.09f) }, Position = new Vector3(0.5f, 1.05f, 0) });
        _pivot.AddChild(body);
        _wasOpen = Open;
        _wasBroken = (W.Broken & (1 << Index)) != 0;
        _angle = _wasOpen ? 1.7f : 0;
        Place();
    }

    void Place()
    {
        bool broken = (W.Broken & (1 << Index)) != 0;
        _pivot.Rotation = new Vector3(broken ? 0.16f : 0, _angle + _shake, broken ? -0.10f : 0);
    }

    public override void _Process(double delta)
    {
        if (W == null) return;
        float dt = (float)delta;
        int state = Works ? 1 : Dead ? 2 : 0;
        if (state != _shown)
        {
            _shown = state;
            foreach (var (lamp, light) in _lamps)
            {
                lamp.MaterialOverride = state == 1 ? _green : state == 0 ? _red : _dark;
                light.Visible = state != 2;
                light.LightColor = state == 1 ? new Color(0.2f, 1f, 0.35f) : new Color(1, 0.10f, 0.05f);
            }
        }
        bool open = Open, broken = (W.Broken & (1 << Index)) != 0;
        if (open != _wasOpen)
        {
            _wasOpen = open;
            if (!broken) Sfx.At(GlobalPosition + Vector3.Up * 1.2f, open ? "key_open" : "latch", open ? 0f : 2f, open ? 1.1f : 0.8f, 10f);
        }
        if (broken && !_wasBroken)
        {
            _wasBroken = true;
            _angle = 1.2f;
        }
        // something on the far side of it wants to be on this side
        bool pounded = W.Pounding == Index;
        _shake = pounded ? 0.035f * Mathf.Sin((float)Time.GetTicksMsec() * 0.045f) * Mathf.Max(0, Mathf.Sin((float)Time.GetTicksMsec() * 0.006f)) : 0;
        float to = broken ? 2.05f : open ? 1.7f : 0;
        if (_angle == to && !pounded && _shake == 0 && _pivot.Rotation.Y == _angle) return;
        bool was = _angle != to;
        _angle = Mathf.MoveToward(_angle, to, dt * (broken ? 9f : open ? 2.6f : 3.2f));
        Place();
        if (was && _angle == 0) Sfx.At(GlobalPosition + Vector3.Up * 1.2f, Sfx.Pick("slam_near", 3), -2f, 1.1f, 10f, 9000f);
    }

    public void Interact(Player player)
    {
        if ((W.Broken & (1 << Index)) != 0) return;
        if (Dead && Open)
        {
            Game.Main.PushLast(Index);
            return;
        }
        if (Works) return;
        Sfx.At(GlobalPosition + Vector3.Up * 1.1f, "latch", -6f, 0.8f);
        Game.Hud.Flash(Last.Coded(Index) ? "It does not move. It has asked its file, and the file has said no." : "It does not move. There is no current in it at all.");
    }
}

/// <summary>The little machine on a shelf beside each of the doors that ask a file: one on each side of the door.</summary>
public partial class DoorPad : Node3D, IInteractable
{
    public int Door;
    public uint Layer = 524288;

    public string Prompt => "Use the computer";

    public override void _Ready()
    {
        var steel = new StandardMaterial3D { AlbedoColor = new Color(0.10f, 0.10f, 0.105f), Metallic = 0.7f, Roughness = 0.5f };
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.62f, 0.035f, 0.40f), Material = steel }, Layers = Layer, Position = new Vector3(0, 1.02f, 0.20f) });
        foreach (float side in new[] { -1f, 1f })
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.03f, 0.26f, 0.03f), Material = steel }, Layers = Layer, Position = new Vector3(side * 0.26f, 0.90f, 0.12f), Rotation = new Vector3(-0.75f, 0, 0) });
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.09f, 0.09f, 0.03f), Material = steel }, Layers = Layer, Position = new Vector3(0.20f, 1.14f, 0.015f) });
        var laptop = Kit.Make("laptop");
        laptop.Layers = Layer;
        laptop.Position = new Vector3(0, 1.038f, 0.20f);
        AddChild(laptop);
        AddChild(new Label3D
        {
            Text = $"DOOR  {Door + 1}", FontSize = 52, PixelSize = 0.0015f, Modulate = new Color(0.72f, 0.60f, 0.14f), OutlineSize = 0, Layers = Layer, Font = Hud.Serif,
            Position = new Vector3(0, 1.62f, 0.006f),
        });
        AddChild(new OmniLight3D { Position = new Vector3(0, 1.25f, 0.42f), LightColor = new Color(0.55f, 0.75f, 1f), LightEnergy = 0.35f, OmniRange = 2.6f, OmniAttenuation = 1.4f, LightCullMask = Layer | World.HandLayer });
        var body = new InteractBody { CollisionLayer = 2, CollisionMask = 0, Target = this };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.66f, 0.40f, 0.44f) }, Position = new Vector3(0, 1.16f, 0.22f) });
        AddChild(body);
    }

    public void Interact(Player player) => Game.Main.OpenLast(Door);
}

/// <summary>The box beside each of the doors that current works: four wires, four places to land them, and nothing to stop a bullet.</summary>
public partial class FeedBox : Node3D, IInteractable, IShootable
{
    public int Box;
    public uint Layer = 524288;
    Node3D _wires;
    MeshInstance3D _pilot;
    OmniLight3D _glow;
    int _seen = -1;
    static readonly float[] TerminalX = { -0.21f, -0.07f, 0.07f, 0.21f };
    static readonly StandardMaterial3D[] Mats = new StandardMaterial3D[Last.Wires];
    static CylinderMesh _wire;

    static World W => World.I;
    bool Ruined => (W.FeedShot & (1 << Box)) != 0;

    public string Prompt => Ruined ? "Look at what is left of the box" : "Open the box";

    public override void _Ready()
    {
        var box = Kit.Make("lift_box");
        box.Layers = Layer;
        AddChild(box);
        _wires = new Node3D();
        AddChild(_wires);
        _pilot = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.016f, Height = 0.032f, RadialSegments = 10, Rings = 6 }, Layers = Layer, Position = new Vector3(0.27f, 1.985f, 0.20f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_pilot);
        _glow = new OmniLight3D { Position = new Vector3(0.27f, 1.95f, 0.45f), LightEnergy = 0.3f, OmniRange = 2.6f, LightCullMask = Layer | World.HandLayer };
        AddChild(_glow);
        AddChild(new Label3D
        {
            Text = $"DOOR  {Box * 2 + 2}\nSUPPLY", FontSize = 40, PixelSize = 0.0011f, LineSpacing = -4, Modulate = new Color(0.66f, 0.56f, 0.16f), OutlineSize = 0, Layers = Layer, Font = Hud.Serif,
            Position = new Vector3(-0.12f, 2.12f, 0.006f),
        });
        var body = new InteractBody { CollisionLayer = 3, CollisionMask = 0, Target = this };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.82f, 1.12f, 0.26f) }, Position = new Vector3(0, 1.40f, 0.13f) });
        AddChild(body);
    }

    public void Interact(Player player)
    {
        if (Ruined) Game.Hud.Flash("There is a hole in it, and nothing behind the hole that still joins anything to anything.");
        else Game.Main.OpenFeed(Box);
    }

    public void Shot() => Game.Main.ShootFeed(Box, GlobalTransform * new Vector3(0, 1.4f, 0.28f));

    void Segment(int colour, Vector3 a, Vector3 b)
    {
        _wire ??= new CylinderMesh { TopRadius = 1, BottomRadius = 1, Height = 1, RadialSegments = 6, Rings = 1 };
        Mats[colour] ??= new StandardMaterial3D { AlbedoColor = Last.WireColours[colour] * 0.8f, Roughness = 0.5f };
        var d = b - a;
        float len = d.Length();
        if (len < 0.0005f) return;
        var y = d / len;
        var x = y.Cross(Mathf.Abs(y.Y) < 0.99f ? Vector3.Up : Vector3.Right).Normalized();
        _wires.AddChild(new MeshInstance3D
        {
            Mesh = _wire, MaterialOverride = Mats[colour], Layers = Layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Transform = new Transform3D(new Basis(x * 0.0075f, y * len, x.Cross(y) * 0.0075f), (a + b) / 2),
        });
    }

    public override void _Process(double delta)
    {
        if (W == null) return;
        int now = (W.FeedShot >> Box & 1) << 20;
        for (int w = 0; w < Last.Wires; w++) now = now * 6 + W.Feed[Box * 4 + w] + 1;
        if (now == _seen) return;
        bool first = _seen < 0;
        _seen = now;
        foreach (var c in _wires.GetChildren()) c.QueueFree();
        for (int w = 0; w < Last.Wires; w++)
        {
            var from = new Vector3(-0.10f + (w - 1.5f) * 0.016f, 1.90f, 0.07f);
            int t = W.Feed[Box * 4 + w];
            Vector3[] pts = t == Last.Loose || Ruined
                ? new[] { from, new Vector3(-0.22f + w * 0.11f, 1.66f, 0.15f), new Vector3(-0.27f + w * 0.14f, 1.30f, 0.30f), new Vector3(-0.24f + w * 0.13f, 1.00f + 0.05f * w, 0.35f) }
                : new[] { from, new Vector3(from.X + (TerminalX[t] - from.X) * 0.4f, 1.70f, 0.10f + 0.006f * w), new Vector3(TerminalX[t], 1.40f, 0.11f + 0.006f * w), new Vector3(TerminalX[t], 1.22f, 0.10f) };
            for (int i = 0; i < pts.Length - 1; i++) Segment(w, pts[i], pts[i + 1]);
        }
        bool live = W.FeedLive(Box);
        _pilot.MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = live ? new Color(0.05f, 0.4f, 0.1f) : new Color(0.25f, 0.03f, 0.02f), EmissionEnabled = !Ruined,
            Emission = live ? new Color(0.2f, 1f, 0.35f) : new Color(1, 0.1f, 0.05f), EmissionEnergyMultiplier = 3.5f,
        };
        _glow.Visible = !Ruined;
        _glow.LightColor = live ? new Color(0.2f, 1f, 0.35f) : new Color(1f, 0.12f, 0.06f);
        if (Ruined)
        {
            // a hole, and the black round it
            AddChild(new Decal
            {
                Size = new Vector3(0.7f, 0.4f, 0.7f), TextureAlbedo = GD.Load<Texture2D>("res://assets/ui/burn.png"), CullMask = Layer, NormalFade = 0.2f,
                Transform = new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), new Vector3(0.02f, 1.42f, 0.24f)),
            });
            if (!first) Burst();
        }
    }

    void Burst()
    {
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(2.2f, 1.8f, 0.9f, 1));
        ramp.SetColor(1, new Color(1.5f, 0.4f, 0.05f, 0));
        var sparks = new CpuParticles3D
        {
            Mesh = new QuadMesh { Size = new Vector2(0.02f, 0.02f), Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, DisableFog = true } },
            Amount = 70, Lifetime = 0.8f, OneShot = true, Explosiveness = 0.9f, Direction = Vector3.Back, Spread = 60f, InitialVelocityMin = 1.5f, InitialVelocityMax = 5f,
            Gravity = new Vector3(0, -7f, 0), ColorRamp = ramp, Position = new Vector3(0, 1.42f, 0.27f), Layers = Layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Emitting = true,
        };
        AddChild(sparks);
        var flash = new OmniLight3D { Position = new Vector3(0, 1.42f, 0.5f), LightColor = new Color(0.7f, 0.85f, 1f), LightEnergy = 8f, OmniRange = 7f, LightCullMask = Layer | World.HandLayer };
        AddChild(flash);
        GetTree().CreateTimer(0.12).Timeout += () => { if (IsInstanceValid(flash)) flash.QueueFree(); };
    }
}

/// <summary>The inside of one of those boxes, close to.</summary>
public partial class FeedView : Control
{
    public int Box, Held = -1;
    public string Said = "";
    readonly Font _font = Hud.Serif;
    readonly Vector2[] _ends = new Vector2[Last.Wires];
    readonly Rect2[] _terms = new Rect2[Last.Wires];
    float _grab = 30;

    static World W => World.I;

    public void Open(int box)
    {
        Box = box;
        Held = -1;
        Said = "";
        Visible = true;
    }

    public override void _Process(double delta)
    {
        if (Visible) QueueRedraw();
    }

    /// <summary>1-4 take hold of a wire; 5-8 land it; X lets it hang.</summary>
    public bool Key(Key key)
    {
        if (key >= Godot.Key.Key1 && key <= Godot.Key.Key4) Held = Held == key - Godot.Key.Key1 ? -1 : (int)(key - Godot.Key.Key1);
        else if (key >= Godot.Key.Key5 && key <= Godot.Key.Key8) LandOn((int)(key - Godot.Key.Key5));
        else if (key == Godot.Key.X || key == Godot.Key.Backspace) { if (Held >= 0) Game.Main.LandFeed(Box, Held, Last.Loose); Held = -1; }
        else return false;
        return true;
    }

    void LandOn(int terminal)
    {
        if (Held < 0)
        {
            Said = "You are not holding a wire.";
            return;
        }
        Game.Main.LandFeed(Box, Held, terminal);
        Held = -1;
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb) return;
        AcceptEvent();
        int near = -1;
        for (int i = 0; i < Last.Wires; i++)
            if (_ends[i].DistanceTo(mb.Position) < _grab && (near < 0 || _ends[i].DistanceTo(mb.Position) < _ends[near].DistanceTo(mb.Position))) near = i;
        if (Held < 0)
        {
            Held = near;
            return;
        }
        for (int t = 0; t < Last.Wires; t++)
            if (_terms[t].HasPoint(mb.Position))
            {
                LandOn(t);
                return;
            }
        if (near == Held) { Game.Main.LandFeed(Box, Held, Last.Loose); Held = -1; }
        else Held = near;
    }

    public override void _Draw()
    {
        if (W == null) return;
        var size = Size;
        DrawRect(new Rect2(Vector2.Zero, size), new Color(0, 0, 0, 0.84f));
        float h = size.Y * 0.70f, w = h * 0.95f;
        var box = new Rect2((size.X - w) / 2, (size.Y - h) / 2 - size.Y * 0.05f, w, h);
        _grab = w * 0.05f;
        DrawRect(box, new Color(0.14f, 0.155f, 0.15f));
        DrawRect(box.Grow(-w * 0.025f), new Color(0.085f, 0.09f, 0.088f));
        DrawRect(box, new Color(0.02f, 0.02f, 0.02f), false, 4f);
        float top = box.Position.Y + h * 0.085f, rail = box.Position.Y + h * 0.70f;
        float Gland(int i) => box.Position.X + w * (0.38f + 0.08f * i);
        float Slot(int t) => box.Position.X + w * (0.20f + 0.20f * t);
        int px = (int)(h * 0.042f), small = (int)(h * 0.028f);
        var pale = new Color(0.80f, 0.82f, 0.76f);
        var dim = new Color(0.55f, 0.57f, 0.52f);
        DrawRect(new Rect2(Gland(0) - w * 0.05f, box.Position.Y + h * 0.03f, Gland(3) - Gland(0) + w * 0.10f, h * 0.055f), new Color(0.03f, 0.03f, 0.035f));
        DrawRect(new Rect2(Slot(0) - w * 0.09f, rail + h * 0.035f, Slot(3) - Slot(0) + w * 0.18f, h * 0.02f), new Color(0.35f, 0.36f, 0.35f));
        for (int t = 0; t < Last.Wires; t++)
        {
            float x = Slot(t), bw = w * 0.11f, bh = h * 0.09f;
            var r = new Rect2(x - bw / 2, rail, bw, bh);
            _terms[t] = r.Grow(w * 0.02f);
            DrawRect(r, new Color(0.46f, 0.47f, 0.45f));
            DrawRect(r, new Color(0.1f, 0.1f, 0.1f), false, 2f);
            DrawCircle(new Vector2(x, rail + bh * 0.5f), bw * 0.18f, new Color(0.70f, 0.56f, 0.24f));
            DrawString(_font, new Vector2(x - bw, rail + bh + px * 1.25f), Last.Terminals[t], HorizontalAlignment.Center, bw * 2, px, pale);
            DrawString(_font, new Vector2(x - bw, rail + bh + px * 2.2f), (t + 5).ToString(), HorizontalAlignment.Center, bw * 2, small, dim);
        }
        for (int pass = 0; pass < Last.Wires; pass++)
        {
            int i = (pass * 3 + 1) % Last.Wires;
            int t = W.Feed[Box * 4 + i];
            var p0 = new Vector2(Gland(i), top);
            Vector2 p3 = t == Last.Loose ? new Vector2(box.Position.X + w * (0.14f + 0.10f * i), box.Position.Y + h * (0.46f + 0.03f * ((i * 3) % 4))) : new Vector2(Slot(t), rail + h * 0.012f);
            var p1 = new Vector2(p0.X, top + (p3.Y - top) * 0.45f);
            var p2 = t == Last.Loose ? new Vector2(p3.X + w * 0.05f, p3.Y - h * 0.16f) : new Vector2(p3.X, p3.Y - (p3.Y - top) * 0.45f);
            var pts = new Vector2[33];
            for (int k = 0; k <= 32; k++)
            {
                float u = k / 32f, v = 1 - u;
                pts[k] = v * v * v * p0 + 3 * v * v * u * p1 + 3 * v * u * u * p2 + u * u * u * p3;
            }
            _ends[i] = p3;
            bool held = Held == i;
            DrawPolyline(pts, held ? new Color(1, 1, 1, 0.9f) : new Color(0, 0, 0, 0.9f), w * (held ? 0.040f : 0.034f), true);
            DrawPolyline(pts, Last.WireColours[i], w * 0.023f, true);
            var dir = (pts[32] - pts[30]).Normalized();
            DrawLine(p3, p3 + dir * w * 0.022f, new Color(0.80f, 0.45f, 0.20f), w * 0.009f);
            DrawString(_font, new Vector2(Gland(i) - w * 0.05f, box.Position.Y + h * 0.025f), (i + 1).ToString(), HorizontalAlignment.Center, w * 0.10f, small, pale);
        }
        bool live = W.FeedLive(Box);
        DrawCircle(box.Position + new Vector2(w * 0.90f, h * 0.10f), w * 0.016f, live ? new Color(0.2f, 1f, 0.35f) : new Color(1f, 0.15f, 0.08f));
        string holding = Held >= 0 ? $"In your hand: the {Last.WireNames[Held]} wire." : live ? "The lamp is green. The door has its current." : "";
        DrawString(_font, new Vector2(box.Position.X, box.End.Y - small * 1.0f), holding, HorizontalAlignment.Center, w, small, pale);
        DrawMultilineString(_font, new Vector2(size.X * 0.16f, box.End.Y + size.Y * 0.05f), Said, HorizontalAlignment.Center, size.X * 0.68f, 19, 3, pale);
        DrawString(_font, new Vector2(0, size.Y - 22), "click, or:   1 \u2013 4  take hold of a wire     \u00b7     5 6 7 8  land it     \u00b7     X  let it hang     \u00b7     E  close the box", HorizontalAlignment.Center, size.X, 15, dim);
    }
}

/// <summary>One of the seventeen desks. The last of them has a picture on it, and an envelope.</summary>
public partial class OfficeDesk : Node3D
{
    public int Number;
    public uint Layer = 524288;
    public const int Ramesh = 16;
    static readonly string[] Idle =
    {
        "> ledger 25\n> 17 open\n> 0 closed\n> _", "> payroll\n> 17 names\n> 0 paid\n> _", "> no carrier\n> no carrier\n> no carrier\n> _", "> roll call\n> 0 of 17\n> retry? _",
        "> stores\n> see -12\n> _", "> shift ends\n> 0600\n> (it is not\n>  0600) _",
    };

    public override void _Ready()
    {
        var desk = Kit.Make("pc_desk");
        desk.Layers = Layer;
        AddChild(desk);
        bool on = Number % 3 != 1;
        if (on)
            foreach (float side in new[] { -1f, 1f })
                AddChild(new Label3D
                {
                    Text = side < 0 ? "C R U C\n\nlevel \u221225\ndesk " + (Number + 1) : Idle[Number % Idle.Length], Font = Terminal.Mono, FontSize = 40, PixelSize = 0.00075f, OutlineSize = 0, Shaded = false,
                    Modulate = new Color(0.45f, 0.95f, 0.60f), Layers = Layer, HorizontalAlignment = HorizontalAlignment.Left,
                    Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(-12 * side)), new Vector3(0.31f * side, 1.085f, 0.26f)).TranslatedLocal(new Vector3(0, 0, 0.017f)),
                });
        if (on && Number % 2 == 0)
            AddChild(new OmniLight3D { Position = new Vector3(0, 1.25f, 0.8f), LightColor = new Color(0.45f, 0.95f, 0.6f), LightEnergy = 0.4f, OmniRange = 3.2f, OmniAttenuation = 1.4f, LightCullMask = Layer | World.HandLayer });
        if (Number % 5 != 3)
        {
            var chair = Kit.Make("office_chair");
            chair.Layers = Layer;
            chair.Position = new Vector3(((Number * 37) % 9 - 4) * 0.06f, 0, 1.2f + ((Number * 13) % 5) * 0.06f);
            chair.Rotation = new Vector3(0, Mathf.Pi + ((Number * 29) % 11 - 5) * 0.22f, 0);
            AddChild(chair);
        }
        if (Number != Ramesh) return;

        // the picture, in a small frame, standing at the end of the desk; and the envelope lying in front of it
        var frame = Kit.Make("photo_frame");
        frame.Layers = Layer;
        frame.Position = new Vector3(-0.62f, 0.762f, 0.24f);
        frame.Rotation = new Vector3(0, 0.38f, 0);
        AddChild(frame);
        var envelope = Kit.Make("envelope");
        envelope.Layers = Layer;
        envelope.Position = new Vector3(-0.50f, 0.763f, 0.56f);
        envelope.Rotation = new Vector3(0, 0.22f, 0);
        AddChild(envelope);
        envelope.AddChild(new Label3D
        {
            Text = "Ramesh.", FontSize = 64, PixelSize = 0.00052f, Modulate = new Color(0.07f, 0.07f, 0.13f), OutlineSize = 0, Layers = Layer,
            Font = new SystemFont { FontNames = new[] { "Segoe Script", "Lucida Handwriting", "Georgia", "serif" }, FontItalic = true },
            Position = new Vector3(0.012f, 0.0052f, 0.006f), Rotation = new Vector3(-Mathf.Pi / 2, 0, 0),
        });
        AddChild(new OmniLight3D { Position = new Vector3(-0.45f, 1.25f, 0.75f), LightColor = new Color(1.0f, 0.86f, 0.62f), LightEnergy = 0.5f, OmniRange = 2.2f, OmniAttenuation = 1.3f, LightCullMask = Layer | World.HandLayer });
        Note(new Vector3(-0.62f, 0.86f, 0.24f), new Vector3(0.20f, 0.24f, 0.12f), "Look at the picture",
            "Somebody in a helmet, goggles and a mask, under a grey sky. You cannot see one inch of their face. There is nothing written on the back.");
        Note(new Vector3(-0.50f, 0.78f, 0.56f), new Vector3(0.26f, 0.05f, 0.16f), "Look at the envelope",
            "It is addressed to \u201cRamesh.\u201d and to nowhere. It has been opened, carefully, and there is nothing in it.");
    }

    void Note(Vector3 at, Vector3 size, string prompt, string says)
    {
        var body = new InteractBody { CollisionLayer = 2, CollisionMask = 0, Target = new Remark { Prompt = prompt, Says = says }, Position = at };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        AddChild(body);
    }
}

/// <summary>Something that can be looked at, and that is all.</summary>
public class Remark : IInteractable
{
    public string Prompt { get; set; }
    public string Says;
    public void Interact(Player player) => Game.Hud.Say(Says);
}

/// <summary>
/// The screen on a stand in front of the door out of the computer room. When somebody comes near it for the first
/// time it plays what it was left to play: assets/video/briefing.ogv, if there is one.
/// </summary>
public partial class Briefing : Node3D
{
    public uint Layer = 524288;
    public const string File = "res://assets/video/briefing.ogv";
    /// <summary>It has been played in this game already (it plays once; using it plays it again).</summary>
    public static bool Played;
    SubViewport _view;
    VideoStreamPlayer _video;
    Label _card;
    OmniLight3D _glow;
    float _age;

    public bool Playing => _video != null && _video.IsPlaying();

    public override void _Ready()
    {
        var stand = Kit.Make("tv_stand");
        stand.Layers = Layer;
        AddChild(stand);
        var solid = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.9f, 1.9f, 0.5f) }, Position = new Vector3(0, 0.95f, 0) });
        AddChild(solid);

        _view = new SubViewport { Size = new Vector2I(960, 540), RenderTargetUpdateMode = SubViewport.UpdateMode.Always, TransparentBg = false, Disable3D = true };
        AddChild(_view);
        _view.AddChild(new ColorRect { Color = new Color(0.01f, 0.012f, 0.02f), AnchorRight = 1, AnchorBottom = 1 });
        _card = new Label
        {
            Text = "LEVEL  \u221225\n\nORIENTATION\n\nplease stand in front of the screen", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            AnchorRight = 1, AnchorBottom = 1,
        };
        _card.AddThemeFontOverride("font", Hud.Serif);
        _card.AddThemeFontSizeOverride("font_size", 44);
        _card.AddThemeColorOverride("font_color", new Color(0.75f, 0.80f, 0.9f));
        _view.AddChild(_card);
        if (ResourceLoader.Exists(File))
        {
            _video = new VideoStreamPlayer { Stream = GD.Load<VideoStream>(File), Expand = true, AnchorRight = 1, AnchorBottom = 1, Visible = false, VolumeDb = 0f };
            _video.Finished += () => { _video.Visible = false; _card.Text = "LEVEL  \u221225\n\nEND  OF  ORIENTATION"; };
            _view.AddChild(_video);
        }
        var mat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = _view.GetTexture(), DisableFog = true };
        AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1.06f, 0.596f), Material = mat }, Layers = Layer, Position = new Vector3(0, 1.50f, 0.047f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _glow = new OmniLight3D { Position = new Vector3(0, 1.5f, 0.7f), LightColor = new Color(0.6f, 0.7f, 1f), LightEnergy = 0.9f, OmniRange = 5f, OmniAttenuation = 1.3f, LightCullMask = Layer | World.HandLayer };
        AddChild(_glow);
        var use = new InteractBody { CollisionLayer = 2, CollisionMask = 0, Target = new Replay { Screen = this } };
        use.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.1f, 0.64f, 0.12f) }, Position = new Vector3(0, 1.50f, 0.03f) });
        AddChild(use);
    }

    public void Play()
    {
        Played = true;
        if (_video == null)
        {
            _card.Text = "LEVEL  \u221225\n\nORIENTATION\n\n(the tape is not in the machine yet)";
            return;
        }
        _video.Visible = true;
        _video.Stop();
        _video.Play();
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        _glow.LightEnergy = 0.9f + 0.12f * Mathf.Sin(_age * 31f) * Mathf.Sin(_age * 4.1f);
        if (_video != null) _video.Paused = Game.State == GameState.Paused && Game.Main.Net.PeerCount == 0;
        var p = Player.I;
        if (Played || p == null || Game.State != GameState.Playing) return;
        var local = ToLocal(p.GlobalPosition);
        if (local.Z > 0.2f && local.Z < 4.2f && Mathf.Abs(local.X) < 3f && Mathf.Abs(local.Y) < 1.5f) Play();
    }

    class Replay : IInteractable
    {
        public Briefing Screen;
        public string Prompt => "Play it again";
        public void Interact(Player player) => Screen.Play();
    }
}

/// <summary>The machine in the last room: lift.cs, and the box under it.</summary>
public partial class LiftDesk : Node3D, IInteractable
{
    public uint Layer = 524288;

    public string Prompt => "Use the computer";

    public override void _Ready()
    {
        var desk = Kit.Make("pc_desk");
        desk.Layers = Layer;
        AddChild(desk);
        var use = new InteractBody { CollisionLayer = 2, CollisionMask = 0, Target = this };
        use.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.25f, 0.44f, 0.14f) }, Position = new Vector3(0, 1.10f, 0.26f) });
        AddChild(use);
        foreach (float side in new[] { -1f, 1f })
            AddChild(new Label3D
            {
                Text = side < 0 ? "C R U C\n\nplant control\nlevel \u221225\nthe way up" : "> lift.cs\n> box closed\n> 80 A in\n> 80 A out\n> _", Font = Terminal.Mono, FontSize = 40, PixelSize = 0.00075f, OutlineSize = 0, Shaded = false,
                Modulate = new Color(0.45f, 0.95f, 0.60f), Layers = Layer, HorizontalAlignment = HorizontalAlignment.Left,
                Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(-12 * side)), new Vector3(0.31f * side, 1.085f, 0.26f)).TranslatedLocal(new Vector3(0, 0, 0.017f)),
            });
        AddChild(new OmniLight3D { Position = new Vector3(0, 1.25f, 0.8f), LightColor = new Color(0.45f, 0.95f, 0.6f), LightEnergy = 0.45f, OmniRange = 3.4f, OmniAttenuation = 1.4f, LightCullMask = Layer | World.HandLayer });
    }

    public void Interact(Player player) => Game.Main.OpenLift();
}

/// <summary>
/// The elevator on -25: an open cage. Origin: the middle of its floor; its gate is toward +Z. The same thing is
/// built again, far away, for the ride (see Ride): this one only has to be got into.
/// </summary>
public partial class Cage : Node3D
{
    public uint Layer = 524288;
    /// <summary>Built for the ride: it has no walls of a room round it, and its gate does what the ride says.</summary>
    public bool Riding;
    public float GateWant = -1;
    Node3D _gate;
    CollisionShape3D _shut;
    OmniLight3D _lamp;
    MeshInstance3D _button;
    StandardMaterial3D _lit, _dark;
    float _open;
    bool _was;

    public static bool Within(Transform3D frame, Vector3 pos)
    {
        var p = frame.AffineInverse() * pos;
        return Mathf.Abs(p.X) < 1.15f && Mathf.Abs(p.Z) < 1.15f && p.Y > -0.5f && p.Y < 2.6f;
    }

    public override void _Ready()
    {
        var car = Kit.Make("lift_cage");
        car.Layers = Layer;
        AddChild(car);
        _gate = new Node3D();
        AddChild(_gate);
        var gate = Kit.Make("lift_cage_gate");
        gate.Layers = Layer;
        _gate.AddChild(gate);

        var body = new StaticBody3D();
        AddChild(body);
        void Box(Vector3 size, Vector3 at) => body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = at });
        foreach (float sx in new[] { -1f, 1f }) Box(new Vector3(0.08f, 2.5f, 2.5f), new Vector3(sx * 1.24f, 1.25f, 0));
        Box(new Vector3(2.5f, 2.5f, 0.08f), new Vector3(0, 1.25f, -1.24f));
        Box(new Vector3(2.5f, 0.1f, 2.5f), new Vector3(0, 2.50f, 0));
        if (Riding) Box(new Vector3(2.5f, 0.2f, 2.5f), new Vector3(0, -0.10f, 0));
        foreach (float sx in new[] { -1f, 1f }) Box(new Vector3(0.62f, 2.5f, 0.08f), new Vector3(sx * 0.94f, 1.25f, 1.24f));
        var doors = new StaticBody3D();
        AddChild(doors);
        _shut = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.3f, 2.3f, 0.08f) }, Position = new Vector3(0, 1.15f, 1.24f) };
        doors.AddChild(_shut);

        _lit = new StandardMaterial3D { AlbedoColor = new Color(0.1f, 0.6f, 0.2f), EmissionEnabled = true, Emission = new Color(0.2f, 1f, 0.35f), EmissionEnergyMultiplier = 3.5f };
        _dark = new StandardMaterial3D { AlbedoColor = new Color(0.10f, 0.03f, 0.02f), Roughness = 0.4f };
        _button = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.035f, Height = 0.02f, RadialSegments = 16, Rings = 1 }, Layers = Layer, Position = new Vector3(-1.13f, 1.30f, 0.62f), Rotation = new Vector3(0, 0, Mathf.Pi / 2) };
        AddChild(_button);
        AddChild(new Label3D { Text = "UP", FontSize = 48, PixelSize = 0.0011f, Modulate = new Color(0.8f, 0.76f, 0.6f), OutlineSize = 0, Layers = Layer, Font = Hud.Serif, Position = new Vector3(-1.135f, 1.42f, 0.62f), Rotation = new Vector3(0, Mathf.Pi / 2, 0) });
        if (!Riding)
        {
            var use = new InteractBody { CollisionLayer = 2, CollisionMask = 0, Target = new Up(), Position = new Vector3(-1.10f, 1.30f, 0.62f) };
            use.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.12f, 0.2f, 0.2f) } });
            AddChild(use);
        }
        _lamp = new OmniLight3D { Position = new Vector3(0, 2.25f, 0), LightColor = new Color(1.0f, 0.86f, 0.62f), LightEnergy = 1.6f, OmniRange = 6f, OmniAttenuation = 1.1f, LightCullMask = Layer | World.HandLayer, ShadowEnabled = true };
        AddChild(_lamp);
        _open = Want;
        Place();
    }

    float Want => GateWant >= 0 ? GateWant : World.I != null && World.I.CarLive && !World.I.Gone ? 1 : 0;

    void Place()
    {
        float s = _open * _open * (3 - 2 * _open);
        _gate.Position = new Vector3(1.22f * s, 0, 0);
        _shut.SetDeferred(CollisionShape3D.PropertyName.Disabled, _open > 0.6f);
    }

    public override void _Process(double delta)
    {
        bool live = Riding || (World.I != null && World.I.CarLive);
        if (live != _was || _button.MaterialOverride == null)
        {
            _was = live;
            _button.MaterialOverride = live ? _lit : _dark;
            if (!Riding && _lamp.IsInsideTree()) Sfx.At(GlobalPosition + Vector3.Up, live ? "motor_up" : "powerdown", -4f, 1f, 9f);
        }
        _lamp.LightEnergy = live ? 1.6f + 0.1f * Mathf.Sin((float)Time.GetTicksMsec() * 0.02f) : 0.05f;
        float want = Want;
        if (Mathf.IsEqualApprox(_open, want)) return;
        if (_open == 0 || _open == 1) Sfx.At(GlobalTransform * new Vector3(0, 1.2f, 1.25f), "gate_rattle", -4f, 0.8f, 6f, 8000f);
        _open = Mathf.MoveToward(_open, want, (float)delta / 1.2f);
        Place();
    }

    class Up : IInteractable
    {
        public string Prompt => "Up";
        public void Interact(Player player) => Game.Main.PressUp();
    }
}

/// <summary>
/// What you see when it has caught up: the dark, two eyes, and more teeth than a mouth should have. It hangs on the
/// camera so that it is in front of you wherever you look, and when it has finished coming it tells Main.
/// </summary>
public partial class Maw : Node3D
{
    Node3D _upper, _lower, _head;
    Camera3D _cam;
    uint _mask;
    OmniLight3D _light;
    readonly MeshInstance3D[] _eyes = new MeshInstance3D[2];
    float _t;
    bool _done, _roared;
    const float Dark = 1.1f, Comes = 1.5f;
    const uint Own = 2;

    public override void _Ready()
    {
        // the lamps go: for as long as this lasts the eye sees nothing but what is on the layer this is drawn on
        _cam = GetParent<Camera3D>();
        _mask = _cam.CullMask;
        _cam.CullMask = Own;
        _head = new Node3D { Position = new Vector3(0, -0.05f, -5.2f) };
        AddChild(_head);
        _upper = new Node3D();
        _lower = new Node3D();
        _head.AddChild(_upper);
        _head.AddChild(_lower);
        foreach (var (pivot, piece) in new[] { (_upper, "maw_upper"), (_lower, "maw_lower") })
        {
            var m = Kit.Make(piece, false);
            m.Layers = Own;
            pivot.AddChild(m);
        }
        var red = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1f, 0.05f, 0.02f), EmissionEnabled = true, Emission = new Color(1f, 0.04f, 0.02f), EmissionEnergyMultiplier = 5f, DisableFog = true };
        for (int i = 0; i < 2; i++)
        {
            _eyes[i] = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.042f, Height = 0.06f, RadialSegments = 12, Rings = 6, Material = red }, Layers = Own, Position = new Vector3(i == 0 ? -0.29f : 0.29f, 0.72f, 0.0f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            _head.AddChild(_eyes[i]);
        }
        _light = new OmniLight3D { Position = new Vector3(0, 0.02f, 1.15f), LightColor = new Color(1f, 0.62f, 0.50f), LightEnergy = 0f, OmniRange = 3.2f, OmniAttenuation = 1.2f, LightCullMask = Own, Layers = Own };   // a lamp the eye cannot see is not lit
        _head.AddChild(_light);
        Sfx.Flat("powerdown", 0f, 0.8f);
    }

    public override void _ExitTree()
    {
        if (_cam != null && IsInstanceValid(_cam)) _cam.CullMask = _mask;
    }

    public override void _Process(double delta)
    {
        if (_done) return;
        _t += (float)delta;
        float k = Mathf.Clamp((_t - Dark) / Comes, 0, 1);
        float near = k * k * k;
        _head.Position = new Vector3(0.05f * Mathf.Sin(_t * 9f) * (1 - k), -0.05f, Mathf.Lerp(-5.2f, -0.55f, near));
        float gape = Mathf.Lerp(0.10f, 0.95f, Mathf.Clamp((k - 0.25f) / 0.75f, 0, 1));
        _upper.Rotation = new Vector3(-gape * 0.55f, 0, 0);
        _lower.Rotation = new Vector3(gape, 0, 0);
        _light.LightEnergy = Mathf.Lerp(0.15f, 3.0f, k);
        float blink = _t < Dark ? (_t > 0.35f && Mathf.PosMod(_t, 0.5f) > 0.08f ? 1 : 0) : 1;
        foreach (var e in _eyes) e.Visible = blink > 0;
        if (!_roared && _t > Dark)
        {
            _roared = true;
            Sfx.Flat(Sfx.Pick("howl", 2), 6f, 1.06f);      // the same howl as all the others, and this time it is here
        }
        if (_t < Dark + Comes) return;
        _done = true;
        Game.Main.LastDied();
    }
}
