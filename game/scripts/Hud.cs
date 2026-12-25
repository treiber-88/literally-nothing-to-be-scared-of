using System.Collections.Generic;
using Godot;

namespace Nothing;

/// <summary>All 2D overlay: crosshair, prompts, the examine captions, inventory, and the book reader.</summary>
public partial class Hud : CanvasLayer
{
    Bars _bars;
    Label _prompt, _flash, _hint, _title, _itemName, _itemDesc, _itemKeys, _pageNum, _paused, _ammo, _carried;
    ColorRect _fade, _dot;
    ShaderMaterial _hurt;
    float _hurtFlash, _hintAge;
    Control _inventory, _book;
    ItemList _list;
    RichTextLabel _left, _right;
    TextureRect _sketch;
    MapView _map;
    PanelView _panel;
    public KeypadView Keypad;
    public TerminalView Computer;
    public WiringView Wires;
    public FeedView Feed;
    Label _end;
    float _over = -1;
    public StationView Station;
    float _flashTime, _age, _titleAge;
    PanelContainer _award;
    Label _awardName, _awardWhat;
    float _awardTime;
    readonly System.Collections.Generic.Queue<Achievement> _awards = new();
    const float AwardHold = 5.5f;
    readonly Dictionary<string, Texture2D> _sketches = new();

    public static Font Serif => new SystemFont { FontNames = new[] { "Georgia", "Times New Roman", "Liberation Serif", "serif" } };

    static T Anchored<T>(T c, float l, float t, float r, float b) where T : Control
    {
        c.AnchorLeft = l; c.AnchorTop = t; c.AnchorRight = r; c.AnchorBottom = b;
        c.OffsetLeft = c.OffsetTop = c.OffsetRight = c.OffsetBottom = 0;
        c.MouseFilter = Control.MouseFilterEnum.Ignore;
        return c;
    }

