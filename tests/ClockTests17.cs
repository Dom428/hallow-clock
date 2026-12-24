// Hallow Clock 1.7 tests: countdowns to a date (calendar days across summer time, time zones, 29 February, the last day, passed
// ones, the notice on the day once, what's typed) and timer sequences (steps, rounds, wait for me, pause / skip / stop, sleep and
// restart, one alert for a catch-up, the game rules for their banner). Same rules as ClockTests.cs: a FAKE clock, a recording
// notifier, temp files - no sound, no window, nothing sleeps or shuts down.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace HallowClock.Tests
{
    public static partial class Run
    {
        static Countdown Cd(string date, int hour, bool yearly) { return new Countdown { Id = "d1", Name = "X", Date = date, Hour = hour, Yearly = yearly, Notify = true }; }
        static void Countdowns17()
        {
            Func<Countdown, DateTime, TimeZoneInfo, CountdownView> at = (c, local, tz) => Countdowns.Look(c, Schedule.ToUtc(local, tz), tz, true);
            var cd = Cd("2026-12-25", -1, false);
            Ok(at(cd, L(2026, 11, 30, 23, 59), London).Big == "25 days" && at(cd, L(2026, 12, 1, 0, 0), London).Big == "24 days", "countdown: days turn at midnight (25 -> 24)");
            Ok(at(cd, L(2026, 12, 24, 0, 0), London).Big == "1 day" && at(cd, L(2026, 12, 24, 0, 1), London).Big == "23 h 59 min" && at(cd, L(2026, 12, 24, 20, 40), London).Big == "3 h 20 min" && at(cd, L(2026, 12, 24, 23, 59), London).Big == "1 min", "countdown: the last day in hours and minutes");
            Ok(at(cd, L(2026, 12, 25, 0, 0), London).Big == "Today" && at(cd, L(2026, 12, 25, 23, 59), London).Big == "Today" && !at(cd, L(2026, 12, 25, 23, 59), London).Passed, "countdown: today all day (no time)");
            Ok(at(cd, L(2026, 12, 26, 0, 0), London).Passed && at(cd, L(2026, 12, 26, 0, 0), London).Big == "Yesterday" && at(cd, L(2027, 1, 4, 9, 0), London).Big == "10 days ago", "countdown: passed says how long ago, across the year end");
            // with a time
            var ti = Cd("2026-12-25", 20, false);
            Ok(at(ti, L(2026, 12, 24, 10, 0), London).Big == "1 day" && at(ti, L(2026, 12, 24, 21, 0), London).Big == "23 h" && at(ti, L(2026, 12, 25, 19, 30), London).Big == "30 min", "countdown with a time: 1 day, 23 h, 30 min");
            Ok(at(ti, L(2026, 12, 25, 20, 0), London).Big == "Now" && at(ti, L(2026, 12, 25, 22, 5), London).Big == "2 h 5 min ago" && at(ti, L(2026, 12, 25, 22, 5), London).Passed, "countdown with a time: now, then ago");
            // every hour of the weeks around both changes, in four zones: the days are the calendar's, never one off
            int bad = 0, n = 0;
            foreach (var tz in new[] { London, NewYork, Tokyo, TimeZoneInfo.FindSystemTimeZoneById("AUS Eastern Standard Time") })
                foreach (var target in new[] { new DateTime(2026, 4, 12), new DateTime(2026, 11, 8), new DateTime(2027, 4, 11) })
                {
                    var c = Cd(Countdowns.Key(target), -1, false);
                    for (var u = Schedule.ToUtc(target.AddDays(-45), tz); u < Schedule.ToUtc(target.AddDays(3), tz); u = u.AddMinutes(30))
                    {
                        var v = Countdowns.Look(c, u, tz, true); var l = Schedule.ToLocal(u, tz); n++;
                        int days = 0; for (var x = l.Date; x < target; x = x.AddDays(1)) days++; for (var x = l.Date; x > target; x = x.AddDays(-1)) days--;
                        if (v.Days != days || (days > 1 && v.Big != days + " days")) bad++;
                    }
                }
            Ok(bad == 0 && n > 20000, "countdown: right at all " + n + " half hours around the summer time changes in 4 zones (" + bad + " wrong)");
            // the change is tonight: 24 real hours aren't 24 hours on the clock
            var spring = Cd("2026-03-30", -1, false);
            Ok(at(spring, L(2026, 3, 29, 0, 0), London).Big == "23 h" && at(spring, L(2026, 3, 28, 23, 59), London).Big == "2 days", "countdown: the 23-hour day is one day (23 h left), the day before says 2 days");
            var autumn = Cd("2026-10-26", -1, false);
            Ok(at(autumn, L(2026, 10, 25, 0, 0), London).Big == "1 day" && at(autumn, L(2026, 10, 25, 0, 0), London).Days == 1, "countdown: the 25-hour day is one day");
            Ok(at(Cd("2026-10-25", 23, false), L(2026, 10, 25, 0, 0), London).Big == "24 h", "countdown: ...and 23:00 on that day is 24 h away at midnight");
            // the PC goes to another zone: the date stays the date
            var same = U(2026, 12, 23, 3, 0);
            Ok(Countdowns.Look(cd, same, London, true).Days == 2 && Countdowns.Look(cd, same, NewYork, true).Days == 3 && Countdowns.Look(cd, same, Tokyo, true).Days == 2, "countdown: the same moment, counted on the calendar where the PC is");
            // yearly
            var bd = Cd("1961-05-03", -1, true);
            Ok(at(bd, L(2026, 11, 28, 12, 0), London).Day == new DateTime(2027, 5, 3) && at(bd, L(2027, 5, 3, 23, 0), London).Big == "Today" && at(bd, L(2027, 5, 4, 0, 0), London).Day == new DateTime(2028, 5, 3), "yearly: the next one, today all day, then next year's");
            Ok(!at(bd, L(2027, 5, 4, 0, 0), London).Passed && at(Cd("2030-05-03", -1, true), L(2026, 5, 1, 0, 0), London).Day.Year == 2030, "yearly: never passed; one that starts later starts then");
            var leap = Cd("2024-02-29", -1, true);
            Ok(at(leap, L(2027, 1, 1, 0, 0), London).Day == new DateTime(2027, 2, 28) && at(leap, L(2027, 3, 1, 0, 0), London).Day == new DateTime(2028, 2, 29) && at(leap, L(2028, 2, 28, 12, 0), London).Days == 1 && at(leap, L(2028, 3, 1, 0, 0), London).Day == new DateTime(2029, 2, 28), "29 February: the 28th in ordinary years, the 29th in leap years");
            Ok(at(Cd("2026-12-25", 8, true), L(2026, 12, 25, 10, 0), London).Big == "2 h ago" && !at(Cd("2026-12-25", 8, true), L(2026, 12, 25, 10, 0), London).Passed, "yearly with a time: later that day it says how long ago, and isn't passed");
            // order
            var clock = new FakeClock(U(2026, 11, 28, 14, 0), London); var e = Engine(clock);
            Func<string, string, bool, Countdown> add = (name, day, yearly) => e.AddCountdown(new CountdownSpec { Name = name, Day = DateTime.ParseExact(day, "yyyy-MM-dd", T.Inv), Yearly = yearly, Notify = true });
            add("late", "2027-06-01", false); add("gone", "2026-11-01", false); add("soon", "2026-12-01", false); add("just gone", "2026-11-27", false); add("bday", "1990-12-24", true);
            Ok(string.Join(",", e.CountdownsSorted().Select(x => x.Name)) == "soon,bday,late,just gone,gone", "countdowns: the next first, the passed ones last (" + string.Join(",", e.CountdownsSorted().Select(x => x.Name)) + ")");
            Ok((int)e.StatusNumbers()["countdowns"] == 5 && (int)e.StatusNumbers()["countdownsPassed"] == 2 && (int)e.StatusNumbers()["countdownsToday"] == 0, "status: countdown counts");
            var soon = e.D.Countdowns.First(x => x.Name == "soon");
            Ok(e.Cancel(soon.Id) && e.LastDeleted.Kind == "countdown" && e.Undo() == "countdown" && e.D.Countdowns.IndexOf(soon) == 2, "countdowns: removed and put back in its place");
            Ok(e.ClearPassed() == 2 && e.D.Countdowns.Count == 3 && e.ClearPassed() == 0, "countdowns: Clear passed removes only the passed ones");
        }

        static void Notices17()
        {
            var clock = new FakeClock(U(2026, 11, 28, 14, 0), London); var e = Engine(clock); e.Tick();
            Func<string, DateTime, int, bool, bool, Countdown> add = (name, day, hour, yearly, notify) => e.AddCountdown(new CountdownSpec { Name = name, Day = day, Hour = hour, Yearly = yearly, Notify = notify });
            var trip = add("Trip", new DateTime(2026, 11, 30), -1, false, true); var quiet = add("Silent one", new DateTime(2026, 11, 30), -1, false, false);
            Ok(T.Utc(trip.NextTicks) == U(2026, 11, 30, 9, 0) && quiet.NextTicks == 0, "notice: 9:00 on the day; none when it's off");
            Ok(add("Today", new DateTime(2026, 11, 28), -1, false, true).NextTicks == 0 && add("Past", new DateTime(2026, 11, 1), -1, false, true).NextTicks == 0, "notice: added after its time = never at once");
            clock.Utc = U(2026, 11, 30, 8, 59); e.Tick(); clock.Utc = U(2026, 11, 30, 9, 0); var f = e.Tick();
            Ok(f.Count == 1 && f[0].Kind == Kinds.Reminder && f[0].Quiet && f[0].Text == "Trip - today" && f[0].Icon == "calendar-days" && trip.NextTicks == 0, "notice: once, on the day (" + (f.Count > 0 ? f[0].Text : "none") + ")");
            clock.Advance(TimeSpan.FromMinutes(1)); Ok(e.Tick().Count == 0, "notice: ...only once");
            // snooze: the same words again, and it never becomes a reminder
            Ok(e.Snooze(null) == 1 && e.D.Reminders.Count == 0 && trip.SnoozeTicks > 0, "notice: Snooze belongs to the countdown");
            clock.AdvanceSeconds(e.S.SnoozeMinutes * 60 + 1); f = e.Tick();
            Ok(f.Count == 1 && f[0].Text == "Trip - today" && trip.SnoozeTicks == 0 && !f[0].Missed, "notice: comes back after the snooze");
            e.Snooze(null); e.Cancel(trip.Id); clock.AdvanceSeconds(3600); Ok(e.Tick().Count == 0 && e.D.Reminders.Count == 0, "notice: removed while snoozed = nothing rings");
            // the PC was off that day
            var exam = add("Exam", new DateTime(2026, 12, 2), 10, false, true);
            clock.Utc = U(2026, 12, 4, 8, 0); f = e.Tick();
            Ok(f.Count == 1 && f[0].Missed && f[0].Text == "Exam - it was Wed 2 Dec" && f[0].MissedNote.StartsWith("Missed at 10:00"), "notice: asleep that day = once when back, with when it was (" + (f.Count > 0 ? f[0].Text + "; " + f[0].MissedNote : "") + ")");
            var late = add("Late show", new DateTime(2026, 12, 4), 23, false, true); clock.Utc = U(2026, 12, 4, 23, 0); f = e.Tick(); e.S.SnoozeMinutes = 30; var t1 = f[0].Text; clock.Utc = U(2026, 12, 4, 23, 45); e.Snooze(null); clock.Utc = U(2026, 12, 5, 0, 15); f = e.Tick();
            Ok(t1 == "Late show - now" && f.Count == 1 && f[0].Text == "Late show - it was Fri 4 Dec", "notice: snoozed past midnight = it says the day it was"); e.Dismiss(null);
            // yearly goes on; another zone the same day doesn't say it twice
            var bd = add("Birthday", new DateTime(1990, 12, 10), -1, true, true);
            clock.Utc = U(2026, 12, 10, 9, 0); f = e.Tick();
            Ok(f.Count == 1 && T.Utc(bd.NextTicks) == U(2027, 12, 10, 9, 0), "notice: yearly = next year's is planned");
            clock.Utc = U(2026, 12, 10, 12, 0); clock.Z = NewYork; e.Rezone();   // 07:00 on the same day there
            Ok(T.Utc(bd.NextTicks) == U(2027, 12, 10, 14, 0), "notice: flown to New York the same day = not said twice, next year at 9:00 there");
            clock.Z = London; e.Rezone();
            // summer time: 9:00 stays 9:00; editing plans again
            var june = add("June", new DateTime(2027, 6, 1), -1, false, true); Ok(T.Utc(june.NextTicks) == U(2027, 6, 1, 8, 0), "notice: 9:00 in summer time");
            e.EditCountdown(june.Id, new CountdownSpec { Name = "July", Day = new DateTime(2027, 7, 1), Hour = 18, Minute = 30, Notify = true });
            Ok(june.Name == "July" && T.Utc(june.NextTicks) == U(2027, 7, 1, 17, 30) && !e.EditCountdown("d999", new CountdownSpec { Name = "x" }), "countdown: edited in place, the notice follows");
            // saved and back; an older file; broken entries
            var file = Path.Combine(Dir, "cd17.json"); e.D.SaveTo(file); var back = ClockData.LoadFrom(file);
            Ok(back.Countdowns.Count == e.D.Countdowns.Count && back.Countdowns.Last().Hour == 18 && back.Countdowns.Any(x => x.Name == "Birthday" && x.Yearly && x.Told == "2026-12-10" && !x.HasTime), "countdowns: saved and loaded back");
            File.WriteAllText(file, "{\"Timers\":[],\"NextId\":3}"); back = ClockData.LoadFrom(file);
            Ok(back.Countdowns.Count == 0 && back.Sequences.Count == 0, "a 1.6 file loads with no countdowns and no sequences");
            File.WriteAllText(file, "{\"Countdowns\":[{\"Id\":\"d7\",\"Name\":\"ok\",\"Date\":\"2027-01-01\"},{\"Id\":\"d8\",\"Date\":\"rubbish\"},null],\"Sequences\":[{\"Id\":\"s9\",\"Rounds\":500,\"Steps\":[{\"Name\":\"a\",\"Sec\":30},{\"Sec\":-4},null],\"Run\":{\"State\":\"running\",\"Step\":7,\"Round\":1,\"EndTicks\":5}},{\"Id\":\"s10\",\"Steps\":[]}],\"NextId\":1}");
            back = ClockData.LoadFrom(file);
            Ok(back.Countdowns.Count == 1 && !back.Countdowns[0].HasTime && back.Sequences.Count == 1 && back.Sequences[0].Run == null && back.Sequences[0].Rounds == Sequence.MaxRounds && back.Sequences[0].Steps.Count == 1 && back.NextId == 10, "a damaged file: what's usable stays, the rest goes, ids stay free");
            File.Delete(file);
        }

        static void Typed17()
        {
            var now = L(2026, 11, 28, 14, 5);   // a Saturday
            string err; DateTime d;
            Func<string, string> day = s => Countdowns.ReadDay(s, now, false, out d, out err) ? Countdowns.Key(d) : "error";
            Ok(day("19 Nov") == "2027-11-19" && day("19 November 2026") == "2026-11-19" && day("Nov 30") == "2026-11-30" && day("28 nov") == "2026-11-28" && day("on the 3rd of December") == "2026-12-03" && day("sept 5") == "2027-09-05", "date box: 19 Nov (gone = next year), with a year, Nov 30, today's date = today");
            Ok(day("2027-03-28") == "2027-03-28" && day("tomorrow") == "2026-11-29" && day("saturday") == "2026-12-05" && day("fri") == "2026-12-04" && day("in 10 days") == "2026-12-08" && day("in 3 weeks") == "2026-12-19", "date box: 2027-03-28, tomorrow, weekdays (the coming one), in 10 days");
            Ok(day("31/12/2026") == "2026-12-31" && day("12/31/2026") == "2026-12-31" && day("5/5/2027") == "2027-05-05" && day("3/4/2027") == "error" && !Countdowns.ReadDay("3/4/2027", now, false, out d, out err) && err.Contains("3 Apr 2027") && err.Contains("4 Mar 2027"), "date box: 3/4/2027 could be two days = it asks (" + (Countdowns.ReadDay("3/4/2027", now, false, out d, out err) ? "" : err) + ")");
            Ok(day("29 feb") == "2028-02-29" && day("29 feb 2027") == "error" && day("31 june") == "error" && day("") == "error" && day("soon") == "error" && day("0 may") == "error" && day("in 99999 days") == "error" && day("2026-13-01") == "error", "date box: 29 feb = the next leap year; days that don't exist and words = an error");
            Ok(Countdowns.ReadDay("29 feb", now, true, out d, out err) && d == new DateTime(2024, 2, 29), "date box: 29 feb every year starts in a leap year that has been (so 2027 isn't skipped)");
            Func<string, string, string, bool, string> read = (name, date, time, yearly) => { var s = Countdowns.Read(name, date, time, yearly, true, now, out err); return s == null ? "error" : s.Name + "|" + Countdowns.Key(s.Day) + "|" + (s.HasTime ? s.Hour + ":" + s.Minute.ToString("00") : "-") + (s.Yearly ? "|yearly" : ""); };
            Ok(read("GTA on 19 November 2027", "", "", false) == "GTA|2027-11-19|-" && read("Trip in 3 weeks", "", "", false) == "Trip|2026-12-19|-" && read("Concert friday at 8pm", "", "", false) == "Concert|2026-12-04|20:00", "all in the name: GTA on 19 November 2027, Trip in 3 weeks, Concert friday at 8pm");
            Ok(read("Mum's birthday 3 May every year", "", "", false) == "Mum's birthday|2027-05-03|-|yearly" && read("Party today", "", "", false) == "Party|2026-11-28|-" && read("Party on 28 nov", "", "", false) == "Party|2026-11-28|-" && read("Party on saturday", "", "", false) == "Party|2026-12-05|-", "all in the name: every year; today's own date is today, not next year");
            Ok(read("The 5 Nov film", "2027-01-02", "7:30 pm", false) == "The 5 Nov film|2027-01-02|19:30", "with the date box filled the name is left alone");
            Ok(read("", "19 Nov", "", false) == "error" && read("GTA", "", "", false) == "error" && err.Contains("Which day") && read("Call at 9", "", "", false) == "error" && read("GTA", "19 Nov", "25:00", false) == "error" && read("on 19 November", "", "", false) == "error", "wrong input: no name, no day, only a time, a bad time = said in words");
            // the reminders' own reader answers as before
            var p = Remind.Parse("GTA on 19 November", now); Ok(p.Ok && p.Text == "GTA" && p.Due == L(2027, 11, 19, 9, 0) && p.HasDate && !p.HasTime, "reminders: the same sentence is still a 9:00 reminder there");
        }

        // ---------------- sequences
        static SequenceSpec Spec17(string name, int rounds, params object[] steps)   // name, seconds, wait, ...
        {
            var s = new SequenceSpec { Name = name, Rounds = rounds };
            for (int i = 0; i < steps.Length; i += 3) s.Steps.Add(new SeqStep { Name = (string)steps[i], Sec = Convert.ToDouble(steps[i + 1]), Wait = (bool)steps[i + 2] });
            return s;
        }
        static void Sequences17()
        {
            var clock = new FakeClock(U(2026, 11, 28, 14, 0), London); var e = Engine(clock); e.Tick();
            var w = e.AddSequence(Spec17("Workout", 8, "Work", 30, false, "Rest", 10, false));
            Ok(w.TotalSec == 320 && w.Run == null && !e.SeqPause(w.Id) && !e.SeqSkip(w.Id) && !e.SeqStop(w.Id) && !e.SeqGo(w.Id), "sequence: 30 s / 10 s x 8 = 5:20; nothing to pause before it starts");
            Ok(e.SeqStart(w.Id) && !e.SeqStart(w.Id) && w.Now.Name == "Work" && w.Next.Name == "Rest" && Near(w.StepLeft(e.Now), 30, 1e-6) && Near(w.TotalLeft(e.Now), 320, 1e-6), "sequence: started once, on Work, Rest next");
            // half-second ticks to the end: every change once, in order, no drift
            var log = new List<string>(); var start = e.Now; DateTime done = DateTime.MinValue; int brief = 0;
            for (int i = 0; i < 700 && w.Run != null; i++) { clock.AdvanceSeconds(0.53); foreach (var a in e.Tick()) { if (a.Brief) { brief++; log.Add(a.Title + (a.DueUtc - start).TotalSeconds); } else done = a.DueUtc; } }
            Ok(brief == 15 && log[0] == "Rest30" && log[1] == "Work40" && log[14] == "Rest310" && (done - start).TotalSeconds == 320, "sequence: 15 changes and the end, each at its exact second (" + string.Join(" ", log.Take(3)) + " ... " + (done - start).TotalSeconds + ")");
            var ring = e.RingingNow();
            Ok(ring.Count == 1 && ring[0].Title == "Workout" && ring[0].Text == "All done - 8 rounds" && ring[0].Kind == Kinds.Timer, "sequence: the steps leave nothing ringing; the end rings once");
            // snooze the end, then start again
            e.Snooze(null); clock.AdvanceSeconds(e.S.SnoozeMinutes * 60 + 1); var f = e.Tick(); Ok(f.Count == 1 && f[0].Text.StartsWith("All done") && e.D.Timers.Count == 0, "sequence: the end can be snoozed");
            e.SeqStart(w.Id); Ok(e.RingingNow().Count == 0, "sequence: starting it again stops the ringing");
            // pause / resume / skip
            clock.AdvanceSeconds(12); e.Tick(); e.SeqPause(w.Id); clock.AdvanceSeconds(5000);
            Ok(e.Tick().Count == 0 && Near(w.StepLeft(e.Now), 18, 1e-6) && w.Run.State == RunStates.Paused, "sequence: paused = time stands still");
            e.SeqSkip(w.Id); Ok(w.Now.Name == "Rest" && w.Run.State == RunStates.Paused && Near(w.StepLeft(e.Now), 10, 1e-6), "sequence: skipped while paused = the next step, still paused");
            e.SeqGo(w.Id); clock.AdvanceSeconds(4); e.SeqSkip(w.Id);
            Ok(w.Now.Name == "Work" && w.Run.Round == 2 && Near(w.StepLeft(e.Now), 30, 1e-6) && e.Tick().Count == 0, "sequence: skip = the next step from now, in round 2, no ring");
            w.Run.Round = 8; e.SeqSkip(w.Id); Ok(w.Now.Name == "Rest" && w.Next == null && Near(w.TotalLeft(e.Now), 10, 1e-6), "sequence: the last step has nothing next");
            e.SeqSkip(w.Id); Ok(w.Run == null && e.Tick().Count == 0, "sequence: skipping the last step ends it quietly");
            e.SeqStart(w.Id); Ok(!e.EditSequence(w.Id, Spec17("x", 1, "a", 5, false)) && e.SeqStop(w.Id) && e.EditSequence(w.Id, Spec17("Workout", 2, "Work", 20, false, "Rest", 10, false)) && w.TotalSec == 60, "sequence: not changed while it runs; stopped = edited in place");

            // wait for me
            var l = e.AddSequence(Spec17("Laundry", 1, "Wash", 2400, true, "Dryer", 3600, true));
            e.SeqStart(l.Id); Ok(l.Run.State == RunStates.Running, "wait: the first step never waits - you pressed Start");
            clock.AdvanceSeconds(2400); f = e.Tick();
            Ok(f.Count == 1 && !f[0].Brief && f[0].Title == "Laundry" && f[0].Text.StartsWith("Ready for Dryer?") && l.Run.State == RunStates.Waiting && Near(l.TotalLeft(e.Now), 3600, 1e-6), "wait: Wash done = it rings and waits before Dryer");
            clock.AdvanceSeconds(7200); e.Tick(); Ok(l.Run.State == RunStates.Waiting && Near(l.StepLeft(e.Now), 3600, 1e-6), "wait: two hours later it still waits, the dryer's hour untouched");
            e.SeqGo(l.Id); Ok(l.Run.State == RunStates.Running && Near(l.StepLeft(e.Now), 3600, 1e-6) && e.RingingNow().Count == 0, "wait: Start step = the full hour from now, the ringing stops");
            e.Cancel(l.Id); Ok(e.LastDeleted.Kind == "sequence" && e.Undo() == "sequence" && l.Run.State == RunStates.Running && Near(l.StepLeft(e.Now), 3600, 1e-6), "sequence: removed and undone = still running");
            e.SeqStop(l.Id);

            // sleep and restart: where it would have been, one alert
            e.D.Sequences.Clear(); e.Dismiss(null); e.D.Away.Clear();
            var c3 = e.AddSequence(Spec17("Bake", 2, "Heat", 600, false, "Bake", 1200, false, "Cool", 300, false));
            e.SeqStart(c3.Id); var t0 = e.Now;
            clock.AdvanceSeconds(2100 + 600 + 200); f = e.Tick();   // asleep into round 2, 200 s into Bake
            Ok(f.Count == 1 && f[0].Title == "Bake" && f[0].Missed && f[0].MissedNote.EndsWith("while your PC was asleep") && c3.Run.Round == 2 && c3.Now.Name == "Bake" && Near(c3.StepLeft(e.Now), 1000, 1e-6), "sleep: woke in round 2 = the right step and time, one alert for four changes");
            Ok(e.D.Away.Count == 1, "sleep: once on the Missed list");
            var file = Path.Combine(Dir, "seq17.json"); e.D.SaveTo(file);
            clock.AdvanceSeconds(1100); var e2 = new ClockEngine(clock, ClockData.LoadFrom(file), new ClockSettings()); f = e2.Tick(); var r3 = e2.SequenceById(c3.Id);
            Ok(f.Count == 1 && f[0].Title == "Cool" && f[0].MissedNote.Contains("wasn't running") && r3.Now.Name == "Cool" && Near(r3.StepLeft(e2.Now), 200, 1e-6), "restart: carries on where it would have been");
            clock.Advance(TimeSpan.FromHours(3)); f = e2.Tick();
            Ok(f.Count == 1 && f[0].Text == "All done - 2 rounds" && f[0].Missed && f[0].DueUtc == t0.AddSeconds(4200) && r3.Run == null, "sleep: ended while asleep = one ring that says when");
            Ok(e2.D.Away.Count == 1 && e2.D.Away[0].Text.StartsWith("All done"), "sleep: the Missed list keeps its latest only");
            File.Delete(file);
            // asleep at a step that waits: stays there
            var ws = e.AddSequence(Spec17("Wash", 1, "Wash", 60, false, "Dry", 60, true)); e.SeqStart(ws.Id); e.SeqStop(c3.Id); clock.Advance(TimeSpan.FromHours(8)); f = e.Tick();
            Ok(f.Count == 1 && f[0].Missed && ws.Run.State == RunStates.Waiting && Near(ws.StepLeft(e.Now), 60, 1e-6), "sleep: a step that waits for you waits through the night");
            // the clocks change in the middle: a step is as long as it says
            var ds = new FakeClock(U(2026, 10, 25, 0, 30), London); var ed = Engine(ds); ed.Tick(); var q = ed.AddSequence(Spec17("Night", 1, "A", 3600, false, "B", 3600, false)); ed.SeqStart(q.Id); ds.AdvanceSeconds(3600); ed.Tick();
            Ok(q.Now.Name == "B" && Near(q.StepLeft(ed.Now), 3600, 1e-6), "sequence: the clocks going back don't make a step longer");

            // the editor's boxes
            string err; Func<string, string, bool, Tuple<string, string, bool>> R = (a, b, x) => Tuple.Create(a, b, x);
            var sp = SequenceSpec.Read(" ", "8", new[] { R("Work", "30s", false), R("", "0:10", true), R("Long", "40", false) }, out err);
            Ok(sp != null && sp.Name == "Sequence" && sp.Rounds == 8 && sp.Steps[0].Sec == 30 && sp.Steps[1].Sec == 10 && sp.Steps[1].Wait && sp.Steps[1].Name == "Step 2" && sp.Steps[2].Sec == 2400, "editor: 30s, 0:10, 40 = minutes; blank names get one");
            Ok(SequenceSpec.Read("x", "0", new[] { R("a", "30s", false) }, out err) == null && SequenceSpec.Read("x", "100", new[] { R("a", "30s", false) }, out err) == null && SequenceSpec.Read("x", "two", new[] { R("a", "30s", false) }, out err) == null && err.Contains("Rounds"), "editor: rounds 0 / 100 / words = an error");
            Ok(SequenceSpec.Read("x", "1", new[] { R("a", "30s", false), R("b", "soon", false) }, out err) == null && err.StartsWith("Step 2") && SequenceSpec.Read("x", "1", new[] { R("a", "25h", false) }, out err) == null && SequenceSpec.Read("x", "1", new Tuple<string, string, bool>[0], out err) == null, "editor: a bad length names its step; over 24 h and no steps = an error");
            foreach (var sec in new[] { 1.0, 30, 90, 2400, 3600, 4200, 5445 }) if (!Near(Entry.Duration(Sequence.Typed(sec)), sec, 1e-6)) Ok(false, "editor: " + Sequence.Typed(sec) + " reads back as " + sec);
            Ok(Sequence.Len(5445) == "1 h 30 min 45 s" && Sequence.Typed(5445) == "1h30m45s", "editor: a length is shown the way it's typed");
        }

        // ---------------- both through the controller: where they go, what's told, status without names
        static void Deliver17()
        {
            var clock = new FakeClock(U(2026, 11, 28, 14, 0), London); var rn = new RecordingNotifier();
            var ctl = new Controller(false, clock, rn, new ClockData()); var pushed = new List<string>(); ctl.RemotePush = line => { lock (pushed) pushed.Add(line); return null; };
            bool gaming = false; ctl.GamingNow = () => gaming; ctl.E.Tick();
            Action<double> run = s => { clock.AdvanceSeconds(s); lock (ctl.Gate) ctl.E.Tick(); };
            var q = ctl.E.AddSequence(Spec17("SecretPlan", 2, "SecretWork", 30, false, "SecretRest", 90, false, "SecretLast", 30, true));
            ctl.Seq(() => ctl.E.SeqStart(q.Id)); run(30);
            Func<Route> last = () => ctl.Routes[ctl.Routes.Count - 1];
            Ok(last().Way == Way.Banner && last().Repeats == 1 && last().Sound && rn.Sounds == 1 && ctl.E.RingingNow().Count == 0, "alerts: a change = a banner with one sound, nothing to answer (" + last() + ")");
            Ok(ctl.TrayText().StartsWith("Hallow Clock - step 1:30, round 1 of 2"), "tray: the step's time and the round (" + ctl.TrayText() + ")");
            var st = ctl.StatusJson();
            Ok(st.Contains("\"sequences\":1") && st.Contains("\"sequencesRunning\":1") && st.Contains("\"sequencesWaiting\":0") && !st.Contains("Secret"), "status.json: sequence counts, never a name");
            Ok(!ctl.Command("list").Contains("Secret"), "pipe: list has no sequence names either");
            run(90);
            Ok(last().Way == Way.Card && last().Repeats > 1 && ctl.E.RingingNow().Count == 1 && ctl.ReadyFor(ctl.E.RingingNow()[0]) != null && ctl.StatusJson().Contains("\"sequencesWaiting\":1"), "alerts: a step that waits rings like a timer (" + last() + "), with Start step");
            var card = ctl.E.RingingNow()[0]; ctl.ReadyFor(card)();
            Ok(q.Run.State == RunStates.Running && ctl.E.RingingNow().Count == 0 && rn.Log.Contains("hide " + card.Id) && ctl.ReadyFor(card) == null, "alerts: Start step on the card starts it and takes the card away");
            // a game: the same rules as every alert
            gaming = true; run(30);
            Ok(last().Way == Way.Banner && last().Repeats == 1 && last().Volume == ctl.S.GameVolume, "game: one monitor = the quiet banner at the game's volume (" + last() + ")");
            ctl.MonitorsNow = () => Monitors.Parse("\\\\.\\DISPLAY1 0 0 2560 1440 primary\n\\\\.\\DISPLAY2 2560 0 1920 1080"); ctl.GameMonitorNow = m => m.First(x => x.Primary);
            run(30); Ok(last().Way == Way.Banner && last().Monitor.Device.EndsWith("DISPLAY2"), "game: two monitors = the banner on the other one (" + last() + ")");
            ctl.S.GameSound = false; run(90); Ok(!last().Sound && last().Way == Way.Popup, "game: sounds off in games = silent, waiting on the other monitor (" + last() + ")");
            ctl.S.GameSound = true; gaming = false; ctl.Dismiss(null);
            Ok(ctl.E.D.Away.Count(x => x.ItemId == q.Id) == 1, "game: the sequence is on the Missed list once");
            ctl.Seq(() => ctl.E.SeqStop(q.Id));
            // something is ringing: a step's sound doesn't cut it off
            ctl.E.AddTimer(10, "Eggs", true); run(10); int sounds = rn.Sounds; ctl.Seq(() => ctl.E.SeqStart(q.Id)); run(30);
            Ok(last().Way == Way.Banner && !last().Sound && rn.Sounds == sounds, "alerts: while a timer rings, a step's banner stays silent (it would stop the ringing)");
            ctl.Dismiss(null); ctl.Seq(() => ctl.E.SeqStop(q.Id));
            // the phone: not the short steps
            for (int i = 0; i < 50 && ctl.LastPush == null; i++) System.Threading.Thread.Sleep(20); System.Threading.Thread.Sleep(100);
            int workPush, waitPush; lock (pushed) { workPush = pushed.Count(x => x.Contains("\"SecretRest\"")); waitPush = pushed.Count(x => x.Contains("Ready for SecretLast")); }
            Ok(workPush == 0 && waitPush == 2, "phone: a change after a step under a minute isn't sent, a step that waits is (" + workPush + ", " + waitPush + ")");
            // a countdown's day: rings, one sound, no repeat; in a game the banner
            var d = ctl.E.AddCountdown(new CountdownSpec { Name = "SecretTrip", Day = ctl.E.LocalNow.Date, Hour = 20, Notify = true });
            clock.SetLocal(L(2026, 11, 28, 20, 0)); lock (ctl.Gate) ctl.E.Tick();
            Ok(last().Way == Way.Card && last().Repeats == 1 && ctl.E.RingingNow().Count == 1 && ctl.E.RingingNow()[0].Text == "SecretTrip - now" && ctl.StatusJson().Contains("\"countdownsToday\":1") && !ctl.StatusJson().Contains("Secret"), "countdown: its card with one sound; status has no name (" + last() + ")");
            ctl.Dismiss(null); gaming = true; ctl.MonitorsNow = () => Monitors.Parse("\\\\.\\DISPLAY1 0 0 2560 1440 primary");
            ctl.E.AddCountdown(new CountdownSpec { Name = "Two", Day = ctl.E.LocalNow.Date, Hour = 21, Notify = true }); clock.SetLocal(L(2026, 11, 28, 21, 0)); lock (ctl.Gate) ctl.E.Tick();
            Ok(last().Way == Way.Banner && last().Volume == ctl.S.GameVolume, "countdown: during a game = the quiet banner (" + last() + ")");
            Ok(ctl.Command("open countdowns") == "ok" && ctl.Command("cancel " + d.Id) == "ok" && ctl.Command("undo") == "ok countdown" && ctl.Command("open nonsense").StartsWith("error"), "pipe: open countdowns; cancel and undo work on them");
        }

        static void Pages17()
        {
            Snap.On = true;
            foreach (var light in new[] { false, true })
            {
                Look.IsLight = light; Accent.Hex = Accent.Own; Program.LoadTheme(Application.Current); var look = light ? "-light" : "-dark";
                var c = Snaps.Seeded(); c.E.Dismiss(null); Snaps.Seed17(c); var mw = new MainWindow(c); var clock = (FakeClock)c.E.Clock;
                Func<string, List<string>> texts = page => { mw.Go(page); return Texts(mw.Content as DependencyObject); };
                Action<string> draw = name =>
                {
                    foreach (var w in new[] { 1000.0, mw.MinWidth }) { var file = Path.Combine(Dir, "p17-" + name + "-" + w + look + ".png"); string e2 = null; try { Snap.Save(mw, file, w, 0); } catch (Exception ex) { e2 = ex.Message; } Ok(e2 == null && new FileInfo(file).Length > 5000, "page 1.7: " + name + " draws at " + w + " px in " + look.Substring(1) + e2); }
                };
                var t = texts("countdowns"); draw("countdowns");
                Ok(t.Contains("20 days") && t.Contains("Trip to Lisbon") && t.Contains("Today") && t.Contains("PASSED") && t.Contains("Clear passed") && t.Contains("46 days ago"), "page 1.7: the countdowns, today and the passed ones");
                mw.NewCountdown.Name = "Beach on 4 July"; Ok(mw.AddCountdown() == null && c.E.D.Countdowns.Last().Name == "Beach" && c.E.D.Countdowns.Last().Date == "2027-07-04" && mw.NewCountdown.Name == "", "page 1.7: one added from its name");
                mw.NewCountdown.Name = "Beach"; Ok(mw.AddCountdown() != null && texts("countdowns").Any(x => x.StartsWith("Which day?")), "page 1.7: no day = it says so, what was typed stays"); mw.NewCountdown.Name = "";
                mw.Edit(c.E.D.Countdowns[0].Id); Ok(mw.Editing == c.E.D.Countdowns[0].Id, "page 1.7: a countdown opens its editor"); draw("countdown-edit");
                Ok(mw.SaveCountdown(c.E.D.Countdowns[0].Id) == null && c.E.D.Countdowns[0].Hour == 6 && c.E.D.Countdowns[0].Name == "Trip to Lisbon", "page 1.7: saved unchanged = unchanged");
                mw.Go("timers"); mw.Edit(MainWindow.NewSeq); draw("sequence-edit"); mw.SeqEdit.Name = "Tabata"; mw.SeqEdit.Rows[0].Length = "rubbish";
                Ok(mw.SaveSequence(null, true) != null && c.E.D.Sequences.Count == 2 && mw.Editing == MainWindow.NewSeq, "page 1.7: a bad length isn't saved, the editor stays open");
                mw.SeqEdit.Rows[0].Length = "20s"; Ok(mw.SaveSequence(null, true) == null && c.E.D.Sequences.Count == 3 && c.E.D.Sequences[2].Run != null, "page 1.7: Save and start");
                t = texts("timers"); draw("sequence-running");
                Ok(t.Contains("Work") && t.Contains("TABATA  \u00B7  ROUND 1 OF 8") && t.Any(x => x.StartsWith("Next: Rest 10 s") && x.EndsWith("4:00 left in all")) && t.Contains("Skip step"), "page 1.7: the running card - step, round, next, all that's left");
                clock.AdvanceSeconds(21); c.E.Tick(); mw.Tick(); t = Texts(mw.Content as DependencyObject);
                Ok(t.Contains("Rest") && t.Contains("0:09") && t.Any(x => x.StartsWith("Next: Work 20 s")), "page 1.7: it moves to the next step by itself");
                mw.Edit(c.E.D.Sequences[2].Id); Ok(mw.Editing == null, "page 1.7: a running one isn't edited");
                var laundry = c.E.D.Sequences[1]; c.E.SeqStop(c.E.D.Sequences[2].Id); c.E.SeqStart(laundry.Id); clock.AdvanceSeconds(2400); c.E.Tick(); t = texts("alarms");
                Ok(t.Contains("Start step") && t.Any(x => x.Contains("Ready for Dryer?")), "page 1.7: a waiting one can be started from the bar on every page");
                var mini = Texts(Cards.Mini(c.E, 85)); Ok(mini.Contains("Dryer") && mini.Contains("Ready?"), "overlay: the sequence and that it waits");
                // the tabs all fit at the narrowest, with the count on Missed and a 12-hour clock
                foreach (var h24 in new[] { true, false })
                {
                    c.S.Use24h = h24; c.E.D.Away.Clear(); Snaps.SeedAway(c); mw.Rebuild(); mw.Go("timers"); double tabs = 0, room = 0;
                    Snap.Save(mw, Path.Combine(Dir, "p17-tabs" + h24 + look + ".png"), mw.MinWidth, 0, v =>
                    {
                        var nav = Find17<StackPanel>(v).First(x => x.Children.Count == Controller.PageIds.Length - 1 && x.Orientation == Orientation.Horizontal);
                        tabs = nav.Children.Cast<FrameworkElement>().Sum(x => { x.Measure(new Size(double.PositiveInfinity, 60)); return x.DesiredSize.Width; }); room = ((Grid)nav.Parent).ColumnDefinitions[1].ActualWidth;
                    });
                    Ok(tabs > 300 && tabs + 16 <= room, "tabs: all fit with room for a longer time or count at " + mw.MinWidth + " px, " + (h24 ? "24" : "12") + "-hour clock (" + Math.Round(tabs) + " of " + Math.Round(room) + ")");
                }
                c.S.Use24h = true;
                Ok(mw.PageKey(Key.D6, ModifierKeys.Control) && mw.Page == "clocks" && mw.PageKey(Key.D7, ModifierKeys.Control) && mw.Page == "countdowns" && mw.PageKey(Key.D8, ModifierKeys.Control) && mw.Page == "missed", "keys: Ctrl+6 is still World clocks, Ctrl+7 Countdowns, Ctrl+8 Missed");
                mw.CloseForReal();
            }
            Look.IsLight = false; Snap.On = false; Program.LoadTheme(Application.Current);
        }
        static IEnumerable<TT> Find17<TT>(DependencyObject o) where TT : DependencyObject
        {
            for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(o); i++) { var ch = System.Windows.Media.VisualTreeHelper.GetChild(o, i); if (ch is TT) yield return (TT)ch; foreach (var x in Find17<TT>(ch)) yield return x; }
        }
    }
}
