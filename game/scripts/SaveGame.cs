using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Nothing;

/// <summary>Everything that has to survive between sessions: where you are, what you carry, what the building has lost.</summary>
public class SaveData
{
    public Vector3 Pos;
    public float Yaw, Pitch;
    public bool Torch, Drawn, HasPistol;
    public int Loaded, Reserve;
    public List<string> Order = new();
    public Dictionary<string, int> Counts = new();
    public List<int> Taken = new();
    public List<(Vector3I key, bool open, int sign)> Doors = new();
    public string When = "";
    /// <summary>What the player called this save.</summary>
    public string Name = "";
    public List<Spawn> Dropped = new();
    /// <summary>The map so far: for each level, a string of 0s and 1s, one per cell.</summary>
    public List<string> Seen = new();
    /// <summary>Turrets that have been damaged: number and what is left of them.</summary>
    public Dictionary<int, int> Turrets = new();
    public float Health = 100;
    /// <summary>The breaker box: one bit per circuit, set is on.</summary>
    public int Breakers = 63;
    /// <summary>The valve wall: which line is open (-1 none), and how full the cistern is.</summary>
    public int Valve = -1;
    public float Water = 1f;
    /// <summary>The door to -14 has been opened.</summary>
    public bool Code;
    /// <summary>The door to -15: whether the figure has shut it yet, and whether it has been opened since.</summary>
    public bool Sealed, Code2;
    /// <summary>-15: the DO NOT ENTER door has shut, has been opened, and the man behind it has been shot.</summary>
    public bool Punched, Code3, GuardDead;
    /// <summary>-15: the door to -16 has been talked round, and what its file says now (null: as it was found).</summary>
    public bool Code4;
    /// <summary>The door to the slide, and whether the shooting in the first hall of -16 has happened.</summary>
    public bool Code5, Crossfire;
    /// <summary>The elevator's supply box: where each wire is, the disconnect, and whether it runs (Wiring.Code).</summary>
    public int Lift = Wiring.Found;
    public string Script;
    /// <summary>The three lines in the plant room of -14, the fire in the hall, and the water in the room.</summary>
    public int Lines = Deep.StartMask;
    public float Fire = 1f, Pool = 1f;
    /// <summary>-19: the drain of its cistern and the water in it. -18 and -20: how far each travelling barrier has gone (below nought: home), the file they go by (null: as found), and which workstations are signed in.</summary>
    public bool Drain2;
    public float Water2 = 1f, Sweep0 = -1f, Sweep1 = -1f;
    public string LaserCode;
    public int Signed;
    /// <summary>-21: CRUC's file (null: as found). -22: which doors are not checking, each door's file, where the laptop is and which door it talks to, and how long until the twelve arrive (-1: they are not coming; 0: they are there).</summary>
    public string CrucCode;
    /// <summary>-24: the two files in the control room (null: as found), whether the grid has been sent down, and where it is.</summary>
    public string PowerCode, GridCode;
    public bool GridDown;
    public float GridH = Tall.Parked;
    public int Emp, Pushed, LaptopAt, Linked;
    /// <summary>The most players this game has had in it at once.</summary>
    public int Crowd = 1;
    public readonly string[] EmpCode = new string[Staff.Count];
    public float Wave = -1f;
    public bool HasRifle, RifleDrawn;
    public int RifleLoaded, RifleReserve;
}

/// <summary>Save slots, each a small JSON file in the user data folder, each with a name of the player's choosing.</summary>
public static class SaveGame
{
    public const int Slots = 60;
    public const int NameLength = 40;
    public static string Path(int slot) => $"user://save{slot}.json";
    public static bool Exists(int slot) => FileAccess.FileExists(Path(slot));