    Label Text(float l, float t, float r, float b, int size, Color color, Font font = null)
    {
        var lab = Anchored(new Label(), l, t, r, b);
        lab.HorizontalAlignment = HorizontalAlignment.Center;
        lab.VerticalAlignment = VerticalAlignment.Center;
        lab.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        lab.AddThemeFontSizeOverride("font_size", size);
        lab.AddThemeColorOverride("font_color", color);
        lab.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.8f));
        lab.AddThemeConstantOverride("shadow_offset_x", 1);
        lab.AddThemeConstantOverride("shadow_offset_y", 1);
        if (font != null) lab.AddThemeFontOverride("font", font);
        AddChild(lab);
        return lab;
    }

    public override void _Ready()
    {
        Game.Hud = this;
        var pale = new Color(0.78f, 0.80f, 0.74f);
        var dim = new Color(0.55f, 0.57f, 0.52f);

        // vignette and film grain over the 3D view
        var grain = Anchored(new ColorRect(), 0, 0, 1, 1);
        grain.Material = new ShaderMaterial
        {
            Shader = new Shader
            {
                Code = @"shader_type canvas_item;
float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
void fragment() {
    vec2 uv = UV - 0.5;
    float v = smoothstep(0.42, 0.95, length(uv * vec2(1.0, 0.82)));
    float g = hash(floor(FRAGCOORD.xy) + fract(TIME) * 61.0);
    COLOR = vec4(vec3(g * 0.5), v * 0.45 + 0.012 + (g - 0.5) * 0.014);
}",
            },
        };
        AddChild(grain);

        // red at the edges: brighter the worse off you are, and a pulse when you are hit
        _hurt = new ShaderMaterial
        {
            Shader = new Shader
            {
                Code = @"shader_type canvas_item;
uniform float amount = 0.0;
void fragment() {
    vec2 uv = UV - 0.5;
    float v = smoothstep(0.18, 0.78, length(uv * vec2(1.0, 0.9)));
    COLOR = vec4(0.42, 0.0, 0.0, clamp(v * amount, 0.0, 0.85));
}",
            },
        };
        var red = Anchored(new ColorRect(), 0, 0, 1, 1);
        red.Material = _hurt;
        AddChild(red);

        _dot = Anchored(new ColorRect { Color = new Color(0.8f, 0.8f, 0.75f, 0.45f) }, 0.5f, 0.5f, 0.5f, 0.5f);
        _dot.OffsetLeft = -1.5f; _dot.OffsetTop = -1.5f; _dot.OffsetRight = 1.5f; _dot.OffsetBottom = 1.5f;
        AddChild(_dot);

        _prompt = Text(0.2f, 0.56f, 0.8f, 0.62f, 20, pale);
        _flash = Text(0.2f, 0.66f, 0.8f, 0.72f, 20, pale, Serif);
        _hint = Text(0.1f, 0.88f, 0.9f, 0.97f, 16, dim);

        // an achievement, when one is earned: a small card that comes in at the top right and goes again
        _award = Anchored(new PanelContainer(), 0.66f, 0.05f, 0.975f, 0.05f);
        _award.GrowVertical = Control.GrowDirection.End;
        _award.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.035f, 0.04f, 0.038f, 0.88f), BorderColor = new Color(0.62f, 0.64f, 0.56f, 0.7f),
            BorderWidthLeft = 3, ContentMarginLeft = 18, ContentMarginRight = 16, ContentMarginTop = 10, ContentMarginBottom = 12,
        });
        var card = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        card.AddThemeConstantOverride("separation", 2);
        _award.AddChild(card);
        Label Line(int size, Color color, Font font)
        {
            var l = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Ignore };
            l.AddThemeFontSizeOverride("font_size", size);
            l.AddThemeColorOverride("font_color", color);
            if (font != null) l.AddThemeFontOverride("font", font);
            card.AddChild(l);
            return l;
        }
        Line(13, dim, null).Text = "ACHIEVEMENT";
        _awardName = Line(22, pale, Serif);
        _awardWhat = Line(15, dim, Serif);
        _award.Modulate = new Color(1, 1, 1, 0);
        _award.Visible = false;
        AddChild(_award);
        _ammo = Text(0.80f, 0.90f, 0.97f, 0.96f, 24, pale, Serif);
        _ammo.HorizontalAlignment = HorizontalAlignment.Right;
        _bars = Anchored(new Bars(), 0.022f, 0.875f, 0.27f, 0.968f);
        AddChild(_bars);
        _hint.Text = "WASD move  \u00b7  Shift run  \u00b7  Mouse look  \u00b7  F torch  \u00b7  E use  \u00b7  Tab inventory  \u00b7  M map  \u00b7  Esc pause  \u00b7  F5 save\nQ draw or holster  \u00b7  1 pistol  \u00b7  2 rifle  \u00b7  Left mouse fire  \u00b7  R reload";

        _itemName = Text(0.15f, 0.72f, 0.85f, 0.79f, 30, new Color(0.88f, 0.86f, 0.78f), Serif);
        _itemDesc = Text(0.22f, 0.79f, 0.78f, 0.90f, 19, pale, Serif);
        _itemKeys = Text(0.15f, 0.91f, 0.85f, 0.96f, 16, dim);

        BuildInventory(pale, dim);
        BuildBook();
        BuildBoard(pale, dim);
        _map = Anchored(new MapView(), 0, 0, 1, 1);
        _map.Visible = false;
        AddChild(_map);
        _panel = Anchored(new PanelView(), 0, 0, 1, 1);
        _panel.Visible = false;
        AddChild(_panel);
        Keypad = Anchored(new KeypadView { MouseFilter = Control.MouseFilterEnum.Stop }, 0, 0, 1, 1);
        Keypad.Visible = false;
        AddChild(Keypad);
        Computer = Anchored(new TerminalView { MouseFilter = Control.MouseFilterEnum.Stop }, 0, 0, 1, 1);
        Computer.Visible = false;
        AddChild(Computer);
        Wires = Anchored(new WiringView { MouseFilter = Control.MouseFilterEnum.Stop }, 0, 0, 1, 1);
        Wires.Visible = false;
        AddChild(Wires);
        Feed = Anchored(new FeedView { MouseFilter = Control.MouseFilterEnum.Stop }, 0, 0, 1, 1);
        Feed.Visible = false;
        AddChild(Feed);
        Station = Anchored(new StationView { MouseFilter = Control.MouseFilterEnum.Stop }, 0, 0, 1, 1);
        Station.Visible = false;
        AddChild(Station);

        _paused = Text(0, 0.25f, 1, 0.75f, 24, pale, Serif);
        _paused.Text = "Paused";
        _paused.Visible = false;

        _fade = Anchored(new ColorRect { Color = Colors.Black }, 0, 0, 1, 1);
        AddChild(_fade);
        _title = Text(0, 0.42f, 1, 0.58f, 34, new Color(0.7f, 0.72f, 0.66f), Serif);
        _title.Text = Map.Names[Map.StartCell.Z];

        HideInspect();
    }

    void BuildInventory(Color pale, Color dim)
    {
        _inventory = Anchored(new Control(), 0, 0, 1, 1);
        AddChild(_inventory);
        _inventory.AddChild(Anchored(new ColorRect { Color = new Color(0, 0, 0, 0.72f) }, 0, 0, 1, 1));
        var panel = Anchored(new ColorRect { Color = new Color(0.045f, 0.05f, 0.045f, 0.94f) }, 0.32f, 0.16f, 0.68f, 0.84f);
        _inventory.AddChild(panel);
        var head = Anchored(new Label { Text = "WHAT YOU ARE CARRYING", HorizontalAlignment = HorizontalAlignment.Center }, 0.32f, 0.17f, 0.68f, 0.23f);
        head.AddThemeFontSizeOverride("font_size", 18);
        head.AddThemeColorOverride("font_color", dim);
        _inventory.AddChild(head);
        _list = Anchored(new ItemList { AllowSearch = false }, 0.34f, 0.24f, 0.66f, 0.71f);
        _list.MouseFilter = Control.MouseFilterEnum.Stop;
        _list.AddThemeFontSizeOverride("font_size", 22);
        _list.AddThemeFontOverride("font", Serif);
        _list.AddThemeColorOverride("font_color", pale);
        _list.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        _list.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        _list.ItemActivated += _ => Game.Main.InspectSelected();
        _inventory.AddChild(_list);
        _carried = Anchored(new Label { HorizontalAlignment = HorizontalAlignment.Center }, 0.32f, 0.72f, 0.68f, 0.77f);
        _carried.AddThemeFontSizeOverride("font_size", 17);
        _carried.AddThemeColorOverride("font_color", pale);
        _inventory.AddChild(_carried);
        var foot = Anchored(new Label { Text = "\u2191\u2193 choose   \u00b7   E examine   \u00b7   H hold   \u00b7   G drop   \u00b7   T throw   \u00b7   Tab close", HorizontalAlignment = HorizontalAlignment.Center }, 0.22f, 0.77f, 0.78f, 0.83f);
        foot.AddThemeFontSizeOverride("font_size", 16);
        foot.AddThemeColorOverride("font_color", dim);
        _inventory.AddChild(foot);
        _inventory.Visible = false;
    }

    void BuildBook()
    {
        _book = Anchored(new Control(), 0, 0, 1, 1);
        AddChild(_book);
        _book.AddChild(Anchored(new ColorRect { Color = new Color(0, 0, 0, 0.80f) }, 0, 0, 1, 1));
        var paper = Anchored(new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://assets/ui/paper.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
        }, 0.16f, 0.08f, 0.84f, 0.90f);
        _book.AddChild(paper);

        RichTextLabel Page(float l, float r)
        {
            var p = Anchored(new RichTextLabel { BbcodeEnabled = true, ScrollActive = false }, l, 0.15f, r, 0.84f);
            p.AddThemeFontOverride("normal_font", Serif);
            p.AddThemeFontOverride("italics_font", new SystemFont { FontNames = new[] { "Georgia", "Times New Roman", "serif" }, FontItalic = true });
            p.AddThemeFontSizeOverride("normal_font_size", 21);
            p.AddThemeFontSizeOverride("italics_font_size", 21);
            p.AddThemeColorOverride("default_color", new Color(0.10f, 0.07f, 0.05f));
            p.AddThemeConstantOverride("line_separation", 5);
            _book.AddChild(p);
            return p;
        }

        _left = Page(0.205f, 0.475f);
        _right = Page(0.525f, 0.795f);
        _sketch = Anchored(new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        }, 0.52f, 0.15f, 0.80f, 0.84f);
        _book.AddChild(_sketch);
        _pageNum = Anchored(new Label { HorizontalAlignment = HorizontalAlignment.Center }, 0.16f, 0.91f, 0.84f, 0.96f);
        _pageNum.AddThemeFontSizeOverride("font_size", 16);
        _pageNum.AddThemeColorOverride("font_color", new Color(0.55f, 0.57f, 0.52f));
        _book.AddChild(_pageNum);
        _book.Visible = false;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        _hintAge += dt;
        _titleAge += dt;
        _hurtFlash = Mathf.Max(0, _hurtFlash - dt * 1.8f);
        _hurt.SetShaderParameter("amount", _hurtFlash * 0.9f + (1 - Mathf.Clamp(Game.Health / 100f, 0, 1)) * 0.75f);
        _fade.Color = new Color(0, 0, 0, Mathf.Clamp(1.6f - _age * 0.45f, 0, 1));
        if (_over >= 0)
        {
            // the end: black, and it stays black, and after a while there are words on it
            _over += dt;
            _fade.Color = Colors.Black;
            _end.Modulate = new Color(1, 1, 1, Mathf.Clamp((_over - 2.5f) * 0.4f, 0, 1));
            // and then, without being asked, who made it
            if (_over > CreditsAfter && Game.State == GameState.Ending && !Game.Main.Testing)
            {
                Game.Main.ToCredits();
                return;
            }
        }
        _fade.Visible = _fade.Color.A > 0.001f;
        _title.Modulate = new Color(1, 1, 1, Mathf.Clamp(Mathf.Min(_titleAge * 0.8f, 4.2f - _titleAge), 0, 1));
        _hint.Modulate = new Color(1, 1, 1, Mathf.Clamp(Mathf.Min((_hintAge - 4f) * 0.5f, 24f - _hintAge), 0, 1));
        if (_flashTime > 0)
        {
            _flashTime -= dt;
            _flash.Modulate = new Color(1, 1, 1, Mathf.Clamp(_flashTime, 0, 1));
        }
        if (_awardTime > 0)
        {
            _awardTime -= dt;
            _award.Modulate = new Color(1, 1, 1, Mathf.Clamp(Mathf.Min((AwardHold - _awardTime) * 3f, _awardTime * 1.5f), 0, 1));
            if (_awardTime <= 0) _award.Visible = false;
        }
        else if (_awards.Count > 0)
        {
            var a = _awards.Dequeue();
            _awardName.Text = a.Name;
            _awardWhat.Text = a.What;
            _award.Visible = true;
            _awardTime = AwardHold;
            Sfx.Flat("latch", -9f, 1.6f);
        }
        bool playing = Game.State == GameState.Playing;
        if (_board.Visible && Game.State != GameState.Board) CloseBoard();   // something took you away from it
        _feedTime = Mathf.Max(0, _feedTime - dt);
        _feedLines.Visible = _feedTime > 0 && !_board.Visible && (playing || Game.State == GameState.Paused);
        _feedLines.Modulate = new Color(1, 1, 1, Mathf.Clamp(_feedTime, 0, 1) * 0.9f);
        _dot.Visible = playing;
        _prompt.Visible = playing;
        _paused.Visible = Game.State == GameState.Paused && !Game.Main.MenuOpen;
        var gun = Player.I?.Gun;
        _ammo.Visible = playing && gun != null && gun.Drawn;
        _bars.Visible = playing;
        if (_ammo.Visible)
        {
            int loaded = gun.Rifle ? Game.RifleLoaded : Game.Loaded, reserve = gun.Rifle ? Game.RifleReserve : Game.Reserve;
            _ammo.Text = gun.Reloading ? $"\u2013  \u00b7  {reserve}" : $"{loaded}  \u00b7  {reserve}";
        }
    }

    public void SetPauseText(string text) => _paused.Text = text;

    // ------------------------------------------------------------------ the message board (multiplayer)
    Control _board;
    Label _boardLines, _feedLines;
    LineEdit _boardLine;
    float _feedTime;
    const int BoardShown = 16, FeedShown = 4;

    void BuildBoard(Color pale, Color dim)
    {
        // what was said lately, in the corner, while you are getting on with things
        _feedLines = Text(0.022f, 0.05f, 0.46f, 0.26f, 17, pale, Serif);
        _feedLines.HorizontalAlignment = HorizontalAlignment.Left;
        _feedLines.VerticalAlignment = VerticalAlignment.Top;
        _feedLines.Visible = false;

        _board = Anchored(new Control(), 0, 0, 1, 1);
        _board.Visible = false;
        AddChild(_board);
        _board.AddChild(Anchored(new ColorRect { Color = new Color(0.03f, 0.035f, 0.032f, 0.90f) }, 0.02f, 0.08f, 0.48f, 0.84f));
        var head = Anchored(new Label { Text = "THE BOARD", HorizontalAlignment = HorizontalAlignment.Center }, 0.02f, 0.09f, 0.48f, 0.14f);
        head.AddThemeFontSizeOverride("font_size", 18);
        head.AddThemeColorOverride("font_color", dim);
        _board.AddChild(head);
        _boardLines = Anchored(new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, VerticalAlignment = VerticalAlignment.Bottom, ClipText = true }, 0.035f, 0.15f, 0.465f, 0.72f);
        _boardLines.AddThemeFontOverride("font", Serif);
        _boardLines.AddThemeFontSizeOverride("font_size", 18);
        _boardLines.AddThemeColorOverride("font_color", pale);
        _board.AddChild(_boardLines);
        _boardLine = Anchored(new LineEdit { PlaceholderText = "Write something", MaxLength = Net.LineLength, KeepEditingOnTextSubmit = true }, 0.035f, 0.735f, 0.465f, 0.785f);
        _boardLine.MouseFilter = Control.MouseFilterEnum.Stop;
        _boardLine.AddThemeFontSizeOverride("font_size", 19);
        _boardLine.TextSubmitted += text =>
        {
            _boardLine.Clear();
            if (text.Trim().Length == 0) Game.Main.CloseBoard();
            else Game.Main.Net.Post(text);
        };
        _board.AddChild(_boardLine);
        var keys = Anchored(new Label { Text = "Enter   write it up      \u00b7      Enter on an empty line, or Esc   back to the game", HorizontalAlignment = HorizontalAlignment.Center }, 0.02f, 0.79f, 0.48f, 0.84f);
        keys.AddThemeFontSizeOverride("font_size", 14);
        keys.AddThemeColorOverride("font_color", dim);
        _board.AddChild(keys);
    }

    static string LastLines(int most)
    {
        var all = Game.Main.Net.Board;
        return string.Join("\n", all.GetRange(Mathf.Max(0, all.Count - most), Mathf.Min(most, all.Count)));
    }

    public bool BoardOpen => _board.Visible;

    Label _talking;

    /// <summary>The microphone is being sent to the others (V is held), or has stopped being.</summary>
    public void SetTalking(bool on)
    {
        if (_talking == null)
        {
            _talking = Text(0.35f, 0.04f, 0.65f, 0.09f, 17, new Color(0.80f, 0.34f, 0.28f), Serif);
            _talking.Text = "\u25cf   they can hear you";
        }
        _talking.Visible = on;
    }

    public void OpenBoard()
    {
        MoveChild(_board, -1);
        _boardLines.Text = Game.Main.Net.Board.Count > 0 ? LastLines(BoardShown) : "Nobody has written anything yet.";
        _board.Visible = true;
        _boardLine.Clear();
        _boardLine.GrabFocus();
        _boardLine.Edit();
    }

    public void CloseBoard()
    {
        if (!_board.Visible) return;
        _boardLine.ReleaseFocus();
        _board.Visible = false;
    }

    /// <summary>Somebody wrote on the board (or, quietly, a newcomer was handed what was on it already).</summary>
    public void BoardChanged(bool show = true)
    {
        if (_board.Visible) _boardLines.Text = LastLines(BoardShown);
        if (!show) return;
        _feedLines.Text = LastLines(FeedShown);
        _feedTime = 10f;
    }

    /// <summary>Shows the card for an achievement just earned. If one is up already, this one waits its turn.</summary>
    public void Award(Achievement a) => _awards.Enqueue(a);

    /// <summary>The name on the card now showing, or null.</summary>
    public string AwardShowing => _awardTime > 0 ? _awardName.Text : null;

    public void SkipIntro() => _age = _hintAge = _titleAge = 100;

    public void Hurt() => _hurtFlash = 1;

    /// <summary>Everything goes black and comes back slowly, with a line of text over it.</summary>
    public void Blackout(string text)
    {
        _age = -0.8f;
        ShowTitle(text);
    }

    /// <summary>Fades a line of text in and out in the middle of the screen (arriving on a level).</summary>
    public void ShowTitle(string text)
    {
        _title.Text = text;
        _titleAge = 0;
    }

    public void SetPrompt(string text) => _prompt.Text = string.IsNullOrEmpty(text) ? "" : $"[E]  {text}";

    public void Flash(string text)
    {
        _flash.Text = text;
        _flashTime = 2.6f;
    }

    /// <summary>The same, for something long enough to need reading.</summary>
    public void Say(string text)
    {
        _flash.Text = text;
        _flashTime = 6.5f;
    }

    /// <summary>The screen goes black at once and does not come back. After a moment, these words.</summary>
    public void End(string text)
    {
        if (_over >= 0) return;
        _over = 0;
        MoveChild(_fade, -1);
        _end = Text(0.1f, 0.2f, 0.9f, 0.8f, 26, new Color(0.80f, 0.78f, 0.70f), Serif);
        _end.Text = text;
        _end.Modulate = new Color(1, 1, 1, 0);
    }

    /// <summary>Has the last of it been on the screen long enough to have been read?</summary>
    public bool Ended => _over > 6f;
    const float CreditsAfter = 11f;

    public void ShowInspect(ItemDef def, bool justFound)
    {
        _itemName.Text = def.Name;
        _itemDesc.Text = def.Description;
        _itemKeys.Text = (def.Book != null ? "R  read   \u00b7   " : def.Id == "laptop" ? "R  open it   \u00b7   " : "") + "Mouse  turn it over   \u00b7   E  " + (justFound ? "keep" : "put away");
        _itemName.Visible = _itemDesc.Visible = _itemKeys.Visible = true;
    }

    public void HideInspect() => _itemName.Visible = _itemDesc.Visible = _itemKeys.Visible = false;

    public void ShowInventory(int select = 0)
    {
        _list.Clear();
        foreach (var def in Game.Order)
        {
            int n = Game.Counts[def.Id];
            _list.AddItem(n > 1 ? $"{def.Name}   \u00d7{n}" : def.Name);
        }
        if (Game.Order.Count == 0)
        {
            _list.AddItem("Nothing.");
            _list.SetItemDisabled(0, true);
        }
        else _list.Select(Mathf.Clamp(select, 0, Game.Order.Count - 1));
        _carried.Text = Game.HasPistol ? $"Rounds:  {Game.Loaded} in the pistol,  {Game.Reserve} spare" : Game.Reserve > 0 ? $"Rounds:  {Game.Reserve}, and nothing to fire them from" : "";
        if (Game.HasRifle) _carried.Text += $"      Rifle:  {Game.RifleLoaded} in it,  {Game.RifleReserve} spare";
        else if (Game.RifleReserve > 0) _carried.Text += $"      Rifle rounds:  {Game.RifleReserve}, and no rifle";
        _inventory.Visible = true;
        _list.GrabFocus();
    }

    public void HideInventory() => _inventory.Visible = false;

    public int MapLevel => _map.Level;

    public void ShowMap(int level)
    {
        _map.Level = level;
        _map.Visible = true;
    }

    public void HideMap() => _map.Visible = false;

    public void ShowPanel(bool on) => _panel.Visible = on;

    public int SelectedIndex
    {
        get
        {
            var sel = _list.GetSelectedItems();
            return sel.Length > 0 && Game.Order.Count > 0 ? sel[0] : -1;
        }
    }

    public void ShowBook(Book book, int spread)
    {
        var s = book.Spreads[spread];
        _left.Text = s.Left ?? "";
        _right.Text = s.Right ?? "";
        if (s.Sketch != null)
        {
            if (!_sketches.TryGetValue(s.Sketch, out var tex))
                _sketches[s.Sketch] = tex = GD.Load<Texture2D>($"res://assets/ui/sketch_{s.Sketch}.png");
            _sketch.Texture = tex;
            _sketch.AnchorLeft = s.Under ? 0.25f : 0.52f;
            _sketch.AnchorRight = s.Under ? 0.43f : 0.80f;
            _sketch.AnchorTop = s.Under ? 0.36f : 0.15f;
            _sketch.AnchorBottom = s.Under ? 0.74f : 0.84f;
        }
        _sketch.Visible = s.Sketch != null;
        _pageNum.Text = $"{book.Title}   \u00b7   {spread + 1} / {book.Spreads.Length}   \u00b7   A / D  turn page   \u00b7   R  close" + (s.Link != null ? "   \u00b7   L  open the link" : "");
        _book.Visible = true;
    }

    public void HideBook() => _book.Visible = false;
}

