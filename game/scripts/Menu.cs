using System;
using Godot;

namespace Nothing;

/// <summary>The title screen: new game, load, host, join, quit.</summary>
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
        var bg = new ColorRect { Color = new Color(0.012f, 0.014f, 0.013f) };
        bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(bg);

        var title = new Label { Text = "LITERALLY NOTHING\nTO BE SCARED OF", HorizontalAlignment = HorizontalAlignment.Center };
        title.AnchorLeft = 0; title.AnchorRight = 1; title.AnchorTop = 0.12f; title.AnchorBottom = 0.34f;
        title.AddThemeFontOverride("font", Serif);
        title.AddThemeFontSizeOverride("font_size", 46);
        title.AddThemeColorOverride("font_color", new Color(0.70f, 0.72f, 0.66f));
        AddChild(title);

        _box = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Begin };
        _box.AnchorLeft = 0.30f; _box.AnchorRight = 0.70f; _box.AnchorTop = 0.40f; _box.AnchorBottom = 0.86f;
        _box.AddThemeConstantOverride("separation", 6);
        AddChild(_box);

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

    Button Add(string text, Action action, bool enabled = true)
    {
        var b = new Button { Text = text, Flat = true, Disabled = !enabled, FocusMode = Control.FocusModeEnum.All };
        b.AddThemeFontOverride("font", Serif);
        b.AddThemeFontSizeOverride("font_size", 25);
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
        Clear();
        _focused = false;
        Add("New game", () => Game.Main.StartGame(null));
        Add("Load game", ShowLoad);
        Add("Host a two-player game", ShowHost);
        Add("Join a two-player game", ShowJoin);
        Add("Quit", () => GetTree().Quit());
    }

    void ShowLoad()
    {
        Clear();
        _focused = false;
        for (int i = 1; i <= SaveGame.Slots; i++)
        {
            int slot = i;
            Add($"Slot {i}:   {SaveGame.Describe(i)}", () => Game.Main.StartFromSlot(slot, false), SaveGame.Read(i) != null);
        }
        Add("Back", ShowMain);
    }

    void ShowHost()
    {
        Clear();
        _focused = false;
        Note($"The other player joins at  {Net.LocalAddress()}  (port {Net.Port}, UDP).\nOn the same network that address works as it is. Over the internet, forward the port on your router and give them your public address.");
        Add("Host a new game", () => Game.Main.HostGame(0));
        for (int i = 1; i <= SaveGame.Slots; i++)
        {
            int slot = i;
            if (SaveGame.Read(i) != null) Add($"Host from slot {i}:   {SaveGame.Describe(i)}", () => Game.Main.HostGame(slot));
        }
        Add("Back", ShowMain);
    }

    void ShowJoin()
    {
        Clear();
        _focused = false;
        Note("Address of the player who is hosting:");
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
        Add("Connect", Connect);
        Add("Back", () =>
        {
            Game.Main.Net.Close();
            SetStatus("");
            ShowMain();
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
