using System.Collections.Generic;
using Godot;

namespace Nothing;

/// <summary>
/// The six circuits that leave the breaker box on level -10. Each is a cable of its own colour,
/// run along the hall ceilings to whatever it feeds. Two of them feed the lasers across the
/// stair down to -11, and both have to be off before the stair is clear.
/// </summary>
public static class Power
{
    public const int Lights = 0, LaserA = 1, Pumps = 2, Turrets = 3, LaserB = 4, Kennels = 5, Count = 6;

    /// <summary>Cable colours, the same as the cable_N materials in art/build_kit.py.</summary>
    public static readonly Color[] Colours =
    {
        new(0.55f, 0.03f, 0.02f), new(0.75f, 0.55f, 0.03f), new(0.04f, 0.14f, 0.60f),
        new(0.04f, 0.38f, 0.09f), new(0.75f, 0.75f, 0.70f), new(0.33f, 0.07f, 0.50f),
    };

    /// <summary>Which circuit each breaker switches, left to right. Inside the box the wires cross.</summary>
    public static readonly int[] BoxOrder = { 4, 0, 5, 1, 2, 3 };
    public static readonly float[] LaserHeights = { 0.35f, 0.80f, 1.25f, 1.70f, 2.15f };

    public static readonly Vector3I BoxCell = new(17, 10, 1);
    public static readonly Vector3I GateCell = new(20, 24, 1);
    /// <summary>Where each circuit's cable ends.</summary>
    public static readonly Vector3I[] Ends = { new(28, 3, 1), GateCell, new(20, 10, 1), new(9, 12, 1), GateCell, new(8, 7, 1) };

    public const float CableY = 2.66f;
    public static float Lane(int circuit) => (circuit - 2.5f) * 0.05f;

    static readonly StandardMaterial3D[] Mats = new StandardMaterial3D[Count + 1];
    static CylinderMesh _wire;

    /// <summary>A length of cable between two points (circuit Count is the dark steel of the hangers).</summary>
    public static void Wire(Node3D parent, int circuit, Vector3 a, Vector3 b, uint layer, float radius = 0.011f)
    {
        _wire ??= new CylinderMesh { TopRadius = 1, BottomRadius = 1, Height = 1, RadialSegments = 6, Rings = 1 };
        Mats[circuit] ??= new StandardMaterial3D
        {
            AlbedoColor = circuit < Count ? Colours[circuit] : new Color(0.03f, 0.03f, 0.035f),
            Roughness = 0.55f, Metallic = circuit < Count ? 0 : 0.8f,
        };
        var d = b - a;
        float len = d.Length();
        if (len < 0.001f) return;
        var y = d / len;
        var x = y.Cross(Mathf.Abs(y.Y) < 0.99f ? Vector3.Up : Vector3.Right).Normalized();
        var z = x.Cross(y);
        parent.AddChild(new MeshInstance3D
        {
            Mesh = _wire, MaterialOverride = Mats[circuit], Layers = layer,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Transform = new Transform3D(new Basis(x * radius, y * len, z * radius), (a + b) / 2),
        });
    }
}

/// <summary>The cabinet on the pump room wall. Using it opens the panel; the handles show the state.</summary>
public partial class BreakerBox : Node3D, IInteractable
{
    public uint Layer = 4;
    readonly Node3D[] _handles = new Node3D[Power.Count];

    public string Prompt => "Open the breaker box";

    public override void _Ready()
    {
        var box = Kit.Make("breaker_box");
        box.Layers = Layer;
        AddChild(box);
        for (int i = 0; i < Power.Count; i++)
        {
            var h = Kit.Make("breaker_handle", false);
            h.Layers = Layer;
            _handles[i] = new Node3D { Position = new Vector3((2.5f - i) * 0.082f, -0.06f, -0.105f) };   // breaker 1 is on the left as you face it
            _handles[i].AddChild(h);
            AddChild(_handles[i]);
        }
        var body = new InteractBody { CollisionLayer = 2, CollisionMask = 0, Target = this };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.7f, 0.95f, 0.3f) }, Position = new Vector3(0, 0, -0.12f) });
        AddChild(body);
        // a pilot lamp, so that it can be found in the dark
        AddChild(new OmniLight3D
        {
            Position = new Vector3(0.2f, 0.34f, -0.25f), LightColor = new Color(0.3f, 1f, 0.4f), LightEnergy = 0.22f, OmniRange = 2.4f,
            LightCullMask = Layer | World.HandLayer,
        });
        World.I.Box = this;
        Refresh();
    }

    public override void _ExitTree()
    {
        if (World.I != null && World.I.Box == this) World.I.Box = null;
    }

    public void Refresh()
    {
        for (int i = 0; i < Power.Count; i++)
            _handles[i].Rotation = new Vector3(World.I.Breakers[Power.BoxOrder[i]] ? 0.5f : -0.5f, 0, 0);
    }

    public void Interact(Player player) => Game.Main.OpenPanel();
}

