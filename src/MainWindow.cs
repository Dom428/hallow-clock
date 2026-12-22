// Hallow Clock - the window: Timers (presets, custom, pause / resume / +1 min), Alarms (once or by weekday, any time zone, snooze),
// Stopwatch (laps), Reminders ("in 20 min stretch", "at 9pm call mum", "tomorrow 8:00 bins"), World clocks and Settings.
// Anything ringing shows at the top of every page with Snooze / Dismiss. 1.2: edit in place (rename a timer; an alarm's time, days,
// name, zone, sound and gentle wake; a reminder's words and time), the per-alarm sound picker with Preview, duplicate / skip next.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace HallowClock
{
    public class MainWindow : Window
    {
        readonly Controller c; ClockEngine E { get { return c.E; } } ClockSettings S { get { return c.S; } }
        public string Page = "timers";
        static readonly string[] PageNames = { "Timers", "Alarms", "Stopwatch", "Reminders", "World clocks", "Missed", "Settings" };   // 1.5: Missed
        ContentControl body; StackPanel nav; ScrollViewer scroll;
        bool closingForReal; string shape;
        readonly List<Action> live = new List<Action>();   // updated twice a second without rebuilding the page
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        // what's typed into the forms survives a redraw
        string newTimerText = "", newTimerLabel = "", remindText = "", clockZone = null;
        public string FormMessage;   // a line under a form ("Couldn't read that time")
        // 1.2 edit in place: the open editor ("t3" = rename that timer, "a2" = edit that alarm, "r5" = edit that reminder; null = none)
        // and what's typed in it (also survives a redraw)
        public string Editing { get { return editing; } }
        string editing, editMessage, editName = "", editWhen = "";
        readonly AlarmDraft newAlarm = new AlarmDraft(); AlarmDraft editAlarm;
        public class AlarmDraft
        {
            public string Time = "07:00", Label = "", Zone, Sound; public int Days = Alarm.Weekdays, Every; public bool Ramp;
            public static AlarmDraft Of(Alarm a) { return new AlarmDraft { Time = a.Hour.ToString("00") + ":" + a.Minute.ToString("00"), Label = a.Label ?? "", Zone = a.Zone, Sound = a.Sound, Days = a.Days, Every = a.EveryDays, Ramp = a.Ramp }; }
            public AlarmSpec Spec(int h, int m) { return new AlarmSpec { Hour = h, Minute = m, Days = Days, EveryDays = Every, Label = Label, Zone = Zone, Sound = Sound, Ramp = Ramp }; }
        }

        public MainWindow(Controller controller)
        {
            c = controller;
            Title = "Hallow Clock"; Width = 1000; Height = 740; MinWidth = 820; MinHeight = 520; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Ui.Prepare(this);
            Content = Build();
            Closing += (s, e) => { if (!closingForReal && !Snap.On) { e.Cancel = true; Hide(); } };
            // 1.4: Ctrl+Z (outside a text box) = the undo bar's Undo
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Z || Keyboard.Modifiers != ModifierKeys.Control || Keyboard.FocusedElement is TextBox) return;
                if (UndoDelete() != null) e.Handled = true;
            };
            Refresh();
        }
        public void Rebuild() { Background = Ui.Res("Bg"); Foreground = Ui.Res("Text"); Content = Build(); Refresh(); }
        public void CloseForReal() { closingForReal = true; Close(); }
        public void Go(string page) { if (Controller.PageIds.Contains(page)) { if (page != Page) { FormMessage = null; editing = null; editMessage = null; } Page = page; } if (Page == "missed") lock (c.Gate) E.SeeAway(); Refresh(); }
        // 1.2: open the editor for a timer (rename), an alarm or a reminder, in its own card / row
        public void Edit(string id)
        {
            editing = null; editMessage = null;
            lock (c.Gate)
            {
                var t = E.Timer(id); var a = E.AlarmById(id); var r = E.ReminderById(id);
                if (t != null) { editing = t.Id; editName = t.Label ?? ""; }
                else if (a != null) { editing = a.Id; editAlarm = AlarmDraft.Of(a); }
                else if (r != null) { editing = r.Id; editName = r.Text ?? ""; editWhen = ""; }
            }
            Refresh();
        }
        public void StopEditing() { editing = null; editMessage = null; Refresh(); }

        // twice a second while visible: the countdowns move; the page is redrawn only when something changed shape
        public void Tick()
        {
            string now; lock (c.Gate) now = Shape();
            if (now != shape) { Refresh(); return; }
            lock (c.Gate) foreach (var a in live) try { a(); } catch { }
        }
        string Shape()
        {
            // 1.2: names, sounds, skips and reminder edits (also over the pipe) and the open editor change the shape too
            return string.Join(",", E.D.Timers.Select(t => t.Id + t.State + t.Label)) + "|" + string.Join(",", E.RingingNow().Select(a => a.Id)) + "|" +
                string.Join(",", E.D.Reminders.Select(r => r.Id + r.DueTicks + r.Text)) + "|" +
                string.Join(",", E.D.Alarms.Select(a => a.Id + a.On + a.NextTicks + a.SnoozeTicks + a.SkipTicks + a.Label + a.Sound + a.Ramp + a.EveryDays)) + "|" + E.Watch.Running + E.Watch.Laps.Count + "|" +
                E.LocalNow.ToString("yyyyMMddHHmm", Inv) + Look.IsLight + "|" + editing + "|" + E.Pomodoro.On + E.Pomodoro.Phase + E.Pomodoro.Round + E.Pomodoro.TimerId + "|" +   // 1.3
                (E.LastDeleted == null ? "" : E.LastDeleted.Id + E.LastDeleted.AtUtc.Ticks) + "|" +   // 1.4: the undo bar comes and goes
                string.Join(",", E.D.Away.Select(x => x.AlertId + x.FiredTicks + x.Seen));   // 1.5: the Missed list and its bar
        }

        FrameworkElement Build()
        {
            // v1.1: the top bar - the name, text tabs (accent underline on the open page), the time now and the settings gear;
            // a slim status bar with the date and the version at the bottom
            var root = new DockPanel { LastChildFill = true };
            var g = new Grid { Height = 52 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var title = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(22, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
            title.Children.Add(new TextBlock { Text = "HALLOW", FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Accent.Brush });
            title.Children.Add(new TextBlock { Text = " Clock", FontSize = 15, FontWeight = FontWeights.SemiBold });
            g.Children.Add(title);
            nav = new StackPanel { Orientation = Orientation.Horizontal, ClipToBounds = true };
            for (int i = 0; i < Controller.PageIds.Length; i++)
            {
                var id = Controller.PageIds[i];
                if (id == "settings") continue;   // behind the gear
                var b = new ToggleButton { Content = PageNames[i], Style = Ui.St("Tab"), Tag = id };
                b.Click += (s, e) => Go(id);
                System.Windows.Automation.AutomationProperties.SetName(b, PageNames[i]);
                nav.Children.Add(b);
            }
            Grid.SetColumn(nav, 1); g.Children.Add(nav);
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            var clock = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            right.Children.Add(clock);
            gear = new ToggleButton { Content = "Settings", Tag = "icon", Style = Ui.St("Ghost"), Padding = new Thickness(9, 8, 9, 8), ToolTip = "Settings", VerticalAlignment = VerticalAlignment.Center };
            gear.Click += (s, e) => Go("settings");
            System.Windows.Automation.AutomationProperties.SetName(gear, "Settings");
            right.Children.Add(gear);
            Grid.SetColumn(right, 2); g.Children.Add(right);
            var top = new Border { Background = Ui.Res("Bg"), Child = g }; DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);
            var foot = new DockPanel { Margin = new Thickness(22, 0, 22, 0) };
            var ver = new TextBlock { Text = "v" + Program.Version, FontSize = 11, Foreground = Ui.Res("Muted"), VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(ver, Dock.Right); foot.Children.Add(ver);
            var date = new TextBlock { FontSize = 11, Foreground = Ui.Res("Muted"), VerticalAlignment = VerticalAlignment.Center }; foot.Children.Add(date);
            var bar = new Border { Background = Ui.Res("Panel"), Height = 28, Child = foot }; DockPanel.SetDock(bar, Dock.Bottom); root.Children.Add(bar);
            Action upd = () => { var l = E.LocalNow; clock.Text = l.ToString(S.Use24h ? "HH:mm:ss" : "h:mm:ss tt", Inv); date.Text = l.ToString("dddd d MMMM", Inv); };
            upd(); navClock = upd;
            body = new ContentControl();
            scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            root.Children.Add(scroll);
            return root;
        }
        Action navClock; ToggleButton gear;

        public void Refresh()
        {
            if (body == null) return;
            if (IsVisible && Keyboard.FocusedElement is TextBox && shape != null)
            {
                string now; lock (c.Gate) now = Shape();
                if (now == shape || Page == "settings") { lock (c.Gate) foreach (var a in live) try { a(); } catch { } return; }
            }
            if (Page == "missed" && (IsVisible || Snap.On)) lock (c.Gate) E.SeeAway();   // looking at the list = seen (also what rings while it's open)
            int unseen; lock (c.Gate) unseen = E.AwayUnseen();
            foreach (var b in nav.Children.OfType<ToggleButton>())
            {
                b.IsChecked = (string)b.Tag == Page;
                if ((string)b.Tag == "missed") b.Content = unseen > 0 ? "Missed (" + unseen + ")" : "Missed";   // 1.5
            }
            if (gear != null) gear.IsChecked = Page == "settings";
            live.Clear(); if (navClock != null) live.Add(navClock);
            var sp = new StackPanel { Margin = new Thickness(26, 20, 26, 26) };
            lock (c.Gate)
            {
                shape = Shape();
                try
                {
                    RingingStrip(sp);
                    UndoStrip(sp);
                    AwayStrip(sp);   // 1.5
                    switch (Page)
                    {
                        case "missed": MissedPage(sp); break;
                        case "alarms": AlarmsPage(sp); break;
                        case "stopwatch": StopwatchPage(sp); break;
                        case "reminders": RemindersPage(sp); break;
                        case "clocks": ClocksPage(sp); break;
                        case "settings": SettingsPage(sp); break;
                        default: TimersPage(sp); break;
                    }
                }
                catch (Exception e) { sp.Children.Add(Ui.Small("Couldn't draw this page: " + e.Message)); }
            }
            body.Content = sp;
        }

        // ---------------- little builders
        static TextBlock H1(string text, string sub, StackPanel into)
        {
            into.Children.Add(new TextBlock { Text = text, FontSize = 21, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 2) });
            var s = Ui.Small(sub ?? ""); s.Margin = new Thickness(0, 0, 0, 14); s.FontSize = 12; into.Children.Add(s); return s;
        }
        static Border Note(string text, string icon, bool warn)
        {
            var b = new Border { Background = Pal.B("#1A1522"), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 8, 0, 0) };
            var d = new DockPanel();
            var ic = Icons.Make(icon, 13, warn ? Pal.B("#FFB060") : Accent.Brush); ic.Margin = new Thickness(0, 1, 10, 0); ic.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(ic, Dock.Left); d.Children.Add(ic);
            d.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Foreground = warn ? Pal.B("#FFB060") : Ui.Res("Muted") });
            b.Child = d; return b;
        }
        static TextBox Field(string text, double width, string tip)
        {
            return new TextBox { Text = text ?? "", Width = width, Style = Ui.St("Field"), ToolTip = tip, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        }
        static Button Btn(string label, string tip, Action click, bool accent)
        {
            var b = accent ? Ui.Btn(label, tip, click) : Ui.Ghost(label, tip, click); if (accent) b.Style = Ui.St("Accent");   // v1.1: secondary actions are quiet ghost buttons
            b.Margin = new Thickness(0, 0, 8, 0); b.VerticalAlignment = VerticalAlignment.Center; return b;
        }
        static FrameworkElement Labeled(string label, UIElement child)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 14, 8) };
            sp.Children.Add(new TextBlock { Text = label, FontSize = 11, Foreground = Ui.Res("Muted"), Margin = new Thickness(0, 0, 0, 4) });
            sp.Children.Add(child); return sp;
        }
        // a progress bar up to maxWidth wide that shrinks with the window (never runs under the buttons)
        static FrameworkElement Bar(double fraction, double maxWidth)
        {
            fraction = Math.Max(0, Math.Min(1, fraction));
            var outer = new Grid();
            outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MaxWidth = maxWidth });
            outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });
            var track = new Grid { Height = 6 };
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(fraction, GridUnitType.Star) });
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - fraction, GridUnitType.Star) });
            var bg = new Border { CornerRadius = new CornerRadius(3), Background = Pal.B("#3A3248") }; Grid.SetColumnSpan(bg, 2); track.Children.Add(bg);
            if (fraction > 0) track.Children.Add(new Border { CornerRadius = new CornerRadius(3), Background = Accent.FillBrush });
            outer.Children.Add(track); return outer;
        }
        string When(DateTime utc)
        {
            var l = Schedule.ToLocal(utc, E.Clock.Zone); var today = E.LocalNow.Date;
            var day = l.Date == today ? "Today" : l.Date == today.AddDays(1) ? "Tomorrow" : l.ToString("ddd d MMM", Inv);
            return day + " " + T.Clock(l, S.Use24h);
        }
        static string In(TimeSpan d)
        {
            if (d.TotalSeconds < 60) return "in under a minute";
            var m = (int)Math.Ceiling(d.TotalMinutes);
            if (m < 60) return "in " + m + " min";
            int h = m / 60, mm = m % 60;
            if (h < 48) return "in " + h + " h" + (mm > 0 ? " " + mm + " min" : "");
            return "in " + (int)Math.Round(d.TotalDays) + " days";
        }
        void Say(string msg) { FormMessage = msg; Refresh(); }

        // ---------------- ringing (every page)
        void RingingStrip(StackPanel into)
        {
            var ring = E.RingingNow(); if (ring.Count == 0) return;
            foreach (var a in ring)
            {
                var id = a.Id;
                var b = new Border { Background = Ui.Res("Panel"), CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 0, 0, 12) };
                var d = new DockPanel();
                var ic = Icons.Make(a.Icon, 24, Accent.Brush); ic.Margin = new Thickness(0, 0, 14, 0); DockPanel.SetDock(ic, Dock.Left); d.Children.Add(ic);
                var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                btns.Children.Add(Btn("Snooze " + S.SnoozeMinutes + " min", "Ring again in " + S.SnoozeMinutes + " minutes", () => c.Snooze(id), false));
                btns.Children.Add(Btn("Dismiss", "Stop it", () => c.Dismiss(id), true));
                DockPanel.SetDock(btns, Dock.Right); d.Children.Add(btns);
                var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                txt.Children.Add(new TextBlock { Text = a.Title + (a.Text != null ? "  ·  " + a.Text : ""), FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                var since = new TextBlock { FontSize = 11.5, Foreground = a.Missed ? Pal.B("#FFB060") : Ui.Res("Muted"), TextWrapping = TextWrapping.Wrap };
                Action u = () => since.Text = a.Missed ? a.MissedNote : "Ringing for " + T.Span((E.Now - a.FiredUtc).TotalSeconds);
                u(); live.Add(u); txt.Children.Add(since);
                d.Children.Add(txt); b.Child = d; into.Children.Add(b);
            }
        }

        // ---------------- 1.4: "Deleted timer "Tea". Undo" for ClockEngine.UndoSeconds after an x / Delete (every page)
        public string UndoDelete() { string k; lock (c.Gate) k = E.Undo(); if (k != null) Refresh(); return k; }
        string DeletedName(ClockEngine.Deleted u)
        {
            string n = null;
            if (u.Timer != null) n = string.IsNullOrWhiteSpace(u.Timer.Label) ? T.Minutes(Math.Round(u.Timer.TotalSec / 60.0, 1)) + " min" : u.Timer.Label;
            else if (u.Alarm != null) n = E.AlarmTitle(u.Alarm);
            else if (u.Reminder != null) n = u.Reminder.Text;
            if (n != null && n.Length > 40) n = n.Substring(0, 39) + "\u2026";
            return n;
        }
        void UndoStrip(StackPanel into)
        {
            var u = E.LastDeleted; if (u == null) return;
            var b = new Border { Background = Ui.Res("Panel"), CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 7, 8, 7), Margin = new Thickness(0, 0, 0, 12) };
            var d = new DockPanel();
            var ic = Icons.Make("trash-can", 14, Ui.Res("Muted")); ic.Margin = new Thickness(0, 0, 12, 0); ic.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ic, Dock.Left); d.Children.Add(ic);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var left = new TextBlock { FontSize = 11.5, Foreground = Ui.Res("Muted"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            btns.Children.Add(left);
            btns.Children.Add(Btn("Undo", "Put it back as it was (Ctrl+Z)", () => UndoDelete(), true));
            var x = Ui.IconBtn("x", "Hide this", () => { lock (c.Gate) E.ForgetUndo(); Refresh(); }); x.VerticalAlignment = VerticalAlignment.Center; btns.Children.Add(x);
            DockPanel.SetDock(btns, Dock.Right); d.Children.Add(btns);
            var name = DeletedName(u);
            d.Children.Add(new TextBlock { Text = "Deleted " + u.Kind + (string.IsNullOrEmpty(name) ? "" : " \u201C" + name + "\u201D") + ".", FontSize = 13, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            Action upd = () => { var s = Math.Max(0, Math.Ceiling(ClockEngine.UndoSeconds - (E.Now - u.AtUtc).TotalSeconds)); left.Text = s + " s"; };
            upd(); live.Add(upd);
            b.Child = d; into.Children.Add(b);
        }

        // ---------------- 1.5: "While you were away: 2 alarms rang. See them" on every page until you look at the Missed list
        void AwayStrip(StackPanel into)
        {
            if (Page == "missed") return;
            var l = E.AwayList().Where(y => !y.Seen).ToList(); if (l.Count == 0) return;
            var b = new Border { Background = Ui.Res("Panel"), CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 7, 8, 7), Margin = new Thickness(0, 0, 0, 12) };
            var d = new DockPanel();
            var ic = Icons.Make("clock", 14, Accent.Brush); ic.Margin = new Thickness(0, 0, 12, 0); ic.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ic, Dock.Left); d.Children.Add(ic);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            btns.Children.Add(Btn("See them", "Open the Missed list", () => Go("missed"), false));
            var x = Ui.IconBtn("x", "Hide this (the list keeps them for 24 hours)", () => { lock (c.Gate) E.SeeAway(); Refresh(); }); x.VerticalAlignment = VerticalAlignment.Center; btns.Children.Add(x);
            DockPanel.SetDock(btns, Dock.Right); d.Children.Add(btns);
            d.Children.Add(new TextBlock { Text = AwayLog.Summary(l), FontSize = 13, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            b.Child = d; into.Children.Add(b);
        }

        // ---------------- 1.5: Missed - what rang while you were away, the last 24 hours (this PC only)
        public void ClearMissed() { lock (c.Gate) E.ClearAway(); Refresh(); }
        void MissedPage(StackPanel sp)
        {
            H1("Missed", "What rang while you weren't there to see it: the PC locked or asleep, a game in front, nobody at the PC, or no answer. Kept on this PC for 24 hours.", sp);
            var l = E.AwayList();
            if (l.Count == 0) { sp.Children.Add(Note("Nothing missed in the last 24 hours.", "circle-info", false)); return; }
            var list = new StackPanel();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var clear = Btn("Clear the list", "Forget them all now (they go by themselves after 24 hours)", ClearMissed, false); clear.Margin = new Thickness(0); DockPanel.SetDock(clear, Dock.Right); head.Children.Add(clear);
            var lab = Ui.Label("LAST 24 HOURS"); lab.VerticalAlignment = VerticalAlignment.Center; lab.Margin = new Thickness(0); head.Children.Add(lab);
            list.Children.Add(head);
            var today = E.LocalNow.Date;
            foreach (var x in l)
            {
                var d = new DockPanel { Margin = new Thickness(0, 6, 0, 6) };
                var ic = Icons.Make(x.Icon, 16, Ui.Res("Muted")); ic.Margin = new Thickness(0, 2, 14, 0); ic.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(ic, Dock.Left); d.Children.Add(ic);
                var fired = Schedule.ToLocal(T.Utc(x.FiredTicks), E.Clock.Zone);
                var when = new TextBlock { FontSize = 11.5, Foreground = Ui.Res("Muted"), Width = 120, Margin = new Thickness(12, 2, 0, 0), TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                    Text = (fired.Date == today ? "Today " : "Yesterday ") + T.Clock(fired, S.Use24h) };
                DockPanel.SetDock(when, Dock.Right); d.Children.Add(when);
                var txt = new StackPanel();
                txt.Children.Add(new TextBlock { Text = x.Name ?? "Reminder", FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                var sub = (x.Sub != null ? x.Sub + "  \u00B7  " : "") + Cap(AwayWhy.Text(x.Why));
                var due = Schedule.ToLocal(T.Utc(x.DueTicks), E.Clock.Zone);
                if (x.DueTicks > 0 && (T.Utc(x.FiredTicks) - T.Utc(x.DueTicks)).TotalSeconds > ClockEngine.MissedSeconds) sub += " (due " + (due.Date == today ? "" : due.Date == today.AddDays(-1) ? "yesterday " : due.ToString("ddd d MMM", Inv) + " ") + T.Clock(due, S.Use24h) + ")";
                txt.Children.Add(new TextBlock { Text = sub, FontSize = 11.5, Foreground = Ui.Res("Muted"), TextWrapping = TextWrapping.Wrap });
                d.Children.Add(txt);
                list.Children.Add(d);
            }
            sp.Children.Add(Ui.Card(list));
            sp.Children.Add(Note("Only on this PC: the list isn't in status.json, isn't sent to Hallow Remote or your phone, and goes after 24 hours.", "eye-slash", false));
        }
        static string Cap(string s) { return string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0], CultureInfo.InvariantCulture) + s.Substring(1); }

        // ---------------- Timers
        void TimersPage(StackPanel sp)
        {
            H1("Timers", "As many as you like, each with its own name. They keep running when this window is closed - and through a restart.", sp);
            var card = new StackPanel();
            card.Children.Add(Ui.Label("START A TIMER"));
            var presets = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            foreach (var p in S.Presets)
            {
                var m = p;
                var b = Btn(m + " min", "Start a " + m + " minute timer now", () => { var lbl = newTimerLabel; lock (c.Gate) E.AddTimer(m * 60, lbl, true); newTimerLabel = ""; Say(null); }, false);
                b.Style = Ui.St("Btn"); b.Margin = new Thickness(0, 0, 8, 6); b.Padding = new Thickness(16, 7, 16, 7); presets.Children.Add(b);
            }
            card.Children.Add(presets);
            var row = new WrapPanel();
            var len = Field(newTimerText, 110, "25 = 25 minutes; also 1:30 (m:ss), 1h30, 90s"); len.TextChanged += (s, e) => newTimerText = len.Text;
            var lab = Field(newTimerLabel, 220, "A name, e.g. Pizza (optional)"); lab.TextChanged += (s, e) => newTimerLabel = lab.Text;
            Action start = () =>
            {
                var sec = Entry.Duration(newTimerText);
                if (sec <= 0) { Say("Couldn't read that length - try 25, 1:30, 1h30 or 90s."); return; }
                lock (c.Gate) E.AddTimer(sec, newTimerLabel, true); newTimerText = ""; newTimerLabel = ""; Say(null);
            };
            len.KeyDown += (s, e) => { if (e.Key == Key.Enter) start(); }; lab.KeyDown += (s, e) => { if (e.Key == Key.Enter) start(); };
            row.Children.Add(Labeled("Length", len)); row.Children.Add(Labeled("Name (optional)", lab));
            var go = Btn("Start", "Start this timer", start, true); go.Margin = new Thickness(0, 17, 0, 8); row.Children.Add(go);
            card.Children.Add(row);
            if (FormMessage != null) card.Children.Add(Note(FormMessage, "triangle-exclamation", true));
            sp.Children.Add(Ui.Card(card));
            sp.Children.Add(PomodoroCard());   // 1.3

            if (E.D.Timers.Count == 0) { sp.Children.Add(Note("No timers yet. Pick a preset above, or ask Hallow Remote: \"timer 10 pizza\".", "circle-info", false)); return; }
            foreach (var t in E.D.Timers.OrderBy(x => x.State == TimerStates.Done ? 0 : x.Running ? 1 : 2).ThenBy(x => x.Remaining(E.Now)).ToList()) sp.Children.Add(TimerCard(t));
        }
        // 1.3: the pomodoro - one quiet card: what it does and Start, or where it is with Next part / Stop (its timer is in the list below)
        FrameworkElement PomodoroCard()
        {
            var p = E.Pomodoro;
            var d = new DockPanel();
            var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (!p.On) btns.Children.Add(Btn("Start pomodoro", "Focus " + S.PomoFocus + " min, then a break - round after round until you stop it", () => { lock (c.Gate) E.StartPomodoro(); Refresh(); }, false));
            else
            {
                btns.Children.Add(Btn("Next part", p.Break ? "End the break now and start the next focus round" : "Take the break now", () => { lock (c.Gate) E.NextPomodoro(true); Refresh(); }, false));
                btns.Children.Add(Btn("Stop pomodoro", "Stop it (its timer goes too)", () => { lock (c.Gate) E.StopPomodoro(); Refresh(); }, false));
            }
            DockPanel.SetDock(btns, Dock.Right); d.Children.Add(btns);
            var ic = Icons.Make(p.On && p.Break ? "pause" : "hourglass-half", 20, p.On ? Accent.Brush : Ui.Res("Muted")); ic.Margin = new Thickness(0, 0, 14, 0); ic.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ic, Dock.Left); d.Children.Add(ic);
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            txt.Children.Add(new TextBlock { Text = p.On ? "Pomodoro  ·  " + E.PomoLabel() : "Pomodoro", FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            string sub;
            if (!p.On) sub = S.PomoFocus + " min focus and " + S.PomoShort + " min breaks, a " + S.PomoLong + " min break after " + S.PomoRounds + (S.PomoRounds == 1 ? " round" : " rounds") + ". Change it in Settings.";
            else
            {
                var after = p.Break ? (p.Phase == Phases.Long ? "Then focus round 1 again" : "Then focus round " + Math.Min(p.Round + 1, S.PomoRounds)) : (p.Round >= S.PomoRounds ? "Then a " + S.PomoLong + " min long break" : "Then a " + S.PomoShort + " min break");
                sub = after + (S.PomoAuto ? " - it starts by itself." : " - press Start on its timer.");
            }
            txt.Children.Add(new TextBlock { Text = sub, FontSize = 11.5, Foreground = Ui.Res("Muted"), TextWrapping = TextWrapping.Wrap });
            d.Children.Add(txt);
            var card = Ui.Card(d); card.Padding = new Thickness(20, 12, 16, 12); return card;
        }
        FrameworkElement TimerCard(ClockTimer t)
        {
            var id = t.Id; bool renaming = editing == id;
            var d = new DockPanel();
            var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            TextBox nameBox = null; Action saveName = null;
            if (renaming)
            {
                // 1.2 rename in place: the countdown carries on; Enter saves, Esc cancels
                nameBox = Field(editName, 220, "A name, e.g. Pizza (blank = called by its length)"); nameBox.Margin = new Thickness(0);
                nameBox.TextChanged += (s, e) => editName = nameBox.Text;
                saveName = () => { lock (c.Gate) E.RenameTimer(id, editName); editing = null; Refresh(); };
                nameBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) saveName(); else if (e.Key == Key.Escape) StopEditing(); };
                var nb = nameBox; nameBox.Loaded += (s, e) => { if (!Snap.On) { nb.Focus(); nb.SelectAll(); } };
                var sv = Btn("Save", "Save the new name", saveName, false); sv.Style = Ui.St("Btn"); btns.Children.Add(sv);
                btns.Children.Add(Btn("Cancel", "Keep the old name", StopEditing, false));
            }
            else if (t.Running) btns.Children.Add(Btn("Pause", "Pause this timer", () => { lock (c.Gate) E.Pause(id); Refresh(); }, false));
            else if (t.State == TimerStates.Done) btns.Children.Add(Btn("Restart", "Run it again from the start", () => { lock (c.Gate) E.Resume(id); c.Dismiss(id); Refresh(); }, false));
            else btns.Children.Add(Btn(t.State == TimerStates.Paused ? "Resume" : "Start", null, () => { lock (c.Gate) E.Resume(id); Refresh(); }, false));   // v1.1: the form's Start is the one accent
            if (!renaming)
            {
                btns.Children.Add(Btn("+1 min", "One more minute", () => { lock (c.Gate) E.PlusMinute(id); c.Dismiss(id); Refresh(); }, false));
                btns.Children.Add(Btn("Reset", "Back to the start (stopped)", () => { lock (c.Gate) E.ResetTimer(id); c.Dismiss(id); Refresh(); }, false));
                btns.Children.Add(Ui.IconBtn("Rename", "Rename this timer (it keeps running)", () => Edit(id)));
                var x = Ui.IconBtn("x", "Remove this timer", () => { lock (c.Gate) E.Cancel(id); c.Dismiss(id); Refresh(); }); btns.Children.Add(x);
            }
            DockPanel.SetDock(btns, Dock.Right); d.Children.Add(btns);
            var left = new StackPanel();
            var top = new DockPanel { Margin = new Thickness(0, 0, 12, 0) };
            var time = new TextBlock { FontSize = 30, FontWeight = FontWeights.SemiBold, MinWidth = 120, Foreground = t.State == TimerStates.Done ? Accent.Brush : Ui.Res("Text") };
            DockPanel.SetDock(time, Dock.Left); top.Children.Add(time);
            var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
            if (nameBox != null) { nameBox.HorizontalAlignment = HorizontalAlignment.Left; nameBox.Margin = new Thickness(0, 0, 0, 3); name.Children.Add(nameBox); }
            else
            {
                var nt = new TextBlock { Text = string.IsNullOrWhiteSpace(t.Label) ? "Timer" : t.Label, FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = "Double-click to rename" };
                nt.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) Edit(id); };
                name.Children.Add(nt);
            }
            var state = new TextBlock { FontSize = 11.5, Foreground = Ui.Res("Muted"), TextTrimming = TextTrimming.CharacterEllipsis };
            name.Children.Add(state); top.Children.Add(name);
            left.Children.Add(top);
            var barHost = new ContentControl { Margin = new Thickness(0, 8, 16, 0) };
            left.Children.Add(barHost);
            d.Children.Add(left);
            Action u = () =>
            {
                var now = E.Now; time.Text = T.Span(t.Remaining(now));
                state.Text = t.Running ? "Ends " + T.Clock(Schedule.ToLocal(T.Utc(t.EndTicks), E.Clock.Zone), S.Use24h) + "  ·  " + T.Span(t.TotalSec) + " set"
                    : t.State == TimerStates.Paused ? "Paused  ·  " + T.Span(t.TotalSec) + " set" : t.State == TimerStates.Done ? "Time's up" : "Ready  ·  " + T.Span(t.TotalSec);
                barHost.Content = Bar(t.Progress(now), 300);
            };
            u(); live.Add(u);
            return Ui.Card(d);
        }

        // ---------------- Alarms
        static readonly string[] DayShort = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
        void AlarmsPage(StackPanel sp)
        {
            H1("Alarms", "Once, on the days you pick or every few days. They're saved, survive restarts, and ring after sleep (with a note if they were missed).", sp);
            var card = new StackPanel();
            card.Children.Add(Ui.Label("NEW ALARM"));
            Action add = () =>
            {
                int h, m; if (!Entry.ClockTime(newAlarm.Time, out h, out m)) { Say("Couldn't read that time - try 07:30 or 7:30 pm."); return; }
                lock (c.Gate) E.AddAlarm(newAlarm.Spec(h, m)); newAlarm.Label = ""; Say(null);
            };
            AlarmForm(card, newAlarm, add, null);
            var go = Btn("Add alarm", null, add, true); go.HorizontalAlignment = HorizontalAlignment.Left; go.Margin = new Thickness(0, 4, 0, 0); card.Children.Add(go);
            if (FormMessage != null) card.Children.Add(Note(FormMessage, "triangle-exclamation", true));
            sp.Children.Add(Ui.Card(card));

            if (E.D.Alarms.Count == 0) { sp.Children.Add(Note("No alarms yet.", "circle-info", false)); return; }
            foreach (var a in E.D.Alarms.OrderBy(x => x.Hour * 60 + x.Minute).ToList()) sp.Children.Add(editing == a.Id && editAlarm != null ? AlarmEditor(a) : AlarmCard(a));
        }
        // 1.2: the alarm form, the same for a new alarm and for editing one - time, name, zone, repeat (days or every N days),
        // the alarm's own sound with a preview, and gentle wake
        static readonly int[] EveryChoices = { 2, 3, 4, 5, 6, 7, 10, 14, 21, 28, 30 };
        void AlarmForm(StackPanel card, AlarmDraft d, Action submit, Action cancel)
        {
            var row = new WrapPanel();
            var tm = Field(d.Time, 90, "07:30, 7:30 am, 19:05"); tm.TextChanged += (s, e) => d.Time = tm.Text;
            var lab = Field(d.Label, 200, "A name, e.g. Gym (optional)"); lab.TextChanged += (s, e) => d.Label = lab.Text;
            KeyEventHandler keys = (s, e) => { if (e.Key == Key.Enter) submit(); else if (e.Key == Key.Escape && cancel != null) cancel(); };
            tm.KeyDown += keys; lab.KeyDown += keys;
            row.Children.Add(Labeled("Time", tm)); row.Children.Add(Labeled("Name (optional)", lab));
            var zone = ZoneCombo(d.Zone, true, 230); zone.SelectionChanged += (s, e) => { var it = zone.SelectedItem as ComboBoxItem; d.Zone = it == null ? null : it.Tag as string; };
            row.Children.Add(Labeled("Time zone", zone));
            card.Children.Add(row);

            var rep = new WrapPanel();
            var every = new List<Tuple<string, string>> { Tuple.Create("0", "On the days picked") };
            foreach (var n in EveryChoices.Concat(d.Every >= 2 && !EveryChoices.Contains(d.Every) ? new[] { d.Every } : new int[0])) every.Add(Tuple.Create(n.ToString(Inv), "Every " + n + " days"));
            var ec = Combo(every, d.Every.ToString(Inv), v => { d.Every = int.Parse(v, Inv); Refresh(); }, 170); ec.Margin = new Thickness(0, 0, 12, 6); ec.VerticalAlignment = VerticalAlignment.Center;
            rep.Children.Add(ec);
            if (d.Every < 2)
            {
                for (int i = 1; i <= 7; i++)
                {
                    var dIdx = i % 7;
                    var chip = new ToggleButton { Content = DayShort[dIdx], Style = Ui.St("Pill"), IsChecked = (d.Days & (1 << dIdx)) != 0, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(11, 5, 11, 5) };
                    chip.Click += (s, e) => { if (chip.IsChecked == true) d.Days |= 1 << dIdx; else d.Days &= ~(1 << dIdx); };
                    rep.Children.Add(chip);
                }
                rep.Children.Add(new TextBlock { Text = "None picked = once", FontSize = 11.5, Foreground = Ui.Res("Muted"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 6) });
            }
            else rep.Children.Add(new TextBlock { Text = "Counted from the first day it rings (today if that time is still to come).", FontSize = 11.5, Foreground = Ui.Res("Muted"), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
            card.Children.Add(Labeled("Repeat", rep));

            var snd = new WrapPanel();
            var sc = Combo(SoundChoices(), d.Sound ?? "", v => d.Sound = v == "" ? null : v, 190); sc.Margin = new Thickness(0, 0, 8, 6); sc.VerticalAlignment = VerticalAlignment.Center;
            snd.Children.Add(sc);
            var pv = Btn("Preview", "Hear this sound at your alarm volume", () => c.Preview(d.Sound, S.Volume), false); pv.Margin = new Thickness(0, 0, 16, 6); snd.Children.Add(pv);
            var ramp = Ui.Switch("Gentle wake - starts quiet, full volume after " + Tones.RampSeconds + " s", d.Ramp, on => d.Ramp = on);
            ramp.ToolTip = "Outside games only - in a game it's always one short sound"; ramp.Margin = new Thickness(0, 0, 0, 6); ramp.VerticalAlignment = VerticalAlignment.Center;
            snd.Children.Add(ramp);
            card.Children.Add(Labeled("Sound", snd));
        }
        List<Tuple<string, string>> SoundChoices()
        {
            var l = new List<Tuple<string, string>> { Tuple.Create("", "Default (" + Tones.Label(S.Sound) + ")") };
            foreach (var x in Tones.Builtin) l.Add(Tuple.Create(x, Tones.Label(x)));
            if (!string.IsNullOrEmpty(S.CustomWav)) l.Add(Tuple.Create(Tones.Custom, Tones.Label(Tones.Custom)));
            l.Add(Tuple.Create(Tones.Silent, Tones.Label(Tones.Silent)));
            return l;
        }
        // 1.2: an alarm edited in its own card - same id and place; Save takes effect for the next ring
        FrameworkElement AlarmEditor(Alarm a)
        {
            var id = a.Id;
            var card = new StackPanel();
            card.Children.Add(Ui.Label("EDIT ALARM"));
            Action save = () =>
            {
                int h, m; if (!Entry.ClockTime(editAlarm.Time, out h, out m)) { editMessage = "Couldn't read that time - try 07:30 or 7:30 pm."; Refresh(); return; }
                lock (c.Gate) E.EditAlarm(id, editAlarm.Spec(h, m)); editing = null; editMessage = null; Refresh();
            };
            AlarmForm(card, editAlarm, save, StopEditing);
            var btns = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            var sv = Btn("Save", "Save - takes effect for the next ring", save, false); sv.Style = Ui.St("Btn"); btns.Children.Add(sv);
            btns.Children.Add(Btn("Cancel", "Keep it as it was", StopEditing, false));
            card.Children.Add(btns);
            if (editMessage != null) card.Children.Add(Note(editMessage, "triangle-exclamation", true));
            return Ui.Card(card);
        }
        FrameworkElement AlarmCard(Alarm a)
        {
            var id = a.Id;
            var d = new DockPanel();
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var sw = Ui.Switch("", a.On, on => { lock (c.Gate) E.SetAlarmOn(a, on); Refresh(); }); sw.ToolTip = a.On ? "On" : "Off"; sw.Margin = new Thickness(0, 0, 10, 0);
            right.Children.Add(sw);
            right.Children.Add(Ui.IconBtn("Edit", "Edit this alarm", () => Edit(id)));
            // 1.2: the rarer actions in one More menu (Delete is here now, instead of its own x)
            var more = Ui.IconBtn("More", "More", null);
            more.Click += (s, e) =>
            {
                var menu = new ContextMenu { PlacementTarget = more, Placement = PlacementMode.Bottom };
                Action<string, string, Action> item = (label, icon, act) => { var mi = new MenuItem { Header = label, Icon = Icons.Make(icon, 13, Ui.Res("Text")) }; mi.Click += (s2, e2) => act(); menu.Items.Add(mi); };
                item("Edit", "pen", () => Edit(id));
                item("Duplicate", "clone", () => { lock (c.Gate) E.DuplicateAlarm(id); Refresh(); });
                if (a.SkipTicks > 0) item("Don't skip " + When(T.Utc(a.SkipTicks)), "rotate-left", () => { lock (c.Gate) E.Unskip(id); Refresh(); });
                else if (a.Repeats && a.On && a.NextTicks > 0) item("Skip " + When(T.Utc(a.NextTicks)), "forward-step", () => { lock (c.Gate) E.SkipNext(id); Refresh(); });
                item("Delete", "trash-can", () => { lock (c.Gate) E.Cancel(id); c.Dismiss(id); Refresh(); });
                menu.IsOpen = true;
            };
            right.Children.Add(more);
            DockPanel.SetDock(right, Dock.Right); d.Children.Add(right);
            var top = new DockPanel { Margin = new Thickness(0, 0, 12, 0) };
            var big = new TextBlock { Text = T.Clock(new DateTime(2000, 1, 1, a.Hour, a.Minute, 0), S.Use24h), FontSize = 30, FontWeight = FontWeights.SemiBold, MinWidth = 120, Foreground = a.On ? Ui.Res("Text") : Ui.Res("Muted") };
            DockPanel.SetDock(big, Dock.Left); top.Children.Add(big);
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
            info.Children.Add(new TextBlock { Text = (string.IsNullOrWhiteSpace(a.Label) ? "Alarm" : a.Label) + "  ·  " + a.DaysText, FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            var next = new TextBlock { FontSize = 11.5, Foreground = Ui.Res("Muted"), TextWrapping = TextWrapping.Wrap };
            info.Children.Add(next); top.Children.Add(info);
            d.Children.Add(top);
            var extra = (a.Sound != null ? "  ·  " + Tones.Label(a.Sound) : "") + (a.Ramp ? "  ·  Gentle wake" : "");   // 1.2
            Action u = () =>
            {
                var zone = string.IsNullOrEmpty(a.Zone) ? "" : "  ·  " + Schedule.City(E.ZoneOf(a)) + " time";
                if (a.SnoozeTicks > 0) next.Text = "Snoozed until " + When(T.Utc(a.SnoozeTicks)) + zone + extra;
                else if (!a.On) next.Text = "Off" + zone + extra;
                else if (a.NextTicks > 0) next.Text = (a.SkipTicks > 0 ? "Skipping " + When(T.Utc(a.SkipTicks)) + "  ·  then " : "Next: ") + When(T.Utc(a.NextTicks)) + (string.IsNullOrEmpty(a.Zone) ? "" : " here") + " (" + In(T.Utc(a.NextTicks) - E.Now) + ")" + (string.IsNullOrEmpty(a.Zone) ? "" : "  ·  " + T.Clock(new DateTime(2000, 1, 1, a.Hour, a.Minute, 0), S.Use24h) + " in " + Schedule.City(E.ZoneOf(a))) + extra;
                else next.Text = (zone + extra).TrimStart(' ', '·');
            };
            u(); live.Add(u);
            return Ui.Card(d);
        }
        ComboBox ZoneCombo(string selected, bool withLocal, double width)
        {
            var cb = new ComboBox { Style = Ui.St("Combo"), Width = width, MaxDropDownHeight = 320 };
            if (withLocal) cb.Items.Add(new ComboBoxItem { Content = "This PC's time (" + Schedule.City(E.Clock.Zone) + ")", Tag = null });
            foreach (var z in TimeZoneInfo.GetSystemTimeZones())
            {
                var it = new ComboBoxItem { Content = Schedule.OffsetText(z.BaseUtcOffset) + "  " + Schedule.City(z), Tag = z.Id, ToolTip = z.DisplayName };
                cb.Items.Add(it);
                if (z.Id == selected) cb.SelectedItem = it;
            }
            if (cb.SelectedItem == null && cb.Items.Count > 0) cb.SelectedIndex = 0;
            return cb;
        }

        // ---------------- Stopwatch
        void StopwatchPage(StackPanel sp)
        {
            H1("Stopwatch", "Keeps counting with the window closed (and through a restart). Laps show their own time and the total.", sp);
            var w = E.Watch;
            var card = new StackPanel();
            var big = new TextBlock { FontSize = 54, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) };
            Action u = () => big.Text = T.Watch(w.ElapsedMs(E.Now)); u(); live.Add(u);
            card.Children.Add(big);
            var btns = new WrapPanel();
            if (w.Running) btns.Children.Add(Btn("Stop", null, () => { lock (c.Gate) E.WatchStop(); Refresh(); }, true));
            else btns.Children.Add(Btn(w.ElapsedMs(E.Now) > 0 ? "Resume" : "Start", null, () => { lock (c.Gate) E.WatchStart(); Refresh(); }, true));
            var lap = Btn("Lap", "Mark a lap", () => { lock (c.Gate) E.WatchLap(); Refresh(); }, false); lap.IsEnabled = w.Running; btns.Children.Add(lap);
            btns.Children.Add(Btn("Reset", "Back to zero, laps cleared", () => { lock (c.Gate) E.WatchReset(); Refresh(); }, false));
            card.Children.Add(btns);
            sp.Children.Add(Ui.Card(card));
            if (w.Laps.Count == 0) return;
            var laps = new StackPanel();
            laps.Children.Add(Ui.Label("LAPS"));
            var lens = Enumerable.Range(0, w.Laps.Count).Select(i => w.LapMs(i)).ToList();
            double best = lens.Min(), worst = lens.Max();
            var head = LapRow("Lap", "Lap time", "Total", Ui.Res("Muted"), FontWeights.SemiBold); laps.Children.Add(head);
            for (int i = w.Laps.Count - 1; i >= 0; i--)
            {
                var l = lens[i];
                Brush col = lens.Count > 1 && l == best ? Pal.B("#6ED28C") : lens.Count > 1 && l == worst ? Pal.B("#E05A64") : Ui.Res("Text");
                laps.Children.Add(LapRow((i + 1).ToString(), T.Watch(l) + (lens.Count > 1 && l == best ? "  fastest" : lens.Count > 1 && l == worst ? "  slowest" : ""), T.Watch(w.Laps[i]), col, FontWeights.Normal));
            }
            sp.Children.Add(Ui.Card(laps));
        }
        static FrameworkElement LapRow(string n, string lap, string total, Brush col, FontWeight fw)
        {
            var g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            var a = new TextBlock { Text = n, Foreground = col, FontWeight = fw }; var b = new TextBlock { Text = lap, Foreground = col, FontWeight = fw }; var cc = new TextBlock { Text = total, Foreground = col, FontWeight = fw };
            Grid.SetColumn(b, 1); Grid.SetColumn(cc, 2); g.Children.Add(a); g.Children.Add(b); g.Children.Add(cc); return g;
        }

        // ---------------- Reminders
        void RemindersPage(StackPanel sp)
        {
            H1("Reminders", "Type it the way you'd say it. Works on this PC only - nothing is sent to an online service.", sp);
            var card = new StackPanel();
            card.Children.Add(Ui.Label("REMIND ME"));
            var row = new DockPanel();
            var box = new TextBox { Text = remindText, Style = Ui.St("Field"), ToolTip = "in 20 min stretch  ·  at 9pm call mum  ·  tomorrow 8:00 bins out  ·  tomorrow morning gym  ·  on 3 Dec at 9 dentist",VerticalAlignment = VerticalAlignment.Center };
            var preview = new TextBlock { FontSize = 12, Foreground = Ui.Res("Muted"), Margin = new Thickness(2, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
            Action show = () =>
            {
                if (string.IsNullOrWhiteSpace(remindText)) { preview.Text = "Try: \"in 30 min to stretch\", \"at 9pm call mum\", \"tomorrow 8:00 bins out\", \"friday 6pm pay rent\""; preview.Foreground = Ui.Res("Muted"); return; }
                var p = Remind.Parse(remindText, E.LocalNow);
                if (p.Ok) { preview.Text = "→ " + WhenLocal(p.Due) + ":  " + p.Text; preview.Foreground = Accent.Brush; }
                else { preview.Text = p.Error; preview.Foreground = Pal.B("#FFB060"); }
            };
            Action add = () =>
            {
                string err; Reminder r; lock (c.Gate) r = E.AddReminder(remindText, out err);
                if (r == null) { Say(err); return; }
                remindText = ""; Say(null);
            };
            box.TextChanged += (s, e) => { remindText = box.Text; show(); };
            box.KeyDown += (s, e) => { if (e.Key == Key.Enter) add(); };
            var go = Btn("Add", "Add this reminder", add, true); go.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(go, Dock.Right); row.Children.Add(go);
            row.Children.Add(box);
            card.Children.Add(row); card.Children.Add(preview); show();
            if (FormMessage != null) card.Children.Add(Note(FormMessage, "triangle-exclamation", true));
            sp.Children.Add(Ui.Card(card));
            if (E.D.Reminders.Count == 0) { sp.Children.Add(Note("Nothing to remind you about. Hallow Remote can add one too: \"remind 30 stretch\".", "circle-info", false)); return; }
            var list = new StackPanel();
            list.Children.Add(Ui.Label("COMING UP"));
            foreach (var r in E.D.Reminders.OrderBy(x => x.DueTicks).ToList())
            {
                var id = r.Id;
                if (editing == id) { list.Children.Add(ReminderEditor(r)); continue; }
                var d = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
                var x = Ui.IconBtn("x", "Remove", () => { lock (c.Gate) E.Cancel(id); Refresh(); }); DockPanel.SetDock(x, Dock.Right); d.Children.Add(x);
                var ed = Ui.IconBtn("Edit", "Change the words or the time", () => Edit(id)); DockPanel.SetDock(ed, Dock.Right); d.Children.Add(ed);
                var when = new TextBlock { FontSize = 11.5, Foreground = Ui.Res("Muted"), Width = 230, VerticalAlignment = VerticalAlignment.Center };
                var due = T.Utc(r.DueTicks);
                Action u = () => when.Text = When(due) + "  (" + In(due - E.Now) + ")"; u(); live.Add(u);
                DockPanel.SetDock(when, Dock.Left); d.Children.Add(when);
                d.Children.Add(new TextBlock { Text = r.Text, FontSize = 13.5, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
                list.Children.Add(d);
            }
            sp.Children.Add(Ui.Card(list));
        }
        string WhenLocal(DateTime local) { return When(Schedule.ToUtc(local, E.Clock.Zone)); }
        // 1.2: a reminder edited in its row - new words and / or a new time said the usual way (blank = keep it)
        FrameworkElement ReminderEditor(Reminder r)
        {
            var id = r.Id; var due = T.Utc(r.DueTicks);
            var ed = new StackPanel { Margin = new Thickness(0, 6, 0, 8) };
            var row = new WrapPanel();
            var words = Field(editName, 280, "What to remind you about"); words.TextChanged += (s, e) => editName = words.Text;
            var when = Field(editWhen, 190, "at 9pm  ·  tomorrow 8:00  ·  in 20 min  ·  friday 6pm (blank = keep the time)");
            var preview = new TextBlock { FontSize = 11.5, Margin = new Thickness(2, 0, 0, 6), TextWrapping = TextWrapping.Wrap };
            Action show = () =>
            {
                if (string.IsNullOrWhiteSpace(editWhen)) { preview.Text = "Rings " + When(due) + " (blank time = unchanged)"; preview.Foreground = Ui.Res("Muted"); return; }
                var p = Remind.Parse(editWhen, E.LocalNow);
                if (p.Ok) { preview.Text = "→ " + WhenLocal(p.Due); preview.Foreground = Accent.Brush; }
                else { preview.Text = p.Error; preview.Foreground = Pal.B("#FFB060"); }
            };
            when.TextChanged += (s, e) => { editWhen = when.Text; show(); };
            Action save = () =>
            {
                string err; bool ok; lock (c.Gate) ok = E.EditReminder(id, editName, editWhen, out err);
                if (!ok) { editMessage = err; Refresh(); return; }
                editing = null; editMessage = null; Refresh();
            };
            KeyEventHandler keys = (s, e) => { if (e.Key == Key.Enter) save(); else if (e.Key == Key.Escape) StopEditing(); };
            words.KeyDown += keys; when.KeyDown += keys;
            var wb = words; words.Loaded += (s, e) => { if (!Snap.On) { wb.Focus(); wb.SelectAll(); } };
            row.Children.Add(Labeled("Words", words)); row.Children.Add(Labeled("New time (optional)", when));
            var btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 17, 0, 8) };
            var sv = Btn("Save", "Save the changes", save, false); sv.Style = Ui.St("Btn"); btns.Children.Add(sv);
            btns.Children.Add(Btn("Cancel", "Keep it as it was", StopEditing, false));
            row.Children.Add(btns);
            ed.Children.Add(row); ed.Children.Add(preview); show();
            if (editMessage != null) ed.Children.Add(Note(editMessage, "triangle-exclamation", true));
            return new Border { Background = Ui.Res("PanelHi"), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 4), Margin = new Thickness(-12, 2, -12, 2), Child = ed };
        }

        // ---------------- World clocks
        void ClocksPage(StackPanel sp)
        {
            H1("World clocks", "Built-in time zones - no internet needed. Summer time is followed automatically.", sp);
            var here = new StackPanel();
            here.Children.Add(Ui.Label("HERE  ·  " + Schedule.City(E.Clock.Zone).ToUpperInvariant()));
            var big = new TextBlock { FontSize = 40, FontWeight = FontWeights.SemiBold };
            var sub = new TextBlock { FontSize = 12, Foreground = Ui.Res("Muted") };
            Action u0 = () => { var l = E.LocalNow; big.Text = l.ToString(S.Use24h ? "HH:mm:ss" : "h:mm:ss tt", Inv); sub.Text = l.ToString("dddd d MMMM yyyy", Inv) + "  ·  " + Schedule.OffsetText(E.Clock.Zone.GetUtcOffset(E.Now)); };
            u0(); live.Add(u0);
            here.Children.Add(big); here.Children.Add(sub);
            sp.Children.Add(Ui.Card(here));
            var grid = new WrapPanel();
            foreach (var w in E.D.Clocks.ToList())
            {
                var tz = Schedule.Zone(w.Zone, null); if (tz == null) continue;
                var zid = w.Zone;
                var cd = new Border { Background = Ui.Res("Panel"), CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 12, 10, 14), Margin = new Thickness(0, 0, 12, 12), Width = 232 };
                var st = new StackPanel();
                var hd = new DockPanel();
                var x = Ui.IconBtn("x", "Remove", () => { lock (c.Gate) E.RemoveClock(zid); Refresh(); }); x.Padding = new Thickness(6, 4, 6, 4); DockPanel.SetDock(x, Dock.Right); hd.Children.Add(x);
                hd.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(w.Label) ? Schedule.City(tz) : w.Label, FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                st.Children.Add(hd);
                var t = new TextBlock { FontSize = 30, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 0) };
                var info = new TextBlock { FontSize = 11.5, Foreground = Ui.Res("Muted"), TextWrapping = TextWrapping.Wrap };
                Action u = () =>
                {
                    var now = E.Now; var l = Schedule.ToLocal(now, tz); var mine = E.LocalNow;
                    t.Text = T.Clock(l, S.Use24h);
                    var day = l.Date == mine.Date ? "Today" : l.Date > mine.Date ? "Tomorrow" : "Yesterday";
                    info.Text = day + "  ·  " + Schedule.Diff(tz.GetUtcOffset(now) - E.Clock.Zone.GetUtcOffset(now)) + (tz.IsDaylightSavingTime(l) ? "  ·  summer time" : "");
                };
                u(); live.Add(u);
                st.Children.Add(t); st.Children.Add(info);
                cd.Child = st; grid.Children.Add(cd);
            }
            sp.Children.Add(grid);
            var add = new StackPanel();
            add.Children.Add(Ui.Label("ADD A CLOCK"));
            var row = new WrapPanel();
            var cb = ZoneCombo(clockZone ?? "UTC", false, 300); cb.SelectionChanged += (s, e) => { var it = cb.SelectedItem as ComboBoxItem; clockZone = it == null ? null : it.Tag as string; };
            row.Children.Add(cb);
            var go = Btn("Add", null, () =>
            {
                var it = cb.SelectedItem as ComboBoxItem; var z = it == null ? null : it.Tag as string; if (z == null) return;
                bool ok; lock (c.Gate) ok = E.AddClock(z, null); Say(ok ? null : "That clock is already there.");
            }, true);
            go.Margin = new Thickness(8, 0, 0, 0); row.Children.Add(go);
            add.Children.Add(row);
            if (FormMessage != null) add.Children.Add(Note(FormMessage, "circle-info", false));
            sp.Children.Add(Ui.Card(add));
        }

        // ---------------- Settings
        static ComboBox Combo(IEnumerable<Tuple<string, string>> items, string selected, Action<string> changed, double width)
        {
            var cb = new ComboBox { Style = Ui.St("Combo"), Width = width };
            foreach (var it in items) { var ci = new ComboBoxItem { Content = it.Item2, Tag = it.Item1 }; cb.Items.Add(ci); if (it.Item1 == selected) cb.SelectedItem = ci; }
            if (cb.SelectedItem == null && cb.Items.Count > 0) cb.SelectedIndex = 0;
            cb.SelectionChanged += (s, e) => { var ci = cb.SelectedItem as ComboBoxItem; if (ci != null) changed((string)ci.Tag); };
            return cb;
        }
        static FrameworkElement SettingRow(string label, string help, UIElement control)
        {
            var d = new DockPanel { Margin = new Thickness(0, 6, 0, 6) };
            var fe = control as FrameworkElement; if (fe != null) fe.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(control, Dock.Right); d.Children.Add(control);
            var sp = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
            sp.Children.Add(new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap });
            if (help != null) sp.Children.Add(Ui.Small(help));
            d.Children.Add(sp); return d;
        }
        Slider Volume(int value, Action<int> changed)
        {
            var sl = new Slider { Style = Ui.St("HFader"), Minimum = 0, Maximum = 100, Value = value, Width = 180, Foreground = Accent.FillBrush, IsSnapToTickEnabled = true, TickFrequency = 5 };
            sl.ValueChanged += (s, e) => changed((int)Math.Round(sl.Value));
            return sl;
        }
        void Save() { S.Fix(); S.Save(); c.WriteStatus(); }
        void SettingsPage(StackPanel sp)
        {
            H1("Settings", "Saved as you change them.", sp);

            var snd = new StackPanel(); snd.Children.Add(Ui.Label("SOUND"));
            var tones = Tones.Builtin.Concat(new[] { Tones.Custom, Tones.Silent }).Select(x => Tuple.Create(x, Tones.Label(x)));
            var pick = new StackPanel { Orientation = Orientation.Horizontal };
            pick.Children.Add(Combo(tones, S.Sound, v => { S.Sound = v; if (v == Tones.Custom && string.IsNullOrEmpty(S.CustomWav)) PickWav(); Save(); Refresh(); }, 170));
            pick.Children.Add(Btn("Play", "Hear it at this volume", () => c.Preview(null, S.Volume), false));   // 1.2: never a sound in tests or snaps
            snd.Children.Add(SettingRow("Alert sound", "Made on this PC (nothing downloaded), or a .wav of your own.", pick));
            if (S.Sound == Tones.Custom)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(new TextBlock { Text = string.IsNullOrEmpty(S.CustomWav) ? "No file picked" : Path.GetFileName(S.CustomWav), Foreground = Ui.Res("Muted"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0), MaxWidth = 220, TextTrimming = TextTrimming.CharacterEllipsis });
                row.Children.Add(Btn("Choose .wav", null, () => { PickWav(); Refresh(); }, false));
                snd.Children.Add(SettingRow("Your sound", "16-bit PCM .wav, up to 8 MB. It's read from where it is - never copied.", row));
            }
            snd.Children.Add(SettingRow("Volume", "Scales the sound itself - Windows' and your game's volume are never changed.", Volume(S.Volume, v => { S.Volume = v; Save(); })));
            snd.Children.Add(SettingRow("Keep ringing for", "Outside games the sound repeats until you dismiss it, or this long.",
                Combo(new[] { 15, 30, 60, 120, 300 }.Select(x => Tuple.Create(x.ToString(Inv), x < 60 ? x + " seconds" : x / 60 + (x == 60 ? " minute" : " minutes"))), S.RingSeconds.ToString(Inv), v => { S.RingSeconds = int.Parse(v, Inv); Save(); }, 170)));
            sp.Children.Add(Ui.Card(snd));

            var al = new StackPanel(); al.Children.Add(Ui.Label("ALERTS"));
            al.Children.Add(SettingRow("Outside games", "Hallow Clock's card never takes focus and has Snooze / Dismiss. A Windows notification needs Hallow Clock's Start menu shortcut.",
                Combo(new[] { Tuple.Create(NormalStyles.Card, "Hallow Clock card"), Tuple.Create(NormalStyles.Toast, "Windows notification") }, S.Normal, v => { S.Normal = v; Save(); }, 200)));
            al.Children.Add(SettingRow("Snooze for", null, Combo(new[] { 1, 5, 9, 10, 15, 30 }.Select(x => Tuple.Create(x.ToString(Inv), x + (x == 1 ? " minute" : " minutes"))), S.SnoozeMinutes.ToString(Inv), v => { S.SnoozeMinutes = int.Parse(v, Inv); Save(); }, 170)));
            al.Children.Add(Ui.Switch("24-hour clock", S.Use24h, on => { S.Use24h = on; Save(); Refresh(); }));
            sp.Children.Add(Ui.Card(al));

            var gm = new StackPanel(); gm.Children.Add(Ui.Label("DURING A FULL-SCREEN GAME"));
            gm.Children.Add(Ui.Small("Hallow Clock never takes focus from a game and never minimises it."));
            gm.Children.Add(Ui.Switch("Show the card on another monitor when there is one", S.GameOtherMonitor, on => { S.GameOtherMonitor = on; Save(); }));
            gm.Children.Add(SettingRow("Otherwise, a quiet banner in the", "Click-through, hides by itself. Only corners - never the middle of the screen.",
                Combo(new[] { Corners.TopRight, Corners.TopLeft }.Select(x => Tuple.Create(x, Corners.Label(x) + " corner")), S.BannerCorner, v => { S.BannerCorner = v; Save(); }, 170)));
            gm.Children.Add(SettingRow("Banner shows for", null, Combo(new[] { 5, 8, 15, 30 }.Select(x => Tuple.Create(x.ToString(Inv), x + " seconds")), S.BannerSeconds.ToString(Inv), v => { S.BannerSeconds = int.Parse(v, Inv); Save(); }, 170)));
            gm.Children.Add(Ui.Switch("Play one short sound (on your default audio device, never repeated)", S.GameSound, on => { S.GameSound = on; Save(); }));
            gm.Children.Add(SettingRow("In-game volume", null, Volume(S.GameVolume, v => { S.GameVolume = v; Save(); })));
            sp.Children.Add(Ui.Card(gm));

            var ov = new StackPanel(); ov.Children.Add(Ui.Label("MINI TIMER OVERLAY"));
            ov.Children.Add(Ui.Switch("Show running timers and the stopwatch in a small always-on-top box", S.Overlay, on => { S.Overlay = on; Save(); c.OverlayChanged(); }));
            ov.Children.Add(Ui.Small("Click-through (your mouse goes to what's under it), never takes focus, only in a corner - it can't cover a game's crosshair."));
            var mons = new List<Tuple<string, string>> { Tuple.Create("auto", "Main monitor") };
            try { if (!Snap.On) mons.AddRange(Monitors.All().Select(m => Tuple.Create(m.Device, m.Label))); } catch { }
            ov.Children.Add(SettingRow("Monitor", null, Combo(mons, S.OverlayMonitor, v => { S.OverlayMonitor = v; Save(); c.OverlayChanged(); }, 220)));
            ov.Children.Add(SettingRow("Corner", null, Combo(Corners.All.Select(x => Tuple.Create(x, Corners.Label(x))), S.OverlayCorner, v => { S.OverlayCorner = v; Save(); c.OverlayChanged(); }, 220)));
            ov.Children.Add(SettingRow("Distance from the edge", "Pixels across / down from the corner.",
                Combo(new[] { 0, 12, 24, 48, 96, 160 }.Select(x => Tuple.Create(x.ToString(Inv), x + " px")), S.OverlayMarginX.ToString(Inv), v => { S.OverlayMarginX = S.OverlayMarginY = int.Parse(v, Inv); Save(); c.OverlayChanged(); }, 220)));
            ov.Children.Add(SettingRow("Background", null, Combo(new[] { 50, 70, 85, 100 }.Select(x => Tuple.Create(x.ToString(Inv), x + "% solid")), S.OverlayOpacity.ToString(Inv), v => { S.OverlayOpacity = int.Parse(v, Inv); Save(); c.OverlayChanged(); }, 220)));
            sp.Children.Add(Ui.Card(ov));

            // 1.3: the pomodoro
            var po = new StackPanel(); po.Children.Add(Ui.Label("POMODORO"));
            Func<int[], int, Action<int>, string, ComboBox> mins = (choices, value, set, unit) => Combo(choices.Concat(choices.Contains(value) ? new int[0] : new[] { value }).OrderBy(x => x).Select(x => Tuple.Create(x.ToString(Inv), x + unit)), value.ToString(Inv), v => { set(int.Parse(v, Inv)); Save(); }, 170);
            po.Children.Add(SettingRow("Focus", null, mins(new[] { 15, 20, 25, 30, 45, 50, 60, 90 }, S.PomoFocus, v => S.PomoFocus = v, " minutes")));
            po.Children.Add(SettingRow("Short break", null, mins(new[] { 3, 5, 10, 15 }, S.PomoShort, v => S.PomoShort = v, " minutes")));
            po.Children.Add(SettingRow("Long break", null, mins(new[] { 10, 15, 20, 25, 30 }, S.PomoLong, v => S.PomoLong = v, " minutes")));
            po.Children.Add(SettingRow("Long break after", "Focus rounds before the long break; then it starts again from round 1.", mins(new[] { 2, 3, 4, 5, 6 }, S.PomoRounds, v => S.PomoRounds = v, " rounds")));
            po.Children.Add(Ui.Switch("Start the next part by itself (otherwise it waits for Start)", S.PomoAuto, on => { S.PomoAuto = on; Save(); }));
            po.Children.Add(Ui.Small("A change counts from the next part. Each part is an ordinary timer, so it rings - and works around games - like any other."));
            sp.Children.Add(Ui.Card(po));

            // 1.3: your phone through Hallow Remote
            var ph = new StackPanel(); ph.Children.Add(Ui.Label("YOUR PHONE"));
            ph.Children.Add(Ui.Switch("Tell Hallow Remote when something rings, for a notice on your phone", S.TellRemote, on => { S.TellRemote = on; Save(); }));
            ph.Children.Add(Ui.Small("Needs Hallow Remote on this PC and Hallow Remote for Android on your phone; Remote's Phone app switches decide. The name or the reminder's words go to your own phone only - never into a log."));
            sp.Children.Add(Ui.Card(ph));

            // 1.3: hotkeys while gaming (off by default)
            var hk = new StackPanel(); hk.Children.Add(Ui.Label("HOTKEYS WHILE GAMING"));
            hk.Children.Add(Ui.Switch("Dismiss or snooze with a key combo - without leaving your game", S.Hotkeys, on => { S.Hotkeys = on; Save(); c.ApplyKeys(); Refresh(); }));
            hk.Children.Add(Ui.Small("Always Ctrl+Alt+Shift + a key: games don't use those, and Windows gives a combo to one app only. Hallow Clock holds them only while this is on."));
            if (S.Hotkeys)
            {
                var keyChoices = new[] { Tuple.Create("", "Off") }.Concat(GameKeys.Keys.Select(k => Tuple.Create(k, GameKeys.Text(k)))).ToList();
                hk.Children.Add(SettingRow("Dismiss", null, Combo(keyChoices, S.HotkeyDismiss, v => { S.HotkeyDismiss = v; Save(); c.ApplyKeys(); Refresh(); }, 200)));
                hk.Children.Add(SettingRow("Snooze " + S.SnoozeMinutes + " min", null, Combo(keyChoices, S.HotkeySnooze, v => { S.HotkeySnooze = v; Save(); c.ApplyKeys(); Refresh(); }, 200)));
                if (c.Keys.Problem != null) hk.Children.Add(Note(c.Keys.Problem, "triangle-exclamation", true));
            }
            sp.Children.Add(Ui.Card(hk));

            var tp = new StackPanel(); tp.Children.Add(Ui.Label("TIMER PRESETS"));
            var pre = Field(string.Join(", ", S.Presets), 220, "Minutes, comma separated (up to 8)");
            pre.LostFocus += (s, e) => { var l = pre.Text.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => { int n; return int.TryParse(x, out n) ? n : 0; }).Where(n => n > 0).ToList(); if (l.Count > 0) { S.Presets = l; Save(); } };
            tp.Children.Add(SettingRow("Preset buttons (minutes)", "Shown on Timers, in the tray menu and in Hallow Hub's menu.", pre));
            sp.Children.Add(Ui.Card(tp));

            var fam = new StackPanel(); fam.Children.Add(Ui.Label("LOOK AND THE HALLOW FAMILY"));
            fam.Children.Add(SettingRow("Look", "Follow = the Hallow family setting (Hallow Toolkit).", Combo(new[] { Tuple.Create(Look.Follow, "Follow Hallow"), Tuple.Create(Look.Dark, "Dark"), Tuple.Create(Look.Light, "Light") }, S.Look, v => { S.Look = v; Save(); c.ApplyLook(true); }, 170)));
            fam.Children.Add(Ui.Switch("Use the Hallow accent colour", S.UseHallowAccent, on => { S.UseHallowAccent = on; Save(); c.ApplyLook(true); }));
            fam.Children.Add(Ui.Switch("Use Hallow Hub's one tray icon when Hub is running", S.UseHallowIcon, on => { S.UseHallowIcon = on; Save(); }));
            fam.Children.Add(Ui.Small("Starting with Windows is set in Hallow Setup."));
            sp.Children.Add(Ui.Card(fam));

            var ab = new StackPanel(); ab.Children.Add(Ui.Label("ABOUT"));
            ab.Children.Add(new TextBlock { Text = "Hallow Clock v" + Program.Version, FontWeight = FontWeights.SemiBold });
            ab.Children.Add(Ui.Small("Your timers, alarms and reminders stay on this PC. Crash reports are saved here only, with paths taken out."));
            var ub = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            if (c.HasUpdate) ub.Children.Add(Btn("Update now", null, () => c.InstallUpdate(this), true));
            else ub.Children.Add(Btn("Check for updates", null, () => { c.CheckForUpdate(true); Refresh(); }, false));
            ub.Children.Add(Btn("Crash reports", "Open the crash reports folder", () => c.OpenFolder(Crash.Dir), false));
            ab.Children.Add(ub);
            if (!string.IsNullOrEmpty(c.UpdateText)) ab.Children.Add(Ui.Small(c.UpdateText));
            // 1.2.1: the one place that names everything Hallow Clock is built on (everyday screens use Hallow's own words)
            var pw = Ui.Label("What powers Hallow Clock"); pw.Margin = new Thickness(0, 16, 0, 4); ab.Children.Add(pw);
            foreach (var line in PoweredBy) ab.Children.Add(Ui.Small("•  " + line));
            ab.Children.Add(new TextBlock { Text = "Hallow Clock goes online only to check for updates.", FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Foreground = Ui.Res("Muted"), Margin = new Thickness(0, 8, 0, 0) });
            sp.Children.Add(Ui.Card(ab));
        }
        public static readonly string[] PoweredBy = {
            "Updates: GitHub releases (Dom428/hallow-clock); each download is checked against its published SHA-256 before it installs.",
            "Sounds: made on this PC (or your own .wav) and played through Windows' built-in sound player.",
            "Time zones and summer time: Windows' own time zone list - no internet needed.",
            "Notifications: Windows notifications (toasts) when you pick them; otherwise Hallow Clock's own card.",
            "Game detection: your game library folders (Steam, Xbox, Epic, Riot, EA, Ubisoft) and Windows' full-screen check.",
            "Built with .NET Framework 4.8 and WPF, which come with Windows.",
            "Icons: Font Awesome Free 7.3.1 by Fonticons, Inc. - CC BY 4.0 (licence in FontAwesome-LICENSE.txt)." };
        void PickWav()
        {
            if (Snap.On || Paths.TestMode) return;
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "WAV sound (*.wav)|*.wav", Title = "Choose a sound for Hallow Clock" };
            if (dlg.ShowDialog(this) == true) { S.CustomWav = dlg.FileName; S.Sound = Tones.Custom; }
            else if (string.IsNullOrEmpty(S.CustomWav)) S.Sound = Tones.Chime;
            Save();
        }
    }
}
