using Godot;

namespace Nothing;

/// <summary>What is behind the title screen: an interview room on -9, with nobody in it, and a camera that will not keep still.</summary>
public partial class Backdrop : Node3D
{
    /// <summary>Where the camera stands, and which way it faces to begin with (degrees: 0 north, -90 east).</summary>
    static readonly Vector3 Eye = Map.Center(8, 10, 0) + new Vector3(1.0f, 1.62f, 1.0f);
    const float Yaw = -13f, Pitch = 0f;

    /// <summary>How far round to the right it goes before it comes back, and how long there and back takes.</summary>
    const float Sweep = 75f, Period = 150f;
    /// <summary>It also slides to its right as it turns, so that near things pass in front of far ones.</summary>
    const float Slide = 0.6f;

    Camera3D _cam;
    World _world;
    float _time;

    public override void _Ready()
    {
        _world = new World();
        AddChild(_world);
        _world.UpdateAround(Eye, true);
        _cam = new Camera3D
        {
            Fov = 72, Near = 0.04f, Far = 70, Current = true,
            Attributes = new CameraAttributesPractical { DofBlurFarDistance = 0.7f, DofBlurFarTransition = 0.6f, DofBlurAmount = 0.11f },
        };
        AddChild(_cam);
        Pose();
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        Pose();
    }

    void Pose()
    {
        // eases out of the opening view, round to the right, and back again
        float k = 0.5f - 0.5f * Mathf.Cos(Mathf.Tau * _time / Period);
        float yaw = Mathf.DegToRad(Yaw);
        var right = new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));
        _cam.Position = Eye + right * (Slide * k) + Vector3.Up * (0.012f * Mathf.Sin(_time * 0.9f));
        _cam.Rotation = new Vector3(Mathf.DegToRad(Pitch), yaw - Mathf.DegToRad(Sweep) * k, 0);
    }
}