    public static bool Write(int slot, SaveData d)
    {
        var doors = new Godot.Collections.Array();
        foreach (var (key, open, sign) in d.Doors)
            doors.Add(new Godot.Collections.Array { key.X, key.Y, key.Z, open ? 1 : 0, sign });
        var counts = new Godot.Collections.Dictionary();
        foreach (var kv in d.Counts) counts[kv.Key] = kv.Value;
        var dropped = new Godot.Collections.Array();
        foreach (var s in d.Dropped)
            dropped.Add(new Godot.Collections.Array { s.Id, s.Item, s.Cell.X, s.Cell.Y, s.Cell.Z, s.Pos.X, s.Pos.Y, s.Pos.Z, s.Yaw, s.Charge });
        var root = new Godot.Collections.Dictionary
        {
            ["version"] = 1,
            ["when"] = d.When,
            ["name"] = d.Name,
            ["pos"] = new Godot.Collections.Array { d.Pos.X, d.Pos.Y, d.Pos.Z },
            ["yaw"] = d.Yaw, ["pitch"] = d.Pitch,
            ["torch"] = d.Torch, ["drawn"] = d.Drawn, ["pistol"] = d.HasPistol,
            ["loaded"] = d.Loaded, ["reserve"] = d.Reserve,
            ["order"] = new Godot.Collections.Array(d.Order.Select(s => (Variant)s)),
            ["counts"] = counts,
            ["taken"] = new Godot.Collections.Array(d.Taken.Select(i => (Variant)i)),
            ["doors"] = doors,
            ["dropped"] = dropped,
            ["turrets"] = new Godot.Collections.Array(d.Turrets.SelectMany(kv => new Variant[] { kv.Key, kv.Value })),
            ["health"] = d.Health,
            ["breakers"] = d.Breakers,
            ["valve"] = d.Valve, ["water"] = d.Water, ["code"] = d.Code,
            ["sealed"] = d.Sealed, ["code2"] = d.Code2, ["punched"] = d.Punched, ["code3"] = d.Code3, ["code4"] = d.Code4, ["code5"] = d.Code5, ["crossfire"] = d.Crossfire, ["lift"] = d.Lift, ["script"] = d.Script ?? "", ["guard"] = d.GuardDead, ["lines"] = d.Lines, ["fire"] = d.Fire, ["pool"] = d.Pool,
            ["drain2"] = d.Drain2, ["water2"] = d.Water2, ["sweep0"] = d.Sweep0, ["sweep1"] = d.Sweep1, ["lasers"] = d.LaserCode ?? "", ["signed"] = d.Signed,
            ["power24"] = d.PowerCode ?? "", ["grid24"] = d.GridCode ?? "", ["gridDown"] = d.GridDown, ["gridH"] = d.GridH,
            ["cruc"] = d.CrucCode ?? "", ["emp"] = d.Emp, ["pushed"] = d.Pushed, ["emp0"] = d.EmpCode[0] ?? "", ["emp1"] = d.EmpCode[1] ?? "", ["emp2"] = d.EmpCode[2] ?? "", ["emp3"] = d.EmpCode[3] ?? "", ["crowd"] = d.Crowd, ["laptop"] = d.LaptopAt, ["linked"] = d.Linked, ["wave"] = d.Wave,
            ["rifle"] = d.HasRifle, ["rifleDrawn"] = d.RifleDrawn, ["rifleLoaded"] = d.RifleLoaded, ["rifleReserve"] = d.RifleReserve,
            ["seen"] = new Godot.Collections.Array(d.Seen.Select(s => (Variant)s)),
        };
        using var f = FileAccess.Open(Path(slot), FileAccess.ModeFlags.Write);
        if (f == null) return false;
        f.StoreString(Json.Stringify(root, "  "));
        return true;
    }