/// <summary>
/// Five beams across the head of the stair. Three are on one circuit and two on the other.
/// While any of them burns you cannot pass, and it hurts to try.
/// </summary>
public partial class LaserGate : Node3D
{
    public uint Layer = 4;
    readonly MeshInstance3D[] _beams = new MeshInstance3D[5];
    readonly OmniLight3D[] _glow = new OmniLight3D[2];
    CollisionShape3D _wall;
    AudioStreamPlayer3D _hum;
    float _burn, _age;

    public bool Blocking => World.I.Breakers[Power.LaserA] || World.I.Breakers[Power.LaserB];

    public override void _Ready()
    {
        foreach (float side in new[] { -1f, 1f })
        {
            var post = Kit.Make("laser_post");
            post.Layers = Layer;
            post.Position = new Vector3(0, 0, side * 1.33f);
            post.Rotation = new Vector3(0, side < 0 ? Mathf.Pi : 0, 0);   // lenses face across the hall
            AddChild(post);
        }
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1, 0.10f, 0.06f),
            EmissionEnabled = true, Emission = new Color(1, 0.08f, 0.04f), EmissionEnergyMultiplier = 6f, DisableFog = true,
        };
        var beam = new CylinderMesh { TopRadius = 0.006f, BottomRadius = 0.006f, Height = 2.50f, RadialSegments = 6, Rings = 1, Material = mat };
        for (int i = 0; i < 5; i++)
        {
            _beams[i] = new MeshInstance3D
            {
                Mesh = beam, Position = new Vector3(0, Power.LaserHeights[i], 0), Rotation = new Vector3(Mathf.Pi / 2, 0, 0),
                Layers = Layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(_beams[i]);
        }
        for (int k = 0; k < 2; k++)
        {
            _glow[k] = new OmniLight3D
            {
                Position = new Vector3(0, k == 0 ? 1.25f : 1.0f, k == 0 ? -0.4f : 0.4f), LightColor = new Color(1, 0.08f, 0.04f), LightEnergy = 0.9f,
                OmniRange = 6f, LightCullMask = Layer | World.HandLayer, LightVolumetricFogEnergy = 2.5f,
            };
            AddChild(_glow[k]);
        }
        // the player (and only the player) cannot walk through
        var barrier = new StaticBody3D { CollisionLayer = 16, CollisionMask = 0 };
        _wall = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.14f, 2.6f, 2.76f) }, Position = new Vector3(0, 1.3f, 0) };
        barrier.AddChild(_wall);
        AddChild(barrier);
        _hum = new AudioStreamPlayer3D { Stream = Sfx.Loop("laser_loop"), Bus = "World", VolumeDb = -8f, UnitSize = 5f, MaxDistance = 30f };
        AddChild(_hum);
        World.I.Gate = this;
        Refresh();
    }

    public override void _ExitTree()
    {
        if (World.I != null && World.I.Gate == this) World.I.Gate = null;
    }

    public void Refresh()
    {
        bool a = World.I.Breakers[Power.LaserA], b = World.I.Breakers[Power.LaserB];
        for (int i = 0; i < 5; i++) _beams[i].Visible = i % 2 == 0 ? a : b;
        _glow[0].Visible = a;
        _glow[1].Visible = b;
        _wall.SetDeferred(CollisionShape3D.PropertyName.Disabled, !(a || b));
        if (a || b)
        {
            _hum.VolumeDb = a && b ? -8f : -14f;
            _hum.PitchScale = a && b ? 1f : 0.84f;
            if (!_hum.Playing && _hum.IsInsideTree()) _hum.Play();
        }
        else _hum.Stop();
    }

    public override void _Process(double delta)
    {
        if (World.I == null) return;   // the game it belonged to is being put away
        float dt = (float)delta;
        _age += dt;
        if (!Blocking) return;
        float flicker = 0.85f + 0.15f * Mathf.Sin(_age * 37f) * Mathf.Sin(_age * 5.3f);
        _glow[0].LightEnergy = 0.9f * flicker;
        _glow[1].LightEnergy = 0.9f * (1.7f - flicker);
        var player = Player.I;
        _burn -= dt;
        if (player == null || _burn > 0 || Game.State == GameState.Menu) return;
        var p = ToLocal(player.GlobalPosition);
        if (Mathf.Abs(p.X) < 0.62f && Mathf.Abs(p.Z) < 1.5f && p.Y > -0.5f && p.Y < 2.6f)
        {
            _burn = 0.4f;
            Sfx.At(GlobalPosition + Vector3.Up * 1.2f, Sfx.Pick("zap", 2), 0f, (float)GD.RandRange(0.92, 1.08), 8f);
            Game.Main.Hurt(15, GlobalPosition);
        }
    }
}

