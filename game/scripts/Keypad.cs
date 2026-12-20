using Godot;

namespace Nothing;

/// <summary>The door on -13 that keeps -14 shut: two numbers of two figures each, and it opens once.</summary>
public static class Code
{
    public static readonly Vector3I DoorCell = new(24, 21, 5);
    public const string First = "17", Second = "17";
}

/// <summary>The door itself. It does not swing for anybody, and it does not slam: it stays where it is put.</summary>
public partial class CodeDoor : Node3D, IInteractable
{
    public uint Layer = 128;
    Node3D _pivot;
    CollisionShape3D _shape;
    float _angle;
    bool _wasOpen;

    public string Prompt => World.I != null && World.I.CodeOpen ? "" : "Use the keypad";

    public override void _Ready()
    {
        _pivot = new Node3D { Position = new Vector3(-0.5f, 0, 0) };
        AddChild(_pivot);
        var leaf = Kit.Make("door");
        leaf.Layers = Layer;
        _pivot.AddChild(leaf);
        // a pad on each face, beside the handle
        foreach (float side in new[] { -1f, 1f })
        {
            var pad = Kit.Make("keypad", false);
            pad.Layers = Layer;
            pad.Position = new Vector3(0.50f, 1.32f, side * 0.03f);
            pad.Rotation = new Vector3(0, side > 0 ? 0 : Mathf.Pi, 0);
            _pivot.AddChild(pad);
            _pivot.AddChild(new OmniLight3D
            {
                Position = new Vector3(0.55f, 1.44f, side * 0.14f), LightColor = new Color(1, 0.10f, 0.05f), LightEnergy = 0.12f, OmniRange = 1.4f,
                LightCullMask = Layer | World.HandLayer,
            });
        }
        var body = new InteractBody { Target = this, CollisionLayer = 3 };
        _shape = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.0f, 2.1f, 0.09f) }, Position = new Vector3(0.5f, 1.05f, 0) };
        body.AddChild(_shape);
        _pivot.AddChild(body);
        _wasOpen = World.I.CodeOpen;
        _angle = _wasOpen ? 1.7f : 0;
        _pivot.Rotation = new Vector3(0, _angle, 0);
    }

    public override void _Process(double delta)
    {
        var world = World.I;
        if (world == null) return;
        if (world.CodeOpen && !_wasOpen)
        {
            _wasOpen = true;
            Sfx.At(GlobalPosition + Vector3.Up * 1.2f, "key_open", 2f, 1f, 12f);
        }
        float to = world.CodeOpen ? 1.7f : 0;
        if (_angle == to) return;
        _angle = Mathf.MoveToward(_angle, to, (float)delta * 0.7f);
        _pivot.Rotation = new Vector3(0, _angle, 0);
    }

    public void Interact(Player player)
    {
        if (!World.I.CodeOpen) Game.Main.OpenKeypad();
    }
}

