// Hallow Clock 1.5 tests: the Missed list ("while you were away": locked, asleep, not running, a game, away from the PC, no
// answer; said once when you're back; 24 h; this PC only) and the new sentences ("the day after tomorrow", "in 2 weeks",
// "friday next week") incl. a Friday today, month and year ends, leap years and DST. Same rules as ClockTests.cs: a FAKE clock
// for every time-based check, test mode, a recording notifier, files only in the test's own temp folder.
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
        // ---------------- 1.5: the Missed list in the engine (pure, fake clock)
        static void Away15()
        {
            // the reasons
            Ok(AwayLog.Presence(false, false, 0) == null && AwayLog.Presence(false, false, 299) == null, "away: at the PC = present (idle under 5 min too)");
            Ok(AwayLog.Presence(true, true, 900) == AwayWhy.Locked && AwayLog.Presence(false, true, 900) == AwayWhy.Game && AwayLog.Presence(false, false, 300) == AwayWhy.Idle, "away: locked beats a game beats idle (5 min)");

            var clock = new FakeClock(U(2026, 11, 28, 14, 5), London); var e = Engine(clock); e.Tick();
            string here = null; e.Presence = () => here;
            // you're here and it's on time: not on the list
            var t1 = e.AddTimer(60, "Tea", true); clock.AdvanceSeconds(61); var f = e.Tick();
            Ok(f.Count == 1 && e.AwayList().Count == 0, "away: a ring while you're there isn't on the list");
            e.Dismiss(null);
            // locked
            here = AwayWhy.Locked;
            var t2 = e.AddTimer(120, "Pizza", true); clock.AdvanceSeconds(121); f = e.Tick();
            var l = e.AwayList();
            Ok(f.Count == 1 && l.Count == 1 && l[0].Why == AwayWhy.Locked && l[0].Kind == Kinds.Timer && l[0].Name == "Pizza" && l[0].Sub == "Time's up" && !l[0].Told && !l[0].Seen, "away: a timer that rang while the PC was locked is on the list (not said yet)");
            Ok(l[0].ItemId == t2.Id && l[0].FiredTicks == clock.UtcNow.Ticks && l[0].DueTicks == f[0].DueUtc.Ticks, "away: the entry keeps the item, when it was due and when it rang");
            // a game
            here = AwayWhy.Game; string err;
            var r = e.AddReminder("in 1 min stretch", out err); clock.AdvanceSeconds(61); f = e.Tick();
            l = e.AwayList();
            Ok(l.Count == 2 && l[0].Why == AwayWhy.Game && l[0].Kind == Kinds.Reminder && l[0].Name == "Stretch" && l[0].Sub == null, "away: a reminder during a game is on the list (newest first, its words as the name)");
            // idle
            here = AwayWhy.Idle;
            var al = e.AddAlarm(14, 10, 0, "Raid", null); clock.SetLocal(L(2026, 11, 28, 14, 10)); f = e.Tick();
            l = e.AwayList();
            Ok(f.Count == 1 && l.Count == 3 && l[0].Why == AwayWhy.Idle && l[0].Kind == Kinds.Alarm && l[0].Name == "Raid", "away: an alarm while nobody touched the PC is on the list");
            Ok(e.AwayUnseen() == 3, "away: three not looked at yet");
            // no answer for 15 minutes: the locked one isn't listed twice; one that rang while you were there is added as "no answer"
            here = null; e.Dismiss(null);
            var t3 = e.AddTimer(30, "Eggs", true); clock.AdvanceSeconds(31); e.Tick();
            here = AwayWhy.Locked; var t4 = e.AddTimer(30, "Bread", true); clock.AdvanceSeconds(31); e.Tick(); here = null;
            Ok(e.AwayList().Count == 4, "away: Eggs (you were there) isn't listed yet, Bread (locked) is");
            clock.AdvanceSeconds(ClockEngine.AutoDismissMinutes * 60 + 1); e.Tick();
            l = e.AwayList();
            Ok(e.RingingNow().Count == 0 && l.Count == 5 && l.Count(x => x.ItemId == t4.Id) == 1 && l.Single(x => x.ItemId == t3.Id).Why == AwayWhy.Unanswered, "away: 15 min with no answer = on the list as \"nobody answered\" (once, never twice)");
            // said once
            var told = e.TakeUntold();
            Ok(told.Count == 5 && e.TakeUntold().Count == 0 && AwayLog.Summary(told) == "1 alarm, 3 timers and 1 reminder rang while you were away.", "away: said once - " + AwayLog.Summary(told));
            // seen / clear
            Ok(e.AwayUnseen() == 5, "away: said isn't seen - the bar stays until you look");
            e.SeeAway(); Ok(e.AwayUnseen() == 0 && e.AwayList().Count == 5, "away: looking at the list = seen (they stay on it)");
            // 24 hours
            var oldest = e.AwayList().Last();
            clock.Utc = T.Utc(oldest.FiredTicks).AddHours(24).AddSeconds(-1); e.Tick();
            Ok(e.AwayList().Contains(oldest), "away: still there at 23:59:59");
            clock.AdvanceSeconds(2); e.Tick();
            Ok(!e.AwayList().Contains(oldest) && !e.D.Away.Contains(oldest), "away: gone after 24 hours (from the file too)");
            clock.Advance(TimeSpan.FromHours(24)); e.Tick();
            Ok(e.D.Away.Count == 0, "away: a day later the list is empty");
            Ok(e.ClearAway() == 0, "away: clearing nothing = 0");

            // asleep: a late ring while you're here says "missed" on its card - listed, already said, not yet seen
            clock = new FakeClock(U(2026, 11, 30, 6, 0), London); e = Engine(clock); here = null; e.Presence = () => here; e.Tick();
            var work = e.AddAlarm(7, 0, Alarm.Weekdays, "Work", null);
            clock.SetLocal(L(2026, 11, 30, 7, 42)); f = e.Tick();
            l = e.AwayList();
            Ok(f.Count == 1 && f[0].Missed && l.Count == 1 && l[0].Why == AwayWhy.Asleep && l[0].Told && !l[0].Seen && l[0].Sub == "Weekdays", "away: missed while asleep, you're back = listed, said by its own card (not twice), the bar shows");
            // asleep and the PC woke up locked: still "asleep" (the more useful reason), said once you unlock
            here = AwayWhy.Locked; e.Dismiss(null);
            var w2 = e.AddAlarm(8, 0, 0, "Gym", null);
            clock.SetLocal(L(2026, 11, 30, 9, 30)); f = e.Tick();
            Ok(f.Count == 1 && e.AwayList()[0].Why == AwayWhy.Asleep && !e.AwayList()[0].Told, "away: missed while asleep and woke up locked = \"asleep\", said once you're back");
            // Hallow Clock wasn't running
            var data = new ClockData(); data.LastTickTicks = U(2026, 11, 30, 6, 0).Ticks;
            var a3 = new Alarm { Id = "a1", Hour = 7, Minute = 0, Days = Alarm.Every, On = true, NextTicks = U(2026, 11, 30, 7, 0).Ticks }; data.Alarms.Add(a3);
            clock = new FakeClock(U(2026, 11, 30, 10, 0), London); e = new ClockEngine(clock, data, new ClockSettings()); e.Tick();
            Ok(e.AwayList().Count == 1 && e.AwayList()[0].Why == AwayWhy.Closed && AwayWhy.Text(AwayWhy.Closed) == "while Hallow Clock wasn't running", "away: rang while Hallow Clock wasn't running = listed as such");

            // the words
            Func<string, string, AwayEntry> E1 = (kind, why) => new AwayEntry { Kind = kind, Why = why };
            Ok(AwayLog.Summary(new[] { E1(Kinds.Alarm, AwayWhy.Locked) }) == "1 alarm rang while you were away.", "away words: 1 alarm");
            Ok(AwayLog.Summary(new[] { E1(Kinds.Timer, AwayWhy.Locked), E1(Kinds.Timer, AwayWhy.Idle), E1(Kinds.Reminder, AwayWhy.Locked) }) == "2 timers and 1 reminder rang while you were away.", "away words: 2 timers and 1 reminder");
            Ok(AwayLog.Summary(new[] { E1(Kinds.Timer, AwayWhy.Game), E1(Kinds.Alarm, AwayWhy.Game) }) == "1 alarm and 1 timer rang during your game.", "away words: during your game");
            Ok(AwayLog.Summary(new AwayEntry[0]) == "Nothing rang while you were away.", "away words: nothing");
            Ok(new[] { AwayWhy.Asleep, AwayWhy.Closed, AwayWhy.Locked, AwayWhy.Game, AwayWhy.Idle, AwayWhy.Unanswered }.Select(AwayWhy.Text).Distinct().Count() == 6, "away words: each reason has its own words");
            // at most 100
            var big = new List<AwayEntry>();
            for (int i = 0; i < 130; i++) AwayLog.Add(big, new Alert { Id = "x" + i, Kind = Kinds.Timer, Title = "T" + i, FiredUtc = U(2026, 11, 30, 9, 0).AddSeconds(i) }, AwayWhy.Locked, false);
            Ok(big.Count == AwayLog.Max && big[0].Title == "T30" && big[99].Title == "T129", "away: at most 100 kept, the oldest go first");
            Ok(AwayLog.Add(big, new Alert { Id = "x129", FiredUtc = U(2026, 11, 30, 9, 0).AddSeconds(129) }, AwayWhy.Idle, false) == big[99] && big.Count == 100, "away: the same ring twice = one entry");
            Ok(AwayLog.Why(new Alert(), null) == null && AwayLog.Add(big, new Alert(), null, false) == null, "away: no reason = not listed");

            // saved in clock.json (this PC) and back; older files without it load as an empty list
            var file = Path.Combine(Dir, "away15.json");
            var sd = new ClockData(); AwayLog.Add(sd.Away, new Alert { Id = "x1", Kind = Kinds.Alarm, ItemId = "a1", Title = "Work", Text = "Weekdays", DueUtc = U(2026, 11, 30, 7, 0), FiredUtc = U(2026, 11, 30, 7, 42) }, AwayWhy.Asleep, true);
            sd.SaveTo(file); var back = ClockData.LoadFrom(file);
            Ok(back.Away.Count == 1 && back.Away[0].Title == "Work" && back.Away[0].Why == AwayWhy.Asleep && back.Away[0].Told && !back.Away[0].Seen && back.Away[0].DueTicks == U(2026, 11, 30, 7, 0).Ticks, "away: saved and loaded back (clock.json)");
            File.WriteAllText(file, "{\"Timers\":[],\"Alarms\":[],\"Reminders\":[],\"NextId\":3}");
            Ok(ClockData.LoadFrom(file).Away != null && ClockData.LoadFrom(file).Away.Count == 0, "away: a 1.4 file loads with an empty list");
            File.Delete(file); if (File.Exists(file + ".tmp")) File.Delete(file + ".tmp");
        }

        // ---------------- 1.5: back at the PC - said once (controller, test mode, recording stand-ins)
        static void Back15()
        {
            var clock = new FakeClock(U(2026, 11, 28, 14, 5), London);
            var ctl = new Controller(false, clock, new RecordingNotifier(), new ClockData());
            ctl.RemotePush = line => null;   // never the real pipe
            bool locked = false, gaming = false; double idle = 0;
            ctl.LockedNow = () => locked; ctl.GamingNow = () => gaming; ctl.IdleSecondsNow = () => idle;
            ctl.E.Tick();
            Ok(ctl.E.PresenceNow() == null && !ctl.CheckBack(), "back: nothing missed = nothing said");
            locked = true; Ok(ctl.E.PresenceNow() == AwayWhy.Locked, "back: the controller's lock switch reaches the engine");
            ctl.Command("timer 1 Pizza"); clock.AdvanceSeconds(61); lock (ctl.Gate) ctl.E.Tick();
            Ok(!ctl.CheckBack() && ctl.BackTold == 0, "back: still locked = not said yet");
            locked = false;
            Ok(ctl.CheckBack() && ctl.LastBack == "1 timer rang while you were away." && ctl.BackTold == 1, "back: unlocked = said once (" + ctl.LastBack + ")");
            Ok(!ctl.CheckBack() && ctl.BackTold == 1, "back: ...and only once");
            // a game: said when it closes
            ctl.Dismiss(null); gaming = true;
            ctl.Command("remind 1 stretch"); clock.AdvanceSeconds(61); lock (ctl.Gate) ctl.E.Tick();
            Ok(!ctl.CheckBack(), "back: not during the game");
            gaming = false;
            Ok(ctl.CheckBack() && ctl.LastBack == "1 reminder rang during your game.", "back: said when the game closes (" + ctl.LastBack + ")");
            // idle: said when the mouse moves
            ctl.Dismiss(null); idle = 600;
            ctl.Command("timer 1"); clock.AdvanceSeconds(61); lock (ctl.Gate) ctl.E.Tick();
            Ok(!ctl.CheckBack(), "back: not while nobody's at the PC");
            idle = 1; Ok(ctl.CheckBack() && ctl.BackTold == 3, "back: said when you're back at the PC");
            // local only: never in status.json, the pipe's list, or the line to Hallow Remote
            ctl.Command("timer 1 SecretBread"); locked = true; clock.AdvanceSeconds(61); lock (ctl.Gate) ctl.E.Tick(); locked = false;
            var status = ctl.StatusJson(); var list = ctl.Command("list");
            Ok(!status.Contains("SecretBread") && !status.ToLowerInvariant().Contains("away") && !status.ToLowerInvariant().Contains("missed"), "back: status.json has nothing of the Missed list");
            Ok(list.IndexOf("away", StringComparison.OrdinalIgnoreCase) < 0 && !list.Contains("\"why\""), "back: the pipe's list has nothing of the Missed list");
            Ok(ctl.Command("open missed") == "ok" && ctl.Command("open nowhere").Contains("missed"), "pipe: open missed (1.5)");
        }

        // ---------------- 1.5: the new sentences
        static void Parsing15()
        {
            Func<DateTime, string, RemindResult> P = (now, s) => Remind.Parse(s, now);
            Action<DateTime, string, DateTime, string> Is = (now, s, due, text) =>
            {
                var r = P(now, s);
                Ok(r.Ok && r.Due == due && r.Text == text, "parse 1.5 (" + now.ToString("ddd d MMM yyyy HH:mm", CultureInfo.InvariantCulture) + "): \"" + s + "\" -> " + due.ToString("ddd d MMM yyyy HH:mm", CultureInfo.InvariantCulture) + " \"" + text + "\"" + (r.Ok ? (r.Due == due && r.Text == text ? "" : "  (got " + r.Due.ToString("ddd d MMM yyyy HH:mm", CultureInfo.InvariantCulture) + " \"" + r.Text + "\")") : "  (" + r.Error + ")"));
            };
            var sat = new DateTime(2026, 11, 28, 14, 5, 0);   // Saturday
            Ok(sat.DayOfWeek == DayOfWeek.Saturday, "parse 1.5: 28 Nov 2026 is a Saturday");
            // the day after tomorrow
            Is(sat, "the day after tomorrow call gran", new DateTime(2026, 11, 30, 9, 0, 0), "Call gran");
            Is(sat, "day after tomorrow at 3pm", new DateTime(2026, 11, 30, 15, 0, 0), "Reminder");
            Is(sat, "dentist the day after tomorrow at 10:30", new DateTime(2026, 11, 30, 10, 30, 0), "Dentist");
            Is(sat, "the day after tomorrow morning run", new DateTime(2026, 11, 30, 9, 0, 0), "Run");
            Is(sat, "the day after tomorrow in the evening film", new DateTime(2026, 11, 30, 19, 0, 0), "Film");
            Is(sat, "the day after tomorrow at 7", new DateTime(2026, 11, 30, 7, 0, 0), "Reminder");
            Is(sat, "on the day after tomorrow", new DateTime(2026, 11, 30, 9, 0, 0), "Reminder");
            Is(sat, "remind me the day after tomorrow to pay the rent", new DateTime(2026, 11, 30, 9, 0, 0), "Pay the rent");
            Is(sat, "Day After Tmrw bins", new DateTime(2026, 11, 30, 9, 0, 0), "Bins");
            Is(sat, "tomorrow bins", new DateTime(2026, 11, 29, 9, 0, 0), "Bins");   // plain tomorrow is unchanged
            // in N weeks (same time of day), a fortnight, with a time
            Is(sat, "in 2 weeks dentist", new DateTime(2026, 12, 12, 14, 5, 0), "Dentist");
            Is(sat, "in two weeks", new DateTime(2026, 12, 12, 14, 5, 0), "Reminder");
            Is(sat, "in a week call gran", new DateTime(2026, 12, 5, 14, 5, 0), "Call gran");
            Is(sat, "in 1 week", new DateTime(2026, 12, 5, 14, 5, 0), "Reminder");
            Is(sat, "2 weeks renew the pass", new DateTime(2026, 12, 12, 14, 5, 0), "Renew the pass");
            Is(sat, "in 3 wks", new DateTime(2026, 12, 19, 14, 5, 0), "Reminder");
            Is(sat, "in 2w tax", new DateTime(2026, 12, 12, 14, 5, 0), "Tax");
            Is(sat, "in a fortnight haircut", new DateTime(2026, 12, 12, 14, 5, 0), "Haircut");
            Is(sat, "in 2 weeks at 9 dentist", new DateTime(2026, 12, 12, 9, 0, 0), "Dentist");
            Is(sat, "dentist in 2 weeks at 10:15", new DateTime(2026, 12, 12, 10, 15, 0), "Dentist");
            Is(sat, "in 2 weeks at 9pm", new DateTime(2026, 12, 12, 21, 0, 0), "Reminder");
            Is(sat, "in a week in the evening concert", new DateTime(2026, 12, 5, 19, 0, 0), "Concert");
            Is(sat, "in 3 days at 8am gym", new DateTime(2026, 12, 1, 8, 0, 0), "Gym");
            Is(sat, "in 52 weeks renew", new DateTime(2027, 11, 27, 14, 5, 0), "Renew");
            Is(sat, "in 3 days decorate", sat.AddDays(3), "Decorate");   // unchanged without a time
            foreach (var bad in new[] { "in 53 weeks", "in 0 weeks", "in 60 weeks at 9" })
            { var r = P(sat, bad); Ok(!r.Ok && !string.IsNullOrEmpty(r.Error), "parse 1.5: \"" + bad + "\" -> a helpful error (" + r.Error + ")"); }
            // friday next week (weeks start on Monday) and close variants
            Is(sat, "friday next week pay rent", new DateTime(2026, 12, 4, 9, 0, 0), "Pay rent");
            Is(sat, "next week friday", new DateTime(2026, 12, 4, 9, 0, 0), "Reminder");
            Is(sat, "next week on friday at 3pm review", new DateTime(2026, 12, 4, 15, 0, 0), "Review");
            Is(sat, "on friday next week at 6pm", new DateTime(2026, 12, 4, 18, 0, 0), "Reminder");
            Is(sat, "pay rent friday of next week", new DateTime(2026, 12, 4, 9, 0, 0), "Pay rent");
            Is(sat, "friday next week morning", new DateTime(2026, 12, 4, 9, 0, 0), "Reminder");
            Is(sat, "friday next week evening drinks", new DateTime(2026, 12, 4, 19, 0, 0), "Drinks");
            Is(sat, "monday next week standup", new DateTime(2026, 11, 30, 9, 0, 0), "Standup");
            Is(sat, "saturday next week", new DateTime(2026, 12, 5, 9, 0, 0), "Reminder");
            Is(sat, "sunday next week", new DateTime(2026, 12, 6, 9, 0, 0), "Reminder");
            Is(sat, "next week dentist", new DateTime(2026, 12, 5, 9, 0, 0), "Dentist");   // 1.4's "next week" is unchanged
            // today is Friday
            var fri = new DateTime(2026, 11, 27, 14, 5, 0);
            Ok(fri.DayOfWeek == DayOfWeek.Friday, "parse 1.5: 27 Nov 2026 is a Friday");
            Is(fri, "friday next week", new DateTime(2026, 12, 4, 9, 0, 0), "Reminder");
            Is(fri, "friday next week at 6pm", new DateTime(2026, 12, 4, 18, 0, 0), "Reminder");
            Is(fri, "friday at 6pm", new DateTime(2026, 11, 27, 18, 0, 0), "Reminder");   // plain "friday" is still today
            Is(fri, "thursday next week", new DateTime(2026, 12, 3, 9, 0, 0), "Reminder");
            Is(fri, "monday next week", new DateTime(2026, 11, 30, 9, 0, 0), "Reminder");
            Is(fri, "the day after tomorrow", new DateTime(2026, 11, 29, 9, 0, 0), "Reminder");
            Is(fri, "in 2 weeks", new DateTime(2026, 12, 11, 14, 5, 0), "Reminder");
            // Sunday and Monday (the edges of a Monday-to-Sunday week)
            Is(new DateTime(2026, 11, 29, 20, 0, 0), "friday next week", new DateTime(2026, 12, 4, 9, 0, 0), "Reminder");
            Is(new DateTime(2026, 11, 30, 8, 0, 0), "friday next week", new DateTime(2026, 12, 11, 9, 0, 0), "Reminder");
            Is(new DateTime(2026, 11, 30, 8, 0, 0), "monday next week", new DateTime(2026, 12, 7, 9, 0, 0), "Reminder");
            // month and year ends
            Is(new DateTime(2026, 12, 28, 10, 0, 0), "friday next week", new DateTime(2027, 1, 8, 9, 0, 0), "Reminder");
            Is(new DateTime(2026, 12, 31, 23, 30, 0), "friday next week", new DateTime(2027, 1, 8, 9, 0, 0), "Reminder");
            Is(new DateTime(2026, 12, 30, 12, 0, 0), "the day after tomorrow", new DateTime(2027, 1, 1, 9, 0, 0), "Reminder");
            Is(new DateTime(2026, 12, 31, 23, 30, 0), "the day after tomorrow at 9pm", new DateTime(2027, 1, 2, 21, 0, 0), "Reminder");
            Is(new DateTime(2026, 12, 28, 10, 0, 0), "in 2 weeks", new DateTime(2027, 1, 11, 10, 0, 0), "Reminder");
            Is(new DateTime(2026, 12, 30, 12, 0, 0), "in a week at 8", new DateTime(2027, 1, 6, 8, 0, 0), "Reminder");
            Is(new DateTime(2027, 1, 30, 12, 0, 0), "the day after tomorrow", new DateTime(2027, 2, 1, 9, 0, 0), "Reminder");
            Is(new DateTime(2026, 11, 25, 12, 0, 0), "friday next week", new DateTime(2026, 12, 4, 9, 0, 0), "Reminder");
            Is(new DateTime(2027, 4, 28, 12, 0, 0), "friday next week", new DateTime(2027, 5, 7, 9, 0, 0), "Reminder");
            // February, leap and not
            Is(new DateTime(2028, 2, 27, 12, 0, 0), "the day after tomorrow", new DateTime(2028, 2, 29, 9, 0, 0), "Reminder");
            Is(new DateTime(2027, 2, 27, 12, 0, 0), "the day after tomorrow", new DateTime(2027, 3, 1, 9, 0, 0), "Reminder");
            Is(new DateTime(2028, 2, 20, 12, 0, 0), "in 2 weeks", new DateTime(2028, 3, 5, 12, 0, 0), "Reminder");
            Is(new DateTime(2027, 2, 20, 12, 0, 0), "in 2 weeks", new DateTime(2027, 3, 6, 12, 0, 0), "Reminder");
            // what was understood
            var w = P(sat, "dentist in 2 weeks at 10:15");
            Ok(w.When == "in 2 weeks at 10:15", "parse 1.5: the preview says what was understood (\"" + w.When + "\")");
            w = P(sat, "the day after tomorrow call gran"); Ok(w.When == "the day after tomorrow", "parse 1.5: ...\"the day after tomorrow\" (\"" + w.When + "\")");

            // DST: the wall-clock time stays (engine, fake clock, London and New York)
            Action<FakeClock, string, DateTime, string> Utc = (clock, s, dueUtc, name) =>
            {
                var e = Engine(clock); string err; var r = e.AddReminder(s, out err);
                Ok(r != null && T.Utc(r.DueTicks) == dueUtc, "parse 1.5 DST: " + name + (r == null ? " (" + err + ")" : r != null && T.Utc(r.DueTicks) != dueUtc ? " (got " + T.Utc(r.DueTicks).ToString("d MMM HH:mm", CultureInfo.InvariantCulture) + " UTC)" : ""));
            };
            var c1 = new FakeClock(U(2026, 10, 20, 13, 5), London);   // Tue 20 Oct 14:05 BST
            Utc(c1, "in 2 weeks dentist", U(2026, 11, 3, 14, 5), "\"in 2 weeks\" across the autumn change keeps 14:05 (BST -> GMT)");
            Utc(new FakeClock(U(2026, 10, 22, 11, 0), London), "friday next week at 9", U(2026, 10, 30, 9, 0), "\"friday next week at 9\" after the clocks go back = 09:00 GMT");
            Utc(new FakeClock(U(2027, 3, 21, 10, 0), London), "in a week", U(2027, 3, 28, 9, 0), "\"in a week\" across the spring change keeps 10:00 (GMT -> BST)");
            Utc(new FakeClock(U(2027, 3, 26, 12, 0), London), "the day after tomorrow at 1:30", U(2027, 3, 28, 1, 0), "\"the day after tomorrow at 1:30\" in the skipped hour rings when the clocks jump (02:00 BST)");
            Utc(new FakeClock(U(2026, 10, 23, 11, 0), London), "the day after tomorrow at 1:30", U(2026, 10, 25, 0, 30), "\"the day after tomorrow at 1:30\" in the repeated hour = the first one (BST)");
            Utc(new FakeClock(U(2026, 10, 29, 16, 0), NewYork), "friday next week at 9", U(2026, 11, 6, 14, 0), "New York: \"friday next week at 9\" after the clocks go back = 09:00 EST");
        }

        // ---------------- 1.5: the Missed page and its bar draw in dark and light, full width and narrow
        static void Pages15()
        {
            Snap.On = true;
            foreach (var light in new[] { false, true })
            {
                Look.IsLight = light; Accent.Hex = Accent.Own; Program.LoadTheme(Application.Current);
                var c = Snaps.Seeded(); c.E.Dismiss(null); var mw = new MainWindow(c);
                var look = light ? "-light" : "-dark";
                mw.Go("missed"); var empty = Texts(mw.Content as DependencyObject);
                Ok(empty.Contains("Nothing missed in the last 24 hours."), "page 1.5: an empty Missed page says so (" + look.Substring(1) + ")");
                Snaps.SeedAway(c); mw.Go("timers");
                var texts = Texts(mw.Content as DependencyObject);
                Ok(texts.Contains("2 alarms, 2 timers and 1 reminder rang while you were away.") && texts.Contains("See them"), "page 1.5: the bar says what you missed, with See them (" + look.Substring(1) + ")");
                Ok(texts.Contains("Missed (5)"), "page 1.5: the Missed tab counts what you haven't looked at");
                foreach (var w in new[] { 1000.0, mw.MinWidth })
                    foreach (var page in new[] { "timers", "missed" })
                    {
                        if (page == "timers") { foreach (var x in c.E.D.Away) x.Seen = false; }
                        mw.Go(page);
                        var file = Path.Combine(Dir, "p15-" + page + "-" + w + look + ".png");
                        bool ok = true; string err = null;
                        try { Snap.Save(mw, file, w, 0); } catch (Exception ex) { ok = false; err = ex.Message; }
                        Ok(ok && File.Exists(file) && new FileInfo(file).Length > 5000, "page 1.5: " + (page == "missed" ? "the Missed page" : "the bar") + " draws at " + w + " px in " + look.Substring(1) + (err != null ? " (" + err + ")" : ""));
                    }
                mw.Go("missed");
                texts = Texts(mw.Content as DependencyObject);
                Ok(texts.Contains("Wind down") && texts.Contains("Call mum about Sunday lunch") && texts.Any(t => t.Contains("While your PC was locked")) && texts.Any(t => t.Contains("During a game")) && texts.Any(t => t.StartsWith("Weekdays") && t.Contains("asleep") && t.Contains("(due 07:00)")), "page 1.5: the list shows the names, the reasons and when a late one was due");
                Ok(c.E.AwayUnseen() == 0 && texts.Contains("Missed") && !texts.Any(t => t.Contains("rang while you were away")), "page 1.5: opening the list = seen (no bar, no count)");
                var order = texts.Where(t => t == "Wind down" || t == "Call mum about Sunday lunch").ToList();
                Ok(order.Count == 2 && order[0] == "Call mum about Sunday lunch", "page 1.5: newest first");
                mw.ClearMissed();
                Ok(c.E.D.Away.Count == 0 && Texts(mw.Content as DependencyObject).Contains("Nothing missed in the last 24 hours."), "page 1.5: Clear the list empties it");
                mw.CloseForReal();
            }
            Look.IsLight = false; Snap.On = false; Program.LoadTheme(Application.Current);
        }
    }
}
