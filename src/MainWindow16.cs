// Hallow Clock 1.6 - the new parts of the window: World clocks found by city / zone name (day or night there, the offset, pins for
// the tray tooltip) with the time zone converter under them, the Focus page (the pomodoro with a big countdown, its lengths, and
// the sessions you finished each day), and the sleep timer (a card on Timers; its 60 s countdown as a bar on every page).
// Also Ctrl+1..8 for the tabs, Ctrl+, for Settings, and boxes that keep their focus while the page redraws.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace HallowClock
{
    public partial class MainWindow
    {
        // ---------------- keys and focus
        // Ctrl+1..8 = the tabs left to right, Ctrl+, = Settings
        public bool PageKey(Key k, ModifierKeys m)
        {
            if (m != ModifierKeys.Control) return false;
            if (k == Key.OemComma) { Go("settings"); return true; }
            int n = k >= Key.D1 && k <= Key.D9 ? k - Key.D1 : k >= Key.NumPad1 && k <= Key.NumPad9 ? k - Key.NumPad1 : -1;
            var tabs = Controller.PageIds.Where(p => p != "settings").ToList();
            if (n < 0 || n >= tabs.Count) return false;
            Go(tabs[n]); return true;
        }
        // a box being typed in keeps its focus (and caret) when the page is drawn again (a minute ticking over, something ringing)
        string refocusKey, focusNext; int refocusCaret;
        void Remember()
        {
            var tb = Keyboard.FocusedElement as TextBox; var k = tb == null ? null : tb.Tag as string;
            refocusKey = k != null && k.StartsWith("keep:") ? k : null; refocusCaret = tb == null ? 0 : tb.CaretIndex;
            if (focusNext != null) { refocusKey = focusNext; refocusCaret = 0; focusNext = null; }
        }
        TextBox Keep(TextBox tb, string key)
        {
            tb.Tag = "keep:" + key;
            if (refocusKey == (string)tb.Tag && !Snap.On && IsVisible) { var at = refocusCaret; tb.Loaded += (s, e) => { tb.Focus(); tb.CaretIndex = Math.Min(at, tb.Text.Length); }; }
            return tb;
        }
        static TextBlock Muted(string text, double size) { return new TextBlock { Text = text, FontSize = size, Foreground = Ui.Res("Muted"), TextWrapping = TextWrapping.Wrap }; }

        // ================================================================ World clocks
        public string ClockSearch = "";                      // what's typed in the search box (survives a redraw; the snaps set it)
        public string ConvTime = "", ConvDay = "", ConvFrom = "";   // the converter ("" = now / today / here)
        void ClocksPage(StackPanel sp)
        {
            H1("World clocks", "Find a city, country or time zone - from Windows' own list, no internet needed. Summer time is followed automatically; pin up to " + ClockEngine.MaxPins + " to the tray icon.", sp);
            // here
            var here = new StackPanel();
            here.Children.Add(Ui.Label("HERE  \u00B7  " + Schedule.City(E.Clock.Zone).ToUpperInvariant()));
            var big = new TextBlock { FontSize = 40, FontWeight = FontWeights.SemiBold };
            var sub = new TextBlock { FontSize = 12, Foreground = Ui.Res("Muted"), TextWrapping = TextWrapping.Wrap };
            Action u0 = () => { var l = E.LocalNow; big.Text = l.ToString(S.Use24h ? "HH:mm:ss" : "h:mm:ss tt", Inv); sub.Text = l.ToString("dddd d MMMM yyyy", Inv) + "  \u00B7  " + Schedule.OffsetText(E.Clock.Zone.GetUtcOffset(E.Now)) + (E.Clock.Zone.IsDaylightSavingTime(E.Now) ? "  \u00B7  summer time" : ""); };
            u0(); live.Add(u0);
            here.Children.Add(big); here.Children.Add(sub);
            sp.Children.Add(Ui.Card(here));

            if (E.D.Clocks.Count == 0) sp.Children.Add(Note("No world clocks yet. Search below for a city (Tokyo, New York), a country, a zone (pacific) or an offset (utc+5:30).", "circle-info", false));
            else
            {
                var grid = new WrapPanel { Margin = new Thickness(0, 0, -12, 0) };
                var list = E.D.Clocks.ToList();
                for (int i = 0; i < list.Count; i++) { var card = ClockCard(list[i], i, list.Count); if (card != null) grid.Children.Add(card); }
                sp.Children.Add(grid);
            }
            sp.Children.Add(AddClockCard());
            sp.Children.Add(ConverterCard());
        }
        FrameworkElement ClockCard(WorldClock w, int index, int count)
        {
            var tz = Places.Find(w.Zone); if (tz == null) return null;
            var zid = w.Zone; var lab = w.Label; var name = w.Name(tz);
            var cd = new Border { Background = Ui.Res("Panel"), CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 10, 8, 14), Margin = new Thickness(0, 0, 12, 12), Width = 222 };   // four in a row at 1000 px, three at the narrowest
            var st = new StackPanel();
            var hd = new DockPanel();
            var more = Ui.IconBtn("More", "Pin, move or remove", null); more.Padding = new Thickness(6, 4, 6, 4);
            more.Click += (s, e) =>
            {
                var menu = new ContextMenu { PlacementTarget = more, Placement = PlacementMode.Bottom };
                Action<string, string, bool, Action> item = (label, icon, on, act) => { var mi = new MenuItem { Header = label, Icon = Icons.Make(icon, 13, Ui.Res("Text")), IsEnabled = on }; mi.Click += (s2, e2) => act(); menu.Items.Add(mi); };
                bool full = !w.Pinned && E.D.Clocks.Count(x => x.Pinned) >= ClockEngine.MaxPins;
                item(w.Pinned ? "Unpin from the tray icon" : full ? "Pin to the tray icon (" + ClockEngine.MaxPins + " pinned already)" : "Pin to the tray icon", "thumbtack", w.Pinned || !full, () => PinClock(zid, lab, !w.Pinned));
                item("Move left", "chevron-left", index > 0, () => { lock (c.Gate) E.MoveClock(zid, lab, -1); Refresh(); });
                item("Move right", "chevron-right", index < count - 1, () => { lock (c.Gate) E.MoveClock(zid, lab, 1); Refresh(); });
                item("Remove", "trash-can", true, () => { lock (c.Gate) E.RemoveClock(zid, lab); Refresh(); });
                menu.IsOpen = true;
            };
            DockPanel.SetDock(more, Dock.Right); hd.Children.Add(more);
            if (w.Pinned) { var pin = Icons.Make("thumbtack", 11, Accent.Brush); pin.Margin = new Thickness(6, 0, 2, 0); pin.VerticalAlignment = VerticalAlignment.Center; pin.ToolTip = "Pinned to the tray icon's tooltip"; DockPanel.SetDock(pin, Dock.Right); hd.Children.Add(pin); }
            hd.Children.Add(new TextBlock { Text = name, FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, ToolTip = tz.DisplayName });
            st.Children.Add(hd);
            var t = new TextBlock { FontSize = 30, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 2) };
            var partRow = new StackPanel { Orientation = Orientation.Horizontal };
            var icHost = new ContentControl { Width = 14, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, Focusable = false };
            var part = new TextBlock { FontSize = 11.5, Foreground = Ui.Res("Muted"), VerticalAlignment = VerticalAlignment.Center };
            partRow.Children.Add(icHost); partRow.Children.Add(part);
            var info = new TextBlock { FontSize = 11.5, Foreground = Ui.Res("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
            bool? lastDay = null;
            Action u = () =>
            {
                var now = E.Now; var l = Schedule.ToLocal(now, tz); var mine = E.LocalNow;
                t.Text = T.Clock(l, S.Use24h);
                var day = l.Date == mine.Date ? "Today" : l.Date > mine.Date ? "Tomorrow" : "Yesterday";
                var sun = DayParts.Daylight(l);
                if (lastDay != sun) { icHost.Content = Icons.Make(sun ? "sun" : "moon", 12, sun ? Pal.B("#FFB060") : Ui.Res("Muted")); lastDay = sun; }
                part.Text = DayParts.Of(l) + "  \u00B7  " + day + (DayParts.WorkHours(l) ? "  \u00B7  working hours" : "");
                info.Text = Schedule.Diff(tz.GetUtcOffset(now) - E.Clock.Zone.GetUtcOffset(now)) + "  \u00B7  " + Schedule.OffsetText(tz.GetUtcOffset(now)) + (tz.IsDaylightSavingTime(now) ? "  \u00B7  summer time" : "");
            };
            u(); live.Add(u);
            st.Children.Add(t); st.Children.Add(partRow); st.Children.Add(info);
            cd.Child = st; return cd;
        }
        public void PinClock(string zone, string label, bool pin)
        {
            bool ok; lock (c.Gate) ok = E.PinClock(zone, label, pin);
            FormMessage = ok ? null : "Up to " + ClockEngine.MaxPins + " clocks fit in the tray icon's tooltip - unpin one first.";
            Refresh();
        }
        public bool AddClockHit(ZoneHit h)
        {
            if (h == null) return false;
            bool ok; lock (c.Gate) ok = E.AddClock(h.Zone, h.Name);
            ClockSearch = ""; focusNext = "keep:clocksearch";
            Say(ok ? null : h.Name + " is already there.");
            return ok;
        }
        FrameworkElement AddClockCard()
        {
            var add = new StackPanel();
            add.Children.Add(Ui.Label("ADD A CLOCK"));
            var box = Keep(new TextBox { Text = ClockSearch, Style = Ui.St("Field"), ToolTip = "A city, country, time zone, abbreviation (pst, cet) or offset (utc+9, +5:30)", VerticalAlignment = VerticalAlignment.Center }, "clocksearch");
            var row = new DockPanel();
            var ic = Icons.Make("magnifying-glass", 13, Ui.Res("Muted")); ic.Margin = new Thickness(2, 0, 10, 0); ic.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ic, Dock.Left); row.Children.Add(ic);
            row.Children.Add(box); add.Children.Add(row);
            var results = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            List<ZoneHit> hits = new List<ZoneHit>();
            Action show = () =>
            {
                results.Children.Clear();
                hits = Places.Search(ClockSearch, 8);
                if (string.IsNullOrWhiteSpace(ClockSearch)) { results.Children.Add(Muted("Try: Tokyo  \u00B7  Brazil  \u00B7  pacific  \u00B7  cet  \u00B7  utc+5:30", 11.5)); return; }
                if (hits.Count == 0) { results.Children.Add(Muted("Nothing called \u201C" + ClockSearch.Trim() + "\u201D - try a bigger city nearby, the country, or an offset like utc+2.", 11.5)); return; }
                var now = E.Now;
                for (int i = 0; i < hits.Count; i++)
                {
                    var h = hits[i]; var tz = Places.Find(h.Zone); if (tz == null) continue;
                    bool there = E.D.Clocks.Any(x => x.Zone == h.Zone && x.Name(tz).Equals(h.Name, StringComparison.OrdinalIgnoreCase));
                    var d = new DockPanel();
                    var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    right.Children.Add(new TextBlock { Text = T.Clock(Schedule.ToLocal(now, tz), S.Use24h), FontSize = 13, FontWeight = FontWeights.SemiBold, Width = 70, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) });
                    if (there) right.Children.Add(new TextBlock { Text = "Added", FontSize = 11.5, Foreground = Ui.Res("Muted"), Width = 64, VerticalAlignment = VerticalAlignment.Center });
                    else { var hit = h; var b = Btn("Add", "Add " + h.Name + (i == 0 ? " (Enter)" : ""), () => AddClockHit(hit), i == 0); b.Margin = new Thickness(0); b.Width = 64; right.Children.Add(b); }
                    DockPanel.SetDock(right, Dock.Right); d.Children.Add(right);
                    var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
                    txt.Children.Add(new TextBlock { Text = h.Name, FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                    txt.Children.Add(new TextBlock { Text = h.Detail + (h.Detail != null && h.Detail.StartsWith("(UTC") ? "" : "  \u00B7  " + Schedule.OffsetText(tz.GetUtcOffset(now))), FontSize = 11, Foreground = Ui.Res("Muted"), TextTrimming = TextTrimming.CharacterEllipsis });
                    d.Children.Add(txt);
                    var rowB = new Border { Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(-8, 0, -8, 0), CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Child = d };
                    rowB.MouseEnter += (s, e) => rowB.Background = Ui.Res("PanelHi"); rowB.MouseLeave += (s, e) => rowB.Background = Brushes.Transparent;
                    results.Children.Add(rowB);
                }
            };
            box.TextChanged += (s, e) => { ClockSearch = box.Text; show(); };
            box.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) { var top = hits.FirstOrDefault(x => { var tz = Places.Find(x.Zone); return tz != null && !E.D.Clocks.Any(y => y.Zone == x.Zone && y.Name(tz).Equals(x.Name, StringComparison.OrdinalIgnoreCase)); }); if (top != null) AddClockHit(top); e.Handled = true; }
                else if (e.Key == Key.Escape) { box.Text = ""; e.Handled = true; }
            };
            show();
            add.Children.Add(results);
            if (FormMessage != null) add.Children.Add(Note(FormMessage, "circle-info", false));
            return Ui.Card(add);
        }

        // ---------------- the converter: one time in one place -> the same moment here and at every world clock
        public ConvertResult ConvertNow()
        {
            bool fromHere = string.IsNullOrEmpty(ConvFrom) || Places.Find(ConvFrom) == null || ConvFrom == E.Clock.Zone.Id;   // this PC's own zone picked = "Here", not listed twice
            var from = fromHere ? E.Clock.Zone : Places.Find(ConvFrom);
            var hereName = "Here (" + Schedule.City(E.Clock.Zone) + ")";
            var to = new List<Tuple<string, TimeZoneInfo>>();
            if (!fromHere) to.Add(Tuple.Create(hereName, E.Clock.Zone));
            foreach (var w in E.D.Clocks) { var tz = Places.Find(w.Zone); if (tz != null) to.Add(Tuple.Create(w.Name(tz), tz)); }
            var r = ZoneConvert.At(ConvTime, ConvDay, from, E.Now, to);
            if (r.Ok && fromHere && r.Rows.Count > 0) r.Rows[0].Name = hereName;
            return r;
        }
        FrameworkElement ConverterCard()
        {
            var conv = new StackPanel();
            conv.Children.Add(Ui.Label("CONVERT A TIME"));
            var row = new WrapPanel();
            var tf = Keep(Field(ConvTime, 96, "9:30, 21:30 or 9:30 pm (blank = now)"), "convtime");
            var df = Keep(Field(ConvDay, 130, "today, tomorrow, friday, 28 Mar, 2027-03-28 (blank = today)"), "convday");
            var zones = new List<Tuple<string, string>> { Tuple.Create("", "Here (" + Schedule.City(E.Clock.Zone) + ")") };
            foreach (var w in E.D.Clocks) { var tz = Places.Find(w.Zone); if (tz != null && !zones.Any(x => x.Item1 == w.Zone)) zones.Add(Tuple.Create(w.Zone, w.Name(tz))); }
            foreach (var z in TimeZoneInfo.GetSystemTimeZones()) if (!zones.Any(x => x.Item1 == z.Id)) zones.Add(Tuple.Create(z.Id, Schedule.OffsetText(z.BaseUtcOffset) + "  " + Schedule.City(z)));
            var from = Combo(zones, ConvFrom ?? "", v => { }, 220); from.MaxDropDownHeight = 320;
            row.Children.Add(Labeled("Time", tf)); row.Children.Add(Labeled("Day", df)); row.Children.Add(Labeled("In", from));
            var now = Btn("Now", "Back to now, here", () => { ConvTime = ""; ConvDay = ""; ConvFrom = ""; Refresh(); }, false); now.Margin = new Thickness(0, 17, 0, 8); row.Children.Add(now);
            conv.Children.Add(row);
            var outp = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            Action show = () =>
            {
                outp.Children.Clear();
                var r = ConvertNow();
                if (!r.Ok) { outp.Children.Add(Note(r.Error, "triangle-exclamation", true)); return; }
                foreach (var x in r.Rows)
                {
                    var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
                    var n = new TextBlock { Text = x.Name, FontSize = 13, FontWeight = x.Source ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
                    var tm = new TextBlock { Text = T.Clock(x.Local, S.Use24h), FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Foreground = x.Source ? Accent.Brush : Ui.Res("Text") };
                    var dy = new TextBlock { Text = x.Local.ToString("ddd d MMM", Inv) + (x.DayDiff != 0 ? "  (" + ZoneConvert.DayText(x.DayDiff) + ")" : ""), FontSize = 11.5, Foreground = Ui.Res("Muted"), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                    var of = new TextBlock { Text = Schedule.OffsetText(x.Offset) + (x.Summer ? "  \u00B7  summer" : ""), FontSize = 11.5, Foreground = Ui.Res("Muted"), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                    Grid.SetColumn(tm, 1); Grid.SetColumn(dy, 2); Grid.SetColumn(of, 3);
                    g.Children.Add(n); g.Children.Add(tm); g.Children.Add(dy); g.Children.Add(of);
                    outp.Children.Add(g);
                }
                if (r.Note != null) outp.Children.Add(Note(r.Note, "triangle-exclamation", true));
                if (E.D.Clocks.Count == 0) outp.Children.Add(Muted("Add world clocks above to see this time in each of them too.", 11.5));
            };
            tf.TextChanged += (s, e) => { ConvTime = tf.Text; show(); };
            df.TextChanged += (s, e) => { ConvDay = df.Text; show(); };
            from.SelectionChanged += (s, e) => { var it = from.SelectedItem as ComboBoxItem; ConvFrom = it == null ? "" : (string)it.Tag; show(); };
            KeyEventHandler esc = (s, e) => { if (e.Key == Key.Escape) { ((TextBox)s).Text = ""; e.Handled = true; } };
            tf.KeyDown += esc; df.KeyDown += esc;
            show();
            conv.Children.Add(outp);
            return Ui.Card(conv);
        }

        // ================================================================ Focus
        void FocusPage(StackPanel sp)
        {
            H1("Focus", "Focus rounds with short breaks, and a long break after " + S.PomoRounds + (S.PomoRounds == 1 ? " round" : " rounds") + ". Each part rings around your games like any timer - on another monitor or as a quiet banner, never taking focus.", sp);
            var p = E.Pomodoro; var t = p.On ? E.Timer(p.TimerId) : null;
            var main = new StackPanel();
            main.Children.Add(Ui.Label(!p.On ? "Ready" : p.Phase == Phases.Long ? "Long break" : p.Phase == Phases.Short ? "Short break" : "Focus " + p.Round + " of " + S.PomoRounds));
            var big = new TextBlock { FontSize = 54, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, -4, 0, 4) };
            var barHost = new ContentControl { Margin = new Thickness(0, 2, 0, 8), Focusable = false };
            var subl = Muted("", 12);
            Action u = () =>
            {
                var now = E.Now;
                big.Text = t == null ? T.Span(S.PomoFocus * 60.0) : T.Span(t.Remaining(now));
                barHost.Content = Bar(t == null ? 0 : t.Progress(now), 460);
                if (t == null) subl.Text = S.PomoFocus + " min focus, then a " + S.PomoShort + " min break - a " + S.PomoLong + " min break after round " + S.PomoRounds + ".";
                else
                {
                    var after = p.Break ? (p.Phase == Phases.Long ? "Then focus round 1 again" : "Then focus round " + Math.Min(p.Round + 1, S.PomoRounds)) : (p.Round >= S.PomoRounds ? "Then a " + S.PomoLong + " min long break" : "Then a " + S.PomoShort + " min break");
                    subl.Text = (t.State == TimerStates.Paused ? "Paused.  " : t.Running ? "Ends " + T.Clock(Schedule.ToLocal(T.Utc(t.EndTicks), E.Clock.Zone), S.Use24h) + ".  " : "") + after + (S.PomoAuto ? " - it starts by itself." : " - press Start when you're ready.");
                }
            };
            u(); live.Add(u);
            main.Children.Add(big); main.Children.Add(barHost); main.Children.Add(subl);
            // the rounds as dots: done, now (ringed), to come
            var dots = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 12) };
            for (int i = 1; i <= S.PomoRounds; i++)
            {
                bool done = p.On && (i < p.Round || (i == p.Round && p.Break)); bool now = p.On && i == p.Round && !p.Break;
                var el = new Ellipse { Width = 10, Height = 10, Margin = new Thickness(0, 0, 7, 0), Fill = done ? (Brush)Accent.FillBrush : now ? Brushes.Transparent : Ui.Res("Muted"), Opacity = done || now ? 1 : 0.35, Stroke = now ? Accent.Brush : null, StrokeThickness = now ? 2 : 0, ToolTip = "Round " + i };
                dots.Children.Add(el);
            }
            dots.Children.Add(Muted(p.On ? (p.Break ? "Break after round " + p.Round : "Round " + p.Round + " of " + S.PomoRounds) : S.PomoRounds + " rounds", 11.5));
            main.Children.Add(dots);
            var btns = new WrapPanel();
            if (!p.On) btns.Children.Add(Btn("Start focus", "Start round 1 now (" + S.PomoFocus + " min)", () => { lock (c.Gate) E.StartPomodoro(); Refresh(); }, true));
            else
            {
                if (t != null && t.Running) { var pb = Btn("Pause", "Pause this part", () => { lock (c.Gate) E.Pause(t.Id); Refresh(); }, false); pb.Style = Ui.St("Btn"); btns.Children.Add(pb); }
                else if (t != null) btns.Children.Add(Btn(t.State == TimerStates.Paused ? "Resume" : "Start", null, () => { lock (c.Gate) E.Resume(t.Id); Refresh(); }, true));
                if (t != null) btns.Children.Add(Btn("+1 min", "One more minute on this part", () => { lock (c.Gate) E.PlusMinute(t.Id); c.Dismiss(t.Id); Refresh(); }, false));
                btns.Children.Add(Btn("Next part", p.Break ? "End the break now and start the next focus round" : "Take the break now (this round isn't counted)", () => { lock (c.Gate) E.NextPomodoro(true); Refresh(); }, false));
                btns.Children.Add(Btn("Stop pomodoro", "Stop it (its timer goes too)", () => { lock (c.Gate) E.StopPomodoro(); Refresh(); }, false));
            }
            main.Children.Add(btns);
            sp.Children.Add(Ui.Card(main));
            sp.Children.Add(FocusStatsCard());

            // the lengths, right here too (the same settings as Settings > Pomodoro)
            var len = new StackPanel(); len.Children.Add(Ui.Label("LENGTHS"));
            var lr = new WrapPanel();
            Func<int[], int, Action<int>, string, ComboBox> mins = (choices, value, set, unit) => Combo(choices.Concat(choices.Contains(value) ? new int[0] : new[] { value }).OrderBy(x => x).Select(x => Tuple.Create(x.ToString(Inv), x + unit)), value.ToString(Inv), v => { set(int.Parse(v, Inv)); Save(); Refresh(); }, 140);
            lr.Children.Add(Labeled("Focus", mins(new[] { 15, 20, 25, 30, 45, 50, 60, 90 }, S.PomoFocus, v => S.PomoFocus = v, " min")));
            lr.Children.Add(Labeled("Short break", mins(new[] { 3, 5, 10, 15 }, S.PomoShort, v => S.PomoShort = v, " min")));
            lr.Children.Add(Labeled("Long break", mins(new[] { 10, 15, 20, 25, 30 }, S.PomoLong, v => S.PomoLong = v, " min")));
            lr.Children.Add(Labeled("Long break after", mins(new[] { 2, 3, 4, 5, 6 }, S.PomoRounds, v => S.PomoRounds = v, " rounds")));
            len.Children.Add(lr);
            len.Children.Add(Ui.Switch("Start the next part by itself (otherwise it waits for Start)", S.PomoAuto, on => { S.PomoAuto = on; Save(); Refresh(); }));
            len.Children.Add(Ui.Small("A change counts from the next part. A session counts when a focus round runs to its end - one skipped with Next part doesn't."));
            sp.Children.Add(Ui.Card(len));
        }
        FrameworkElement FocusStatsCard()
        {
            var st = new StackPanel();
            var today = E.FocusToday(); var week = E.FocusLast(7); var month = E.FocusLast(30);
            int weekN = week.Sum(x => x.Sessions), monthN = month.Sum(x => x.Sessions); double monthMin = month.Sum(x => x.Minutes);
            var tiles = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            Action<string, string, string> tile = (label, value, under) =>
            {
                var t = new StackPanel { Margin = new Thickness(0, 0, 40, 6), MinWidth = 110 };
                t.Children.Add(Ui.Label(label));
                t.Children.Add(new TextBlock { Text = value, FontSize = 28, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, -6, 0, 0) });
                t.Children.Add(Muted(under, 11.5));
                tiles.Children.Add(t);
            };
            tile("Today", today.Sessions.ToString(Inv), (today.Sessions == 1 ? "session" : "sessions") + (today.Minutes > 0 ? "  \u00B7  " + Hours(today.Minutes) : ""));
            tile("Last 7 days", weekN.ToString(Inv), (weekN == 1 ? "session" : "sessions") + (weekN > 0 ? "  \u00B7  " + Hours(week.Sum(x => x.Minutes)) : ""));
            var streak = E.FocusStreak();
            tile("Streak", streak.ToString(Inv), streak == 1 ? "day in a row" : "days in a row");
            st.Children.Add(tiles);
            // the last 7 days as bars (today on the right)
            var max = Math.Max(1, week.Max(x => x.Sessions));
            var chart = new Grid { Height = 120, HorizontalAlignment = HorizontalAlignment.Left };
            for (int i = 0; i < week.Count; i++)
            {
                chart.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
                var d = week[i]; var day = DateTime.ParseExact(d.Date, "yyyy-MM-dd", Inv); bool isToday = i == week.Count - 1;
                var col = new DockPanel { LastChildFill = false };
                var lab = new TextBlock { Text = isToday ? "Today" : day.ToString("ddd", Inv), FontSize = 11, Foreground = isToday ? Ui.Res("Text") : Ui.Res("Muted"), FontWeight = isToday ? FontWeights.SemiBold : FontWeights.Normal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
                DockPanel.SetDock(lab, Dock.Bottom); col.Children.Add(lab);
                var bar = new Border { Width = 26, Height = d.Sessions == 0 ? 3 : Math.Max(6, 78.0 * d.Sessions / max), CornerRadius = new CornerRadius(4, 4, 2, 2), Background = d.Sessions == 0 ? Ui.Res("PanelHi") : (Brush)Accent.FillBrush, HorizontalAlignment = HorizontalAlignment.Center,
                    ToolTip = day.ToString("dddd d MMM", Inv) + ": " + d.Sessions + (d.Sessions == 1 ? " session" : " sessions") + (d.Minutes > 0 ? ", " + Hours(d.Minutes) : "") };
                DockPanel.SetDock(bar, Dock.Bottom); col.Children.Add(bar);
                if (d.Sessions > 0) { var n = new TextBlock { Text = d.Sessions.ToString(Inv), FontSize = 11, Foreground = Ui.Res("Muted"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3) }; DockPanel.SetDock(n, Dock.Bottom); col.Children.Add(n); }
                Grid.SetColumn(col, i); chart.Children.Add(col);
            }
            st.Children.Add(chart);
            st.Children.Add(new Border { Height = 8 });
            st.Children.Add(Muted(monthN == 0 ? "No focus sessions yet. One counts when a focus round runs to its end." : "Last 30 days: " + monthN + (monthN == 1 ? " session, " : " sessions, ") + Hours(monthMin) + " of focus.", 11.5));
            var card = Ui.Card(st); return card;
        }
        static string Hours(double minutes)
        {
            var m = (int)Math.Round(minutes); if (m < 60) return m + " min";
            return m / 60 + " h" + (m % 60 > 0 ? " " + m % 60 + " min" : "");
        }

        // ================================================================ the sleep timer
        bool sleepInit, sleepMedia; int sleepPick; string sleepThen, sleepCustom = "", sleepMessage;
        void SleepDefaults() { if (sleepInit) return; sleepInit = true; sleepMedia = S.SleepMedia; sleepThen = S.SleepThen; sleepPick = S.SleepMinutes; }
        static readonly int[] SleepChoices = { 15, 30, 45, 60, 90, 120 };
        public string StartSleepFromCard()
        {
            SleepDefaults();
            double min = sleepPick;
            if (!string.IsNullOrWhiteSpace(sleepCustom)) { var sec = Entry.Duration(sleepCustom); if (sec < 60 || sec > 24 * 3600) { sleepMessage = "Couldn't read that - minutes from 1 to 1440 (or 1h30)."; Refresh(); return sleepMessage; } min = Math.Round(sec / 60.0); }
            var err = c.StartSleep(min, sleepMedia, sleepThen);
            sleepMessage = err; if (err == null) sleepCustom = "";
            Refresh(); return err;
        }
        FrameworkElement SleepCard()
        {
            SleepDefaults();
            var s = E.Sleep;
            var st = new StackPanel();
            var head = new DockPanel();
            var ic = Icons.Make(s.Then == SleepThen.Shutdown && s.On ? "power-off" : "moon", 20, s.On ? Accent.Brush : Ui.Res("Muted")); ic.Margin = new Thickness(0, 0, 14, 0); ic.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ic, Dock.Left); head.Children.Add(ic);
            if (s.On && !s.Counting)
            {
                var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                if (!s.Held && !s.Acted) btns.Children.Add(Btn("+15 min", "15 more minutes", () => { lock (c.Gate) E.AddSleep(15); Refresh(); }, false));
                btns.Children.Add(Btn("Cancel sleep timer", "Nothing happens when it would have ended", () => c.CancelSleep(), false));
                DockPanel.SetDock(btns, Dock.Right); head.Children.Add(btns);
            }
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var title = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            var sub = Muted("", 11.5);
            Action u = () =>
            {
                var now = E.Now;
                if (!s.On) { title.Text = "Sleep timer"; sub.Text = "After a while, pause what's playing - and turn the screens off, sleep or shut down the PC. Sleep and shut down always show a 60 s countdown you can cancel, and wait while a game is in front."; return; }
                if (s.Held) { title.Text = "Sleep timer  \u00B7  waiting for your game"; sub.Text = "When the game closes: a 60 s countdown, then it " + (s.Then == SleepThen.Shutdown ? "shuts the PC down." : s.Then == SleepThen.Screens ? "turns the screens off." : "puts the PC to sleep."); return; }
                if (s.Counting) { title.Text = "Sleep timer  \u00B7  " + SleepThen.Verb(s.Then).ToLowerInvariant() + " in " + T.Span(s.CountdownLeft(now)); sub.Text = "Cancel it from the bar at the top, or the card on your screen."; return; }
                title.Text = "Sleep timer  \u00B7  " + T.Span(s.Left(now)) + " left";
                sub.Text = SleepTimer.Plan(s.Media, s.Then) + " at " + T.Clock(Schedule.ToLocal(T.Utc(s.EndTicks), E.Clock.Zone), S.Use24h) + (SleepThen.NeedsCountdown(s.Then) ? " - after a 60 s countdown you can cancel." : ".");
            };
            u(); live.Add(u);
            txt.Children.Add(title); txt.Children.Add(sub);
            head.Children.Add(txt);
            st.Children.Add(head);
            if (!s.On)
            {
                var opts = new StackPanel { Margin = new Thickness(34, 10, 0, 0) };
                var mins = new WrapPanel();
                foreach (var m in SleepChoices)
                {
                    // (a TextBlock for Content: these length chips have no timer icon)
                    var mm = m; var chip = new SwitchToggle { Content = new TextBlock { Text = m < 60 ? m + " min" : m % 60 == 0 ? m / 60 + " h" : m / 60 + " h " + m % 60 }, Style = Ui.St("Pill"), IsChecked = string.IsNullOrWhiteSpace(sleepCustom) && sleepPick == m, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(11, 5, 11, 5) };
                    chip.Click += (s2, e2) => { sleepPick = mm; sleepCustom = ""; sleepMessage = null; Refresh(); };
                    mins.Children.Add(chip);
                }
                var cu = Keep(Field(sleepCustom, 64, "Your own length: 20, 1h30, 2:15 (minutes or h:mm)"), "sleepmin"); cu.Margin = new Thickness(0, 0, 6, 6);
                cu.TextChanged += (s2, e2) => sleepCustom = cu.Text;
                cu.KeyDown += (s2, e2) => { if (e2.Key == Key.Enter) StartSleepFromCard(); };
                mins.Children.Add(new TextBlock { Text = "or", FontSize = 11.5, Foreground = Ui.Res("Muted"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 4, 6) });
                mins.Children.Add(cu);
                mins.Children.Add(new TextBlock { Text = "min", FontSize = 11.5, Foreground = Ui.Res("Muted"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 6) });
                if (!SleepChoices.Contains(sleepPick) && string.IsNullOrWhiteSpace(sleepCustom)) mins.Children.Add(new TextBlock { Text = "last time " + sleepPick + " min", FontSize = 11.5, Foreground = Ui.Res("Muted"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 6) });
                opts.Children.Add(mins);
                var row = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
                var media = Ui.Switch("Pause music and videos", sleepMedia, on => { sleepMedia = on; sleepMessage = null; });
                media.ToolTip = "Presses the media play / pause key - the app that's playing pauses"; media.Margin = new Thickness(0, 0, 18, 6); media.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(media);
                var then = Combo(SleepThen.All.Select(x => Tuple.Create(x, x == SleepThen.None ? "Then nothing more" : "Then: " + SleepThen.Label(x).Substring(0, 1).ToLowerInvariant() + SleepThen.Label(x).Substring(1))), sleepThen, v => { sleepThen = v; sleepMessage = null; }, 210);
                then.Margin = new Thickness(0, 0, 12, 6); then.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(then);
                var go = Btn("Start sleep timer", "Start it now", () => StartSleepFromCard(), false); go.Style = Ui.St("Btn"); go.Margin = new Thickness(0, 0, 0, 6); row.Children.Add(go);
                opts.Children.Add(row);
                if (sleepMessage != null) opts.Children.Add(Note(sleepMessage, "triangle-exclamation", true));
                else if (s.Note != null) opts.Children.Add(Muted(s.Note, 11.5));
                st.Children.Add(opts);
            }
            var card = Ui.Card(st); card.Padding = new Thickness(20, 12, 16, 12); return card;
        }
        // the 60 s countdown (or "waiting for your game") at the top of every page
        void SleepStrip(StackPanel into)
        {
            var s = E.Sleep; if (!s.On || (!s.Counting && !s.Held)) return;
            var b = new Border { Background = Ui.Res("Panel"), BorderBrush = Pal.B("#FFB060"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 10, 12, 10), Margin = new Thickness(0, 0, 0, 12) };
            var d = new DockPanel();
            var ic = Icons.Make(s.Then == SleepThen.Shutdown ? "power-off" : "moon", 20, Pal.B("#FFB060")); ic.Margin = new Thickness(0, 0, 14, 0); ic.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ic, Dock.Left); d.Children.Add(ic);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (s.Counting) btns.Children.Add(Btn(s.Then == SleepThen.Shutdown ? "Shut down now" : "Sleep now", "Don't wait for the countdown", () => c.SleepNowFromCard(), false));
            btns.Children.Add(Btn(s.Counting ? "Cancel" : "Cancel sleep timer", "Keep the PC on - the sleep timer stops", () => c.CancelSleep(), true));
            DockPanel.SetDock(btns, Dock.Right); d.Children.Add(btns);
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var line = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            Action u = () => line.Text = s.Counting ? SleepThen.Verb(s.Then) + " in " + T.Span(s.CountdownLeft(E.Now)) : "Sleep timer: waiting for your game to close";
            u(); live.Add(u);
            txt.Children.Add(line);
            txt.Children.Add(Muted(s.Counting ? (s.Then == SleepThen.Shutdown ? "Save your work - open apps will close. Cancel keeps the PC on." : "Cancel keeps the PC on.") : (s.Then == SleepThen.Screens ? "Then the screens go off." : "Then a 60 s countdown before " + (s.Then == SleepThen.Shutdown ? "it shuts down." : "it sleeps.")), 11.5));
            d.Children.Add(txt); b.Child = d; into.Children.Add(b);
        }
    }
}
