// Hallow Clock 1.7 - the new parts of the window: the Countdowns page (days until a date) and, on Timers, the timer sequences: a
// big card for each one that runs (its step, what's next, the round, what's left) and the saved ones with their editor.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace HallowClock
{
    public partial class MainWindow
    {
        // what the open editors hold (survives a redraw)
        public class CountDraft
        {
            public string Name = "", Date = "", Time = ""; public bool Yearly, Notify = true;
            public static CountDraft Of(Countdown c) { return new CountDraft { Name = c.Name, Date = c.Day.ToString("d MMM yyyy", Inv), Time = c.HasTime ? c.Hour.ToString("00") + ":" + c.Minute.ToString("00") : "", Yearly = c.Yearly, Notify = c.Notify }; }
        }
        public class SeqDraft
        {
            public class Row { public string Name = "", Length = ""; public bool Wait; }
            public string Name = "", Rounds = "1"; public List<Row> Rows = new List<Row>();
            public static SeqDraft New() { return new SeqDraft { Name = "Intervals", Rounds = "8", Rows = { new Row { Name = "Work", Length = "30s" }, new Row { Name = "Rest", Length = "10s" } } }; }
            public static SeqDraft Of(Sequence q) { return new SeqDraft { Name = q.Name, Rounds = q.Rounds.ToString(Inv), Rows = q.Steps.Select(x => new Row { Name = x.Name, Length = Sequence.Typed(x.Sec), Wait = x.Wait }).ToList() }; }
            public SequenceSpec Read(out string error) { return SequenceSpec.Read(Name, Rounds, Rows.Select(x => Tuple.Create(x.Name, x.Length, x.Wait)).ToList(), out error); }
        }
        public CountDraft NewCountdown = new CountDraft(); CountDraft editCountdown;
        public SeqDraft SeqEdit;                      // the open sequence editor's boxes
        public const string NewSeq = "new-sequence";  // "editing" while a new one is made

        // opens the editor of a countdown / a sequence that isn't running (with the gate held); false = neither
        bool Edit17(string id)
        {
            var d = E.CountdownById(id); if (d != null) { editing = d.Id; editCountdown = CountDraft.Of(d); return true; }
            var q = E.SequenceById(id); if (q != null && q.Run == null) { editing = q.Id; SeqEdit = SeqDraft.Of(q); return true; }
            if (id == NewSeq) { editing = NewSeq; SeqEdit = SeqDraft.New(); return true; }
            return false;
        }
        string Shape17()
        {
            return string.Join(",", E.D.Countdowns.Select(x => x.Id + x.Name + x.Date + x.Hour + ":" + x.Minute + x.Yearly + x.Notify + x.NextTicks + x.SnoozeTicks)) + "|" +
                string.Join(",", E.D.Sequences.Select(x => x.Id + x.Name + x.Rounds + (x.Run == null ? "" : x.Run.State)));   // the step and the round move in place
        }

        // ================================================================ Countdowns
        public string AddCountdown()
        {
            string err; CountdownSpec s; Countdown made = null;
            lock (c.Gate) { var f = NewCountdown; s = Countdowns.Read(f.Name, f.Date, f.Time, f.Yearly, f.Notify, E.LocalNow, out err); if (s != null && (made = E.AddCountdown(s)) == null) err = "That's " + Countdowns.MaxCount + " countdowns already - remove one first."; }
            if (made != null) { NewCountdown = new CountDraft { Notify = NewCountdown.Notify }; focusNext = "keep:cdname"; }
            Say(err); return err;
        }
        public string SaveCountdown(string id)
        {
            string err; var f = editCountdown; CountdownSpec s;
            lock (c.Gate) { s = Countdowns.Read(f.Name, f.Date, f.Time, f.Yearly, f.Notify, E.LocalNow, out err); if (s != null) E.EditCountdown(id, s); }
            if (err != null) editMessage = err; else { editing = null; editMessage = null; }
            Refresh(); return err;
        }
        void CountdownForm(StackPanel card, CountDraft f, string key, Action submit, Action cancel)
        {
            var row = new WrapPanel();
            var name = Keep(Field(f.Name, 270, "What it is - or all in one: GTA on 19 November  \u00B7  Trip in 3 weeks  \u00B7  Mum's birthday 3 May every year"), key + "name");
            var date = Keep(Field(f.Date, 130, "19 Nov, 19 Nov 2026, 2026-11-19, friday, in 10 days"), key + "date");
            var time = Keep(Field(f.Time, 80, "20:00 or 8 pm (optional)"), key + "time");
            var said = new TextBlock { FontSize = 12, Margin = new Thickness(2, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
            Action show = () =>
            {
                if (string.IsNullOrWhiteSpace(f.Name) && string.IsNullOrWhiteSpace(f.Date)) { said.Text = "Or type it in the name: \"GTA on 19 November\", \"Trip in 3 weeks\", \"Mum's birthday 3 May every year\""; said.Foreground = Ui.Res("Muted"); return; }
                string err; var s = Countdowns.Read(string.IsNullOrWhiteSpace(f.Name) ? "Countdown" : f.Name, f.Date, f.Time, f.Yearly, f.Notify, E.LocalNow, out err);
                if (s == null) { said.Text = err; said.Foreground = Pal.B("#FFB060"); return; }
                var v = Countdowns.Look(new Countdown { Date = Countdowns.Key(s.Day), Hour = s.Hour, Minute = s.Minute, Yearly = s.Yearly }, E.Now, E.Clock.Zone, S.Use24h);
                said.Text = "\u2192 " + s.Name + ":  " + v.Sub + "  \u00B7  " + v.Big.ToLowerInvariant() + (s.Yearly && s.Day.Month == 2 && s.Day.Day == 29 ? "  \u00B7  28 February in years without a 29th" : ""); said.Foreground = Accent.Brush;
            };
            name.TextChanged += (s, e) => { f.Name = name.Text; show(); }; date.TextChanged += (s, e) => { f.Date = date.Text; show(); }; time.TextChanged += (s, e) => { f.Time = time.Text; show(); };
            KeyEventHandler keys = (s, e) => { if (e.Key == Key.Enter) submit(); else if (e.Key == Key.Escape && cancel != null) cancel(); };
            name.KeyDown += keys; date.KeyDown += keys; time.KeyDown += keys;
            row.Children.Add(Labeled("Name", name)); row.Children.Add(Labeled("Date", date)); row.Children.Add(Labeled("Time (optional)", time));
            card.Children.Add(row); card.Children.Add(said); show();
            var opts = new WrapPanel();
            var ye = Ui.Switch("Every year", f.Yearly, on => { f.Yearly = on; show(); }); ye.Margin = new Thickness(0, 0, 22, 10); opts.Children.Add(ye);
            var no = Ui.Switch("A quiet notice on the day", f.Notify, on => f.Notify = on); no.Margin = new Thickness(0, 0, 0, 10);
            no.ToolTip = "At its time (9:00 without one), with one short sound. During a game it's a banner or on your other monitor, like every alert."; opts.Children.Add(no);
            card.Children.Add(opts);
        }
        void CountdownsPage(StackPanel sp)
        {
            H1("Countdowns", "How long until a release, a trip, a birthday. Days are counted on the calendar, so summer time and time zones never make it one off.", sp);
            var card = new StackPanel(); card.Children.Add(Ui.Label("NEW COUNTDOWN"));
            CountdownForm(card, NewCountdown, "cd", () => AddCountdown(), null);
            var go = Btn("Add countdown", null, () => AddCountdown(), true); go.HorizontalAlignment = HorizontalAlignment.Left; card.Children.Add(go);
            if (FormMessage != null) card.Children.Add(Note(FormMessage, "triangle-exclamation", true));
            sp.Children.Add(Ui.Card(card));
            var all = E.CountdownsSorted();
            if (all.Count == 0) { sp.Children.Add(Note("Nothing to count down to yet.", "circle-info", false)); return; }
            bool passed = false;
            foreach (var d in all)
            {
                if (!passed && E.Look(d).Passed)
                {
                    passed = true;
                    var head = new DockPanel { Margin = new Thickness(20, 8, 8, 6) };
                    var clear = Btn("Clear passed", "Remove everything that has passed", () => { c.Seq(() => E.ClearPassed() > 0); Refresh(); }, false); clear.Margin = new Thickness(0); DockPanel.SetDock(clear, Dock.Right); head.Children.Add(clear);
                    var lab = Ui.Label("PASSED"); lab.Margin = new Thickness(0); lab.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(lab);
                    sp.Children.Add(head);
                }
                sp.Children.Add(editing == d.Id && editCountdown != null ? CountdownEditor(d) : CountdownCard(d));
            }
        }
        FrameworkElement CountdownEditor(Countdown d)
        {
            var id = d.Id; var card = new StackPanel(); card.Children.Add(Ui.Label("EDIT COUNTDOWN"));
            CountdownForm(card, editCountdown, "cde", () => SaveCountdown(id), StopEditing);
            var btns = new WrapPanel();
            var sv = Btn("Save", "Save the changes", () => SaveCountdown(id), false); sv.Style = Ui.St("Btn"); btns.Children.Add(sv);
            btns.Children.Add(Btn("Cancel", "Keep it as it was", StopEditing, false));
            card.Children.Add(btns);
            if (editMessage != null) card.Children.Add(Note(editMessage, "triangle-exclamation", true));
            return Ui.Card(card);
        }
        FrameworkElement CountdownCard(Countdown d)
        {
            var id = d.Id; var row = new DockPanel();
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            right.Children.Add(Ui.IconBtn("Edit", "Edit this countdown", () => Edit(id)));
            right.Children.Add(Ui.IconBtn("x", "Remove this countdown", () => { c.Seq(() => E.Cancel(id)); Refresh(); }));
            DockPanel.SetDock(right, Dock.Right); row.Children.Add(right);
            var big = new TextBlock { FontSize = 26, FontWeight = FontWeights.SemiBold, Width = 210, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            DockPanel.SetDock(big, Dock.Left); row.Children.Add(big);
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 12, 0) };
            txt.Children.Add(new TextBlock { Text = d.Name, FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = d.Name });
            var sub = Muted("", 11.5); txt.Children.Add(sub); row.Children.Add(txt);
            Action u = () =>
            {
                var v = E.Look(d); big.Text = v.Big; sub.Text = v.Sub + (d.SnoozeTicks > 0 ? "  \u00B7  notice again " + When(T.Utc(d.SnoozeTicks)) : d.NextTicks > 0 ? "  \u00B7  notice on the day" : "");
                big.Foreground = v.Passed ? Ui.Res("Muted") : v.Today ? Accent.Brush : Ui.Res("Text");
            };
            u(); live.Add(u);
            var card = Ui.Card(row); card.Padding = new Thickness(20, 12, 12, 12); return card;
        }

        // ================================================================ timer sequences (on Timers)
        void RunningSequences(StackPanel sp) { foreach (var q in E.D.Sequences.Where(x => x.Run != null).ToList()) sp.Children.Add(RunCard(q)); }
        FrameworkElement RunCard(Sequence q)
        {
            var id = q.Id; bool waiting = q.Run.State == RunStates.Waiting, paused = q.Run.State == RunStates.Paused;
            var d = new DockPanel();
            var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Action<Func<bool>> act = f => { c.Seq(f); Refresh(); };
            if (waiting) { var b = Btn("Start step", "You're ready - start this step", () => act(() => E.SeqGo(id)), false); b.Style = Ui.St("Btn"); btns.Children.Add(b); }
            else if (paused) btns.Children.Add(Btn("Resume", "Carry on", () => act(() => E.SeqGo(id)), false));
            else btns.Children.Add(Btn("Pause", "Pause the sequence", () => act(() => E.SeqPause(id)), false));
            btns.Children.Add(Btn("Skip step", "Go to the next step now", () => act(() => E.SeqSkip(id)), false));
            btns.Children.Add(Btn("Stop", "Stop the sequence (it stays saved)", () => act(() => E.SeqStop(id)), false));
            DockPanel.SetDock(btns, Dock.Right); d.Children.Add(btns);
            var left = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            var over = Ui.Label(""); over.Margin = new Thickness(0, 0, 0, 2); over.TextTrimming = TextTrimming.CharacterEllipsis; left.Children.Add(over);
            var top = new DockPanel();
            var time = new TextBlock { FontSize = 38, FontWeight = FontWeights.SemiBold, MinWidth = 104, Foreground = waiting || paused ? Ui.Res("Muted") : Ui.Res("Text") };
            DockPanel.SetDock(time, Dock.Left); top.Children.Add(time);
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
            var step = new TextBlock { FontSize = 17, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }; txt.Children.Add(step);
            var next = Muted("", 11.5); txt.Children.Add(next); top.Children.Add(txt); left.Children.Add(top);
            var bar = new ContentControl { Margin = new Thickness(0, 6, 0, 0), Focusable = false }; left.Children.Add(bar);
            d.Children.Add(left);
            Action u = () =>
            {
                if (q.Run == null) return;   // over: the page is redrawn right after
                var now = E.Now; var n = q.Next;
                over.Text = (q.Name + (q.RoundText.Length > 0 ? "  \u00B7  " + q.RoundText : "")).ToUpperInvariant();
                time.Text = T.Span(q.StepLeft(now)); step.Text = waiting ? "Ready for " + q.Now.Name + "?" : q.Now.Name; step.ToolTip = q.Now.Name;
                next.Text = (waiting ? "It waits for you" : paused ? "Paused" : n == null ? "The last step" : "Next: " + n.Name + " " + Sequence.Len(n.Sec) + (n.Wait ? " (waits for you)" : "")) + "  \u00B7  " + T.Span(q.TotalLeft(now)) + " left in all";
                bar.Content = Bar(q.Progress(now), 340);
            };
            u(); live.Add(u);
            return Ui.Card(d);
        }
        FrameworkElement SequencesCard()
        {
            var st = new StackPanel(); var idle = E.D.Sequences.Where(x => x.Run == null).ToList();
            var head = new DockPanel();
            if (editing != NewSeq) { var add = Btn("New sequence", "Steps one after another, for as many rounds as you like", () => Edit(NewSeq), false); add.Margin = new Thickness(0); DockPanel.SetDock(add, Dock.Right); head.Children.Add(add); }
            var ic = Icons.Make("arrows-rotate", 18, Ui.Res("Muted")); ic.Margin = new Thickness(1, 0, 15, 0); ic.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ic, Dock.Left); head.Children.Add(ic);
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            txt.Children.Add(new TextBlock { Text = "Sequences", FontSize = 14, FontWeight = FontWeights.SemiBold });
            txt.Children.Add(Muted("Steps that follow each other, with a sound at each change: 30 s work and 10 s rest for 8 rounds, or wash, then dryer.", 11.5));
            head.Children.Add(txt); st.Children.Add(head);
            foreach (var q in idle)
            {
                var id = q.Id;
                if (editing == id && SeqEdit != null) { st.Children.Add(SequenceEditor(id)); continue; }
                var row = new DockPanel { Margin = new Thickness(34, 10, 0, 0) };
                var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                btns.Children.Add(Btn("Start", "Start " + q.Name, () => { c.Seq(() => E.SeqStart(id)); Refresh(); }, false));
                btns.Children.Add(Ui.IconBtn("Edit", "Edit this sequence", () => Edit(id)));
                btns.Children.Add(Ui.IconBtn("x", "Remove this sequence", () => { c.Seq(() => E.Cancel(id)); Refresh(); }));
                DockPanel.SetDock(btns, Dock.Right); row.Children.Add(btns);
                var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
                t.Children.Add(new TextBlock { Text = q.Name, FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                t.Children.Add(Muted(Sequence.Plan(q.Steps, q.Rounds), 11.5));
                row.Children.Add(t); st.Children.Add(row);
            }
            if (editing == NewSeq && SeqEdit != null) st.Children.Add(SequenceEditor(null));
            var card = Ui.Card(st); card.Padding = new Thickness(20, 12, 16, 14); return card;
        }
        // id null = a new one; start = also run it
        public string SaveSequence(string id, bool start)
        {
            string err; var s = SeqEdit.Read(out err);
            if (s != null)
                lock (c.Gate)
                {
                    if (id == null) { var q = E.AddSequence(s); if (q == null) err = "That's " + Sequence.MaxCount + " sequences already - remove one first."; else id = q.Id; }
                    else if (!E.EditSequence(id, s)) err = "It's running (or was removed) - stop it first.";
                }
            if (err != null) editMessage = err;
            else { editing = null; editMessage = null; if (start) c.Seq(() => E.SeqStart(id)); }
            Refresh(); return err;
        }
        FrameworkElement SequenceEditor(string id)
        {
            var f = SeqEdit; var ed = new StackPanel();
            ed.Children.Add(Ui.Label(id == null ? "NEW SEQUENCE" : "EDIT SEQUENCE"));
            var plan = new TextBlock { FontSize = 12, Margin = new Thickness(2, 6, 0, 10), TextWrapping = TextWrapping.Wrap };
            Action show = () => { string err; var s = f.Read(out err); plan.Text = s == null ? err : Sequence.Plan(s.Steps, s.Rounds); plan.Foreground = s == null ? Pal.B("#FFB060") : Accent.Brush; };
            KeyEventHandler keys = (s, e) => { if (e.Key == Key.Enter) SaveSequence(id, false); else if (e.Key == Key.Escape) StopEditing(); };
            Func<TextBox, string, Action<string>, TextBox> box = (tb, key, set) => { Keep(tb, key); tb.TextChanged += (s, e) => { set(tb.Text); show(); }; tb.KeyDown += keys; return tb; };
            var top = new WrapPanel();
            top.Children.Add(Labeled("Name", box(Field(f.Name, 220, "e.g. Workout, Laundry"), "seqname", v => f.Name = v)));
            top.Children.Add(Labeled("Rounds", box(Field(f.Rounds, 60, "How many times all the steps run (1 to " + Sequence.MaxRounds + ")"), "seqrounds", v => f.Rounds = v)));
            ed.Children.Add(top);
            for (int i = 0; i < f.Rows.Count; i++)
            {
                int at = i; var r = f.Rows[i]; var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
                row.Children.Add(new TextBlock { Text = (i + 1).ToString(Inv), Width = 22, FontSize = 12, Foreground = Ui.Res("Muted"), VerticalAlignment = VerticalAlignment.Center });
                row.Children.Add(box(Field(r.Name, 190, "The step's name, e.g. Work, Wash"), "seqstep" + i, v => r.Name = v));
                row.Children.Add(box(Field(r.Length, 80, "30s, 0:30, 40 (minutes), 1h10"), "seqlen" + i, v => r.Length = v));
                var w = Ui.Switch("Wait for me first", r.Wait, on => { r.Wait = on; show(); }); w.Margin = new Thickness(6, 0, 10, 0); w.VerticalAlignment = VerticalAlignment.Center;
                w.ToolTip = "Rings and waits until you press Start step (not before the very first step)"; row.Children.Add(w);
                var more = Ui.IconBtn("More", "Move or copy this step", null);
                more.Click += (s, e) =>
                {
                    var menu = new ContextMenu { PlacementTarget = more, Placement = PlacementMode.Bottom };
                    Action<string, string, bool, Action> item = (label, icon, on, run) => { var mi = new MenuItem { Header = label, Icon = icon == null ? null : Icons.Make(icon, 13, Ui.Res("Text")), IsEnabled = on }; mi.Click += (s2, e2) => { run(); Refresh(); }; menu.Items.Add(mi); };
                    item("Move up", null, at > 0, () => { f.Rows.RemoveAt(at); f.Rows.Insert(at - 1, r); });
                    item("Move down", null, at < f.Rows.Count - 1, () => { f.Rows.RemoveAt(at); f.Rows.Insert(at + 1, r); });
                    item("Duplicate", "clone", f.Rows.Count < Sequence.MaxSteps, () => f.Rows.Insert(at + 1, new SeqDraft.Row { Name = r.Name, Length = r.Length, Wait = r.Wait }));
                    menu.IsOpen = true;
                };
                row.Children.Add(more);
                var x = Ui.IconBtn("x", "Remove this step", () => { f.Rows.RemoveAt(at); Refresh(); }); x.IsEnabled = f.Rows.Count > 1; row.Children.Add(x);
                ed.Children.Add(row);
            }
            var add = Btn("Add step", null, () => { f.Rows.Add(new SeqDraft.Row { Length = "1:00" }); focusNext = "keep:seqstep" + (f.Rows.Count - 1); Refresh(); }, false); add.HorizontalAlignment = HorizontalAlignment.Left; add.Margin = new Thickness(12, 0, 0, 0); add.IsEnabled = f.Rows.Count < Sequence.MaxSteps;
            ed.Children.Add(add); ed.Children.Add(plan); show();
            var btns = new WrapPanel();
            var sv = Btn("Save", "Save it for later", () => SaveSequence(id, false), false); sv.Style = Ui.St("Btn"); btns.Children.Add(sv);
            btns.Children.Add(Btn("Save and start", "Save it and start now", () => SaveSequence(id, true), false));
            btns.Children.Add(Btn("Cancel", "Close without saving", StopEditing, false));
            ed.Children.Add(btns);
            if (editMessage != null) ed.Children.Add(Note(editMessage, "triangle-exclamation", true));
            return new Border { Background = Ui.Res("PanelHi"), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(0, 12, 4, 0), Child = ed };
        }
    }
}
