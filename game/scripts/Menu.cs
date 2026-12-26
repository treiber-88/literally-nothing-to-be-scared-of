using System;
using Godot;

namespace Nothing;

/// <summary>The title screen: new game, load, multiplayer, quit. Also the list of save slots that comes up over the pause screen.</summary>
public partial class Menu : CanvasLayer
{
    VBoxContainer _box;
    Label _status;
    LineEdit _address;

    static Font Serif => new SystemFont { FontNames = new[] { "Georgia", "Times New Roman", "Liberation Serif", "serif" } };
    static readonly Color Pale = new(0.78f, 0.80f, 0.74f);
    static readonly Color Dim = new(0.50f, 0.52f, 0.48f);

    public override void _Ready()
    {
        Layer = 10;
        // the room behind shows through, darkened enough that the words can be read
        var bg = new ColorRect { Color = new Color(0.012f, 0.014f, 0.013f, 0.55f), MouseFilter = Control.MouseFilterEnum.Ignore };
        bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(bg);

        var title = new Label { Text = "LITERALLY NOTHING\nTO BE SCARED OF", HorizontalAlignment = HorizontalAlignment.Center };
        title.AnchorLeft = 0; title.AnchorRight = 1; title.AnchorTop = 0.12f; title.AnchorBottom = 0.34f;
        title.AddThemeFontOverride("font", Serif);
        title.AddThemeFontSizeOverride("font_size", 46);
        title.AddThemeColorOverride("font_color", new Color(0.70f, 0.72f, 0.66f));
        AddChild(title);

        // the lists of slots are longer than the screen, so everything sits in something that scrolls
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        scroll.AnchorLeft = 0.20f; scroll.AnchorRight = 0.80f; scroll.AnchorTop = 0.40f; scroll.AnchorBottom = 0.86f;
        AddChild(scroll);
        _box = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Begin, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _box.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_box);