/// <summary>The pad, close up: two windows of two figures, and twelve keys you can press with the mouse or type.</summary>
public partial class KeypadView : Control
{
    readonly Font _font = Hud.Serif;
    readonly string[] _entry = { "", "" };
    float _wrong, _right;
    static readonly string[] Keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "\u2190", "0", "\u21b5" };
    readonly Rect2[] _rects = new Rect2[12];
    int _hover = -1;

    public void Reset()
    {
        _entry[0] = _entry[1] = "";
        _wrong = _right = 0;
    }

    /// <summary>A figure, "back" or "enter".</summary>
    public void Press(string key)
    {
        if (_right > 0) return;
        if (key == "back")
        {
            if (_entry[1].Length > 0) _entry[1] = _entry[1][..^1];
            else if (_entry[0].Length > 0) _entry[0] = _entry[0][..^1];
            Sfx.Flat("key_beep", -12f, 0.8f);
            return;
        }
        if (key == "enter") { Try(); return; }
        if (_entry[0].Length < 2) _entry[0] += key;
        else if (_entry[1].Length < 2) _entry[1] += key;
        else return;
        Sfx.Flat("key_beep", -10f, 1f + 0.02f * (key[0] - '0'));
    }

    void Try()
    {
        if (_entry[0] == Code.First && _entry[1] == Code.Second)
        {
            _right = 1.1f;
            Sfx.Flat("key_beep", -8f, 1.5f);
            return;
        }
        _wrong = 0.7f;
        Sfx.Flat("key_wrong", -6f);
        Game.Hud.Flash(_entry[0].Length < 2 || _entry[1].Length < 2 ? "It wants two numbers, of two figures each." : "The pad considers it, and refuses.");
        _entry[0] = _entry[1] = "";
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if (_wrong > 0) _wrong -= (float)delta;
        if (_right > 0 && (_right -= (float)delta) <= 0) Game.Main.CodeAccepted();
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseMotion mm)
        {
            _hover = -1;
            for (int i = 0; i < 12; i++) if (_rects[i].HasPoint(mm.Position)) _hover = i;
        }
        else if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb)
        {
            for (int i = 0; i < 12; i++)
                if (_rects[i].HasPoint(mb.Position)) Press(i == 9 ? "back" : i == 11 ? "enter" : Keys[i]);
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        var size = Size;
        DrawRect(new Rect2(Vector2.Zero, size), new Color(0, 0, 0, 0.82f));
        float h = size.Y * 0.72f, w = h * 0.62f;
        var box = new Rect2((size.X - w) / 2, (size.Y - h) / 2 - size.Y * 0.02f, w, h);
        DrawRect(box, new Color(0.10f, 0.105f, 0.11f));
        DrawRect(box.Grow(-w * 0.03f), new Color(0.065f, 0.07f, 0.072f));
        DrawRect(box, new Color(0.02f, 0.02f, 0.02f), false, 4f);

        // the two windows, and the break between them
        float wy = box.Position.Y + h * 0.07f, wh = h * 0.16f, ww = w * 0.34f;
        var green = _wrong > 0 ? new Color(0.95f, 0.15f, 0.08f) : _right > 0 ? new Color(0.5f, 1f, 0.55f) : new Color(0.35f, 0.85f, 0.45f);
        for (int k = 0; k < 2; k++)
        {
            var win = new Rect2(box.Position.X + w * (k == 0 ? 0.11f : 0.55f), wy, ww, wh);
            DrawRect(win, new Color(0.01f, 0.03f, 0.015f));
            DrawRect(win, new Color(0.18f, 0.19f, 0.18f), false, 2f);
            string shown = _entry[k].PadRight(2, '_');
            int px = (int)(wh * 0.74f);
            DrawString(_font, new Vector2(win.Position.X, win.Position.Y + wh * 0.78f), $"{shown[0]} {shown[1]}", HorizontalAlignment.Center, ww, px, green);
        }
        DrawRect(new Rect2(box.Position.X + w * 0.47f, wy + wh * 0.46f, w * 0.06f, wh * 0.08f), new Color(0.55f, 0.57f, 0.52f));

        // the keys
        float gx = box.Position.X + w * 0.13f, gy = box.Position.Y + h * 0.30f, kw = w * 0.21f, kh = h * 0.125f, gap = w * 0.055f, vgap = h * 0.03f;
        for (int i = 0; i < 12; i++)
        {
            var r = new Rect2(gx + (i % 3) * (kw + gap), gy + (i / 3) * (kh + vgap), kw, kh);
            _rects[i] = r;
            DrawRect(r, i == _hover ? new Color(0.30f, 0.31f, 0.29f) : new Color(0.17f, 0.18f, 0.17f));
            DrawRect(r, new Color(0.02f, 0.02f, 0.02f), false, 2f);
            DrawString(_font, new Vector2(r.Position.X, r.Position.Y + kh * 0.70f), Keys[i], HorizontalAlignment.Center, kw, (int)(kh * 0.55f), new Color(0.80f, 0.82f, 0.76f));
        }
        DrawString(_font, new Vector2(0, box.End.Y + size.Y * 0.055f), "click the keys, or type      \u00b7      Enter   try it      \u00b7      E   step back", HorizontalAlignment.Center, size.X, 16, new Color(0.55f, 0.57f, 0.52f));
    }
}
