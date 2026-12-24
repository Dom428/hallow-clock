// Hallow Clock - where an alert goes, and the sounds.
//   Outside games: Hallow Clock's card (top-right of the main monitor, Snooze / Dismiss, never takes focus) or a Windows
//   notification (AppUserModelID "Hallow.Clock" on its Start menu shortcut, like Hallow Gear / Net); the sound repeats until you
//   answer or RingSeconds pass.
//   During a full-screen game: NEVER a focus change, NEVER a minimised game. The card goes to another monitor when there is one
//   (like Hallow Gear's pop-up); with one monitor, a quiet click-through banner in the top corner of the game's screen. One short
//   sound on the default device if you want it (quieter, never repeated). The game's and Windows' volume are never changed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace HallowClock
{
    public enum Way { Card, Toast, Popup, Banner }   // Card = the main monitor (not gaming); Popup = the card on another monitor (gaming)

    public class Route
    {
        public Way Way; public Mon Monitor; public string Corner;
        public bool Sound; public int Volume; public int Repeats;   // Repeats = how many times the sound plays (1 = once)
        public bool Ramp;                                            // 1.2 gentle wake: the repeats build up to Volume (never in a game)
        public override string ToString() { return Way + (Monitor != null ? " on " + Monitor.Device : "") + (Corner != null ? " " + Corner : "") + (Sound ? " sound x" + Repeats + " @" + Volume + (Ramp ? " ramp" : "") : " silent"); }
    }

    public static class Router
    {
        public const int RepeatEverySeconds = 4;
        // gaming: a game or a full-screen app is in front. gameMon: the game's monitor (null = unknown: the main monitor counts as it).
        public static Route Decide(ClockSettings s, bool gaming, IList<Mon> mons, Mon gameMon, bool toastsWork)
        {
            mons = mons ?? new List<Mon>();
            var main = mons.FirstOrDefault(m => m.Primary) ?? mons.FirstOrDefault();
            if (!gaming)
            {
                bool snd = s.Sound != Tones.Silent && s.Volume > 0;
                int reps = Math.Max(1, s.RingSeconds / RepeatEverySeconds);
                if (s.Normal == NormalStyles.Toast && toastsWork) return new Route { Way = Way.Toast, Sound = snd, Volume = s.Volume, Repeats = reps };
                return new Route { Way = Way.Card, Monitor = main, Corner = Corners.TopRight, Sound = snd, Volume = s.Volume, Repeats = reps };
            }
            bool gs = s.GameSound && s.Sound != Tones.Silent && s.GameVolume > 0;
            var other = s.GameOtherMonitor ? Monitors.Other(mons, gameMon) : null;
            if (other != null) return new Route { Way = Way.Popup, Monitor = other, Corner = Corners.TopRight, Sound = gs, Volume = s.GameVolume, Repeats = 1 };
            var on = gameMon ?? main;
            return new Route { Way = Way.Banner, Monitor = on, Corner = Corners.Valid(s.BannerCorner, Corners.TopRight), Sound = gs, Volume = s.GameVolume, Repeats = 1 };
        }
        // 1.7: a quiet alert plays once; a brief one is always the click-through banner that goes by itself, on the monitor the rules
        // above picked. Neither cuts off something that's still ringing (its sound repeats, theirs would stop it).
        public static void Soften(Route r, Alert a, bool otherRings)
        {
            if (!a.Quiet && !a.Brief) return;
            if (a.Brief && r.Way != Way.Banner) { r.Way = Way.Banner; r.Corner = Corners.TopRight; }
            r.Repeats = 1; r.Ramp = false; if (otherRings) r.Sound = false;
        }
    }

    // what actually shows an alert. The real one draws windows and plays sounds; tests and test mode use a recording one.
    public interface INotifier
    {
        void Show(Alert a, Route r);
        void Hide(string alertId);
        void Play(byte[] wav, int repeats);
        void PlaySeries(IList<byte[]> wavs, int repeats);   // 1.2 gentle wake: repeat i plays wavs[i] (the last one from then on)
        void StopSound();
    }
    public class RecordingNotifier : INotifier
    {
        public readonly List<string> Log = new List<string>();
        public readonly List<Tuple<Alert, Route>> Shown = new List<Tuple<Alert, Route>>();
        public int Sounds, Stops; public int LastRepeats; public int LastPeak;
        public Action<string> Echo;   // test mode: also to notice.log
        void Add(string s) { lock (Log) Log.Add(s); var e = Echo; if (e != null) try { e(s); } catch { } }
        public void Show(Alert a, Route r) { lock (Shown) Shown.Add(Tuple.Create(a, r)); Add("show " + a.Kind + " " + r); }
        public void Hide(string id) { Add("hide " + id); }
        public void Play(byte[] wav, int repeats) { Sounds++; LastRepeats = repeats; LastPeak = Tones.Peak(wav); LastSeries = null; Add("sound x" + repeats + " peak " + LastPeak); }
        public List<int> LastSeries;   // the peaks of a gentle-wake series
        public void PlaySeries(IList<byte[]> wavs, int repeats)
        {
            Sounds++; LastRepeats = repeats; LastSeries = wavs.Select(Tones.Peak).ToList(); LastPeak = LastSeries.Count > 0 ? LastSeries[LastSeries.Count - 1] : 0;
            Add("sound ramp x" + repeats + " peaks " + string.Join(",", LastSeries));
        }
        public void StopSound() { Stops++; Add("stop sound"); }
    }

    // ---------------- monitors (from Hallow Gear)
    public class Mon
    {
        public string Device; public int Number; public bool Primary; public IntPtr Handle;
        public int X, Y, W, H;          // the whole monitor (physical pixels)
        public int WX, WY, WW, WH;      // its work area (without the taskbar)
        public string Label { get { return "Screen " + Number + (Primary ? " (main)" : "") + "  " + W + " × " + H; } }
        public static Mon Make(string device, int x, int y, int w, int h, bool primary)
        {
            return new Mon { Device = device, Number = NumberOf(device), Primary = primary, X = x, Y = y, W = w, H = h, WX = x, WY = y, WW = w, WH = h - (primary ? 48 : 0) };
        }
        public static int NumberOf(string device)
        {
            var d = device ?? ""; int i = d.Length; while (i > 0 && char.IsDigit(d[i - 1])) i--;
            int n; return i < d.Length && int.TryParse(d.Substring(i), out n) ? n : 0;
        }
    }

    public static class Monitors
    {
        // a monitor without the game (the main one if it's free), or null when there's only one / every one holds the game
        public static Mon Other(IList<Mon> mons, Mon game)
        {
            if (mons == null || mons.Count < 2) return null;
            Func<Mon, bool> notGame = m => game == null ? !m.Primary : m.Device != game.Device;
            var others = mons.Where(notGame).ToList();
            if (others.Count == 0) return null;
            return others.FirstOrDefault(m => m.Primary) ?? others.OrderBy(m => m.Number).First();
        }
        public static Mon Pick(IList<Mon> mons, string device)
        {
            if (mons == null || mons.Count == 0) return null;
            return (device != null && device != "auto" ? mons.FirstOrDefault(m => m.Device == device) : null) ?? mons.FirstOrDefault(m => m.Primary) ?? mons[0];
        }
        // where a w x h box goes in a corner of the work area (physical pixels). Only the four corners exist - nothing can be put
        // over the middle of a screen (where a game's crosshair and action are). A big margin is cut back so the box never reaches the middle.
        public static System.Windows.Point Place(Mon m, string corner, int w, int h, int marginX, int marginY)
        {
            corner = Corners.Valid(corner, Corners.TopRight);
            bool right = corner.EndsWith("right"), bottom = corner.StartsWith("bottom");
            // a margin can't push the box into the middle: its inner edge stops at the centre area's edge
            var cen = Centre(m);
            int maxX = (right ? (int)Math.Floor(m.WX + m.WW - w - cen.Right) : (int)Math.Floor(cen.Left - w - m.WX)) - 1;
            int maxY = (bottom ? (int)Math.Floor(m.WY + m.WH - h - cen.Bottom) : (int)Math.Floor(cen.Top - h - m.WY)) - 1;
            marginX = Math.Max(0, Math.Min(marginX, Math.Max(0, maxX))); marginY = Math.Max(0, Math.Min(marginY, Math.Max(0, maxY)));
            int x = right ? m.WX + m.WW - marginX - w : m.WX + marginX;
            int y = bottom ? m.WY + m.WH - marginY - h : m.WY + marginY;
            return new System.Windows.Point(x, y);
        }
        // the middle of a screen that alerts and the overlay must never cover: the centre 40% x 40%
        public static System.Windows.Rect Centre(Mon m) { return new System.Windows.Rect(m.X + m.W * 0.3, m.Y + m.H * 0.3, m.W * 0.4, m.H * 0.4); }

        // ---- the real monitors (EnumDisplayMonitors), and which one shows the game
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct MONITORINFOEX { public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice; }
        delegate bool MonEnum(IntPtr h, IntPtr hdc, ref RECT r, IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonEnum f, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")] static extern bool GetMonitorInfo(IntPtr h, ref MONITORINFOEX mi);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        public static List<Mon> All()
        {
            var list = new List<Mon>();
            try
            {
                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr hdc, ref RECT r, IntPtr d) =>
                {
                    var mi = new MONITORINFOEX(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFOEX));
                    if (GetMonitorInfo(h, ref mi))
                        list.Add(new Mon { Handle = h, Device = mi.szDevice, Number = Mon.NumberOf(mi.szDevice), Primary = (mi.dwFlags & 1) != 0,
                            X = mi.rcMonitor.L, Y = mi.rcMonitor.T, W = mi.rcMonitor.R - mi.rcMonitor.L, H = mi.rcMonitor.B - mi.rcMonitor.T,
                            WX = mi.rcWork.L, WY = mi.rcWork.T, WW = mi.rcWork.R - mi.rcWork.L, WH = mi.rcWork.B - mi.rcWork.T });
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
            return list.OrderBy(m => m.Number).ToList();
        }
        // the foreground window's monitor (while gaming that's the game). Read only.
        public static Mon Foreground(IList<Mon> mons)
        {
            try { var fg = GetForegroundWindow(); if (fg == IntPtr.Zero) return null; var h = MonitorFromWindow(fg, 2); return mons.FirstOrDefault(m => m.Handle == h); } catch { return null; }
        }
        // tests / --snap: "DEVICE x y w h [primary]" per line
        public static List<Mon> Parse(string text)
        {
            var list = new List<Mon>();
            foreach (var line in (text ?? "").Split('\n'))
            {
                var p = line.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); int x, y, w, h;
                if (p.Length < 5 || !int.TryParse(p[1], out x) || !int.TryParse(p[2], out y) || !int.TryParse(p[3], out w) || !int.TryParse(p[4], out h)) continue;
                list.Add(Mon.Make(p[0], x, y, w, h, p.Length > 5 && p[5] == "primary"));
            }
            return list;
        }
    }

    // ---------------- sounds: tones made here (nothing downloaded), or a .wav you pick; loudness scaled in the samples
    public static class Tones
    {
        public const string Chime = "chime", Bell = "bell", Beep = "beep", Digital = "digital", Soft = "soft", Rise = "rise", Custom = "custom", Silent = "silent";
        public static readonly string[] Builtin = { Chime, Bell, Beep, Digital, Soft, Rise };
        public static bool Valid(string s) { return Builtin.Contains(s ?? "") || s == Custom || s == Silent; }
        public static string Label(string s)
        {
            switch (s)
            {
                case Chime: return "Chime"; case Bell: return "Bell"; case Beep: return "Beep"; case Digital: return "Digital alarm"; case Soft: return "Soft pulse";
                case Rise: return "Rising"; case Custom: return "My .wav file"; case Silent: return "Silent";
            }
            return s;
        }
        const int Rate = 44100;
        // one play of a tone at volume 0..100 (16-bit mono PCM WAV)
        public static byte[] Make(string tone, int volume)
        {
            double amp = 0.6 * Math.Max(0, Math.Min(100, volume)) / 100.0;
            var s = new List<short>();
            Action<double, double, double, double> note = (freq, secs, decay, harm) =>
            {
                int count = (int)(Rate * secs);
                for (int i = 0; i < count; i++)
                {
                    double t = (double)i / Rate, env = Math.Min(1.0, i / (Rate * 0.005)) * Math.Exp(-t * decay) * Math.Min(1.0, (count - i) / (Rate * 0.01));
                    double v = Math.Sin(2 * Math.PI * freq * t) * (1 - harm) + Math.Sin(2 * Math.PI * freq * 2 * t) * harm;
                    s.Add((short)Math.Round(Math.Max(-1, Math.Min(1, v * env * amp)) * 32767));
                }
            };
            Action<double> rest = secs => { for (int i = 0; i < (int)(Rate * secs); i++) s.Add(0); };
            switch (tone)
            {
                case Bell: note(880, 0.9, 4, 0.35); break;
                case Beep: for (int k = 0; k < 3; k++) { note(1000, 0.12, 0, 0); rest(0.08); } break;
                case Digital: for (int k = 0; k < 2; k++) { for (int j = 0; j < 4; j++) { note(2048, 0.06, 0, 0.1); rest(0.04); } rest(0.25); } break;
                case Soft: note(523.25, 0.35, 5, 0.1); rest(0.1); note(659.25, 0.45, 5, 0.1); break;
                case Rise: note(523.25, 0.14, 6, 0.2); note(659.25, 0.14, 6, 0.2); note(783.99, 0.14, 6, 0.2); note(1046.5, 0.3, 6, 0.2); break;
                default: note(1318.5, 0.1, 16, 0.2); note(1975.5, 0.22, 14, 0.2); break;   // chime
            }
            return Wav(s.ToArray(), Rate, 1);
        }
        public static byte[] Wav(short[] samples, int rate, int channels)
        {
            var ms = new MemoryStream(); var w = new BinaryWriter(ms);
            int data = samples.Length * 2;
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + data); w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(data); foreach (var x in samples) w.Write(x);
            w.Flush(); return ms.ToArray();
        }
        // a 16-bit PCM WAV with its samples scaled to volume % (null when it isn't one we can scale)
        public static byte[] Scale(byte[] wav, int volume)
        {
            try
            {
                if (wav == null || wav.Length < 44 || Encoding.ASCII.GetString(wav, 0, 4) != "RIFF" || Encoding.ASCII.GetString(wav, 8, 4) != "WAVE") return null;
                var o = (byte[])wav.Clone(); int pos = 12; bool pcm16 = false; double f = Math.Max(0, Math.Min(100, volume)) / 100.0;
                while (pos + 8 <= o.Length)
                {
                    var id = Encoding.ASCII.GetString(o, pos, 4); int len = BitConverter.ToInt32(o, pos + 4); int body = pos + 8;
                    if (len < 0 || body + len > o.Length) len = o.Length - body;
                    if (id == "fmt ") pcm16 = BitConverter.ToInt16(o, body) == 1 && BitConverter.ToInt16(o, body + 14) == 16;
                    if (id == "data")
                    {
                        if (!pcm16) return null;
                        for (int i = body; i + 1 < body + len; i += 2) { var x = (short)Math.Round(BitConverter.ToInt16(o, i) * f); o[i] = (byte)(x & 0xFF); o[i + 1] = (byte)((x >> 8) & 0xFF); }
                        return o;
                    }
                    pos = body + len + (len & 1);
                }
            }
            catch { }
            return null;
        }
        public static int Peak(byte[] wav)
        {
            int peak = 0; if (wav == null || wav.Length <= 44) return 0;
            for (int i = 44; i + 1 < wav.Length; i += 2) peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(wav, i)));
            return peak;
        }
        public const long MaxWavBytes = 8 * 1024 * 1024;
        // what plays: the chosen tone, or your .wav made quieter (a file that can't be read or scaled -> the chime). null = silent.
        public static byte[] For(ClockSettings s, string alarmSound, int volume)
        {
            var tone = Valid(alarmSound) ? alarmSound : s.Sound;
            if (tone == Silent || volume <= 0) return null;
            if (tone == Custom)
            {
                try
                {
                    var f = s.CustomWav;
                    if (!string.IsNullOrEmpty(f) && f.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) && File.Exists(f) && new FileInfo(f).Length <= MaxWavBytes)
                    { var x = Scale(File.ReadAllBytes(f), volume); if (x != null) return x; }
                }
                catch { }
                tone = Chime;
            }
            return Make(tone, volume);
        }
        // 1.2 gentle wake: one play per repeat (every Router.RepeatEverySeconds) from 15% up to the full volume over RampSeconds.
        // null = silent.
        public const int RampSeconds = 30;
        public static List<byte[]> Ramp(ClockSettings s, string alarmSound, int volume)
        {
            if (For(s, alarmSound, volume) == null) return null;
            int steps = Math.Max(2, (int)Math.Ceiling(RampSeconds / (double)Router.RepeatEverySeconds));
            var l = new List<byte[]>();
            for (int i = 0; i < steps; i++) l.Add(For(s, alarmSound, Math.Max(1, (int)Math.Round(volume * (0.15 + 0.85 * i / (steps - 1.0))))));
            return l;
        }
    }
}
