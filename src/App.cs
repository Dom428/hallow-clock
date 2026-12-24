// Hallow Clock - timers, alarms, a stopwatch and quick reminders that work around your games. While a full-screen game runs an
// alert never takes focus and never minimises the game: it shows on another monitor if you have one (like Hallow Gear), or as a
// quiet banner in the top corner, with an optional short sound. Alarms are saved, survive restarts and ring after sleep (with a
// "missed while asleep" note). Part of the Hallow family: single instance in the tray (or in Hallow Hub's one Hallow icon), the
// family pipe "HallowFamily.Clock.<user>" (Hallow Remote can start timers and reminders), status.json with counts only, theme.json
// light / dark + accent, crash reports on this PC (paths scrubbed), updates from GitHub that ask first. Runs as you - no admin, no
// service, no registry writes (starting with Windows is Hallow Setup's job), nothing leaves this PC.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using WF = System.Windows.Forms;

[assembly: AssemblyTitle("Hallow Clock")]
[assembly: AssemblyProduct("Hallow Clock")]
[assembly: AssemblyCompany("Hallow")]
[assembly: AssemblyDescription("Timers, alarms, stopwatch, reminders, countdowns, world clocks, focus and a sleep timer that work around your games")]
[assembly: AssemblyVersion("1.7.0.0")]
[assembly: AssemblyFileVersion("1.7.0.0")]

