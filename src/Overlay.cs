// Hallow Clock - its own small windows that NEVER take focus (safe over a game): the alert card, the in-game banner and the mini
// timer overlay. WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST, shown with SW_SHOWNOACTIVATE, WM_MOUSEACTIVATE answered with
// MA_NOACTIVATE, nothing in them can take keyboard focus, no taskbar button (the same way as Hallow Gear's pop-up). The banner and
// the mini overlay are also click-through (WS_EX_TRANSPARENT): your mouse goes to the game underneath. They only ever sit in a
// corner of a screen - never over its middle - and nothing here minimises, moves or touches the game's window.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace HallowClock
{
    public sealed class NoFocusWindow : IDisposable
    {
        public const int WS_POPUP = unchecked((int)0x80000000), WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80, WS_EX_TOPMOST = 0x8, WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000;
        public const int ExStyle = WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST;
        const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3, SW_SHOWNOACTIVATE = 4, SW_HIDE = 0, GWL_EXSTYLE = -20;
        const int SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10, SWP_NOOWNERZORDER = 0x200;
        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, int flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }

        readonly HwndSource src; public IntPtr Handle { get { return src.Handle; } }
        public Mon Monitor; public string Corner, Id; public bool Closed;
        public event Action Dismissed;
        // created hidden, on the given monitor so it gets that monitor's DPI
        public NoFocusWindow(FrameworkElement content, int x, int y, bool clickThrough)
        {
            var p = new HwndSourceParameters("Hallow Clock") { WindowStyle = WS_POPUP, ExtendedWindowStyle = ExStyle | (clickThrough ? WS_EX_TRANSPARENT : 0), PositionX = x, PositionY = y, Width = 1, Height = 1, UsesPerPixelTransparency = true };
            src = new HwndSource(p) { SizeToContent = SizeToContent.WidthAndHeight };
            src.AddHook(Hook);
            src.CompositionTarget.BackgroundColor = Colors.Transparent;
            src.RootVisual = content;
        }
        static IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == WM_MOUSEACTIVATE) { handled = true; return new IntPtr(MA_NOACTIVATE); }   // a click doesn't activate it (the game keeps focus)
            return IntPtr.Zero;
        }
        public void SetContent(FrameworkElement content) { if (!Closed) src.RootVisual = content; }
        public int ExStyleNow { get { return GetWindowLong(Handle, GWL_EXSTYLE); } }
        public int PixelWidth { get { RECT r; GetWindowRect(Handle, out r); return r.R - r.L; } }
        public int PixelHeight { get { RECT r; GetWindowRect(Handle, out r); return r.B - r.T; } }
        public double Scale { get { var fe = src.RootVisual as FrameworkElement; return fe == null || fe.ActualWidth <= 0 ? 1 : Math.Max(1.0, PixelWidth / fe.ActualWidth); } }
        public void MoveTo(int x, int y) { SetWindowPos(Handle, HWND_TOPMOST, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER); }
        public void ShowNoActivate() { ShowWindow(Handle, SW_SHOWNOACTIVATE); SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE | SWP_NOOWNERZORDER); }
        public void HideWindow() { ShowWindow(Handle, SW_HIDE); }
        public void Close() { if (Closed) return; Closed = true; try { src.Dispose(); } catch { } var h = Dismissed; if (h != null) h(); }
        public void Dispose() { Close(); }
    }

    // ---------------- what they look like (theme brushes, so light / dark follow Hallow Clock's look)
    public static class Cards
    {
        static FrameworkElement Brand()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            try { sp.Children.Add(new Image { Source = Program.AppIcon(), Width = 14, Height = 14, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center }); } catch { }
            sp.Children.Add(new TextBlock { Text = "HALLOW", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Accent.Brush, VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = " Clock", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Ui.Res("Muted"), VerticalAlignment = VerticalAlignment.Center });
            return sp;
        }
        static Border Link(string text, bool accent, Action click)
        {
            var b = new Border { Background = accent ? Accent.FillBrush : Ui.Res("PanelHi"), BorderBrush = Ui.Res("Line"), BorderThickness = new Thickness(accent ? 0 : 1), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 5, 12, 6), Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand, Focusable = false };
            b.Child = new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = accent ? Accent.FillTextBrush : Ui.Res("Text") };
            if (click != null) b.MouseLeftButtonUp += (s, e) => { e.Handled = true; click(); };
            return b;
        }
        // the alert card: on the main monitor outside games, or on another monitor while a game runs. Snooze / Dismiss / Open.
        public static FrameworkElement Alert(Alert a, int snoozeMinutes, Action snooze, Action dismiss, Action open, Action ready = null)
        {
            var card = new Border { Width = 340, Background = Ui.Res("Panel"), BorderBrush = Accent.Brush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Focusable = false, Cursor = Cursors.Arrow };
            var sp = new StackPanel { Margin = new Thickness(16, 12, 14, 14) };
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var x = new TextBlock { Text = "✕", Foreground = Ui.Res("Muted"), FontSize = 12, Padding = new Thickness(6, 0, 2, 4), ToolTip = "Dismiss", Cursor = Cursors.Hand, Focusable = false };
            if (dismiss != null) x.MouseLeftButtonUp += (s, e) => { e.Handled = true; dismiss(); };
            DockPanel.SetDock(x, Dock.Right); head.Children.Add(x); head.Children.Add(Brand()); sp.Children.Add(head);
            var row = new DockPanel();
            var ic = Icons.Make(a.Icon, 26, Accent.Brush); ic.Margin = new Thickness(0, 2, 14, 0); ic.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(ic, Dock.Left); row.Children.Add(ic);
            var txt = new StackPanel();
            txt.Children.Add(new TextBlock { Text = a.Title ?? "", FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Ui.Res("Text"), TextWrapping = TextWrapping.Wrap });
            if (!string.IsNullOrEmpty(a.Text)) txt.Children.Add(new TextBlock { Text = a.Text, FontSize = 13, Foreground = Ui.Res("Text"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) });
            if (a.Missed) txt.Children.Add(new TextBlock { Text = a.MissedNote, FontSize = 11.5, Foreground = Pal.B("#FFB060"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0) });
            row.Children.Add(txt); sp.Children.Add(row);
            var btns = new WrapPanel { Margin = new Thickness(40, 12, 0, 0) };
            if (ready != null) btns.Children.Add(Link("Start step", true, ready));   // 1.7: a sequence that waits for you
            btns.Children.Add(Link("Dismiss", ready == null, dismiss));
            btns.Children.Add(Link("Snooze " + snoozeMinutes + " min", false, snooze));
            if (open != null && ready == null) btns.Children.Add(Link("Open", false, open));
            sp.Children.Add(btns);
            card.Child = sp;
            TextElement.SetFontFamily(card, new FontFamily("Segoe UI"));
            return card;
        }
        // the in-game banner (one monitor): one quiet line in the top corner, click-through, hides by itself
        public static FrameworkElement Banner(Alert a)
        {
            var b = new Border { Background = Pal.Tint(235, "#121417"), BorderBrush = Accent.Brush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(12, 8, 14, 9), MaxWidth = 440, Focusable = false };
            var d = new DockPanel();
            var ic = Icons.Make(a.Icon, 16, Accent.Brush); ic.Margin = new Thickness(0, 1, 10, 0); ic.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(ic, Dock.Left); d.Children.Add(ic);
            var sp = new StackPanel();
            var line = new TextBlock { FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Pal.B("#ECEEF1"), TextTrimming = TextTrimming.CharacterEllipsis };
            line.Inlines.Add(new Run(a.Title ?? ""));
            if (!string.IsNullOrEmpty(a.Text)) line.Inlines.Add(new Run("  ·  " + a.Text) { FontWeight = FontWeights.Normal });
            sp.Children.Add(line);
            var sub = a.Missed ? a.MissedNote : a.Brief ? a.Sub : "Hallow Clock - dismiss or snooze after your game, or from Hallow Remote";
            sp.Children.Add(new TextBlock { Text = sub, FontSize = 11, Foreground = a.Missed ? Pal.B("#FFB060") : Pal.B("#8F959F"), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) });
            d.Children.Add(sp); b.Child = d;
            TextElement.SetFontFamily(b, new FontFamily("Segoe UI"));
            return b;
        }
        // the mini timer overlay: the running timers (soonest first, up to 3) and the stopwatch while it runs
        public static FrameworkElement Mini(ClockEngine e, int opacity)
        {
            var now = e.Now;
            var b = new Border { Background = Pal.Tint((byte)Math.Round(255 * opacity / 100.0), "#121417"), BorderBrush = Pal.Tint(160, "#292E35"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(11, 7, 12, 8), Focusable = false };
            var sp = new StackPanel();
            var timers = e.D.Timers.Where(t => t.Running || t.State == TimerStates.Paused).OrderBy(t => t.Running ? 0 : 1).ThenBy(t => t.Remaining(now)).Take(3).ToList();
            foreach (var t in timers)
            {
                var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
                var ic = Icons.Make(t.Running ? "hourglass-half" : "pause", 11, t.Running ? Accent.Brush : Pal.B("#8F959F")); ic.Margin = new Thickness(0, 0, 7, 0); ic.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ic, Dock.Left); row.Children.Add(ic);
                var time = new TextBlock { Text = T.Span(t.Remaining(now)), FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Pal.B("#ECEEF1"), Margin = new Thickness(12, 0, 0, 0), FontFamily = new FontFamily("Segoe UI Semibold, Segoe UI"), VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(time, Dock.Right); row.Children.Add(time);
                row.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(t.Label) ? T.Minutes(Math.Round(t.TotalSec / 60.0, 1)) + " min" : t.Label, FontSize = 12, Foreground = Pal.B("#8F959F"), MaxWidth = 150, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                sp.Children.Add(row);
            }
            // 1.7: a timer sequence - its step, the round, and what's left of the step
            foreach (var q in e.D.Sequences.Where(x => x.Run != null).OrderBy(x => x.Run.State == RunStates.Running ? 0 : 1).ThenBy(x => x.StepLeft(now)).Take(2))
            {
                bool on = q.Run.State == RunStates.Running, wait = q.Run.State == RunStates.Waiting;
                var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
                var ic = Icons.Make(on ? "hourglass-half" : "pause", 11, on ? Accent.Brush : Pal.B("#8F959F")); ic.Margin = new Thickness(0, 0, 7, 0); ic.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ic, Dock.Left); row.Children.Add(ic);
                var time = new TextBlock { Text = wait ? "Ready?" : T.Span(q.StepLeft(now)), FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Pal.B("#ECEEF1"), Margin = new Thickness(12, 0, 0, 0), FontFamily = new FontFamily("Segoe UI Semibold, Segoe UI"), VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(time, Dock.Right); row.Children.Add(time);
                row.Children.Add(new TextBlock { Text = q.Now.Name + (q.Rounds > 1 ? "  " + q.Run.Round + "/" + q.Rounds : ""), FontSize = 12, Foreground = Pal.B("#8F959F"), MaxWidth = 150, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                sp.Children.Add(row);
            }
            if (e.Watch.Running)
            {
                var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
                var ic = Icons.Make("stopwatch", 11, Accent.Brush); ic.Margin = new Thickness(0, 0, 7, 0); ic.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ic, Dock.Left); row.Children.Add(ic);
                var time = new TextBlock { Text = T.Watch(e.Watch.ElapsedMs(now)), FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Pal.B("#ECEEF1"), Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(time, Dock.Right); row.Children.Add(time);
                row.Children.Add(new TextBlock { Text = "Stopwatch", FontSize = 12, Foreground = Pal.B("#8F959F"), VerticalAlignment = VerticalAlignment.Center });
                sp.Children.Add(row);
            }
            var ring = e.RingingNow();
            if (ring.Count > 0)
                sp.Children.Add(new TextBlock { Text = ring.Count == 1 ? ring[0].Title + " - ringing" : ring.Count + " ringing", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Pal.B("#FFB060"), Margin = new Thickness(0, 3, 0, 0), MaxWidth = 230, TextTrimming = TextTrimming.CharacterEllipsis });
            if (sp.Children.Count == 0) sp.Children.Add(new TextBlock { Text = "No timers running", FontSize = 12, Foreground = Pal.B("#8F959F") });
            b.Child = sp; b.MinWidth = 150;
            TextElement.SetFontFamily(b, new FontFamily("Segoe UI"));
            return b;
        }
        public static bool MiniHasSomething(ClockEngine e) { return e.D.Timers.Any(t => t.Running || t.State == TimerStates.Paused) || e.D.Sequences.Any(q => q.Run != null) || e.Watch.Running || e.RingingNow().Count > 0; }
    }

    // ---------------- the real notifier: draws the cards / banners and plays the sound (never in test mode or --snap)
    public class ScreenNotifier : INotifier
    {
        readonly Controller c;
        readonly List<NoFocusWindow> live = new List<NoFocusWindow>();
        System.Media.SoundPlayer player; DispatcherTimer repeat; int left;
        public ScreenNotifier(Controller controller) { c = controller; }

        public void Show(Alert a, Route r)
        {
            if (Paths.TestMode || Snap.On) return;
            Hide(a.Id);
            if (r.Way == Way.Toast)
            {
                try { WinToast.Show(Toasts.Aumid, Toasts.Xml(a.Title, a.Missed ? (a.Text == null ? "" : a.Text + " - ") + a.MissedNote : a.Text ?? "Time's up"), () => c.Ui(() => c.OpenMain(a.Quiet ? "countdowns" : "timers"))); return; }
                catch { r = new Route { Way = Way.Card, Monitor = r.Monitor, Corner = Corners.TopRight }; }
            }
            var mon = r.Monitor ?? Monitors.Pick(Monitors.All(), "auto"); if (mon == null) return;
            bool banner = r.Way == Way.Banner;
            var id = a.Id;
            FrameworkElement content = banner ? Cards.Banner(a) : Cards.Alert(a, c.S.SnoozeMinutes, () => c.Snooze(id), () => c.Dismiss(id), r.Way == Way.Card ? (Action)(() => c.OpenMain(a.Quiet ? "countdowns" : "timers")) : null, c.ReadyFor(a));
            var w = new NoFocusWindow(content, mon.WX + 20, mon.WY + 20, banner) { Monitor = mon, Corner = r.Corner ?? Corners.TopRight, Id = id };
            w.Dismissed += () => { live.Remove(w); Reflow(); };
            live.Add(w); while (live.Count(x => !x.Closed) > 4) live.First(x => !x.Closed).Close();
            Reflow(); w.ShowNoActivate();
            if (banner)
            {
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(c.S.BannerSeconds) };
                t.Tick += (s, e) => { t.Stop(); w.Close(); }; t.Start();
            }
        }
        // the newest sits in its corner, older ones stack away from it (per monitor and corner)
        void Reflow()
        {
            foreach (var g in live.Where(x => !x.Closed).GroupBy(x => x.Monitor.Device + "|" + x.Corner))
            {
                int off = 0;
                foreach (var w in g.Reverse())
                {
                    var sc = w.Scale; int margin = (int)(16 * sc), gap = (int)(10 * sc);
                    var pt = Monitors.Place(w.Monitor, w.Corner, w.PixelWidth, w.PixelHeight, margin, margin);
                    bool bottom = w.Corner.StartsWith("bottom");
                    w.MoveTo((int)pt.X, (int)pt.Y + (bottom ? -off : off)); off += w.PixelHeight + gap;
                }
            }
        }
        public void Hide(string alertId) { foreach (var w in live.Where(x => x.Id == alertId || alertId == null).ToList()) w.Close(); }
        public void Play(byte[] wav, int repeats) { if (wav != null) PlaySeries(new[] { wav }, repeats); }
        // 1.2: repeat i plays wavs[i] (gentle wake: each a little louder), then the last one for the rest of the repeats
        public void PlaySeries(IList<byte[]> wavs, int repeats)
        {
            if (wavs == null || wavs.Count == 0 || wavs.Any(w => w == null) || Paths.TestMode || Snap.On) return;
            StopSound();
            try { player = new System.Media.SoundPlayer(new MemoryStream(wavs[0])); player.Load(); player.Play(); } catch { return; }
            left = repeats - 1; int n = 0;
            if (left > 0)
            {
                repeat = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Router.RepeatEverySeconds) };
                repeat.Tick += (s, e) =>
                {
                    if (left-- <= 0 || player == null) { StopSound(); return; }
                    n++;
                    try
                    {
                        player.Stop();
                        if (n < wavs.Count) { player.Dispose(); player = new System.Media.SoundPlayer(new MemoryStream(wavs[n])); player.Load(); }
                        player.Play();
                    }
                    catch { }
                };
                repeat.Start();
            }
        }
        public void StopSound()
        {
            if (repeat != null) { repeat.Stop(); repeat = null; }
            if (player != null) { try { player.Stop(); player.Dispose(); } catch { } player = null; }
        }
        public void CloseAll() { StopSound(); foreach (var w in live.ToList()) w.Close(); }
    }

    // ---------------- the mini timer overlay (optional): click-through, always on top, in a corner you choose
    public class MiniOverlay
    {
        readonly Controller c; NoFocusWindow w; string placedKey;
        public MiniOverlay(Controller controller) { c = controller; }
        public bool Visible { get { return w != null && !w.Closed; } }
        public void Update()
        {
            if (Paths.TestMode || Snap.On) return;
            bool want = c.S.Overlay && Cards.MiniHasSomething(c.E);
            if (!want) { Close(); return; }
            var mons = Monitors.All(); var mon = Monitors.Pick(mons, c.S.OverlayMonitor); if (mon == null) return;
            var content = Cards.Mini(c.E, c.S.OverlayOpacity);
            if (w == null || w.Closed || w.Monitor == null || w.Monitor.Device != mon.Device) { Close(); w = new NoFocusWindow(content, mon.WX + 40, mon.WY + 40, true) { Monitor = mon }; w.ShowNoActivate(); placedKey = null; }
            else w.SetContent(content);
            var sc = w.Scale;
            var key = mon.Device + c.S.OverlayCorner + c.S.OverlayMarginX + "," + c.S.OverlayMarginY + "," + w.PixelWidth + "x" + w.PixelHeight;
            if (key != placedKey) { var pt = Monitors.Place(mon, c.S.OverlayCorner, w.PixelWidth, w.PixelHeight, (int)(c.S.OverlayMarginX * sc), (int)(c.S.OverlayMarginY * sc)); w.MoveTo((int)pt.X, (int)pt.Y); placedKey = key; }
        }
        public void Close() { if (w != null) { w.Close(); w = null; } }
    }
}
