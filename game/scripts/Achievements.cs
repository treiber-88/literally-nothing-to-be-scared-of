using System.Collections.Generic;
using Godot;

namespace Nothing;

/// <summary>One achievement. Id is the API name it will have on Steam; Name and What are what the player is shown.</summary>
public readonly record struct Achievement(string Id, string Name, string What);

/// <summary>
/// The achievements, and which of them this machine has earned. They belong to the player and not to a saved game,
/// so they are kept in a file of their own. Everything that earns one goes through Unlock(), which is the one place
/// Steam has to be told when the game is on Steam.
/// </summary>
public static class Achievements
{
    public const string TinCan = "ACH_TIN_CAN", Yeet = "ACH_YEET", Lost = "ACH_LOST", Turret = "ACH_TURRET", Rocks = "ACH_ROCKS",
        Pistol = "ACH_PISTOL", FunnyGun = "ACH_FUNNY_GUN", Clapped = "ACH_CLAPPED", LevelDown = "ACH_LEVEL_DOWN", Plumber = "ACH_PLUMBER",
        Loaded = "ACH_LOADED", Excessive = "ACH_EXCESSIVE", Rabbit = "ACH_RABBIT", CSharp = "ACH_CSHARP", Assistant = "ACH_ASSISTANT", Grid = "ACH_GRID";

    public static readonly Achievement[] All =
    {
        new(TinCan, "Probly poison, but whatever", "Keep a tin can."),
        new(Yeet, "YEET", "Throw something."),
        new(Lost, "i think i'm lost", "Go through a hallway more than five times."),
        new(Turret, "YO TAKE THAT", "Destroy a turret."),
        new(Rocks, "Chuckin' rocks", "Destroy a turret with a piece of concrete."),
        new(Pistol, "Got my artillery", "Keep a pistol."),
        new(FunnyGun, "Funny Gun go boom", "Use the Funny Gun."),
        new(Clapped, "Clapped", "Destroy a turret with a tin bomb."),
        new(LevelDown, "You have leveled down", "Reach level -10."),
        new(Plumber, "All this way just to be a plumber", "Empty the cistern."),
        new(Loaded, "We're loaded", "Hold more than 50 rounds of ammunition at once."),
        new(Excessive, "That's excessive", "Hold more than 100 rounds of ammunition at once."),
        new(Rabbit, "Biggest rabbit I've ever seen", "Meet the rabbit on level -15."),
        new(CSharp, "C# Developer", "Unlock the door."),
        new(Assistant, "Thank you for your assistance", "Destroy the laboratory's assistant."),
        new(Grid, "Well done", "Cook three tripods at once."),
    };

    const string File = "user://achievements.json";
    static readonly HashSet<string> Got = new();
    static bool _read;

    /// <summary>Test runs: nothing is read from the player's file and nothing is written to it.</summary>
    public static bool Dry;

    public static int Count => Got.Count;

    public static bool Has(string id)
    {
        Read();
        return Got.Contains(id);
    }

    /// <summary>Earns it, if it has not been earned already. Safe to call as often as the thing happens.</summary>
    public static void Unlock(string id)
    {
        Read();
        if (!Got.Add(id)) return;
        Write();
        foreach (var a in All)
            if (a.Id == id) Game.Hud?.Award(a);
        // Steam: SetAchievement(id) and StoreStats() go here.
    }

    static void Read()
    {
        if (_read) return;
        _read = true;
        if (Dry || !FileAccess.FileExists(File)) return;
        using var f = FileAccess.Open(File, FileAccess.ModeFlags.Read);
        if (f == null) return;
        var parsed = Json.ParseString(f.GetAsText());
        if (parsed.VariantType != Variant.Type.Array) return;
        foreach (var v in parsed.AsGodotArray())
            if (v.VariantType == Variant.Type.String) Got.Add(v.AsString());
    }

    static void Write()
    {
        if (Dry) return;
        var list = new Godot.Collections.Array();
        foreach (var a in All)
            if (Got.Contains(a.Id)) list.Add(a.Id);
        using var f = FileAccess.Open(File, FileAccess.ModeFlags.Write);
        f?.StoreString(Json.Stringify(list));
    }
}
