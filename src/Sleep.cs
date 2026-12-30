// Hallow Clock 1.6 - the sleep timer: after N minutes pause what's playing and / or turn the screens off, put the PC to sleep or
// shut it down. Sleep and shut down ALWAYS come after a visible 60 s countdown (a card that never takes focus, and a bar in the
// window) with Cancel; while a full-screen game is in front they wait until it closes (the game guard). A sleep timer that ended
// while the PC slept or Hallow Clock wasn't running does nothing at all. It lives in memory only - a restart cancels it.
// Tests, test mode and --snap use a recording stand-in (FakePower): nothing is paused, no screen goes off, nothing sleeps.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace HallowClock
{
    public static class SleepThen
    {
        public const string None = "none", Screens = "screens", Sleep = "sleep", Shutdown = "shutdown";
        public static readonly string[] All = { None, Screens, Sleep, Shutdown };
        public static string Valid(string s) { return All.Contains(s ?? "") ? s : None; }
        public static bool NeedsCountdown(string s) { return s == Sleep || s == Shutdown; }
        public static string Label(string s)
        {
            switch (s) { case Screens: return "Turn the screens off"; case Sleep: return "Put the PC to sleep"; case Shutdown: return "Shut down the PC"; }
            return "Nothing more";
        }
        public static string Verb(string s) { return s == Shutdown ? "Shutting down" : s == Sleep ? "Going to sleep" : s == Screens ? "Turning the screens off" : ""; }
    }
    // what the sleep timer asks the controller to do on a step
    public static class SleepActs { public const string Media = "media", Screens = "screens", Countdown = "countdown", Sleep = "sleep", Shutdown = "shutdown", Ended = "ended"; }

    public class SleepTimer
    {
        public const double CountdownSeconds = 60;
        public const double LateMinutes = 5;   // ended this long ago (the PC slept, Hallow Clock was closed) = nothing is done
        public bool On, Media; public string Then = SleepThen.None;
        public long EndTicks, CountdownTicks; public double TotalSec;
        public bool Held;        // its time came during a game: sleep / shut down waits for the game to close
        public bool Acted;       // the media / screens part is done (only the countdown left)
        public string Note;      // the last thing it said ("Sleep timer done - paused what was playing.")

        public double Left(DateTime nowUtc) { return On && EndTicks > 0 ? Math.Max(0, (T.Utc(EndTicks) - nowUtc).TotalSeconds) : 0; }
        public double CountdownLeft(DateTime nowUtc) { return CountdownTicks > 0 ? Math.Max(0, (T.Utc(CountdownTicks) - nowUtc).TotalSeconds) : 0; }
        public bool Counting { get { return On && CountdownTicks > 0; } }

        public void Start(DateTime nowUtc, double minutes, bool media, string then)
        {
            if (double.IsNaN(minutes) || minutes <= 0) throw new ArgumentException("A sleep timer needs some minutes.");
            then = SleepThen.Valid(then);
            if (!media && then == SleepThen.None) throw new ArgumentException("Pick what the sleep timer should do: pause what's playing, or turn off / sleep / shut down.");
            minutes = Math.Min(minutes, 24 * 60);
            On = true; Media = media; Then = then; TotalSec = minutes * 60; EndTicks = nowUtc.AddSeconds(TotalSec).Ticks;
            CountdownTicks = 0; Held = false; Acted = false; Note = null;
        }
        public bool Cancel(string why)
        {
            if (!On) return false;
            On = false; CountdownTicks = 0; Held = false; Acted = false; Note = why; return true;
        }
        public bool Add(DateTime nowUtc, double minutes)
        {
            if (!On || Counting || Held || Acted || minutes <= 0) return false;
            EndTicks = T.Utc(EndTicks).AddMinutes(minutes).Ticks; TotalSec += minutes * 60; return true;
        }
        // during the countdown: do it now (the countdown was seen)
        public List<string> Now(DateTime nowUtc)
        {
            var l = new List<string>(); if (!Counting) return l;
            l.Add(Then); Finish(Then == SleepThen.Shutdown ? "Shutting down." : "Going to sleep."); return l;
        }
        string Done() { return Media && Then == SleepThen.Screens ? "Sleep timer done - paused what was playing and turned the screens off." : Media ? "Sleep timer done - paused what was playing." : "Sleep timer done - turned the screens off."; }
        // the controller found nothing playing: say so instead of "paused what was playing"
        public void NothingPlaying()
        {
            if (Note == null) return;
            Note = Note.Replace("paused what was playing and turned the screens off.", "turned the screens off (nothing was playing).").Replace("paused what was playing.", "nothing was playing, so nothing was paused.");
        }
        void Finish(string note) { On = false; CountdownTicks = 0; Held = false; Acted = false; Note = note; }

        // twice a second: what's due now. gaming = a full-screen game is in front (sleep / shut down wait for it to close).
        public List<string> Step(DateTime nowUtc, bool gaming)
        {
            var l = new List<string>(); if (!On) return l;
            if (CountdownTicks > 0)
            {
                var due = T.Utc(CountdownTicks);
                if ((nowUtc - due).TotalMinutes > LateMinutes) { Finish("The sleep timer's countdown ended while the PC was asleep - nothing was done."); l.Add(SleepActs.Ended); return l; }
                if (gaming) { CountdownTicks = 0; Held = true; Note = "Waiting for your game to close."; return l; }   // a game started during the countdown
                if (nowUtc >= due) { l.Add(Then); Finish(Then == SleepThen.Shutdown ? "Shutting down." : "Going to sleep."); }
                return l;
            }
            if (Held)
            {
                if (gaming) return l;
                Held = false; Note = null;
                if (Then == SleepThen.Screens) { l.Add(SleepActs.Screens); Finish(Done()); l.Add(SleepActs.Ended); return l; }
                CountdownTicks = nowUtc.AddSeconds(CountdownSeconds).Ticks; l.Add(SleepActs.Countdown);
                return l;
            }
            if (EndTicks <= 0 || nowUtc < T.Utc(EndTicks)) return l;
            if ((nowUtc - T.Utc(EndTicks)).TotalMinutes > LateMinutes) { Finish("The sleep timer ended while the PC was asleep or Hallow Clock wasn't running - nothing was done."); l.Add(SleepActs.Ended); return l; }
            // pausing what plays is fine during a game; the screens, sleep and shut down wait for it to close (the game guard)
            if (!Acted) { Acted = true; if (Media) l.Add(SleepActs.Media); }
            if (Then == SleepThen.None) { Finish(Done()); l.Add(SleepActs.Ended); return l; }
            if (gaming) { Held = true; Note = "Waiting for your game to close."; return l; }
            if (Then == SleepThen.Screens) { l.Add(SleepActs.Screens); Finish(Done()); l.Add(SleepActs.Ended); return l; }
            CountdownTicks = nowUtc.AddSeconds(CountdownSeconds).Ticks; l.Add(SleepActs.Countdown);
            return l;
        }
        // "Pauses what's playing, then puts the PC to sleep"
        public static string Plan(bool media, string then)
        {
            then = SleepThen.Valid(then);
            if (media && then == SleepThen.None) return "Pauses what's playing";
            var t = then == SleepThen.Screens ? "turns the screens off" : then == SleepThen.Sleep ? "puts the PC to sleep" : then == SleepThen.Shutdown ? "shuts the PC down" : "";
            if (!media) return t.Length == 0 ? "Does nothing" : char.ToUpperInvariant(t[0]) + t.Substring(1);
            return "Pauses what's playing, then " + t;
        }
    }

    // ---------------- what really pauses / turns off / sleeps (never in tests, test mode or --snap)
    public interface IPower
    {
        bool PauseMedia();
        bool ScreensOff();
        bool Sleep();
        bool Shutdown();
    }
    public class FakePower : IPower
    {
        public readonly List<string> Done = new List<string>();
        // made-up players (null = none set: it just records); KeysSent = how often the play / pause key would have gone out
        public List<FakeMediaSession> Sessions; public FakeMediaSession Current; public int KeysSent;
        public bool PauseMedia()
        {
            Done.Add(SleepActs.Media);
            if (Sessions == null) return true;
            return MediaPause.Run(Sessions.Cast<IMediaSession>().ToList(), Current, () => { KeysSent++; if (Current != null) Current.IsPlaying = !Current.IsPlaying; return true; }) > 0;
        }
        public bool ScreensOff() { Done.Add(SleepActs.Screens); return true; }
        public bool Sleep() { Done.Add(SleepActs.Sleep); return true; }
        public bool Shutdown() { Done.Add(SleepActs.Shutdown); return true; }
    }
    public class RealPower : IPower
    {
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("powrprof.dll", SetLastError = true)] static extern bool SetSuspendState(bool hibernate, bool force, bool wakeupEventsDisabled);
        static bool Blocked { get { return Paths.TestMode || Snap.On; } }   // a second lock: the controller never builds this in tests anyway

        // pause only what's playing (Windows' media sessions; never starts anything - see MediaSessions.cs). The WinRT calls run on
        // their own MTA thread, waited for at most 6 s; true = something was paused.
        public bool PauseMedia()
        {
            if (Blocked) return false;
            int n = 0;
            var th = new System.Threading.Thread(() => { try { n = MediaSessions.PausePlaying(Key); } catch { n = 0; } });
            th.IsBackground = true; th.SetApartmentState(System.Threading.ApartmentState.MTA); th.Start();
            return th.Join(6000) && n > 0;
        }
        // the play / pause media key - only ever sent by MediaPause when the session it goes to is playing
        static bool Key()
        {
            if (Blocked) return false;
            const byte VK_MEDIA_PLAY_PAUSE = 0xB3; const uint KEYUP = 2;
            try { keybd_event(VK_MEDIA_PLAY_PAUSE, 0, 0, UIntPtr.Zero); keybd_event(VK_MEDIA_PLAY_PAUSE, 0, KEYUP, UIntPtr.Zero); return true; } catch { return false; }
        }
        // monitors to power-save (any mouse move or key wakes them)
        public bool ScreensOff()
        {
            if (Blocked) return false;
            try { return PostMessage(new IntPtr(0xFFFF), 0x0112, new IntPtr(0xF170), new IntPtr(2)); } catch { return false; }   // WM_SYSCOMMAND, SC_MONITORPOWER, off
        }
        public bool Sleep()
        {
            if (Blocked) return false;
            try { return SetSuspendState(false, false, false); } catch { return false; }
        }
        public bool Shutdown()
        {
            if (Blocked) return false;
            try
            {
                var psi = new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/s /t 0") { CreateNoWindow = true, UseShellExecute = false };
                Process.Start(psi); return true;
            }
            catch { return false; }
        }
    }

    // ---------------- the countdown on screen: shown while the sleep timer counts down, updated twice a second, gone after
    public class SleepCountdownWindow
    {
        readonly Controller c; NoFocusWindow w; string placedKey;
        public SleepCountdownWindow(Controller controller) { c = controller; }
        public bool Visible { get { return w != null && !w.Closed; } }
        public void Update()
        {
            if (Paths.TestMode || Snap.On || c.SnapMode) return;
            double left; string then; bool counting;
            lock (c.Gate) { counting = c.E.Sleep.Counting; left = c.E.Sleep.CountdownLeft(c.E.Now); then = c.E.Sleep.Then; }
            if (!counting) { Close(); return; }
            var mon = Monitors.Pick(Monitors.All(), "auto"); if (mon == null) return;
            var content = SleepCards.Countdown(then, left, () => c.CancelSleep(), () => c.SleepNowFromCard());
            if (w == null || w.Closed || w.Monitor == null || w.Monitor.Device != mon.Device) { Close(); w = new NoFocusWindow(content, mon.WX + 40, mon.WY + 40, false) { Monitor = mon }; w.ShowNoActivate(); placedKey = null; }
            else w.SetContent(content);
            var sc = w.Scale; var key = mon.Device + w.PixelWidth + "x" + w.PixelHeight;
            if (key != placedKey) { var pt = Monitors.Place(mon, Corners.BottomRight, w.PixelWidth, w.PixelHeight, (int)(24 * sc), (int)(64 * sc)); w.MoveTo((int)pt.X, (int)pt.Y); placedKey = key; }
        }
        public void Close() { if (w != null) { w.Close(); w = null; } }
    }

    // ---------------- the countdown card (bottom right of the main monitor, clear of the alert cards, never takes focus; Cancel is the big button)
    public static class SleepCards
    {
        static Border Link(string text, bool accent, Action click)
        {
            var b = new Border { Background = accent ? Accent.FillBrush : Ui.Res("PanelHi"), BorderBrush = Ui.Res("Line"), BorderThickness = new Thickness(accent ? 0 : 1), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 5, 12, 6), Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand, Focusable = false };
            b.Child = new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = accent ? Accent.FillTextBrush : Ui.Res("Text") };
            if (click != null) b.MouseLeftButtonUp += (s, e) => { e.Handled = true; click(); };
            return b;
        }
        public static FrameworkElement Countdown(string then, double secondsLeft, Action cancel, Action now)
        {
            var card = new Border { Width = 340, Background = Ui.Res("Panel"), BorderBrush = Pal.B("#FFB060"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Focusable = false, Cursor = Cursors.Arrow };
            var sp = new StackPanel { Margin = new Thickness(16, 12, 14, 14) };
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            head.Children.Add(new TextBlock { Text = "HALLOW", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Accent.Brush });
            head.Children.Add(new TextBlock { Text = " Clock  \u00B7  sleep timer", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Ui.Res("Muted") });
            sp.Children.Add(head);
            var row = new DockPanel();
            var ic = Icons.Make(then == SleepThen.Shutdown ? "power-off" : "moon", 24, Pal.B("#FFB060")); ic.Margin = new Thickness(0, 2, 14, 0); ic.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(ic, Dock.Left); row.Children.Add(ic);
            var txt = new StackPanel();
            txt.Children.Add(new TextBlock { Text = SleepThen.Verb(then) + " in " + T.Span(secondsLeft), FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Ui.Res("Text"), TextWrapping = TextWrapping.Wrap });
            txt.Children.Add(new TextBlock { Text = then == SleepThen.Shutdown ? "Save your work - open apps will close." : "Your apps stay open - the PC wakes up as it was.", FontSize = 12, Foreground = Ui.Res("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) });
            row.Children.Add(txt); sp.Children.Add(row);
            var btns = new WrapPanel { Margin = new Thickness(38, 12, 0, 0) };
            btns.Children.Add(Link("Cancel", true, cancel));
            btns.Children.Add(Link(then == SleepThen.Shutdown ? "Shut down now" : "Sleep now", false, now));
            sp.Children.Add(btns);
            card.Child = sp;
            TextElement.SetFontFamily(card, new FontFamily("Segoe UI"));
            return card;
        }
    }
}
