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
}

/// <summary>Three save slots, each a small JSON file in the user data folder.</summary>
public static class SaveGame
{
    public const int Slots = 3;
    public static string Path(int slot) => $"user://save{slot}.json";
    public static bool Exists(int slot) => FileAccess.FileExists(Path(slot));

    public static bool Write(int slot, SaveData d)
    {
        var doors = new Godot.Collections.Array();
        foreach (var (key, open, sign) in d.Doors)
            doors.Add(new Godot.Collections.Array { key.X, key.Y, key.Z, open ? 1 : 0, sign });
        var counts = new Godot.Collections.Dictionary();
        foreach (var kv in d.Counts) counts[kv.Key] = kv.Value;
        var root = new Godot.Collections.Dictionary
        {
            ["version"] = 1,
            ["when"] = d.When,
            ["pos"] = new Godot.Collections.Array { d.Pos.X, d.Pos.Y, d.Pos.Z },
            ["yaw"] = d.Yaw, ["pitch"] = d.Pitch,
            ["torch"] = d.Torch, ["drawn"] = d.Drawn, ["pistol"] = d.HasPistol,
            ["loaded"] = d.Loaded, ["reserve"] = d.Reserve,
            ["order"] = new Godot.Collections.Array(d.Order.Select(s => (Variant)s)),
            ["counts"] = counts,
            ["taken"] = new Godot.Collections.Array(d.Taken.Select(i => (Variant)i)),
            ["doors"] = doors,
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
            return d;
        }
        catch (System.Exception ex)
        {
            GD.PushWarning($"Save slot {slot} could not be read: {ex.Message}");
            return null;
        }
    }

    /// <summary>One line for a menu: when it was saved, where, and with how much.</summary>
    public static string Describe(int slot)
    {
        var d = Read(slot);
        if (d == null) return Exists(slot) ? "unreadable" : "empty";
        int things = d.Counts.Values.Sum();
        return $"{d.When}   \u00b7   {Map.Names[Map.LevelOf(d.Pos.Y)].Replace("  ", " ")}   \u00b7   {things} thing{(things == 1 ? "" : "s")} carried";
    }

    public static void Delete(int slot)
    {
        if (Exists(slot)) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Path(slot)));
    }
}