/// <summary>Bottom left: how much of you is left, and how much there is to shoot with.</summary>
public partial class Bars : Control
{
    /// <summary>The spare rounds that fill the bar. More than this still shows as full, with the number beside it.</summary>
    const int FullReserve = 42;
    float _life = 100, _was = 100;

    public override void _Process(double delta)
    {
        if (!Visible) return;
        float dt = (float)delta;
        _life = Mathf.Lerp(_life, Game.Health, 1 - Mathf.Exp(-dt * 12f));
        _was = Game.Health >= _was ? Game.Health : Mathf.MoveToward(_was, Game.Health, dt * 25f);   // the part just lost drains away after it
        QueueRedraw();
    }

    public override void _Draw()
    {
        var font = Hud.Serif;
        var pale = new Color(0.78f, 0.80f, 0.74f, 0.80f);
        var dim = new Color(0.55f, 0.57f, 0.52f, 0.75f);
        var back = new Color(0, 0, 0, 0.55f);
        var edge = new Color(0.55f, 0.57f, 0.52f, 0.45f);
        float w = Size.X, h = Size.Y, label = w * 0.25f, bw = w - label, bh = h * 0.24f;
        int px = (int)Mathf.Clamp(h * 0.24f, 11, 18);

        // life
        float y = h * 0.10f;
        DrawString(font, new Vector2(0, y + bh * 0.85f), "LIFE", HorizontalAlignment.Left, label, px, dim);
        var bar = new Rect2(label, y, bw, bh);
        DrawRect(bar, back);
        float life = Mathf.Clamp(_life / 100f, 0, 1), was = Mathf.Clamp(_was / 100f, 0, 1);
        if (was > life) DrawRect(new Rect2(label, y, bw * was, bh), new Color(0.85f, 0.80f, 0.70f, 0.55f));
        var red = life < 0.3f ? new Color(0.80f, 0.10f, 0.06f).Lerp(new Color(1f, 0.35f, 0.25f), 0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() * 0.012f)) : new Color(0.56f, 0.09f, 0.06f);
        DrawRect(new Rect2(label, y, bw * life, bh), red);
        DrawRect(bar, edge, false, 1.5f);