        _status = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _status.AnchorLeft = 0.1f; _status.AnchorRight = 0.9f; _status.AnchorTop = 0.88f; _status.AnchorBottom = 0.96f;
        _status.AddThemeFontSizeOverride("font_size", 18);
        _status.AddThemeColorOverride("font_color", Dim);
        AddChild(_status);
    }

    public void SetStatus(string text) => _status.Text = text ?? "";

    void Clear()
    {
        foreach (var c in _box.GetChildren())
        {
            _box.RemoveChild(c);
            c.QueueFree();
        }
    }

    Button Add(string text, Action action, bool enabled = true, int size = 25)
    {
        var b = new Button { Text = text, Flat = true, Disabled = !enabled, FocusMode = Control.FocusModeEnum.All, ClipText = true };
        b.AddThemeFontOverride("font", Serif);
        b.AddThemeFontSizeOverride("font_size", size);
        b.AddThemeColorOverride("font_color", Pale);
        b.AddThemeColorOverride("font_hover_color", Colors.White);
        b.AddThemeColorOverride("font_focus_color", Colors.White);
        b.AddThemeColorOverride("font_disabled_color", new Color(0.3f, 0.31f, 0.29f));
        b.AddThemeStyleboxOverride("focus", new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.05f) });
        b.Pressed += () =>
        {
            Sfx.Flat("click", -12f);
            action();
        };
        _box.AddChild(b);
        if (enabled && !_focused)
        {
            _focused = true;
            Callable.From(() => { if (IsInstanceValid(b) && b.IsInsideTree()) b.GrabFocus(); }).CallDeferred();
        }
        return b;
    }

    bool _focused;

    void Note(string text)
    {
        var l = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        l.AddThemeFontSizeOverride("font_size", 17);
        l.AddThemeColorOverride("font_color", Dim);
        _box.AddChild(l);
    }

    public void ShowMain()
    {
        if (Music.I != null) Music.I.Credits = false;
        Clear();
        _focused = false;
        Add("New game", () => Game.Main.StartGame(null));
        Add("Load game", ShowLoad);
        Add("Multiplayer", ShowMultiplayer);
        Add("Achievements", ShowAchievements);
        Add("Credits", ShowCredits);
        Add("Quit", () => GetTree().Quit());
    }

    /// <summary>Who made it. Comes up by itself after the end, with the song still playing.</summary>
    public void ShowCredits()
    {
        if (Music.I != null) Music.I.Credits = true;
        Clear();
        _focused = false;
        void Line(string text, bool heading)
        {
            var l = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            l.AddThemeFontOverride("font", Serif);
            l.AddThemeFontSizeOverride("font_size", heading ? 17 : 24);
            l.AddThemeColorOverride("font_color", heading ? Dim : Pale);
            _box.AddChild(l);
        }
        Line("This game was made with Claude Code and Godot.", false);
        Line("\nDeveloping Company", true);
        Line("Apraxxin Games", false);
        Line("\nLead Developer", true);
        Line("James Drzycimski", false);
        Line("\nSpecial thanks to", true);
        Line("Mark Drzycimski", false);
        Line("Elias Drzycimski", false);
        Line("Jamie Bleyenberg", false);
        Line("", true);
        Add("Back", ShowMain);
    }

    public void ShowAchievements()
    {
        Clear();
        _focused = false;
        Add("Back", ShowMain);
        int got = 0;
        foreach (var a in Achievements.All)
            if (Achievements.Has(a.Id)) got++;
        Note($"{got} of {Achievements.All.Length}");
        foreach (var a in Achievements.All)
        {
            bool has = Achievements.Has(a.Id);
            var name = new Label { Text = a.Name, HorizontalAlignment = HorizontalAlignment.Center };
            name.AddThemeFontOverride("font", Serif);
            name.AddThemeFontSizeOverride("font_size", 22);
            name.AddThemeColorOverride("font_color", has ? Pale : new Color(0.34f, 0.35f, 0.33f));
            _box.AddChild(name);
            Note(has ? a.What : a.What + "   (not yet)");
        }
    }

    void ShowMultiplayer()
    {
        Clear();
        _focused = false;
        Note("Your name, as the others will see it:");
        var name = new LineEdit { Text = Net.MyName, PlaceholderText = "(no name)", Alignment = HorizontalAlignment.Center, MaxLength = Net.NameLength };
        name.AddThemeFontSizeOverride("font_size", 24);
        name.TextChanged += t => Net.MyName = t;
        _box.AddChild(name);
        Button mic = null;
        mic = Add($"Microphone:   {Net.MicDevice}", () => mic.Text = $"Microphone:   {Net.NextMic()}", true, 20);
        Note("Hold V in a multiplayer game to talk. Choose here which microphone to use: the one built into the computer, or one plugged in.");
        Add("Start a multiplayer game", ShowHost);
        Add("Join a multiplayer game", ShowJoin);
        Add("Back", ShowMain);
    }

    /// <summary>A row for every slot that has something in it. Returns how many there were.</summary>
    int SlotRows(string before, Action<int> chosen)
    {
        int found = 0;
        for (int i = 1; i <= SaveGame.Slots; i++)
        {
            int slot = i;
            if (SaveGame.Read(i) == null) continue;
            found++;
            Add($"{before}{i}.   {SaveGame.Describe(i)}", () => chosen(slot), true, 20);
        }
        return found;
    }

    void ShowLoad()
    {
        Clear();
        _focused = false;
        if (SlotRows("", slot => Game.Main.StartFromSlot(slot, false)) == 0) Note("Nothing has been saved yet.");
        Add("Back", ShowMain);
    }

    void ShowHost()
    {
        Clear();
        _focused = false;
        Note("A password for this game, which the others will have to type. Leave it empty for none:");
        var word = new LineEdit { Text = Net.Password, PlaceholderText = "(no password)", Alignment = HorizontalAlignment.Center, MaxLength = Net.PasswordLength };
        word.AddThemeFontSizeOverride("font_size", 24);
        word.TextChanged += t => Net.Password = t;
        _box.AddChild(word);
        Note($"In this house the others join at  {Net.LocalAddress()}. As many as like can come, at any time.\nFor anybody further away, the game asks your router to let it through when it starts. Press Esc in the game to see the address to give them.");
        Add("Start a new game", () => Game.Main.HostGame(0));
        SlotRows("Start from slot ", slot => Game.Main.HostGame(slot));
        Add("Back", ShowMultiplayer);
    }

    /// <summary>Over the pause screen: every slot, to pick the one to save into.</summary>
    public void ShowSave()
    {
        Clear();
        _focused = false;
        SetStatus("Esc   back to the game");
        Note("Save to which slot?");
        for (int i = 1; i <= SaveGame.Slots; i++)
        {
            int slot = i;
            Add($"{i}.   {SaveGame.Describe(i)}", () => ShowName(slot), true, 20);
        }
        Add("Back", () => Game.Main.CloseSaveScreen());
    }

    /// <summary>The slot is chosen: now what to call it.</summary>
    void ShowName(int slot)
    {
        Clear();
        _focused = true;
        bool used = SaveGame.Exists(slot);
        Note(used ? $"Slot {slot} has a game in it already, which this will replace.\nA name for the new one:" : $"A name for slot {slot}:");
        var name = new LineEdit { Text = SaveGame.NameOf(slot), PlaceholderText = "(no name)", Alignment = HorizontalAlignment.Center, MaxLength = SaveGame.NameLength };
        name.AddThemeFontSizeOverride("font_size", 24);
        _box.AddChild(name);
        Callable.From(() => { if (IsInstanceValid(name) && name.IsInsideTree()) { name.GrabFocus(); name.SelectAll(); } }).CallDeferred();
        void Done()
        {
            Game.Main.Save(slot, name.Text);
            Game.Main.CloseSaveScreen();
        }
        name.TextSubmitted += _ => Done();
        Add("Save", Done);
        Add("Back", ShowSave);
    }

    void ShowJoin()
    {
        Clear();
        _focused = false;
        Note("Address of the player who started the game:");
        string last = "";
        if (FileAccess.FileExists("user://last_address.txt"))
        {
            using var f = FileAccess.Open("user://last_address.txt", FileAccess.ModeFlags.Read);
            last = f?.GetAsText().Trim() ?? "";
        }
        _address = new LineEdit { Text = last, PlaceholderText = "192.168.1.20", Alignment = HorizontalAlignment.Center, MaxLength = 64 };
        _address.AddThemeFontSizeOverride("font_size", 24);
        _box.AddChild(_address);
        var field = _address;
        Callable.From(() => { if (IsInstanceValid(field) && field.IsInsideTree()) field.GrabFocus(); }).CallDeferred();
        _address.TextSubmitted += _ => Connect();
        _focused = true;
        Note("The password, if that game has one:");
        var word = new LineEdit { Text = Net.Password, PlaceholderText = "(no password)", Alignment = HorizontalAlignment.Center, MaxLength = Net.PasswordLength };
        word.AddThemeFontSizeOverride("font_size", 24);
        word.TextChanged += t => Net.Password = t;
        word.TextSubmitted += _ => Connect();
        _box.AddChild(word);
        Add("Connect", Connect);
        Add("Back", () =>
        {
            Game.Main.Net.Close();
            SetStatus("");
            ShowMultiplayer();
        });
    }

    void Connect()
    {
        string address = _address.Text.Trim();
        if (address.Length == 0) return;
        using (var f = FileAccess.Open("user://last_address.txt", FileAccess.ModeFlags.Write)) f?.StoreString(address);
        Game.Main.JoinGame(address);
    }
}
