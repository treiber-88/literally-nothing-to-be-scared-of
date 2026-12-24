using System;
using Godot;

namespace Nothing;

/// <summary>
/// Level -17, past the foot of the slide: a main hall, and off it a room lined with computers that are still
/// running, the machines they run on, and the room the elevator is in. On the north wall of the computer room
/// is a screen with a camera on the way in to every one of the twenty-five levels. Most of them show nothing.
/// </summary>
public static class Seventeen
{
    public const int Level = 9;
    /// <summary>The cell whose north wall the west half of the big screen is on: the screen is centred on its east edge.</summary>
    public static readonly Vector3I ScreenCell = new(13, 17, Level);
    /// <summary>Two desks back to back in the middle of the floor.</summary>
    public static readonly Vector3I[] Islands = { new(12, 19, Level), new(15, 19, Level) };
    /// <summary>The desk the book is on, and where on it (measured from the middle of that cell).</summary>
    public static readonly Vector3I BookCell = Islands[1];
    public static readonly Vector3 BookAt = new(-0.50f, 0.748f, 0.50f);
    public static readonly Vector3I BoxCell = new(4, 18, Level);
    /// <summary>The third tripod, at the west end of the big room, looking down it at the door.</summary>
    public static readonly Vector3I TripodCell = new(4, 4, Level);
    /// <summary>Columns in the big room and the guard room: something to stand behind.</summary>
    public static readonly Vector3I[] Columns = { new(9, 3, Level), new(9, 5, Level), new(6, 3, Level), new(6, 5, Level), new(17, 11, Level), new(19, 11, Level) };

    public static bool InBigRoom(Vector3 pos)
    {
        if (Map.LevelOf(pos.Y) != Level) return false;
        var c = Map.CellOf(pos);
        return c.X >= 3 && c.X <= 11 && c.Y >= 2 && c.Y <= 6;
    }

    const int Pictures = 6;
    static readonly StandardMaterial3D[] Glass = new StandardMaterial3D[Pictures];
    static StandardMaterial3D _big;
    static QuadMesh _small, _wide;

    static StandardMaterial3D Lit(string texture, float energy) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = GD.Load<Texture2D>($"res://assets/ui/{texture}.png"),
        AlbedoColor = new Color(energy, energy, energy), TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
    };

    static void Screen(Node3D parent, Mesh mesh, Material mat, Transform3D at, uint layer)
    {
        parent.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Layers = layer, Transform = at, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    /// <summary>What is on the two monitors of a desk and (if there are any) the two screens over it. `at` is the desk: floor, wall face, +Z out.</summary>
    public static void Screens(Node3D parent, Transform3D at, uint layer, int salt, bool above)
    {
        _small ??= new QuadMesh { Size = new Vector2(0.525f, 0.300f) };
        _wide ??= new QuadMesh { Size = new Vector2(0.885f, 0.505f) };
        for (int k = 0; k < (above ? 4 : 2); k++)
        {
            float r = Map.Rand(salt, k, Level, 60);
            if (r < 0.16f) continue;   // this one has gone dark
            int pic = (int)(Map.Rand(salt, k, Level, 61) * Pictures) % Pictures;
            Glass[pic] ??= Lit($"screen_{pic + 1}", 1.15f);
            float side = k % 2 == 0 ? -1 : 1;
            Transform3D local = k < 2
                ? new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(-12 * side)), new Vector3(0.31f * side, 1.085f, 0.26f)).TranslatedLocal(new Vector3(0, 0, 0.0155f))
                : new Transform3D(new Basis(Vector3.Right, Mathf.DegToRad(10)), new Vector3(0.50f * side, 2.0f, 0.07f)).TranslatedLocal(new Vector3(0, 0, 0.0195f));
            Screen(parent, k < 2 ? _small : _wide, Glass[pic], at * local, layer);
        }
    }

    /// <summary>The big one: the picture, the line under it that says how the elevator is, and the light it throws.</summary>
    public static void BigScreen(Node3D parent, Transform3D at, uint layer)
    {
        _big ??= Lit("bigscreen", 1.0f);
        Screen(parent, new QuadMesh { Size = new Vector2(5.6f, 2.0f) }, _big, at * new Transform3D(Basis.Identity, new Vector3(0, 1.65f, 0.0855f)), layer);
        parent.AddChild(new LiftNotice { Layers = layer, Transform = at * new Transform3D(Basis.Identity, new Vector3(1.25f, 0.775f, 0.089f)) });
        parent.AddChild(new OmniLight3D
        {
            Transform = at * new Transform3D(Basis.Identity, new Vector3(0, 1.7f, 1.6f)), LightColor = new Color(0.72f, 0.90f, 0.86f), LightEnergy = 1.1f, OmniRange = 9f,
            OmniAttenuation = 1.1f, LightCullMask = layer | World.HandLayer, ShadowEnabled = true,
        });
    }
}

