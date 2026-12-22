using System.Collections.Generic;
using Godot;

namespace Nothing;

public interface IInteractable
{
    string Prompt { get; }
    void Interact(Player player);
}

/// <summary>A physics body that forwards the player's "use" key to something else.</summary>
public partial class InteractBody : StaticBody3D
{
    public IInteractable Target;
}

/// <summary>The Blender-built model kit (assets/kit.glb): every piece is looked up by object name.</summary>
public static class Kit
{
    static readonly Dictionary<string, Mesh> Meshes = new();
    public static StandardMaterial3D TubeOff;

    public static void Load()
    {
        var root = GD.Load<PackedScene>("res://assets/kit.glb").Instantiate<Node3D>();
        foreach (var n in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mi = (MeshInstance3D)n;
            Meshes[mi.Name] = mi.Mesh;
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                if (mi.Mesh.SurfaceGetMaterial(i) is BaseMaterial3D m)
                {
                    m.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
                    if (m.ResourceName == "pilot")
                    {
                        m.EmissionEnabled = true;
                        m.Emission = new Color(1.0f, 0.55f, 0.14f);
                        m.EmissionEnergyMultiplier = 3.0f;
                    }
                    if (m.ResourceName.StartsWith("led_"))
                    {
                        m.EmissionEnabled = true;
                        m.Emission = m.AlbedoColor;
                        m.EmissionEnergyMultiplier = 3.5f;
                    }
                    if (m.ResourceName == "tube")
                    {
                        m.EmissionEnabled = true;
                        m.Emission = new Color(0.80f, 1.0f, 0.84f);
                        m.EmissionEnergyMultiplier = 3.2f;
                    }
                }
            }
        }
        root.Free();
        TubeOff = new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.17f, 0.16f), Roughness = 0.35f };
        GD.Print($"Kit: {Meshes.Count} pieces");
    }

    public static Mesh Mesh(string name)
    {
        if (Meshes.TryGetValue(name, out var m)) return m;
        GD.PushError($"Kit piece missing: {name}");
        return new BoxMesh { Size = Vector3.One * 0.2f };
    }

    public static MeshInstance3D Make(string name, bool shadows = true)
    {
        return new MeshInstance3D
        {
            Mesh = Mesh(name),
            CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    public static int SurfaceOf(string mesh, string material)
    {
        var m = Mesh(mesh);
        for (int i = 0; i < m.GetSurfaceCount(); i++)
            if (m.SurfaceGetMaterial(i)?.ResourceName == material) return i;
        return -1;
    }
}

/// <summary>One-shot sounds. Everything positional goes through the reverberant "World" bus.</summary>
public static class Sfx
{
    static readonly Dictionary<string, AudioStream> Cache = new();
    public static Node Holder;

    public static AudioStream Get(string name)
    {
        if (!Cache.TryGetValue(name, out var s))
        {
            s = GD.Load<AudioStream>($"res://assets/audio/{name}.wav");
            Cache[name] = s;
        }
        return s;
    }

    public static AudioStream Loop(string name)
    {
        var s = (AudioStreamWav)Get(name);
        s.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        s.LoopBegin = 0;
        s.LoopEnd = (int)(s.GetLength() * s.MixRate);
        return s;
    }

    public static string Pick(string prefix, int count) => $"{prefix}_{GD.RandRange(1, count)}";

    public static AudioStreamPlayer3D At(Vector3 pos, string name, float db = 0f, float pitch = 1f, float unit = 9f, float cutoff = 5000f)
    {
        var p = new AudioStreamPlayer3D
        {
            Stream = Get(name), VolumeDb = db, PitchScale = pitch, Bus = "World",
            UnitSize = unit, MaxDistance = 90f, AttenuationFilterCutoffHz = cutoff,
            AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
        };
        Holder.AddChild(p);
        p.GlobalPosition = pos;
        p.Finished += p.QueueFree;
        p.Play();
        return p;
    }

    public static void Flat(string name, float db = 0f, float pitch = 1f, string bus = "Master")
    {
        var p = new AudioStreamPlayer { Stream = Get(name), VolumeDb = db, PitchScale = pitch, Bus = bus };
        Holder.AddChild(p);
        p.Finished += p.QueueFree;
        p.Play();
    }
}