    public static SaveData Read(int slot)
    {
        if (!Exists(slot)) return null;
        using var f = FileAccess.Open(Path(slot), FileAccess.ModeFlags.Read);
        if (f == null) return null;
        var parsed = Json.ParseString(f.GetAsText());
        if (parsed.VariantType != Variant.Type.Dictionary) return null;
        var r = parsed.AsGodotDictionary();
        try
        {
            var p = r["pos"].AsGodotArray();
            var d = new SaveData
            {
                When = r["when"].AsString(),
                Pos = new Vector3(p[0].AsSingle(), p[1].AsSingle(), p[2].AsSingle()),
                Yaw = r["yaw"].AsSingle(), Pitch = r["pitch"].AsSingle(),
                Torch = r["torch"].AsBool(), Drawn = r["drawn"].AsBool(), HasPistol = r["pistol"].AsBool(),
                Loaded = r["loaded"].AsInt32(), Reserve = r["reserve"].AsInt32(),
            };
            foreach (var id in r["order"].AsGodotArray())
                if (Items.All.ContainsKey(id.AsString())) d.Order.Add(id.AsString());
            foreach (var kv in r["counts"].AsGodotDictionary())
                if (Items.All.ContainsKey(kv.Key.AsString())) d.Counts[kv.Key.AsString()] = kv.Value.AsInt32();
            foreach (var id in r["taken"].AsGodotArray()) d.Taken.Add(id.AsInt32());
            foreach (var e in r["doors"].AsGodotArray())
            {
                var a = e.AsGodotArray();
                d.Doors.Add((new Vector3I(a[0].AsInt32(), a[1].AsInt32(), a[2].AsInt32()), a[3].AsInt32() != 0, a[4].AsInt32()));
            }
            // saves from before there was a map, or anything could be put down, have neither of these
            if (r.ContainsKey("name")) d.Name = r["name"].AsString();
            if (r.ContainsKey("dropped")) d.Dropped.AddRange(SpawnsFrom(r["dropped"].AsGodotArray()));
            if (r.ContainsKey("health")) d.Health = r["health"].AsSingle();
            if (r.ContainsKey("breakers")) d.Breakers = r["breakers"].AsInt32();
            if (r.ContainsKey("valve")) d.Valve = r["valve"].AsInt32();
            if (r.ContainsKey("water")) d.Water = r["water"].AsSingle();
            if (r.ContainsKey("code")) d.Code = r["code"].AsBool();
            if (r.ContainsKey("sealed")) d.Sealed = r["sealed"].AsBool();
            if (r.ContainsKey("code2")) d.Code2 = r["code2"].AsBool();
            if (r.ContainsKey("punched")) d.Punched = r["punched"].AsBool();
            if (r.ContainsKey("code3")) d.Code3 = r["code3"].AsBool();
            if (r.ContainsKey("code4")) d.Code4 = r["code4"].AsBool();
            if (r.ContainsKey("code5")) d.Code5 = r["code5"].AsBool();
            if (r.ContainsKey("crossfire")) d.Crossfire = r["crossfire"].AsBool();
            if (r.ContainsKey("lift")) d.Lift = r["lift"].AsInt32();
            if (r.ContainsKey("script") && r["script"].AsString().Length > 0) d.Script = r["script"].AsString();
            if (r.ContainsKey("guard")) d.GuardDead = r["guard"].AsBool();
            if (r.ContainsKey("lines")) d.Lines = r["lines"].AsInt32();
            if (r.ContainsKey("fire")) d.Fire = r["fire"].AsSingle();
            if (r.ContainsKey("pool")) d.Pool = r["pool"].AsSingle();
            if (r.ContainsKey("drain2")) d.Drain2 = r["drain2"].AsBool();
            if (r.ContainsKey("water2")) d.Water2 = r["water2"].AsSingle();
            if (r.ContainsKey("sweep0")) d.Sweep0 = r["sweep0"].AsSingle();
            if (r.ContainsKey("sweep1")) d.Sweep1 = r["sweep1"].AsSingle();
            if (r.ContainsKey("lasers") && r["lasers"].AsString().Length > 0) d.LaserCode = r["lasers"].AsString();
            if (r.ContainsKey("signed")) d.Signed = r["signed"].AsInt32();
            if (r.ContainsKey("cruc") && r["cruc"].AsString().Length > 0) d.CrucCode = r["cruc"].AsString();
            if (r.ContainsKey("power24") && r["power24"].AsString().Length > 0) d.PowerCode = r["power24"].AsString();
            if (r.ContainsKey("grid24") && r["grid24"].AsString().Length > 0) d.GridCode = r["grid24"].AsString();
            if (r.ContainsKey("gridDown")) d.GridDown = r["gridDown"].AsBool();
            if (r.ContainsKey("gridH")) d.GridH = r["gridH"].AsSingle();
            if (r.ContainsKey("emp")) d.Emp = r["emp"].AsInt32();
            if (r.ContainsKey("pushed")) d.Pushed = r["pushed"].AsInt32();
            if (r.ContainsKey("crowd")) d.Crowd = r["crowd"].AsInt32();
            for (int i = 0; i < Staff.Count; i++)
                if (r.ContainsKey($"emp{i}") && r[$"emp{i}"].AsString().Length > 0) d.EmpCode[i] = r[$"emp{i}"].AsString();
            if (r.ContainsKey("laptop")) d.LaptopAt = r["laptop"].AsInt32();
            if (r.ContainsKey("linked")) d.Linked = r["linked"].AsInt32();
            if (r.ContainsKey("wave")) d.Wave = r["wave"].AsSingle();
            if (r.ContainsKey("rifle")) d.HasRifle = r["rifle"].AsBool();
            if (r.ContainsKey("rifleDrawn")) d.RifleDrawn = r["rifleDrawn"].AsBool();
            if (r.ContainsKey("rifleLoaded")) d.RifleLoaded = r["rifleLoaded"].AsInt32();
            if (r.ContainsKey("rifleReserve")) d.RifleReserve = r["rifleReserve"].AsInt32();
            if (r.ContainsKey("turrets"))
            {
                var t = r["turrets"].AsGodotArray();
                for (int i = 0; i + 1 < t.Count; i += 2) d.Turrets[t[i].AsInt32()] = t[i + 1].AsInt32();
            }
            if (r.ContainsKey("seen"))
                foreach (var s in r["seen"].AsGodotArray()) d.Seen.Add(s.AsString());
            return d;
        }
        catch (System.Exception ex)
        {
            GD.PushWarning($"Save slot {slot} could not be read: {ex.Message}");
            return null;
        }
    }

