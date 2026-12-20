// Hallow Clock 1.4 tests: undo delete (timers still counting, alarms / reminders that never ring while deleted, only the last delete,
// the 8 s window, the pomodoro, pipe "undo", the bar drawn in dark and light) and the new sentence forms. Same rules as ClockTests.cs:
// a FAKE clock for every time-based check, test mode, files only in the test's own temp folder.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace HallowClock.Tests
{
    public static partial class Run
    {
        // ---------------- 1.4: undo delete
        static void Undo14()
        {
            // a running timer: back in the same place, same settings, and it kept counting while it was gone
            var clock = new FakeClock(U(2026, 11, 30, 9, 0), London); var e = Engine(clock); e.Tick();
            var a = e.AddTimer(600, "Pasta", true); var tea = e.AddTimer(300, "Tea", true); var c3 = e.AddTimer(120, "Eggs", false);
            clock.AdvanceSeconds(60);
            var end = tea.EndTicks;
            Ok(e.Cancel(tea.Id) && e.Timer(tea.Id) == null, "undo: the x removes the timer at once");
            var u = e.LastDeleted;
            Ok(u != null && u.Kind == Kinds.Timer && u.Id == tea.Id && u.Index == 1, "undo: the delete is kept for the bar (kind timer, its place in the list)");
            clock.AdvanceSeconds(5); e.Tick();
            Ok(e.Undo() == Kinds.Timer, "undo: Undo says what came back (timer)");
            var back = e.Timer(tea.Id);
            Ok(back != null && e.D.Timers.IndexOf(back) == 1 && e.D.Timers.Count == 3 && e.D.Timers[0] == a && e.D.Timers[2] == c3, "undo: the timer is back in the same place (2nd of 3)");
            Ok(back.Running && back.EndTicks == end && Near(back.Remaining(clock.UtcNow), 300 - 65, 0.01) && back.Label == "Tea" && back.TotalSec == 300, "undo: a running timer kept counting while deleted (4:55 left after 1:05), same name and length");
            Ok(e.LastDeleted == null && e.Undo() == null, "undo: only once - a second Undo does nothing");
            clock.AdvanceSeconds(235); var f = e.Tick();
            Ok(f.Any(x => x.ItemId == tea.Id), "undo: the restored timer still rings at its own end");

            // a paused timer comes back paused with the time it had
            var p = e.AddTimer(900, "Paused one", true); clock.AdvanceSeconds(100); e.Pause(p.Id);
            e.Cancel(p.Id); clock.AdvanceSeconds(3); e.Undo();
            Ok(e.Timer(p.Id) != null && e.Timer(p.Id).State == TimerStates.Paused && Near(e.Timer(p.Id).Remaining(clock.UtcNow), 800, 0.01), "undo: a paused timer comes back paused with 13:20 left");

            // the window: 8 seconds, then it's gone for good
            e.Cancel(a.Id); clock.AdvanceSeconds(ClockEngine.UndoSeconds - 0.5);
            Ok(e.LastDeleted != null, "undo: still there after 7.5 s");
            bool changed = false; e.Changed += () => changed = true;
            clock.AdvanceSeconds(1); e.Tick();
            Ok(e.LastDeleted == null && e.Undo() == null && e.Timer(a.Id) == null, "undo: after 8 s the bar's gone and Undo does nothing");
            Ok(changed, "undo: the end of the window is a change (the window redraws without the bar)");

            // only the last delete
            var x1 = e.AddTimer(60, "One", false); var x2 = e.AddTimer(60, "Two", false);
            e.Cancel(x1.Id); e.Cancel(x2.Id); e.Undo();
            Ok(e.Timer(x2.Id) != null && e.Timer(x1.Id) == null, "undo: only the last delete comes back");
            e.ForgetUndo(); Ok(e.LastDeleted == null, "undo: the bar's x forgets it");
            Ok(!e.Cancel("t999") && e.LastDeleted == null, "undo: deleting nothing leaves nothing to undo");

            // an alarm: never rings while deleted, comes back exactly as it was
            clock = new FakeClock(U(2026, 11, 30, 6, 59).AddSeconds(57), London); e = Engine(clock); e.Tick();   // Monday 06:59:57
            var other = e.AddAlarm(6, 30, Alarm.Every, "Early", null);
            var work = e.AddAlarm(new AlarmSpec { Hour = 7, Minute = 0, Days = Alarm.Weekdays, Label = "Work", Sound = Tones.Bell, Ramp = true });
            var late = e.AddAlarm(9, 0, 0, "Late", null);
            e.Tick(); var next = work.NextTicks;
            Ok(T.Utc(next) == U(2026, 11, 30, 7, 0), "undo: the alarm is due at 07:00");
            e.Cancel(work.Id);
            clock.AdvanceSeconds(5); f = e.Tick();   // 07:00:02 - its time came while it was deleted
            Ok(f.Count == 0 && e.RingingNow().Count == 0, "undo: a deleted alarm doesn't ring in the undo window");
            Ok(e.Undo() == Kinds.Alarm, "undo: Undo brings the alarm back");
            var wb = e.AlarmById(work.Id);
            Ok(wb != null && e.D.Alarms.IndexOf(wb) == 1 && e.D.Alarms[0] == other && e.D.Alarms[2] == late, "undo: the alarm is back in the same place");
            Ok(wb.Hour == 7 && wb.Minute == 0 && wb.Days == Alarm.Weekdays && wb.Label == "Work" && wb.Sound == Tones.Bell && wb.Ramp && wb.On && wb.NextTicks == next, "undo: same time, days, name, sound, gentle wake and next ring");
            f = e.Tick();
            Ok(f.Count == 1 && f[0].ItemId == work.Id && !f[0].Missed, "undo: a ring that came due in the few seconds it was gone rings once it's back (not 'missed')");
            // deleted and left alone: it never rings
            e.Dismiss(null); var nine = late.Id; clock.SetLocal(L(2026, 11, 30, 8, 59).AddSeconds(58)); e.Tick();
            e.Cancel(nine); clock.AdvanceSeconds(4); f = e.Tick();
            Ok(f.Count == 0, "undo: a deleted one-off alarm doesn't ring at 09:00 during the window");
            clock.AdvanceSeconds(10); f = e.Tick();
            Ok(f.Count == 0 && e.LastDeleted == null && e.AlarmById(nine) == null, "undo: ...nor after it (gone for good)");

            // a reminder: never rings while deleted; undone before it's due, it rings on time
            clock = new FakeClock(U(2026, 11, 28, 14, 5), London); e = Engine(clock); e.Tick(); string err;
            var r1 = e.AddReminder("in 3 seconds stretch", out err); var r2 = e.AddReminder("in 1 hour tea", out err);
            e.Cancel(r1.Id); clock.AdvanceSeconds(5); f = e.Tick();
            Ok(f.Count == 0, "undo: a deleted reminder doesn't ring in the undo window");
            clock.AdvanceSeconds(5); f = e.Tick();
            Ok(f.Count == 0 && e.ReminderById(r1.Id) == null && e.LastDeleted == null, "undo: ...and it's gone for good after 8 s");
            e.Cancel(r2.Id); clock.AdvanceSeconds(2);
            Ok(e.Undo() == Kinds.Reminder && e.ReminderById(r2.Id) != null && e.ReminderById(r2.Id).Text == "Tea" && e.ReminderById(r2.Id).DueTicks == r2.DueTicks, "undo: the reminder is back with its words and time");
            clock.Utc = T.Utc(r2.DueTicks); f = e.Tick();
            Ok(f.Count == 1 && f[0].ItemId == r2.Id, "undo: the restored reminder rings on time");

            // the pomodoro: deleting its timer stops it, Undo starts it again where it was
            clock = new FakeClock(U(2026, 11, 30, 9, 0), London); e = Engine(clock); e.Tick();
            var pt = e.StartPomodoro(); clock.AdvanceSeconds(300);
            e.Cancel(pt.Id);
            Ok(!e.Pomodoro.On, "undo: deleting the pomodoro's timer stops the pomodoro");
            e.Undo();
            Ok(e.Pomodoro.On && e.Pomodoro.TimerId == pt.Id && e.Timer(pt.Id).Running && Near(e.Timer(pt.Id).Remaining(clock.UtcNow), 20 * 60, 0.01), "undo: Undo puts the pomodoro back (round 1, 20:00 left)");

            // pipe "undo"
            var pc = new FakeClock(U(2026, 11, 28, 14, 5), London);
            var ctl = new Controller(false, pc, new RecordingNotifier(), new ClockData());
            var tr = ctl.Command("timer 10 Pizza"); var tid = System.Text.RegularExpressions.Regex.Match(tr, "\"(t\\d+)\"").Groups[1].Value;
            Ok(ctl.Command("undo") == "error nothing to undo", "pipe: undo with nothing deleted -> error");
            Ok(ctl.Command("cancel " + tid) == "ok" && ctl.E.Timer(tid) == null, "pipe: cancel removes the timer");
            pc.AdvanceSeconds(4);
            Ok(ctl.Command("undo") == "ok timer" && ctl.E.Timer(tid) != null && ctl.E.Timer(tid).Running, "pipe: undo puts it back, still running");
            ctl.Command("cancel " + tid); pc.AdvanceSeconds(9);
            Ok(ctl.Command("undo") == "error nothing to undo", "pipe: undo after 8 s -> error");
        }

        // ---------------- 1.4: more sentence forms (Saturday 28 Nov 2026, 14:05)
        static void Parsing14()
        {
            var now = new DateTime(2026, 11, 28, 14, 5, 0);
            Action<string, DateTime, string> Is = (s, due, text) =>
            {
                var r = Remind.Parse(s, now);
                Ok(r.Ok && r.Due == due && r.Text == text, "parse 1.4: \"" + s + "\" -> " + due.ToString("ddd d MMM yyyy HH:mm", CultureInfo.InvariantCulture) + " \"" + text + "\"" + (r.Ok ? (r.Due == due && r.Text == text ? "" : "  (got " + r.Due.ToString("ddd d MMM yyyy HH:mm", CultureInfo.InvariantCulture) + " \"" + r.Text + "\")") : "  (" + r.Error + ")"));
            };
            // parts of the day (14:05 now: the morning has gone -> tomorrow's)
            Is("in the morning call mum", new DateTime(2026, 11, 29, 9, 0, 0), "Call mum");
            Is("call mum in the morning", new DateTime(2026, 11, 29, 9, 0, 0), "Call mum");
            Is("in the afternoon water the plants", new DateTime(2026, 11, 28, 15, 0, 0), "Water the plants");
            Is("in the evening walk the dog", new DateTime(2026, 11, 28, 19, 0, 0), "Walk the dog");
            Is("tonight film night", new DateTime(2026, 11, 28, 20, 0, 0), "Film night");
            Is("this afternoon", new DateTime(2026, 11, 28, 15, 0, 0), "Reminder");
            Is("at 8 in the morning gym", new DateTime(2026, 11, 29, 8, 0, 0), "Gym");
            Is("at 4 in the afternoon tea", new DateTime(2026, 11, 28, 16, 0, 0), "Tea");
            Is("dinner at 7 in the evening", new DateTime(2026, 11, 28, 19, 0, 0), "Dinner");
            Is("tomorrow morning bins out", new DateTime(2026, 11, 29, 9, 0, 0), "Bins out");
            Is("tomorrow morning at 7:30 run", new DateTime(2026, 11, 29, 7, 30, 0), "Run");
            Is("tomorrow afternoon", new DateTime(2026, 11, 29, 15, 0, 0), "Reminder");
            Is("tomorrow evening at 8 raid", new DateTime(2026, 11, 29, 20, 0, 0), "Raid");
            Is("tomorrow night", new DateTime(2026, 11, 29, 20, 0, 0), "Reminder");
            Is("tomorrow in the afternoon dentist", new DateTime(2026, 11, 29, 15, 0, 0), "Dentist");
            Is("friday morning pay rent", new DateTime(2026, 12, 4, 9, 0, 0), "Pay rent");
            Is("on monday evening football", new DateTime(2026, 11, 30, 19, 0, 0), "Football");
            // next week
            Is("next week dentist", new DateTime(2026, 12, 5, 9, 0, 0), "Dentist");
            Is("dentist next week", new DateTime(2026, 12, 5, 9, 0, 0), "Dentist");
            Is("next week at 3pm review", new DateTime(2026, 12, 5, 15, 0, 0), "Review");
            Is("next week in the evening call gran", new DateTime(2026, 12, 5, 19, 0, 0), "Call gran");
            Is("next week morning", new DateTime(2026, 12, 5, 9, 0, 0), "Reminder");
            // dates
            Is("on 3 Dec at 9 dentist", new DateTime(2026, 12, 3, 9, 0, 0), "Dentist");
            Is("dentist on 3 Dec at 9", new DateTime(2026, 12, 3, 9, 0, 0), "Dentist");
            Is("on 24 December", new DateTime(2026, 12, 24, 9, 0, 0), "Reminder");
            Is("24 december buy the tree", new DateTime(2026, 12, 24, 9, 0, 0), "Buy the tree");
            Is("on 3 Dec at 9pm party", new DateTime(2026, 12, 3, 21, 0, 0), "Party");
            Is("on the 3rd of December at 10:30 haircut", new DateTime(2026, 12, 3, 10, 30, 0), "Haircut");
            Is("on Dec 3 at 9 dentist", new DateTime(2026, 12, 3, 9, 0, 0), "Dentist");
            Is("on 3 Dec in the evening concert", new DateTime(2026, 12, 3, 19, 0, 0), "Concert");
            Is("on 1 Jan call gran", new DateTime(2027, 1, 1, 9, 0, 0), "Call gran");
            Is("on 28 Nov at 6pm", new DateTime(2026, 11, 28, 18, 0, 0), "Reminder");
            Is("on 28 Nov at 9 bins", new DateTime(2027, 11, 28, 9, 0, 0), "Bins");          // gone today -> next year's
            Is("on 3 March renew the pass", new DateTime(2027, 3, 3, 9, 0, 0), "Renew the pass");
            Is("on 3 Dec 2027 at 9", new DateTime(2027, 12, 3, 9, 0, 0), "Reminder");
            Is("on 29 Feb leap day", new DateTime(2028, 2, 29, 9, 0, 0), "Leap day");
            foreach (var bad in new[] { "on 31 Nov at 9", "on 3 Dec 2025", "this morning stretch", "on 29 Feb 2027" })
            { var r = Remind.Parse(bad, now); Ok(!r.Ok && !string.IsNullOrEmpty(r.Error), "parse 1.4: \"" + bad + "\" -> a helpful error (" + r.Error + ")"); }
            // words that only look like a date stay words
            Is("in 3 days decorate", now.AddDays(3), "Decorate");
            Is("at 9pm sort 3 decks", new DateTime(2026, 11, 28, 21, 0, 0), "Sort 3 decks");
        }

        // ---------------- 1.4: the undo bar draws in dark and light, full width and narrow
        static void Pages14()
        {
            Snap.On = true;
            foreach (var light in new[] { false, true })
            {
                Look.IsLight = light; Accent.Hex = Accent.Own; Program.LoadTheme(Application.Current);
                var c = Snaps.Seeded(); var mw = new MainWindow(c);
                var tea = c.E.D.Timers.First(t => t.Label == "Tea"); var at = c.E.D.Timers.IndexOf(tea);
                lock (c.Gate) c.E.Cancel(tea.Id);
                mw.Go("timers");
                foreach (var w in new[] { 1000.0, mw.MinWidth })
                {
                    var file = Path.Combine(Dir, "p14-undo-" + w + (light ? "-light" : "-dark") + ".png");
                    bool ok = true; string err = null;
                    try { Snap.Save(mw, file, w, 0); } catch (Exception ex) { ok = false; err = ex.Message; }
                    Ok(ok && File.Exists(file) && new FileInfo(file).Length > 5000, "page: the undo bar draws at " + w + " px in " + (light ? "light" : "dark") + (err != null ? " (" + err + ")" : ""));
                }
                var texts = Texts(mw.Content as DependencyObject);
                Ok(texts.Contains("Undo") && texts.Any(t => t.StartsWith("Deleted timer") && t.Contains("Tea")), "page: the bar says \"Deleted timer \u201CTea\u201D.\" with an Undo button (" + (light ? "light" : "dark") + ")");
                Ok(mw.UndoDelete() == Kinds.Timer && c.E.D.Timers.IndexOf(c.E.Timer(tea.Id)) == at, "page: the bar's Undo puts Tea back in its place");
                texts = Texts(mw.Content as DependencyObject);
                Ok(!texts.Any(t => t.StartsWith("Deleted ")), "page: the bar goes once it's undone");
                mw.CloseForReal();
            }
            Look.IsLight = false; Snap.On = false; Program.LoadTheme(Application.Current);
        }
        static List<string> Texts(DependencyObject root)
        {
            var l = new List<string>(); if (root == null) return l;
            var tb = root as TextBlock; if (tb != null && tb.Text != null) l.Add(tb.Text);
            var cc = root as ContentControl; if (cc != null && cc.Content is string) l.Add((string)cc.Content);
            foreach (var ch in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()) l.AddRange(Texts(ch));
            return l;
        }
    }
}