namespace HallowClock
{
    public static class Program
    {
        public const string Version = "1.7";
        [STAThread]
        public static int Main(string[] args)
        {
            int ci = Array.IndexOf(args, "--cmd");
            if (ci >= 0) return Family.RunCmd(ci + 1 < args.Length ? string.Join(" ", args.Skip(ci + 1)) : "");
            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { Crash.Write(e.ExceptionObject as Exception, "app"); Environment.Exit(1); };
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, e) => { Crash.Write(e.Exception, "background task"); e.SetObserved(); };
            int si = Array.IndexOf(args, "--snap");
            if (si >= 0 && si + 1 < args.Length)
            {
                Snap.On = true; ClockSettings.Frozen = true;
                var sa = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                Snaps.All(sa, args[si + 1]); return 0;
            }
            var startS = ClockSettings.Load();
            Accent.Hex = Accent.Pick(startS.UseHallowAccent);
            Look.IsLight = Look.Resolve(startS.Look, Accent.FilePath);
            var leaf = Paths.TestMode ? ".Test" + (Paths.TestDir.ToLowerInvariant().GetHashCode() & 0x7FFFFFFF) : "";
            bool created;
            var mutex = new Mutex(true, @"Local\HallowClock" + leaf, out created);
            var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\HallowClockShow" + leaf);
            if (!created) { showEvent.Set(); return 0; }
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; LoadTheme(app);
            app.DispatcherUnhandledException += (s, e) => { Crash.Write(e.Exception, "window"); e.Handled = true; Environment.Exit(1); };
            var c = new Controller(false, null, null, null);
            c.Start(args.Contains("--tray") || Paths.TestMode);
            new Thread(() => { while (showEvent.WaitOne()) app.Dispatcher.BeginInvoke(new Action(() => c.OpenMain(null))); }) { IsBackground = true }.Start();
            app.Run();
            GC.KeepAlive(mutex);
            return 0;
        }
        public static void LoadTheme(Application app)
        {
            string xaml; using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("HallowClock.Theme.xaml")) using (var r = new StreamReader(s)) xaml = r.ReadToEnd();
            xaml = xaml.Replace(";assembly=HallowClock\"", ";assembly=" + Assembly.GetExecutingAssembly().GetName().Name + "\"");   // the tests' exe has its own name
            using (var m = new MemoryStream(Encoding.UTF8.GetBytes(Accent.Themed(xaml))))
            {
                var d = (ResourceDictionary)XamlReader.Load(m);
                app.Resources.MergedDictionaries.Clear(); app.Resources.MergedDictionaries.Add(d);
            }
        }
        static ImageSource icon;
        public static ImageSource AppIcon()
        {
            if (icon != null) return icon;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("HallowClock.hallow.ico"))
            {
                if (s == null) return null;
                var d = new IconBitmapDecoder(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                icon = d.Frames.OrderByDescending(f => f.PixelWidth).First(); icon.Freeze(); return icon;
            }
        }
        public static string ExePath { get { return Assembly.GetExecutingAssembly().Location; } }
    }

    public class Controller
    {
        public readonly ClockSettings S;
        public readonly ClockEngine E;
        public readonly INotifier N;
        public readonly bool SnapMode;
        public readonly object Gate = new object();      // the engine is used from the UI tick and the pipe threads
        public Func<bool> GamingNow;                     // a game or a full-screen app is in front
        public Func<List<Mon>> MonitorsNow;
        public Func<List<Mon>, Mon> GameMonitorNow;
        public Func<bool> ToastsWork;
        public Func<bool> LockedNow;                     // 1.5: the PC is locked (the Missed list)
        public Func<double> IdleSecondsNow;              // 1.5: no keyboard / mouse for this long
        bool lockedCached;
        public readonly List<Route> Routes = new List<Route>();   // what the last alerts did (tests, the window's "last alert" line)
        public readonly GameWatcher Games;
        WF.NotifyIcon tray; WF.ContextMenuStrip trayMenu;
        readonly Notice notice = new Notice();
        public MainWindow Main;
        MiniOverlay overlay;
        bool exiting, hostedByHub, checkingHost, dirty;
        public readonly Dispatcher UiThread = Dispatcher.CurrentDispatcher;
        bool gamingCached; string gameName;

        // tests hand in a fake clock, a recording notifier and made-up data; test mode records instead of drawing
        public Controller(bool snap, IClock clock, INotifier notifier, ClockData data)
        {
            SnapMode = snap;
            S = snap ? new ClockSettings() : ClockSettings.Load(); S.Fix();
            var d = data ?? (snap ? new ClockData() : ClockData.LoadFrom(Paths.DataFile));
            E = new ClockEngine(clock ?? new SystemClock(), d, S);
            bool fake = snap || Paths.TestMode;
            if (notifier != null) N = notifier;
            else if (fake) { var rn = new RecordingNotifier(); rn.Echo = s => LogLine("alert: " + s); N = rn; }
            else N = new ScreenNotifier(this);
            Games = new GameWatcher(fake ? (IProcessSource)new FakeProcesses() : new RealProcesses());
            if (fake) { GamingNow = () => false; MonitorsNow = () => Monitors.Parse("\\\\.\\DISPLAY1 0 0 2560 1440 primary"); GameMonitorNow = m => null; ToastsWork = () => false; LockedNow = () => false; IdleSecondsNow = () => 0; }
            else
            {
                Games.FindRoots();
                GamingNow = () => gamingCached;
                MonitorsNow = Monitors.All;
                GameMonitorNow = Monitors.Foreground;
                ToastsWork = () => Toasts.State() == ToastState.On;
                LockedNow = () => lockedCached;
                IdleSecondsNow = Native.IdleSeconds;
            }
            // 1.5: who's not there right now, for the Missed list (locked, a game, or no input for a while)
            E.Presence = () =>
            {
                bool l = false, g = false; double idle = 0;
                try { l = LockedNow(); } catch { }
                try { g = GamingNow(); } catch { }
                try { idle = IdleSecondsNow(); } catch { }
                return AwayLog.Presence(l, g, idle);
            };
            E.Fired += a => Deliver(a);
            E.Changed += () => dirty = true;
            // 1.3: hotkeys - a recording stand-in in tests, test mode and --snap (never a real RegisterHotKey there)
            Keys = new GameKeys(() => fake ? (IHotkeyHost)(FakeKeys = new FakeHotkeyHost()) : new WinHotkeyHost());
            Keys.Pressed = what => Ui(() => KeyPressed(what));
            // 1.6: the sleep timer's media pause / screens / sleep / shut down - a recording stand-in in tests, test mode and --snap
            Power = fake ? (IPower)(FakePower = new FakePower()) : new RealPower();
            countdown = new SleepCountdownWindow(this);
        }
        // ---- 1.6: the sleep timer. Sleep and shut down only after the visible 60 s countdown (card + the window's bar) with Cancel;
        // never while a game is in front (they wait for it to close).
        public readonly IPower Power;
        public FakePower FakePower;        // tests: what would have been done
        readonly SleepCountdownWindow countdown;
        public int CountdownsShown;        // tests: how many countdowns started
        public void SleepStep()
        {
            bool g = false; try { g = GamingNow(); } catch { }
            List<string> acts; lock (Gate) acts = E.SleepStep(g);
            DoSleep(acts);
        }
        void DoSleep(List<string> acts)
        {
            if (acts == null || acts.Count == 0) return;
            foreach (var a in acts)
            {
                LogLine("sleep timer: " + a);
                if (a == SleepActs.Media) { if (!Power.PauseMedia()) lock (Gate) E.Sleep.NothingPlaying(); }   // only what plays is paused; nothing starts
                else if (a == SleepActs.Screens) Power.ScreensOff();
                else if (a == SleepActs.Countdown) CountdownsShown++;
                else if (a == SleepActs.Sleep || a == SleepActs.Shutdown)
                {
                    countdown.Close(); SaveNow();
                    if (a == SleepActs.Sleep) Power.Sleep(); else Power.Shutdown();
                }
                else if (a == SleepActs.Ended) { string n; lock (Gate) n = E.Sleep.Note; if (n != null) Flash("moon", n, 3); }
            }
            countdown.Update(); WriteStatus(); Refresh();
        }
        public bool CancelSleep()
        {
            bool ok; lock (Gate) ok = E.CancelSleep();
            countdown.Close(); if (ok) { WriteStatus(); Refresh(); }
            return ok;
        }
        // the countdown's "Sleep now" / "Shut down now" (only while it counts down - the countdown was seen)
        public void SleepNowFromCard() { List<string> l; lock (Gate) l = E.SleepNow(); DoSleep(l); }
        public string StartSleep(double minutes, bool media, string then)
        {
            try { lock (Gate) E.StartSleep(minutes, media, then); }
            catch (ArgumentException e) { return e.Message; }
            S.SleepMinutes = (int)Math.Max(1, Math.Min(24 * 60, Math.Round(minutes))); S.SleepMedia = media; S.SleepThen = SleepThen.Valid(then); S.Fix(); S.Save();
            WriteStatus(); Refresh(); return null;
        }
        // ---- 1.3: optional hotkeys while gaming (off by default)
        public readonly GameKeys Keys;
        public FakeHotkeyHost FakeKeys;   // tests: the stand-in (created on the first Apply that needs one)
        public int KeyAnswers;            // tests: how many times a hotkey answered something
        public void ApplyKeys() { if (SnapMode) return; Keys.Apply(S); WriteStatus(); }
        void KeyPressed(string what)
        {
            int n = what == "snooze" ? Snooze(null) : Dismiss(null);   // what's ringing now (nothing ringing = nothing happens)
            if (n > 0) KeyAnswers++;
            LogLine("hotkey: " + what + " " + n);
        }
        // ---- 1.3: tell Hallow Remote when something rings, so your phone gets a notice (Remote's own Phone app switches decide; it
        // isn't running = nothing). One line on the family pipe: clock-ring {"kind","title","text","missed","note"}. The words go
        // to Remote only (this Windows user's pipe) - never into a log here.
        // (In test mode Family.PipeName gives Remote's ".test" pipe - a test copy of Remote, never the real one.)
        public Func<string, string> RemotePush = line => Family.Send("Remote", line, 3000);
        public string LastPush;   // "ok" / "error ..." (first words only) / "not running" - for the tests and test mode's log
        public static string RemoteLine(Alert a)
        {
            return "clock-ring " + Family.Json(new Dictionary<string, object> { { "kind", a.Kind }, { "title", a.Title }, { "text", a.Text }, { "missed", a.Missed }, { "note", a.MissedNote } });
        }
        void Push(Alert a)
        {
            if (SnapMode || !S.TellRemote) return;
            var line = RemoteLine(a); var send = RemotePush;
            new Thread(() =>
            {
                string r = null; try { r = send(line); } catch { }
                LastPush = r == null ? "not running" : r == "ok" || r.StartsWith("ok ") ? "ok" : "error";
                LogLine("remote: " + LastPush);
            }) { IsBackground = true, Name = "tell Remote" }.Start();
        }
        void LogLine(string msg) { if (!Paths.TestMode) return; try { File.AppendAllText(Path.Combine(Paths.Dir, "notice.log"), DateTime.Now.ToString("HH:mm:ss") + " " + msg + Environment.NewLine); } catch { } }

        // ================================================================ start
        public void Start(bool hidden)
        {
            if (Paths.TestMode) Notice.Log = msg => LogLine(msg);
            if (!Paths.TestMode) { SetupTray(); try { Toasts.EnsureShortcutId(Program.ExePath); } catch { } }
            overlay = new MiniOverlay(this);
            lock (Gate) E.Tick();   // anything that came due while Hallow Clock wasn't running rings now (with a note)
            Family.Serve("Clock", Command);
            ApplyKeys();   // 1.3: only when the hotkeys switch is on
            var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; tick.Tick += (s, e) => OnTick(); tick.Start();
            var look = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; look.Tick += (s, e) => ApplyLook(false); look.Start();
            if (!Paths.TestMode)
            {
                var host = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) }; host.Tick += (s, e) => CheckTrayHost(); host.Start(); CheckTrayHost();
                var games = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) }; games.Tick += (s, e) => PollGames(); games.Start(); PollGames();
                SystemEvents.PowerModeChanged += OnPower;
                SystemEvents.TimeChanged += OnTimeChanged;
                SystemEvents.SessionSwitch += OnSession;   // 1.5: locked / unlocked (the Missed list)
            }
            WriteStatus();
            DateTime lastCheck;
            if (!Paths.TestMode && (!DateTime.TryParse(S.LastUpdateCheck, CultureInfo.InvariantCulture, DateTimeStyles.None, out lastCheck) || (DateTime.Now - lastCheck).TotalHours > 20)) CheckForUpdate(false);
            CheckBack();   // 1.5: rang while Hallow Clock was closed and you're here: said once
            if (!hidden) OpenMain(null);
            else if (!Paths.TestMode && !S.TrayHintShown) { S.TrayHintShown = true; S.Save(); Balloon("Hallow Clock", "Running in the tray - click the icon for timers, alarms and the stopwatch."); }
            ShowCrashNotice();
        }
        void OnPower(object s, PowerModeChangedEventArgs e) { if (e.Mode == PowerModes.Resume) Ui(() => { lock (Gate) { E.Resumed(); E.Tick(); } }); }
        void OnSession(object s, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.ConsoleDisconnect) lockedCached = true;
            else if (e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.ConsoleConnect) lockedCached = false;
        }
        // 1.5: back (unlocked, the game closed, the mouse moved) with rings you didn't see: say it once - a balloon (or Hallow Hub's
        // notice) "2 alarms and 1 timer rang while you were away", and the window's bar until you look at the Missed page
        public string LastBack;   // what was said last (tests, test mode's log)
        public int BackTold;      // how many times
        public bool CheckBack()
        {
            List<AwayEntry> l;
            lock (Gate) { if (E.PresenceNow() != null) return false; l = E.TakeUntold(); }
            if (l.Count == 0) return false;
            LastBack = AwayLog.Summary(l); BackTold++;
            if (!SnapMode) { balloonPage = "missed"; Balloon("While you were away", LastBack + " See them under Missed in Hallow Clock."); }
            Refresh();
            return true;
        }
        string balloonPage;
        void OnTimeChanged(object s, EventArgs e) { Ui(() => { try { TimeZoneInfo.ClearCachedData(); Places.Forget(); } catch { } lock (Gate) E.Rezone(); if (Main != null) Main.Refresh(); }); }
        void PollGames()
        {
            if (exiting) return;
            new Thread(() =>
            {
                bool changed = false; try { changed = Games.Poll(); } catch { }
                bool g = Games.Current != null || GameWatcher.FullscreenOn;
                var n = Games.CurrentName;
                Ui(() => { gamingCached = g; gameName = n; if (changed) WriteStatus(); });
            }) { IsBackground = true }.Start();
        }
        int ticks;
        void OnTick()
        {
            if (exiting) return;
            ticks++;
            lock (Gate) E.Tick();
            SleepStep();   // 1.6
            if (ticks % 2 == 0) CheckBack();   // 1.5
            if (countdown.Visible) countdown.Update();
            if (Main != null && Main.IsVisible) Main.Tick();
            if (overlay != null) overlay.Update();
            if (ticks % 2 == 0 && tray != null) SetTip(tray, TrayText());
            if (dirty && ticks % 4 == 0) { SaveNow(); WriteStatus(); }   // 1.2: status.json follows a change within 2 s (Hallow Overlay's line)
            else if (ticks % 10 == 0) WriteStatus();
        }
        // 1.2: hear a sound from the window (the alarm sound picker, Settings' Play). Never in tests, test mode or --snap.
        public int Previews;   // tests: how many previews were asked for (none of them made a sound)
        public bool Preview(string sound, int volume)
        {
            Previews++;
            if (SnapMode || Paths.TestMode || Snap.On) return false;
            var wav = Tones.For(S, sound, volume); if (wav == null) return false;
            N.Play(wav, 1); return true;
        }
        public void SaveNow() { if (SnapMode) return; dirty = false; lock (Gate) E.D.SaveTo(Paths.DataFile); }
        public string TrayText()
        {
            string t;
            lock (Gate)
            {
                var now = E.Now; var run = E.D.Timers.Where(x => x.Running).OrderBy(x => x.Remaining(now)).ToList(); var ring = E.RingingNow().Count;
                t = "Hallow Clock"; Sequence sq;
                if (ring > 0) t += " - " + ring + " ringing";
                else if (run.Count > 0) t += " - " + (run.Count == 1 ? "timer " : run.Count + " timers, next ") + T.Span(run[0].Remaining(now));
                else if ((sq = E.D.Sequences.Where(x => x.Run != null).OrderBy(x => x.Run.State == RunStates.Running ? 0 : 1).ThenBy(x => x.StepLeft(now)).FirstOrDefault()) != null) t += " - " + (sq.Run.State == RunStates.Running ? "step " + T.Span(sq.StepLeft(now)) : "sequence " + sq.Run.State) + (sq.Rounds > 1 ? ", round " + sq.Run.Round + " of " + sq.Rounds : "");   // 1.7
                else { var a = E.NextAlarm(); if (a != null) t += " - alarm " + T.Clock(Schedule.ToLocal(T.Utc(a.SnoozeTicks > 0 ? a.SnoozeTicks : a.NextTicks), E.Clock.Zone), S.Use24h); }
                // 1.6: the sleep timer, then the pinned world clocks on their own line
                if (E.Sleep.Counting) t += "\n" + SleepThen.Verb(E.Sleep.Then) + " in " + T.Span(E.Sleep.CountdownLeft(now));
                else if (E.Sleep.On) t += "\nSleep timer " + T.Span(E.Sleep.Left(now));
                var pins = E.PinnedLine(); if (pins.Length > 0) t += "\n" + pins;
            }
            return t.Length > TipMax ? t.Substring(0, TipMax - 1).TrimEnd() + "\u2026" : t;
        }
        // Windows takes 127 characters in a tray tooltip (WinForms checks for 63): set the longer text past its check, else cut to 63
        public const int TipMax = 127;
        static void SetTip(WF.NotifyIcon icon, string text)
        {
            try
            {
                var f = typeof(WF.NotifyIcon).GetField("text", BindingFlags.NonPublic | BindingFlags.Instance);
                var u = typeof(WF.NotifyIcon).GetMethod("UpdateIcon", BindingFlags.NonPublic | BindingFlags.Instance);
                if (f != null && u != null) { if ((string)f.GetValue(icon) == text) return; f.SetValue(icon, text); if (icon.Visible) u.Invoke(icon, new object[] { true }); return; }
            }
            catch { }
            try { icon.Text = text.Length > 63 ? text.Substring(0, 63) : text; } catch { }
        }

        // ================================================================ alerts
        public void Ui(Action a) { if (UiThread.CheckAccess()) a(); else UiThread.BeginInvoke(a); }
        public Route Deliver(Alert a)
        {
            bool gaming = false; List<Mon> mons = null; Mon gm = null; bool toasts = false;
            try { gaming = GamingNow(); } catch { }
            try { mons = MonitorsNow(); } catch { mons = new List<Mon>(); }
            if (gaming) try { gm = GameMonitorNow(mons); } catch { }
            if (!gaming) try { toasts = ToastsWork(); } catch { }
            var r = Router.Decide(S, gaming, mons, gm, toasts);
            lock (Routes) { Routes.Add(r); if (Routes.Count > 50) Routes.RemoveAt(0); }
            string sound = null; bool ramp = false;
            if (a.Kind == Kinds.Alarm) { var al = E.AlarmById(a.ItemId); if (al != null) { sound = al.Sound; ramp = al.Ramp; } }
            // 1.2: an alarm's own sound wins over the default one (also when the default is Silent, or the alarm's is)
            if (Tones.Valid(sound)) r.Sound = sound != Tones.Silent && r.Volume > 0 && (gaming ? S.GameSound : true);
            // 1.2 gentle wake: outside games only (in a game it's one short sound anyway)
            r.Ramp = ramp && !gaming && r.Sound && r.Repeats > 1;
            Router.Soften(r, a, !gaming && E.RingingNow().Any(x => x.Id != a.Id && !x.Quiet && (a.FiredUtc - x.FiredUtc).TotalSeconds < S.RingSeconds));   // 1.7
            if (!a.NoPush) Push(a);   // 1.3: a notice on your phone through Hallow Remote (when it runs and allows it)
            Ui(() =>
            {
                N.Show(a, r);
                if (r.Sound) { if (r.Ramp) N.PlaySeries(Tones.Ramp(S, sound, r.Volume), r.Repeats); else N.Play(Tones.For(S, sound, r.Volume), r.Repeats); }
                if (Main != null && Main.IsVisible) Main.Refresh();
            });
            return r;
        }
        public int Dismiss(string id)
        {
            List<Alert> before; int n;
            lock (Gate) { before = E.RingingNow(); n = E.Dismiss(id); }
            AfterAnswer(before);
            return n;
        }
        public int Snooze(string id)
        {
            List<Alert> before; int n;
            lock (Gate) { before = E.RingingNow(); n = E.Snooze(id); }
            AfterAnswer(before);
            return n;
        }
        // 1.7: a sequence button (start, pause, go, skip, stop) - also takes away the card it answered
        public bool Seq(Func<bool> act)
        {
            List<Alert> before; bool ok;
            lock (Gate) { before = E.RingingNow(); ok = act(); }
            AfterAnswer(before); WriteStatus(); return ok;
        }
        // the card's "Start step" (null = this alert isn't a sequence waiting for you)
        public Action ReadyFor(Alert a)
        {
            if (a == null || !a.Sequence) return null; var id = a.ItemId;
            lock (Gate) { var q = E.SequenceById(id); if (q == null || q.Run == null || q.Run.State != RunStates.Waiting) return null; }
            return () => Seq(() => E.SeqGo(id));
        }
        void AfterAnswer(List<Alert> before)
        {
            List<Alert> after; lock (Gate) after = E.RingingNow();
            Ui(() =>
            {
                foreach (var a in before.Where(b => !after.Any(x => x.Id == b.Id))) N.Hide(a.Id);
                if (after.Count == 0) N.StopSound();
                if (Main != null) Main.Refresh();
            });
        }

        // ================================================================ windows
        public bool ShowsWindows { get { return !Paths.TestMode || Environment.GetEnvironmentVariable("HALLOW_CLOCK_TEST_SHOW") == "1"; } }
        public void OpenMain(string page)
        {
            if (!ShowsWindows || exiting || SnapMode) return;
            if (Main == null) { Main = new MainWindow(this); Main.Closed += (s, e) => Main = null; }
            if (page != null) Main.Go(page); else Main.Refresh();
            Main.Show(); if (Main.WindowState == WindowState.Minimized) Main.WindowState = WindowState.Normal; Main.Activate();
        }
        public void OpenFolder(string path)
        {
            if (SnapMode || Paths.TestMode) return;
            try { Directory.CreateDirectory(path); Process.Start("explorer.exe", "\"" + path + "\""); } catch { }
        }
        void ShowCrashNotice()
        {
            if (Paths.TestMode) return;
            var f = Crash.Files().FirstOrDefault(); if (f == null || f.Name == S.LastCrashShown) return;
            S.LastCrashShown = f.Name; S.Save();
            if (f.LastWriteTime < DateTime.Now.AddDays(-30)) return;
            Balloon("Hallow Clock closed unexpectedly last time", "A crash report was saved on this PC (Settings > About > Crash reports). Nothing was sent anywhere.");
        }
        public void Flash(string icon, string msg, double seconds) { if (Paths.TestMode) { LogLine(msg); return; } if (!SnapMode) notice.Flash(icon, msg, seconds); }
        public void OverlayChanged() { if (overlay != null) { overlay.Close(); overlay.Update(); } WriteStatus(); }

        string lookKey;
        public void ApplyLook(bool force)
        {
            try
            {
                var hex = Accent.Pick(S.UseHallowAccent); var light = Look.Resolve(S.Look, Accent.FilePath); var key = hex + light;
                if (!force && (key == lookKey || (lookKey == null && hex == Accent.Hex && light == Look.IsLight))) { lookKey = key; return; }
                lookKey = key; Accent.Hex = hex; Look.IsLight = light; Program.LoadTheme(Application.Current);
                Look.TitleBars();
                if (Main != null) Main.Rebuild();
                if (overlay != null) overlay.Close();
                WriteStatus();
            }
            catch { }
        }

        // ================================================================ tray / Hallow Hub's one icon
        void SetupTray()
        {
            trayMenu = new WF.ContextMenuStrip();
            trayMenu.Opening += (s, e) => FillTrayMenu();
            tray = new WF.NotifyIcon { Text = "Hallow Clock", ContextMenuStrip = trayMenu, Visible = true };
            try { tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Program.ExePath); } catch { }
            tray.MouseClick += (s, e) => { if (e.Button == WF.MouseButtons.Left) Ui(() => OpenMain(null)); };
            tray.BalloonTipClicked += (s, e) => Ui(() => { var p = balloonPage; balloonPage = null; OpenMain(p); });   // 1.5: "while you were away" opens the Missed page
            FillTrayMenu();
        }
        void FillTrayMenu()
        {
            trayMenu.Items.Clear();
            foreach (var it in MenuItems())
            {
                var d = (Dictionary<string, object>)it; var id = (string)d["id"];
                if (id == "-") { trayMenu.Items.Add(new WF.ToolStripSeparator()); continue; }
                var mi = new WF.ToolStripMenuItem((string)d["label"]);
                if (d.ContainsKey("enabled") && !(bool)d["enabled"]) mi.Enabled = false;
                if (id == "open") mi.Font = new System.Drawing.Font(mi.Font, System.Drawing.FontStyle.Bold);
                mi.Click += (s, e) => UiThread.BeginInvoke(new Action(() => Invoke(id)), DispatcherPriority.Background);
                trayMenu.Items.Add(mi);
            }
            trayMenu.Items.Add(new WF.ToolStripSeparator());
            var q = new WF.ToolStripMenuItem("Quit"); q.Click += (s, e) => UiThread.BeginInvoke(new Action(Quit)); trayMenu.Items.Add(q);
        }
        void CheckTrayHost()
        {
            if (tray == null || checkingHost) return;
            if (!S.UseHallowIcon) { SetHosted(false); return; }
            checkingHost = true;
            new Thread(() =>
            {
                var r = Family.Send("Hub", "tray-host", 1500);
                bool on = r != null && r.StartsWith("ok ") && System.Text.RegularExpressions.Regex.IsMatch(r, "\"on\"\\s*:\\s*true");
                Ui(() => { checkingHost = false; SetHosted(on && S.UseHallowIcon); });
            }) { IsBackground = true }.Start();
        }
        void SetHosted(bool on) { var was = hostedByHub; hostedByHub = on; if (tray != null && !exiting) tray.Visible = !on; if (was != on) WriteStatus(); }
        public void Balloon(string title, string text)
        {
            if (Paths.TestMode) { LogLine(title + " | " + text); return; }
            if (tray == null) return;
            if (!hostedByHub) { tray.ShowBalloonTip(5000, title, text, WF.ToolTipIcon.None); return; }
            new Thread(() =>
            {
                var r = Family.Send("Hub", "notify Clock\t" + title + "\t" + text, 3000);
                if (r == null || !(r == "ok" || r.StartsWith("ok "))) Ui(() => { tray.Visible = true; tray.ShowBalloonTip(5000, title, text, WF.ToolTipIcon.None); });
            }) { IsBackground = true }.Start();
        }

        // ================================================================ the family pipe
        static string Ok(Dictionary<string, object> d) { return "ok " + Family.Json(d); }
        public static readonly string[] PageIds = { "timers", "alarms", "stopwatch", "focus", "reminders", "clocks", "countdowns", "missed", "settings" };   // 1.5: missed; 1.6: focus; 1.7: countdowns
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static bool Minutes(string s, out double min)
        {
            min = 0; s = (s ?? "").Trim().ToLowerInvariant();
            if (s.EndsWith("m")) s = s.Substring(0, s.Length - 1);
            return double.TryParse(s, NumberStyles.Float, Inv, out min) && min > 0 && min <= 6000 && !double.IsNaN(min);
        }
        public string Command(string line)
        {
            line = (line ?? "").Trim();
            var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "error no command";
            var cmd = parts[0].ToLowerInvariant(); var arg = parts.Length > 1 ? parts[1].ToLowerInvariant() : "";
            Func<int, string> rest = n => { var p = line.Split(new[] { ' ' }, n + 1, StringSplitOptions.RemoveEmptyEntries); return p.Length > n ? p[n].Trim() : ""; };
            switch (cmd)
            {
                case "ping": return Ok(new Dictionary<string, object> { { "app", "Clock" }, { "version", Program.Version }, { "look", Look.IsLight ? "light" : "dark" } });
                case "status": return "ok " + StatusJson();
                case "open":
                    if (arg != "" && !PageIds.Contains(arg)) return "error use open [" + string.Join("|", PageIds) + "]";
                    Ui(() => OpenMain(arg == "" ? null : arg)); return "ok";
                case "timer":
                    {
                        double min; if (!Minutes(arg, out min)) return "error use timer <minutes> [label]   (minutes 0.1 to 6000)";
                        ClockTimer t; lock (Gate) t = E.AddTimer(min * 60, rest(2), true);
                        Ui(Refresh);
                        return Ok(new Dictionary<string, object> { { "id", t.Id }, { "seconds", (int)Math.Round(t.TotalSec) } });
                    }
                case "remind":
                    {
                        double min; Reminder r; string err = null;
                        lock (Gate)
                        {
                            if (Minutes(arg, out min)) r = E.AddReminder(E.Now.AddSeconds(Math.Round(min * 60)), rest(2));
                            else if (rest(1).Length == 0) { r = null; err = "use remind <minutes> <text>, or remind <text with a time> (\"in 20 min\", \"at 9pm\", \"tomorrow 8:00\")"; }
                            else r = E.AddReminder(rest(1), out err);
                        }
                        if (r == null) return "error " + err;
                        Ui(Refresh);
                        DateTime due; lock (Gate) due = Schedule.ToLocal(T.Utc(r.DueTicks), E.Clock.Zone);
                        return Ok(new Dictionary<string, object> { { "id", r.Id }, { "due", Family.Time(due) } });
                    }
                case "stopwatch":
                    {
                        lock (Gate)
                        {
                            if (arg == "start") E.WatchStart();
                            else if (arg == "stop") E.WatchStop();
                            else if (arg == "lap") { if (!E.WatchLap()) return "error the stopwatch isn't running"; }
                            else if (arg == "reset") E.WatchReset();
                            else if (arg != "") return "error use stopwatch start|stop|lap|reset";
                        }
                        Ui(Refresh);
                        lock (Gate) return Ok(new Dictionary<string, object> { { "running", E.Watch.Running }, { "ms", (long)E.Watch.ElapsedMs(E.Now) }, { "laps", E.Watch.Laps.Count } });
                    }
                case "list": lock (Gate) return Ok(ListData());
                case "undo":   // 1.4: puts back the last timer / alarm / reminder removed (within ClockEngine.UndoSeconds)
                    {
                        string kind; lock (Gate) kind = E.Undo();
                        if (kind == null) return "error nothing to undo";
                        Ui(Refresh); return "ok " + kind;
                    }
                case "pause": case "resume": case "cancel": case "plus": case "reset":
                    {
                        if (arg == "") return "error use " + cmd + " <id>" + (cmd == "plus" ? " [minutes]" : "");
                        double plusMin = 1;   // 1.2: plus <id> [minutes]
                        if (cmd == "plus" && parts.Length > 2 && !Minutes(parts[2], out plusMin)) return "error use plus <id> [minutes]   (minutes 0.1 to 6000)";
                        bool done; List<Alert> before;
                        lock (Gate) before = E.RingingNow();
                        lock (Gate) done = cmd == "pause" ? E.Pause(arg) : cmd == "resume" ? E.Resume(arg) : cmd == "plus" ? E.PlusMinutes(arg, plusMin) : cmd == "reset" ? E.ResetTimer(arg) : E.Cancel(arg);
                        if (!done) return "error no such " + (cmd == "cancel" ? "timer, reminder or alarm" : "timer") + (cmd == "pause" ? " running" : "");
                        AfterAnswer(before);   // resume / +1 min / reset / cancel also stop that item ringing
                        Ui(Refresh); return "ok";
                    }
                case "quick":   // 1.2: quick +5 / +10 / +15 - more time on the ringing / next timer, or a new timer
                    {
                        double min; if (!Minutes(arg, out min)) return "error use quick <minutes>   (e.g. quick 5)";
                        ClockTimer t; bool extended; List<Alert> before;
                        lock (Gate) { before = E.RingingNow(); t = E.Quick(min, out extended); }
                        AfterAnswer(before);
                        Ui(Refresh);
                        lock (Gate) return Ok(new Dictionary<string, object> { { "id", t.Id }, { "extended", extended }, { "seconds", (int)Math.Ceiling(t.Remaining(E.Now)) } });
                    }
                case "rename":   // 1.2: rename <id> <name> - a timer's or an alarm's name, or a reminder's words (same id)
                    {
                        if (arg == "") return "error use rename <id> <name>";
                        var name = rest(2); bool done = false; string err = null;
                        lock (Gate)
                        {
                            if (E.Timer(arg) != null) done = E.RenameTimer(arg, name);
                            else if (E.AlarmById(arg) != null) { var sp = AlarmSpec.Of(E.AlarmById(arg)); sp.Label = name; done = E.EditAlarm(arg, sp); }
                            else if (E.ReminderById(arg) != null) { if (name.Length == 0) err = "a reminder needs some words"; else done = E.EditReminder(arg, name, null, out err); }
                            else err = "no such timer, alarm or reminder";
                        }
                        if (!done) return "error " + (err ?? "couldn't rename that");
                        Ui(Refresh); return "ok";
                    }
                case "skip": case "unskip": case "duplicate":   // 1.2: an alarm by id
                    {
                        if (arg == "") return "error use " + cmd + " <alarm id>";
                        string newId = null; bool done;
                        lock (Gate)
                        {
                            if (cmd == "duplicate") { var cp = E.DuplicateAlarm(arg); done = cp != null; if (cp != null) newId = cp.Id; }
                            else done = cmd == "skip" ? E.SkipNext(arg) : E.Unskip(arg);
                        }
                        if (!done) return "error " + (cmd == "skip" ? "no such repeating alarm that's on (or it's skipping already)" : cmd == "unskip" ? "no such alarm skipping a ring" : "no such alarm");
                        Ui(Refresh);
                        if (newId != null) return Ok(new Dictionary<string, object> { { "id", newId } });
                        lock (Gate) { var a = E.AlarmById(arg); return Ok(new Dictionary<string, object> { { "next", a.NextTicks > 0 ? Family.Time(Schedule.ToLocal(T.Utc(a.NextTicks), E.Clock.Zone)) : null } }); }
                    }
                case "sound":   // 1.2: sound <alarm id> <chime|bell|beep|digital|soft|rise|custom|silent|default>
                    {
                        var tone = parts.Length > 2 ? parts[2].ToLowerInvariant() : "";
                        if (arg == "" || !(tone == "default" || Tones.Valid(tone))) return "error use sound <alarm id> <" + string.Join("|", Tones.Builtin) + "|custom|silent|default>";
                        bool done; lock (Gate) done = E.SetAlarmSound(arg, tone == "default" ? null : tone);
                        if (!done) return "error no such alarm";
                        Ui(Refresh); return "ok";
                    }
                case "pomodoro":   // 1.3: pomodoro [start|stop|next|status]
                    {
                        if (arg != "" && arg != "start" && arg != "stop" && arg != "next" && arg != "status") return "error use pomodoro start|stop|next|status";
                        List<Alert> before; lock (Gate) before = E.RingingNow();
                        lock (Gate)
                        {
                            if (arg == "start") E.StartPomodoro();
                            else if (arg == "stop") { if (!E.StopPomodoro()) return "error the pomodoro isn't on"; }
                            else if (arg == "next") { if (E.NextPomodoro(true) == null) return "error the pomodoro isn't on"; }
                        }
                        if (arg != "" && arg != "status") { AfterAnswer(before); Ui(Refresh); }
                        lock (Gate) return Ok(PomodoroData());
                    }
                case "sleep":   // 1.6: sleep [status] | sleep <minutes> [media|nomedia] [none|screens|sleep|shutdown] | sleep add <minutes> | sleep cancel
                    {
                        if (arg == "" || arg == "status") { lock (Gate) return Ok(SleepData()); }
                        if (arg == "cancel") { if (!CancelSleep()) return "error the sleep timer isn't on"; lock (Gate) return Ok(SleepData()); }
                        if (arg == "add")
                        {
                            double am; if (parts.Length < 3 || !Minutes(parts[2], out am)) return "error use sleep add <minutes>";
                            bool ok; lock (Gate) ok = E.AddSleep(am);
                            if (!ok) return "error the sleep timer isn't counting (or it's in its last 60 s)";
                            Ui(Refresh); lock (Gate) return Ok(SleepData());
                        }
                        double sm; if (!Minutes(arg, out sm) || sm > 24 * 60) return "error use sleep <minutes> [media|nomedia] [none|screens|sleep|shutdown], sleep add <minutes>, sleep cancel";
                        bool media = true; string then = SleepThen.None;
                        foreach (var w in parts.Skip(2).Select(x => x.ToLowerInvariant()))
                        {
                            if (w == "media") media = true; else if (w == "nomedia" || w == "no-media") media = false;
                            else if (SleepThen.All.Contains(w)) then = w; else if (w == "off" || w == "screen") then = SleepThen.Screens;
                            else return "error unknown word \"" + w + "\" - use media, nomedia, none, screens, sleep or shutdown";
                        }
                        var err = StartSleep(sm, media, then);
                        if (err != null) return "error " + err;
                        lock (Gate) return Ok(SleepData());
                    }
                case "alarm":   // 1.6: alarm <time> [once|daily|weekdays|weekends|mon,wed,fri] [name...]
                    {
                        int h, m; if (arg == "" || !Entry.ClockTime(parts[1], out h, out m)) return "error use alarm <time> [once|daily|weekdays|weekends|mon,wed,fri] [name]   (time like 07:30 or 7:30pm)";
                        int days = 0; var nameAt = 2;
                        if (parts.Length > 2 && Entry.Days(parts[2], out days)) nameAt = 3; else days = 0;
                        Alarm a; lock (Gate) a = E.AddAlarm(new AlarmSpec { Hour = h, Minute = m, Days = days, Label = rest(nameAt) });
                        Ui(Refresh);
                        lock (Gate) return Ok(new Dictionary<string, object> { { "id", a.Id }, { "time", a.Hour.ToString("00") + ":" + a.Minute.ToString("00") }, { "days", a.DaysText }, { "next", Family.Time(Schedule.ToLocal(T.Utc(a.NextTicks), E.Clock.Zone)) } });
                    }
                case "dismiss": { var n = Dismiss(arg == "" ? null : parts[1]); return Ok(new Dictionary<string, object> { { "dismissed", n } }); }
                case "snooze": { var n = Snooze(arg == "" ? null : parts[1]); return Ok(new Dictionary<string, object> { { "snoozed", n }, { "minutes", S.SnoozeMinutes } }); }
                case "menu": return Ok(new Dictionary<string, object> { { "app", "Clock" }, { "items", MenuItems() } });
                case "invoke":
                    {
                        string err = null; var id = parts.Length > 1 ? parts[1] : "";
                        if (UiThread.CheckAccess()) err = Invoke(id);
                        else if (UiThread.BeginInvoke(new Action(() => err = Invoke(id))).Wait(TimeSpan.FromSeconds(10)) != DispatcherOperationStatus.Completed) return "error busy";
                        return err == null ? "ok" : "error " + err;
                    }
                case "quit": new System.Threading.Timer(_ => Ui(Quit), null, 300, Timeout.Infinite); return "ok";
            }
            return "error unknown command";
        }
        void Refresh() { if (Main != null && Main.IsVisible) Main.Refresh(); }
        // 1.3: the pomodoro for the pipe and list (with the gate held)
        public Dictionary<string, object> PomodoroData()
        {
            var p = E.Pomodoro; var t = p.On ? E.Timer(p.TimerId) : null;
            return new Dictionary<string, object> { { "on", p.On }, { "phase", p.On ? p.Phase : null }, { "round", p.On ? (object)p.Round : null }, { "rounds", S.PomoRounds },
                { "id", t == null ? null : t.Id }, { "state", t == null ? null : t.State }, { "seconds", t == null ? null : (object)(int)Math.Ceiling(t.Remaining(E.Now)) },
                { "focus", S.PomoFocus }, { "short", S.PomoShort }, { "long", S.PomoLong }, { "auto", S.PomoAuto },
                { "today", E.FocusToday().Sessions }, { "todayMinutes", (int)Math.Round(E.FocusToday().Minutes) }, { "streak", E.FocusStreak() } };   // 1.6
        }
        // list: what Hallow Remote shows (labels ARE here: the pipe only answers this Windows user)
        public Dictionary<string, object> ListData()
        {
            var now = E.Now; var z = E.Clock.Zone;
            return new Dictionary<string, object> {
                { "timers", E.D.Timers.Select(t => (object)new Dictionary<string, object> { { "id", t.Id }, { "label", t.Label }, { "state", t.State }, { "seconds", (int)Math.Ceiling(t.Remaining(now)) }, { "total", (int)Math.Round(t.TotalSec) } }).ToList() },
                { "alarms", E.D.Alarms.Select(a => (object)new Dictionary<string, object> { { "id", a.Id }, { "label", a.Label }, { "time", a.Hour.ToString("00") + ":" + a.Minute.ToString("00") }, { "days", a.DaysText }, { "on", a.On },
                    { "zone", a.Zone }, { "next", a.NextTicks > 0 ? Family.Time(Schedule.ToLocal(T.Utc(a.SnoozeTicks > 0 ? a.SnoozeTicks : a.NextTicks), z)) : null },
                    // 1.2
                    { "sound", a.Sound }, { "ramp", a.Ramp }, { "everyDays", a.EveryDays }, { "skipping", a.SkipTicks > 0 ? Family.Time(Schedule.ToLocal(T.Utc(a.SkipTicks), z)) : null } }).ToList() },
                { "reminders", E.D.Reminders.OrderBy(r => r.DueTicks).Select(r => (object)new Dictionary<string, object> { { "id", r.Id }, { "text", r.Text }, { "due", Family.Time(Schedule.ToLocal(T.Utc(r.DueTicks), z)) } }).ToList() },
                { "stopwatch", new Dictionary<string, object> { { "running", E.Watch.Running }, { "ms", (long)E.Watch.ElapsedMs(now) }, { "laps", E.Watch.Laps.Count } } },
                { "ringing", E.RingingNow().Select(a => (object)new Dictionary<string, object> { { "id", a.Id }, { "kind", a.Kind }, { "item", a.ItemId }, { "title", a.Title }, { "text", a.Text }, { "missed", a.Missed } }).ToList() },
                { "pomodoro", PomodoroData() },   // 1.3
                // 1.6: the world clocks (with the time there now) and the sleep timer
                { "worldClocks", E.D.Clocks.Select(c => { var tz = Places.Find(c.Zone); return (object)new Dictionary<string, object> { { "zone", c.Zone }, { "name", tz == null ? c.Label : c.Name(tz) }, { "pinned", c.Pinned },
                    { "time", tz == null ? null : Family.Time(Schedule.ToLocal(now, tz)) }, { "offsetMinutes", tz == null ? (object)null : (int)tz.GetUtcOffset(now).TotalMinutes } }; }).ToList() },
                { "sleep", SleepData() },
            };
        }
        // 1.6: the sleep timer for the pipe and list (with the gate held)
        public Dictionary<string, object> SleepData()
        {
            var s = E.Sleep; var now = E.Now;
            return new Dictionary<string, object> { { "on", s.On }, { "seconds", s.On ? (object)(int)Math.Ceiling(s.Left(now)) : null }, { "media", s.On && s.Media }, { "then", s.On ? s.Then : null },
                { "countdown", s.Counting }, { "countdownSeconds", s.Counting ? (object)(int)Math.Ceiling(s.CountdownLeft(now)) : null }, { "waitingForGame", s.On && s.Held }, { "note", s.Note } };
        }
        public List<object> MenuItems()
        {
            Func<string, string, Dictionary<string, object>> it = (id, label) => new Dictionary<string, object> { { "id", id }, { "label", label } };
            var l = new List<object> { it("open", "Open Hallow Clock"), new Dictionary<string, object> { { "id", "-" } } };
            int ring; bool watch; lock (Gate) { ring = E.RingingNow().Count; watch = E.Watch.Running; }
            if (ring > 0) { l.Add(it("dismiss", ring == 1 ? "Dismiss" : "Dismiss all (" + ring + ")")); l.Add(it("snooze", "Snooze " + S.SnoozeMinutes + " min")); l.Add(new Dictionary<string, object> { { "id", "-" } }); }
            foreach (var p in S.Presets.Take(4)) l.Add(it("timer" + p, "Timer " + p + " min"));
            // 1.2 quick +5 / +10 / +15: on the ringing / next timer when there is one, else a new timer
            bool target; lock (Gate) target = E.QuickTarget() != null;
            foreach (var q in QuickMinutes) l.Add(it("quick" + q, target ? "+" + q + " min on the next timer" : "+" + q + " min timer"));
            l.Add(it("stopwatch", watch ? "Stop the stopwatch" : "Start the stopwatch"));
            bool pomo; lock (Gate) pomo = E.Pomodoro.On;
            l.Add(it("pomodoro", pomo ? "Stop the pomodoro" : "Start a pomodoro"));   // 1.3
            bool sleepOn; lock (Gate) sleepOn = E.Sleep.On;   // 1.6
            l.Add(sleepOn ? it("sleep-cancel", "Cancel the sleep timer") : it("sleep" + S.SleepMinutes, "Sleep timer " + S.SleepMinutes + " min"));
            l.Add(it("overlay", S.Overlay ? "Hide the mini overlay" : "Show the mini overlay"));
            l.Add(new Dictionary<string, object> { { "id", "-" } });
            l.Add(it("alarms", "Alarms")); l.Add(it("reminders", "Reminders")); l.Add(it("settings", "Settings"));
            return l;
        }
        public static readonly int[] QuickMinutes = { 5, 10, 15 };
        public string Invoke(string id)
        {
            id = id ?? "";
            if (id.StartsWith("quick"))
            {
                int m; if (!int.TryParse(id.Substring(5), out m) || m <= 0 || m > 6000) return "unknown item";
                bool extended; List<Alert> before;
                lock (Gate) { before = E.RingingNow(); E.Quick(m, out extended); }
                AfterAnswer(before);
                Flash("hourglass-half", extended ? "+" + m + " min on the timer" : m + " min timer started", 2.5); Refresh(); return null;
            }
            if (id == "sleep-cancel") { if (CancelSleep()) Flash("moon", "Sleep timer cancelled", 2.5); return null; }   // 1.6
            if (id.StartsWith("sleep"))
            {
                int m; if (!int.TryParse(id.Substring(5), out m) || m <= 0 || m > 24 * 60) return "unknown item";
                var err = StartSleep(m, S.SleepMedia, S.SleepThen); if (err != null) return err;
                Flash("moon", "Sleep timer " + m + " min - " + SleepTimer.Plan(S.SleepMedia, S.SleepThen).ToLowerInvariant(), 2.5); return null;
            }
            if (id.StartsWith("timer"))
            {
                int m; if (!int.TryParse(id.Substring(5), out m) || m <= 0 || m > 6000) return "unknown item";
                lock (Gate) E.AddTimer(m * 60, null, true); Flash("hourglass-half", m + " min timer started", 2.5); Refresh(); return null;
            }
            switch (id)
            {
                case "open": OpenMain(null); return null;
                case "dismiss": Dismiss(null); return null;
                case "snooze": Snooze(null); return null;
                case "stopwatch": lock (Gate) { if (E.Watch.Running) E.WatchStop(); else E.WatchStart(); } Refresh(); return null;
                case "pomodoro":   // 1.3: start / stop
                    {
                        bool on; List<Alert> before; lock (Gate) { before = E.RingingNow(); on = E.Pomodoro.On; if (on) E.StopPomodoro(); else E.StartPomodoro(); }
                        AfterAnswer(before); Flash("hourglass-half", on ? "Pomodoro stopped" : "Pomodoro started - " + S.PomoFocus + " min focus", 2.5); Refresh(); return null;
                    }
                case "overlay": S.Overlay = !S.Overlay; S.Save(); OverlayChanged(); return null;
                case "alarms": case "reminders": case "settings": case "timers": case "stopwatch-page": case "clocks": case "missed": case "focus": case "countdowns": OpenMain(id == "stopwatch-page" ? "stopwatch" : id); return null;
            }
            return "unknown item";
        }

        // ---- status.json: counts and states only - never a label, a reminder's words or a game's name
        public string StatusJson()
        {
            var d = new Dictionary<string, object> { { "app", "Clock" }, { "version", Program.Version }, { "updated", Family.Time(DateTime.Now) }, { "running", !exiting } };
            lock (Gate) foreach (var kv in E.StatusNumbers()) d[kv.Key] = kv.Value;
            bool g = false; try { g = GamingNow(); } catch { }
            d["gaming"] = g; d["overlay"] = S.Overlay; d["trayHosted"] = hostedByHub; d["look"] = Look.IsLight ? "light" : "dark";
            d["hotkeys"] = Keys.On; d["tellRemote"] = S.TellRemote;   // 1.3: the hotkeys are registered now; rings go to Hallow Remote
            d["lastCrash"] = Crash.Last().HasValue ? Family.Time(Crash.Last().Value) : null;
            return Family.Json(d);
        }
        public void WriteStatus() { if (SnapMode) return; var json = StatusJson(); new Thread(() => Family.WriteStatus(json)) { IsBackground = true }.Start(); }

        // ================================================================ updates
        GhRelease pending;
        public string UpdateText;
        public void CheckForUpdate(bool manual)
        {
            if (Paths.TestMode || SnapMode) return;
            if (manual) UpdateText = "Checking for a newer Hallow Clock...";
            new Thread(() =>
            {
                var r = Updater.Latest();
                Ui(() =>
                {
                    S.LastUpdateCheck = DateTime.Now.ToString("s", CultureInfo.InvariantCulture); S.Save();
                    if (r == null) { if (manual) UpdateText = "Couldn't reach the update server - try again later."; }
                    else if (!Updater.IsNewer(r)) { if (manual) UpdateText = "You have the newest version (v" + Program.Version + ")."; }
                    else { pending = r; UpdateText = "Hallow Clock v" + Updater.Ver(r.Version) + " is available."; if (!manual) Balloon("Hallow Clock", UpdateText + " Open Settings to update."); }
                    if (Main != null) Main.Refresh();
                });
            }) { IsBackground = true }.Start();
        }
        public bool HasUpdate { get { return pending != null; } }
        public void InstallUpdate(Window owner)
        {
            if (pending == null) return;
            if (!Ask.Confirm(owner, "Install Hallow Clock v" + Updater.Ver(pending.Version) + " now?", "It downloads from Hallow's release page, checks the file, and reopens by itself. Your timers, alarms and settings are kept.", "Install update", "Not now", false)) return;
            var r = pending; UpdateText = "Updating..."; SaveNow();
            new Thread(() => { var err = Updater.Install(r); Ui(() => { UpdateText = err ?? "Installing - Hallow Clock reopens by itself."; if (Main != null) Main.Refresh(); }); }) { IsBackground = true }.Start();
        }

        public void Quit()
        {
            if (exiting) return; exiting = true;
            try { SaveNow(); } catch { }
            try { Family.WriteStatus(StatusJson()); } catch { }
            Family.Stopping = true;
            if (!Paths.TestMode) { try { SystemEvents.PowerModeChanged -= OnPower; SystemEvents.TimeChanged -= OnTimeChanged; SystemEvents.SessionSwitch -= OnSession; } catch { } }
            try { Keys.Off(); } catch { }   // 1.3: the hotkeys go with it
            var sn = N as ScreenNotifier; if (sn != null) sn.CloseAll();
            if (overlay != null) overlay.Close();
            try { countdown.Close(); } catch { }   // 1.6: a sleep timer goes with it (nothing sleeps after Quit)
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            foreach (Window w in Application.Current.Windows.Cast<Window>().ToList()) try { w.Close(); } catch { }
            Application.Current.Shutdown();
        }
        public string GameName { get { return gameName; } }
    }
}
