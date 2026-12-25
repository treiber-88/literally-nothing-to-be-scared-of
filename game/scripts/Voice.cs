using System;
using System.Collections.Generic;
using Godot;

namespace Nothing;

/// <summary>
/// Talking to each other. While V is held, what the microphone hears (whichever one Windows, or the Multiplayer
/// menu, has chosen: the one built into the computer, or one plugged in) is cut down to 16 kHz, one channel and
/// eight bits a sample, and sent to everybody. They hear it coming from where the speaker is standing.
/// </summary>
public partial class Net
{
    public const int VoiceRate = 16000;
    const string MicBus = "Mic";
    /// <summary>The most kept if the machine falls behind, and the most in one packet (anything larger than a packet can hold is apt to be lost).</summary>
    const int MostVoice = 6000, Piece = 960;

    void SendVoice(byte[] all)
    {
        for (int at = 0; at < all.Length; at += Piece)
            Rpc(nameof(Voice), all.AsSpan(at, System.Math.Min(Piece, all.Length - at)).ToArray());
    }

    AudioStreamPlayer _mic;
    AudioEffectCapture _capture;
    readonly List<byte> _spoken = new();
    float _acc, _phase, _held;
    int _n;
    bool _warned;
    /// <summary>For the self-test: pieces of somebody's voice that arrived, and samples the microphone has given.</summary>
    public int VoiceHeard, MicFrames;
    /// <summary>The key is down and the microphone is being sent.</summary>
    public bool Talking { get; private set; }
    /// <summary>For the self-test: as if V were held.</summary>
    public bool ForceTalk;

    /// <summary>The microphone the player picked in the menu ("Default" is whatever Windows uses). Kept between games.</summary>
    public static string MicDevice
    {
        get => AudioServer.InputDevice;
        set
        {
            AudioServer.InputDevice = value;
            using var f = FileAccess.Open("user://microphone.txt", FileAccess.ModeFlags.Write);
            f?.StoreString(value);
        }
    }

    /// <summary>The next microphone in the list, coming round again after the last.</summary>
    public static string NextMic()
    {
        var all = AudioServer.GetInputDeviceList();
        if (all.Length == 0) return MicDevice;
        int i = System.Array.IndexOf(all, MicDevice);
        MicDevice = all[(i + 1) % all.Length];
        return MicDevice;
    }

    void SetupVoice()
    {
        if (FileAccess.FileExists("user://microphone.txt"))
        {
            using var f = FileAccess.Open("user://microphone.txt", FileAccess.ModeFlags.Read);
            string want = f?.GetAsText().Trim() ?? "";
            if (System.Array.IndexOf(AudioServer.GetInputDeviceList(), want) >= 0) AudioServer.InputDevice = want;
        }
        // a bus nobody hears, with something on it that keeps what goes through
        if (AudioServer.GetBusIndex(MicBus) < 0)
        {
            AudioServer.AddBus();
            int i = AudioServer.BusCount - 1;
            AudioServer.SetBusName(i, MicBus);
            AudioServer.SetBusMute(i, true);
            AudioServer.AddBusEffect(i, new AudioEffectCapture { BufferLength = 0.5f });
        }
        int bus = AudioServer.GetBusIndex(MicBus);
        _capture = (AudioEffectCapture)AudioServer.GetBusEffect(bus, 0);
        _mic = new AudioStreamPlayer { Stream = new AudioStreamMicrophone(), Bus = MicBus };
        AddChild(_mic);
    }

    static bool MayTalk => Game.State is not (GameState.Menu or GameState.Board or GameState.Computer or GameState.Station or GameState.Wiring or GameState.Feed or GameState.Ending);

    void RunVoice(float dt)
    {
        // the microphone is only open while there is a multiplayer game going on
        bool open = Online && Game.Main.Session != null;
        if (open != _mic.Playing)
        {
            if (open) _mic.Play();
            else _mic.Stop();
            _capture.ClearBuffer();
        }
        bool talk = open && (ForceTalk || (MayTalk && Input.IsPhysicalKeyPressed(Key.V) && !Game.Main.MenuOpen));
        if (talk != Talking)
        {
            Talking = talk;
            _held = 0;
            _warned = false;
            Game.Hud?.SetTalking(talk);
        }
        if (!open) return;
        int have = _capture.GetFramesAvailable();
        if (!talk)
        {
            if (have > 0) _capture.ClearBuffer();
            return;
        }
        _held += dt;
        if (have > 0)
        {
            MicFrames += have;
            float rate = AudioServer.GetMixRate();
            foreach (var s in _capture.GetBuffer(have))
            {
                _acc += (s.X + s.Y) * 0.5f;
                _n++;
                _phase += VoiceRate;
                if (_phase < rate) continue;
                _phase -= rate;
                _spoken.Add(Squeeze(_acc / _n));
                _acc = 0;
                _n = 0;
            }
        }
        else if (_held > 1.5f && MicFrames == 0 && !_warned)
        {
            _warned = true;
            Game.Hud?.Say("Nothing is coming from the microphone. Check that one is plugged in or switched on, and that Windows lets desktop apps use it (Settings, Privacy, Microphone).");
        }
        if (_spoken.Count == 0) return;
        if (_spoken.Count > MostVoice) _spoken.RemoveRange(0, _spoken.Count - MostVoice);
        if (PeerCount > 0) SendVoice(_spoken.ToArray());
        _spoken.Clear();
    }

    /// <summary>For the self-test: a quarter of a second of a note, sent as if it had been said.</summary>
    public void SendTone()
    {
        var tone = new byte[VoiceRate / 4];
        for (int i = 0; i < tone.Length; i++) tone[i] = Squeeze(0.4f * Mathf.Sin(Mathf.Tau * 440f * i / VoiceRate));
        SendVoice(tone);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 1)]   // on a channel of its own, and none of it thrown away
    void Voice(byte[] sound)
    {
        if (sound == null || sound.Length == 0 || sound.Length > Piece) return;
        VoiceHeard++;
        if (Mates.TryGetValue(Multiplayer.GetRemoteSenderId(), out var mate) && IsInstanceValid(mate)) mate.Hear(sound);
    }

    // eight bits a sample, with the quiet end of the scale given most of the room (the telephone's way of doing it)
    public static byte Squeeze(float s)
    {
        s = Mathf.Clamp(s * 1.6f, -1, 1);
        float y = Mathf.Log(1 + 255 * Mathf.Abs(s)) / Mathf.Log(256);
        return (byte)(128 + Mathf.RoundToInt(Mathf.Sign(s) * y * 127));
    }

    public static float Unsqueeze(byte b)
    {
        float y = (b - 128) / 127f;
        return Mathf.Sign(y) * (Mathf.Pow(256, Mathf.Abs(y)) - 1) / 255f;
    }
}