/// <summary>The line on the big screen that changes: whether the elevator has power.</summary>
public partial class LiftNotice : Label3D
{
    bool? _shown;

    public override void _Ready()
    {
        FontSize = 96;
        PixelSize = 0.0011f;
        OutlineSize = 0;
        Font = new SystemFont { FontNames = new[] { "Consolas", "Menlo", "Courier New", "monospace" }, FontWeight = 700 };
        HorizontalAlignment = HorizontalAlignment.Left;
    }

    public override void _Process(double delta)
    {
        if (_shown == Wiring.Powered) return;
        _shown = Wiring.Powered;
        Text = Wiring.Powered ? "IN SERVICE" : "NO POWER  \u00b7  SEE SUPPLY BOX, LIFT ROOM";
        Modulate = Wiring.Powered ? new Color(0.35f, 1f, 0.5f) : new Color(1f, 0.32f, 0.25f);
    }
}

public partial class World
{
    /// <summary>Everything on -17 and -18 that is not a wall, and the car of the elevator on every level.</summary>
    void FurnishDeep(Node3D node, StaticBody3D body, int cx, int cy, int l, char c, uint layer)
    {
        var key = new Vector3I(cx, cy, l);
        if (c == 'e')
        {
            int stop = Lift.StopAt(key);
            if (stop >= 0) node.AddChild(new Elevator { Stop = stop, Layer = layer, Rotation = new Vector3(0, Lift.Yaw(stop), 0) });
            return;
        }
        if (l != Seventeen.Level) return;

        // a place on a wall of this cell: the floor at the wall face, +Z out into the room
        Transform3D OnWall(int d, float along = 0)
        {
            var n = new Vector3(-Map.Dirs[d].X, 0, -Map.Dirs[d].Y);
            var basis = new Basis(Vector3.Up, Mathf.Atan2(n.X, n.Z));
            return new Transform3D(basis, -n * (Half - 0.12f) + basis.X * along);
        }
        void Put(string piece, Transform3D at, Vector3 box, float depth)
        {
            var m = Kit.Make(piece);
            m.Layers = layer;
            m.Transform = at;
            node.AddChild(m);
            if (box != Vector3.Zero)
                body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = box }, Transform = at.TranslatedLocal(new Vector3(0, box.Y / 2, depth)) });
        }
        void Desk(Transform3D at, int salt, bool above, int slot)
        {
            // every desk in the room is a workstation with a number, and can be sat at
            int number = Stations.Number(cx, cy, slot);
            if (number > 0)
            {
                var plate = new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3(0.17f, 0.085f, 0.012f), Material = new StandardMaterial3D { AlbedoColor = new Color(0.74f, 0.72f, 0.64f), Roughness = 0.6f } },
                    Layers = layer, Transform = at.TranslatedLocal(new Vector3(0, 1.31f, 0.262f)),
                };
                node.AddChild(plate);
                plate.AddChild(new Label3D
                {
                    Text = number.ToString("00"), FontSize = 64, PixelSize = 0.001f, Modulate = new Color(0.06f, 0.06f, 0.06f), OutlineSize = 0, Layers = layer, Font = Terminal.Mono,
                    Position = new Vector3(0, 0, 0.0065f),
                });
                var use = new InteractBody { CollisionLayer = 2, CollisionMask = 0, Target = new Station { Number = number }, Transform = at };
                use.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.25f, 0.44f, 0.14f) }, Position = new Vector3(0, 1.10f, 0.26f) });
                node.AddChild(use);
            }
            Put("pc_desk", at, new Vector3(1.6f, 0.76f, 0.75f), 0.375f);
            if (above) Put("wall_screens", at, Vector3.Zero, 0);
            Seventeen.Screens(node, at, layer, salt, above);
            if (Map.Rand(cx, cy, l, 40 + salt % 7) < 0.7f && key != Seventeen.BookCell)   // (nothing in the way of the desk with the book on it)
            {
                var chair = at.TranslatedLocal(new Vector3((Map.Rand(cx, cy, l, 41 + salt) - 0.5f) * 0.5f, 0, 1.15f + 0.3f * Map.Rand(cx, cy, l, 42 + salt)));
                chair.Basis = chair.Basis.Rotated(Vector3.Up, (Map.Rand(cx, cy, l, 43 + salt) - 0.5f) * 2.4f);
                Put("office_chair", chair, new Vector3(0.5f, 0.9f, 0.5f), 0);
            }
            node.AddChild(new OmniLight3D
            {
                Transform = at.TranslatedLocal(new Vector3(0, 1.25f, 0.75f)), LightColor = new Color(0.55f, 0.78f, 0.95f), LightEnergy = 0.42f, OmniRange = 3.2f,
                OmniAttenuation = 1.4f, LightCullMask = layer | HandLayer,
            });
        }

        if (c == 'm')
        {
            bool north = Map.EdgeBetween(cx, cy, l, 0) == Map.Edge.Wall, south = Map.EdgeBetween(cx, cy, l, 2) == Map.Edge.Wall;
            bool screenWall = north && (cx == Seventeen.ScreenCell.X || cx == Seventeen.ScreenCell.X + 1);
            for (int d = 0; d < 4; d++)
            {
                if (Map.EdgeBetween(cx, cy, l, d) != Map.Edge.Wall) continue;
                if (d == 0 && screenWall)
                {
                    if (key != Seventeen.ScreenCell) continue;
                    var at = OnWall(0, Half);
                    Put("big_screen", at, Vector3.Zero, 0);
                    Seventeen.BigScreen(node, at, layer);
                }
                else if (d % 2 == 1 && (north || south))
                    // a corner: the desk has the other wall, and a rack stands on this one, clear of it
                    Put("server_rack", OnWall(d, (d == 1) == north ? 0.75f : -0.75f), new Vector3(0.62f, 2.04f, 0.97f), 0.485f);
                else Desk(OnWall(d), cx * 4 + d, true, d);
            }
            if (Array.IndexOf(Seventeen.Islands, key) >= 0)
            {
                Desk(new Transform3D(Basis.Identity, Vector3.Zero), cx * 4 + 9, false, 4);
                Desk(new Transform3D(new Basis(Vector3.Up, Mathf.Pi), Vector3.Zero), cx * 4 + 10, false, 5);
            }
            if (key == new Vector3I(12, 18, l) || key == new Vector3I(15, 18, l))
                node.AddChild(new Lamp { State = cx == 12 ? 1 : 2, Mask = layer, Position = new Vector3(0, 3, 0) });
            if (key == new Vector3I(13, 19, l))
                node.AddChild(new AudioStreamPlayer3D { Stream = Sfx.Loop("server_hum"), Bus = "World", VolumeDb = -16f, UnitSize = 5f, MaxDistance = 22f, Autoplay = true, Position = new Vector3(1.5f, 1.2f, 0) });
        }
        else if (c == 's')
        {
            // racks along every wall but the one with the door in it
            for (int d = 0; d < 4; d++)
            {
                if (d == 2 || Map.EdgeBetween(cx, cy, l, d) != Map.Edge.Wall) continue;
                bool corner = d % 2 == 1 && Map.EdgeBetween(cx, cy, l, 0) == Map.Edge.Wall;
                foreach (float along in corner ? new[] { 0.8f * (d == 1 ? 1 : -1) } : new[] { -0.95f, -0.32f, 0.32f, 0.95f })
                    Put("server_rack", OnWall(d, along), new Vector3(0.62f, 2.04f, 0.97f), 0.485f);
            }
            if (key == new Vector3I(21, 18, l))
            {
                node.AddChild(new OmniLight3D { Position = new Vector3(0, 2.4f, 0.5f), LightColor = new Color(0.35f, 0.55f, 1f), LightEnergy = 0.9f, OmniRange = 9f, LightCullMask = layer | HandLayer, ShadowEnabled = true });
                node.AddChild(new AudioStreamPlayer3D { Stream = Sfx.Loop("server_hum"), Bus = "World", VolumeDb = -7f, UnitSize = 6f, MaxDistance = 30f, Autoplay = true, Position = new Vector3(0, 1.2f, 0) });
            }
            if (key == new Vector3I(21, 20, l)) node.AddChild(new Lamp { State = 1, Mask = layer, Position = new Vector3(0, 3, 0) });
        }
        else if (c == 'l')
        {
            if (key == new Vector3I(5, 18, l)) node.AddChild(new Lamp { State = 0, Mask = layer, Position = new Vector3(0, 3, 0) });
            if (key == new Vector3I(6, 20, l)) node.AddChild(new Lamp { State = 1, Mask = layer, Position = new Vector3(0, 3, 0) });
            if (key == Seventeen.BoxCell) node.AddChild(new WiringBox { Layer = layer, Transform = OnWall(3) });
        }
    }
}
