using System;
using System.Text;
using System.Threading.Tasks;
using Godot;

namespace Nothing;

/// <summary>
/// Two things that let a game be joined from another house. The host's copy asks its own router (UPnP) to let the
/// game's port through, and to say what address the house has on the internet, so that nobody has to set the router
/// by hand. And the host may set a password: a copy that does not send the same one is not let in.
/// </summary>
public partial class Net
{
    public const int PasswordLength = 32;
    static string _password;

    /// <summary>The password of the game being started, or of the one being joined. Empty: none.</summary>
    public static string Password
    {
        get
        {
            if (_password != null) return _password;
            _password = "";
            if (FileAccess.FileExists("user://password.txt"))
            {
                using var f = FileAccess.Open("user://password.txt", FileAccess.ModeFlags.Read);
                _password = Clean(f?.GetAsText() ?? "", PasswordLength);
            }
            return _password;
        }
        set
        {
            _password = Clean(value, PasswordLength);
            if (Game.Main != null && Game.Main.Testing) return;
            using var f = FileAccess.Open("user://password.txt", FileAccess.ModeFlags.Write);
            f?.StoreString(_password);
        }
    }

    // ------------------------------------------------------------------ the password
    static readonly byte[] Yes = { 1 }, No = { 0 };

    void SetupDoorman()
    {
        if (Multiplayer is not SceneMultiplayer sm) return;
        sm.AuthCallback = Callable.From<int, byte[]>(Knock);
        sm.PeerAuthenticating += id =>
        {
            // whoever is joining says the password as soon as there is somebody to say it to
            if (!Multiplayer.IsServer()) sm.SendAuth((int)id, Encoding.UTF8.GetBytes("pw:" + Password));
        };
    }

    void Knock(int id, byte[] data)
    {
        if (Multiplayer is not SceneMultiplayer sm) return;
        if (Multiplayer.IsServer())
        {
            bool right = Encoding.UTF8.GetString(data ?? Array.Empty<byte>()) == "pw:" + Password;
            sm.SendAuth(id, right ? Yes : No);
            if (right) sm.CompleteAuth(id);
            else Refused++;   // (and it is dropped when its time to answer runs out)
            return;
        }
        if (data != null && data.Length == 1 && data[0] == 1)
        {
            sm.CompleteAuth(id);
            return;
        }
        Close();
        Game.Main.ToMenu("That game has a password, and it is not the one you typed.");
    }

    /// <summary>How many have been turned away at the door (for the self-test).</summary>
    public int Refused;

    // ------------------------------------------------------------------ the router
    public enum RouterState { Idle, Asking, Open, Shared, Failed }
    public RouterState Router;
    /// <summary>The address of the house on the internet, as its router gives it.</summary>
    public string PublicAddress = "";
    Upnp _upnp;
    int _asked;
    volatile string _answer;

    /// <summary>Asks the router, on another thread (it takes a couple of seconds), to let the port through.</summary>
    void OpenRouter()
    {
        Router = RouterState.Asking;
        PublicAddress = "";
        int asked = ++_asked;
        Task.Run(() =>
        {
            string answer = "!";
            Upnp upnp = null;
            try
            {
                upnp = new Upnp();
                if (upnp.Discover(2000, 2, "InternetGatewayDevice") == (int)Upnp.UpnpResult.Success && upnp.GetGateway() != null && upnp.GetGateway().IsValidGateway()
                    && upnp.AddPortMapping(Port, Port, "Literally Nothing To Be Scared Of", "UDP", 0) == (int)Upnp.UpnpResult.Success)
                    answer = upnp.QueryExternalAddress() ?? "";
            }
            catch (Exception)
            {
                answer = "!";
            }
            if (asked != _asked)
            {
                // the game was closed again while the router was thinking
                if (answer != "!") try { upnp.DeletePortMapping(Port, "UDP"); } catch (Exception) { }
                return;
            }
            if (answer != "!") _upnp = upnp;
            _answer = answer;
        });
    }

    void CloseRouter()
    {
        _asked++;
        _answer = null;
        Router = RouterState.Idle;
        PublicAddress = "";
        var upnp = _upnp;
        _upnp = null;
        if (upnp != null) Task.Run(() => { try { upnp.DeletePortMapping(Port, "UDP"); } catch (Exception) { } });
    }

    /// <summary>An address that only means something inside a house, or inside an internet provider.</summary>
    static bool Private(string a)
    {
        var p = a.Split('.');
        if (p.Length != 4 || !int.TryParse(p[0], out int a0) || !int.TryParse(p[1], out int a1)) return true;
        return a0 == 10 || a0 == 127 || (a0 == 192 && a1 == 168) || (a0 == 172 && a1 >= 16 && a1 <= 31) || (a0 == 100 && a1 >= 64 && a1 <= 127) || (a0 == 169 && a1 == 254);
    }

    void RunRouter()
    {
        string answer = _answer;
        if (answer == null) return;
        _answer = null;
        if (answer == "!") Router = RouterState.Failed;
        else
        {
            PublicAddress = answer;
            Router = Private(answer) ? RouterState.Shared : RouterState.Open;
        }
        if (Game.Main.Session != null) Game.Hud?.Flash(RouterLine());
    }

    /// <summary>What the host is told about being joined from somewhere else.</summary>
    public string RouterLine() => Router switch
    {
        RouterState.Asking => "Asking the router to let the game through \u2026",
        RouterState.Open => $"From another house the others join at  {PublicAddress}",
        RouterState.Shared => "The router let the game through, but your internet provider shares one address between many houses, so nobody outside can reach this one.",
        RouterState.Failed => $"The router would not let the game through by itself. From another house, port {Port} (UDP) has to be forwarded on it by hand.",
        _ => "",
    };
}