/// <summary>The inside of the breaker box: six wires come in at the top, cross, and end at six breakers.</summary>
public partial class PanelView : Control
{
    readonly Font _font = Hud.Serif;
    readonly Font _italic = new SystemFont { FontNames = new[] { "Georgia", "Times New Roman", "serif" }, FontItalic = true };

    public override void _Process(double delta)
    {
        if (Visible) QueueRedraw();
    }

    public override void _Draw()
    {
        var world = World.I;
        if (world == null) return;
        var size = Size;
        DrawRect(new Rect2(Vector2.Zero, size), new Color(0, 0, 0, 0.82f));
        float h = size.Y * 0.74f, w = h * 0.86f;
        var box = new Rect2((size.X - w) / 2, (size.Y - h) / 2 - size.Y * 0.02f, w, h);
        DrawRect(box, new Color(0.115f, 0.135f, 0.12f));
        DrawRect(box.Grow(-w * 0.03f), new Color(0.075f, 0.085f, 0.078f));
        DrawRect(box, new Color(0.02f, 0.02f, 0.02f), false, 4f);

        float top = box.Position.Y + h * 0.07f, rail = box.Position.Y + h * 0.60f;
        float Slot(int i) => box.Position.X + w * (0.14f + 0.144f * i);
        // the gland at the top, where the six cables come in side by side
        DrawRect(new Rect2(Slot(0) - w * 0.05f, box.Position.Y + h * 0.035f, Slot(5) - Slot(0) + w * 0.10f, h * 0.04f), new Color(0.03f, 0.03f, 0.035f));

        // wires, drawn so that the ones that cross really do cross
        for (int pass = 0; pass < Power.Count; pass++)
        {
            int c = (pass * 5 + 2) % Power.Count;
            int j = System.Array.IndexOf(Power.BoxOrder, c);
            var p0 = new Vector2(Slot(c), top);
            var p3 = new Vector2(Slot(j), rail);
            float sway = w * 0.20f * ((c % 2 == 0) ? 1 : -1) * (0.6f + 0.2f * c);
            var p1 = new Vector2(p0.X + sway, top + (rail - top) * 0.40f);
            var p2 = new Vector2(p3.X - sway * 0.8f, top + (rail - top) * 0.62f);
            var pts = new Vector2[41];
            for (int k = 0; k <= 40; k++)
            {
                float t = k / 40f, u = 1 - t;
                pts[k] = u * u * u * p0 + 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * p3;
                pts[k].X = Mathf.Clamp(pts[k].X, box.Position.X + w * 0.06f, box.End.X - w * 0.06f);
            }
            DrawPolyline(pts, new Color(0, 0, 0, 0.9f), w * 0.030f, true);
            var col = Power.Colours[c];
            DrawPolyline(pts, new Color(col.R * 1.25f + 0.04f, col.G * 1.25f + 0.04f, col.B * 1.25f + 0.04f), w * 0.019f, true);
        }

        for (int i = 0; i < Power.Count; i++)
        {
            bool on = world.Breakers[Power.BoxOrder[i]];
            float x = Slot(i), bw = w * 0.092f, bh = h * 0.20f;
            var body = new Rect2(x - bw / 2, rail, bw, bh);
            DrawRect(body, new Color(0.02f, 0.02f, 0.022f));
            DrawRect(body, new Color(0.16f, 0.17f, 0.16f), false, 2f);
            // the handle: up is on
            var handle = new Rect2(x - bw * 0.28f, on ? rail + bh * 0.12f : rail + bh * 0.52f, bw * 0.56f, bh * 0.34f);
            DrawRect(handle, new Color(0.55f, 0.56f, 0.52f));
            DrawRect(new Rect2(handle.Position.X, on ? handle.Position.Y : handle.End.Y - bh * 0.07f, handle.Size.X, bh * 0.07f), on ? new Color(0.9f, 0.12f, 0.06f) : new Color(0.2f, 0.05f, 0.04f));
            int px = (int)(h * 0.045f);
            DrawString(_font, new Vector2(x - bw, rail + bh + px * 1.25f), (i + 1).ToString(), HorizontalAlignment.Center, bw * 2, px, new Color(0.78f, 0.80f, 0.74f));
            DrawString(_font, new Vector2(x - bw, rail + bh + px * 2.3f), on ? "on" : "off", HorizontalAlignment.Center, bw * 2, (int)(px * 0.6f), new Color(0.55f, 0.57f, 0.52f));
        }
        int small = (int)(h * 0.030f);
        DrawString(_italic, new Vector2(box.Position.X, box.End.Y - small * 0.9f), "scratched into the paint:   it is never just the one", HorizontalAlignment.Center, w, small, new Color(0.50f, 0.52f, 0.46f));
        DrawString(_font, new Vector2(0, box.End.Y + size.Y * 0.055f), "1 \u2013 6   throw a breaker      \u00b7      E   close the box", HorizontalAlignment.Center, size.X, 16, new Color(0.55f, 0.57f, 0.52f));
    }
}