    /// <summary>Dropped things as they are stored and sent: id, item, cell, place in the cell, turn, rounds.</summary>
    public static IEnumerable<Spawn> SpawnsFrom(Godot.Collections.Array list)
    {
        foreach (var e in list)
        {
            var a = e.AsGodotArray();
            if (a.Count < 10 || !Items.All.ContainsKey(a[1].AsString())) continue;
            yield return new Spawn
            {
                Id = a[0].AsInt32(), Item = a[1].AsString(), Cell = new Vector3I(a[2].AsInt32(), a[3].AsInt32(), a[4].AsInt32()),
                Pos = new Vector3(a[5].AsSingle(), a[6].AsSingle(), a[7].AsSingle()), Yaw = a[8].AsSingle(), Charge = a[9].AsInt32(),
            };
        }
    }

    public static Godot.Collections.Array SpawnsTo(IEnumerable<Spawn> spawns)
    {
        var list = new Godot.Collections.Array();
        foreach (var s in spawns)
            list.Add(new Godot.Collections.Array { s.Id, s.Item, s.Cell.X, s.Cell.Y, s.Cell.Z, s.Pos.X, s.Pos.Y, s.Pos.Z, s.Yaw, s.Charge });
        return list;
    }

    /// <summary>One line for a menu: when it was saved, where, and with how much.</summary>
    public static string Describe(int slot)
    {
        var d = Read(slot);
        if (d == null) return Exists(slot) ? "unreadable" : "empty";
        int things = d.Counts.Values.Sum();
        string name = d.Name.Length > 0 ? d.Name + "   \u00b7   " : "";
        return $"{name}{d.When}   \u00b7   {Map.Names[Map.LevelOf(d.Pos.Y)].Replace("  ", " ")}   \u00b7   {things} thing{(things == 1 ? "" : "s")} carried";
    }

    /// <summary>What a slot is called, or nothing if it is empty or was never named.</summary>
    public static string NameOf(int slot) => Read(slot)?.Name ?? "";

    public static void Delete(int slot)
    {
        if (Exists(slot)) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Path(slot)));
    }
}