        // rounds: the seven in the pistol as seven marks, then what is spare
        y = h * 0.58f;
        // (whichever of the two was last in your hand)
        bool rifle = Game.HasRifle && Player.I?.Gun != null && Player.I.Gun.Rifle;
        bool armed = rifle || Game.HasPistol;
        int mag = rifle ? Gun.RifleMag : Gun.MagSize, loaded = rifle ? Game.RifleLoaded : Game.Loaded, reserve = rifle ? Game.RifleReserve : Game.Reserve;
        int full = rifle ? Gun.RifleMag : FullReserve;
        DrawString(font, new Vector2(0, y + bh * 0.85f), rifle ? "RIFLE" : "ROUNDS", HorizontalAlignment.Left, label, px, dim);
        float magW = bw * 0.36f, gap = bw * 0.04f, pip = magW / mag;
        var brass = new Color(0.78f, 0.60f, 0.26f);
        for (int i = 0; i < mag; i++)
        {
            var r = new Rect2(label + i * pip + 1, y, pip - (rifle ? 1.5f : 3f), bh);
            DrawRect(r, back);
            if (armed && i < loaded) DrawRect(r, brass);
            if (!rifle) DrawRect(r, armed ? edge : new Color(edge, 0.2f), false, 1.2f);
        }
        float rx = label + magW + gap, rw = bw - magW - gap - bw * 0.14f;
        var spare = new Rect2(rx, y, rw, bh);
        DrawRect(spare, back);
        DrawRect(new Rect2(rx, y, rw * Mathf.Clamp(reserve / (float)full, 0, 1), bh), new Color(0.50f, 0.40f, 0.20f));
        DrawRect(spare, edge, false, 1.5f);
        DrawString(font, new Vector2(rx + rw + 6, y + bh * 0.88f), reserve.ToString(), HorizontalAlignment.Left, bw * 0.14f, px, pale);
    }
}
