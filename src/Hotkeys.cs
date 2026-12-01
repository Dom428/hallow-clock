// Hallow Clock 1.3 - optional hotkeys to answer what's ringing without leaving a game (OFF by default). Always Ctrl+Alt+Shift + one
// key from a short list: games don't bind three-modifier combos, and Windows hands each combo to one app only, so nothing is stolen
// from a game that has it (registering just fails, and Settings says so). Registered with RegisterHotKey (MOD_NOREPEAT) on a hidden
// message-only window ONLY while the switch is on - never a keyboard hook, never a key the game sees changed. Tests and --snap use a
// recording stand-in: no real hotkey is ever registered there.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace HallowClock
{
    // what registers a combo: the real one (a message-only window) or the tests' recording one
    public interface IHotkeyHost
    {
        bool Register(int id, uint mods, uint vk);
        void Unregister(int id);
        Action<int> Hit { get; set; }   // a registered combo was pressed
    }

    public class GameKeys
    {
        public const uint ModAlt = 0x1, ModCtrl = 0x2, ModShift = 0x4, ModNoRepeat = 0x4000;
        public const uint Mods = ModCtrl | ModAlt | ModShift;
        public const string Prefix = "Ctrl+Alt+Shift+";
        public const int DismissId = 0xC10C, SnoozeId = 0xC10D;
        // the keys on offer (all with Ctrl+Alt+Shift); "" = that one off
        public static readonly string[] Keys = { "D", "S", "X", "Z", "F9", "F10", "F11", "F12" };
        public static string Valid(string key, string fallback) { if (key == "") return ""; var k = (key ?? "").Trim().ToUpperInvariant(); return Keys.Contains(k) ? k : fallback; }
        public static uint Vk(string key)
        {
            if (string.IsNullOrEmpty(key)) return 0;
            if (key.Length == 1 && key[0] >= 'A' && key[0] <= 'Z') return key[0];   // VK_A..VK_Z are the letters' codes
            int n; if (key[0] == 'F' && int.TryParse(key.Substring(1), out n) && n >= 1 && n <= 24) return (uint)(0x70 + n - 1);   // VK_F1 = 0x70
            return 0;
        }
        public static string Text(string key) { return string.IsNullOrEmpty(key) ? "Off" : Prefix + key; }

        readonly Func<IHotkeyHost> make; IHotkeyHost host;
        readonly Dictionary<int, string> live = new Dictionary<int, string>();   // id -> the key it's registered with
        public Action<string> Pressed;   // "dismiss" / "snooze"
        public string Problem;           // the last Apply's trouble in words (null = none)
        public GameKeys(Func<IHotkeyHost> makeHost) { make = makeHost; }
        public bool On { get { lock (live) return live.Count > 0; } }
        public List<string> Registered { get { lock (live) return live.OrderBy(k => k.Key).Select(k => Prefix + k.Value).ToList(); } }

        // registers exactly what the settings ask for (and nothing while the switch is off); returns Problem
        public string Apply(ClockSettings s)
        {
            Problem = null;
            var want = new Dictionary<int, string>();
            if (s.Hotkeys)
            {
                if (!string.IsNullOrEmpty(s.HotkeyDismiss)) want[DismissId] = s.HotkeyDismiss;
                if (!string.IsNullOrEmpty(s.HotkeySnooze) && s.HotkeySnooze != s.HotkeyDismiss) want[SnoozeId] = s.HotkeySnooze;
            }
            lock (live)
            {
                foreach (var id in live.Keys.ToList())
                    if (!want.ContainsKey(id) || want[id] != live[id]) { try { if (host != null) host.Unregister(id); } catch { } live.Remove(id); }
                if (want.Count == 0) return null;
                if (host == null) { host = make(); host.Hit = Hit; }
                var taken = new List<string>();
                foreach (var w in want)
                {
                    if (live.ContainsKey(w.Key)) continue;
                    bool ok = false; try { ok = host.Register(w.Key, Mods | ModNoRepeat, Vk(w.Value)); } catch { }
                    if (ok) live[w.Key] = w.Value; else taken.Add(Prefix + w.Value);
                }
                if (taken.Count > 0) Problem = string.Join(" and ", taken) + (taken.Count == 1 ? " is" : " are") + " already used by another app - pick another key.";
            }
            return Problem;
        }
        public void Off() { lock (live) { foreach (var id in live.Keys.ToList()) try { host.Unregister(id); } catch { } live.Clear(); } }
        void Hit(int id)
        {
            string what; lock (live) what = !live.ContainsKey(id) ? null : id == DismissId ? "dismiss" : id == SnoozeId ? "snooze" : null;
            var p = Pressed; if (what != null && p != null) try { p(what); } catch { }
        }
    }

    // tests, test mode and --snap: remembers what would be registered; Press() stands in for the keys
    public class FakeHotkeyHost : IHotkeyHost
    {
        public readonly Dictionary<int, uint> Live = new Dictionary<int, uint>();   // id -> vk
        public readonly HashSet<uint> TakenVks = new HashSet<uint>();               // "another app has it"
        public readonly List<string> Log = new List<string>();
        public Action<int> Hit { get; set; }
        public bool Register(int id, uint mods, uint vk)
        {
            Log.Add("register " + id + " " + mods + " " + vk);
            if (TakenVks.Contains(vk) || Live.ContainsKey(id)) return false;
            Live[id] = vk; return true;
        }
        public void Unregister(int id) { Log.Add("unregister " + id); Live.Remove(id); }
        public void Press(int id) { if (Live.ContainsKey(id) && Hit != null) Hit(id); }
    }

    // the real one: a message-only window (never shown, never focused) that gets WM_HOTKEY
    public class WinHotkeyHost : IHotkeyHost
    {
        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        const int WM_HOTKEY = 0x0312;
        readonly HwndSource src;
        public Action<int> Hit { get; set; }
        public WinHotkeyHost()
        {
            src = new HwndSource(new HwndSourceParameters("Hallow Clock hotkeys") { ParentWindow = new IntPtr(-3), Width = 0, Height = 0, WindowStyle = 0 });   // HWND_MESSAGE
            src.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (msg == WM_HOTKEY) { handled = true; var a = Hit; if (a != null) a(w.ToInt32()); }
                return IntPtr.Zero;
            });
        }
        public bool Register(int id, uint mods, uint vk) { return vk != 0 && RegisterHotKey(src.Handle, id, mods, vk); }
        public void Unregister(int id) { UnregisterHotKey(src.Handle, id); }
    }
}
