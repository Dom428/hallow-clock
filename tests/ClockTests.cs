// Hallow Clock unit tests. Strict rules: HALLOW_CLOCK_TESTDIR = test mode (data in a temp folder, its own pipe and mutex, no tray,
// no toasts, no sounds, no windows on screen), a FAKE clock for every time-based check, a recording notifier instead of the screen,
// no installed Hallow app is started. Every file a test makes is deleted again by name - never a recursive delete.
//   tests\ClockTests.exe
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Media;

namespace HallowClock.Tests
{
    public static class Run
    {
        static int pass, fail;
        static void Ok(bool c, string name) { if (c) { pass++; Console.WriteLine("ok   " + name); } else { fail++; Console.WriteLine("FAIL " + name); } }
        static bool Near(double a, double b, double tol) { return Math.Abs(a - b) <= tol; }
        static string Dir;
        static TimeZoneInfo London, NewYork, Tokyo, Pacific;
        static DateTime U(int y, int mo, int d, int h, int mi) { return new DateTime(y, mo, d, h, mi, 0, DateTimeKind.Utc); }
        static DateTime L(int y, int mo, int d, int h, int mi) { return new DateTime(y, mo, d, h, mi, 0, DateTimeKind.Unspecified); }

        [STAThread]
        public static int Main(string[] args)
        {
            Dir = Path.Combine(Path.GetTempPath(), "HallowClockTest" + Process.GetCurrentProcess().Id);
            Environment.SetEnvironmentVariable("HALLOW_CLOCK_TESTDIR", Dir);
            Environment.SetEnvironmentVariable("HALLOW_SYSTEM_LIGHT", "0");
            Directory.CreateDirectory(Dir);
            try
            {
                London = TimeZoneInfo.FindSystemTimeZoneById("GMT Standard Time"); NewYork = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
                Tokyo = TimeZoneInfo.FindSystemTimeZoneById("Tokyo Standard Time"); Pacific = TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");
                Ok(Paths.TestMode && Paths.Dir == Dir && Paths.DataFile.StartsWith(Dir), "test mode is on (data in the temp folder)");
                TimerMath();
                AlarmScheduling();
                DstChanges();
                Zones();
                SleepWake();
                Snoozing();
                Parsing();
                EntryBoxes();
                Routing();
                Placement();
                Sounds();
                Persistence();
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; Program.LoadTheme(app);
                DeliverPath();
                PipeAndStatus();
                CrashScrub();
                Pages();
            }
            catch (Exception e) { fail++; Console.WriteLine("FAIL exception: " + e); }
            Family.Stopping = true;
            Cleanup();
            Console.WriteLine(pass + " passed, " + fail + " failed");
            return fail == 0 ? 0 : 1;
        }

        static ClockEngine Engine(FakeClock clock) { return new ClockEngine(clock, new ClockData(), new ClockSettings()); }

        // ---------------- timers
        static void TimerMath()
        {
            var clock = new FakeClock(U(2026, 11, 28, 12, 0), London); var e = Engine(clock);
            var t = e.AddTimer(300, "Tea", true);
            Ok(t.Running && Near(t.Remaining(clock.UtcNow), 300, 1e-6), "timer: starts with its full time");
            clock.AdvanceSeconds(100); Ok(Near(t.Remaining(clock.UtcNow), 200, 1e-6), "timer: counts down with the clock");
            e.Pause(t.Id); clock.AdvanceSeconds(1000);
            Ok(t.State == TimerStates.Paused && Near(t.Remaining(clock.UtcNow), 200, 1e-6), "timer: paused = time stands still");
            Ok(e.Tick().Count == 0, "timer: a paused timer never rings");
            e.Resume(t.Id); clock.AdvanceSeconds(50);
            Ok(t.Running && Near(t.Remaining(clock.UtcNow), 150, 1e-6), "timer: resume carries on from where it paused");
            e.PlusMinute(t.Id); Ok(Near(t.Remaining(clock.UtcNow), 210, 1e-6) && Near(t.TotalSec, 360, 1e-6), "timer: +1 min while running");
            e.Pause(t.Id); e.PlusMinute(t.Id); Ok(Near(t.Remaining(clock.UtcNow), 270, 1e-6), "timer: +1 min while paused");
            e.Resume(t.Id); clock.AdvanceSeconds(269.5); Ok(e.Tick().Count == 0, "timer: not yet at 0.5 s left");
            clock.AdvanceSeconds(1); var f = e.Tick();
            Ok(f.Count == 1 && f[0].Kind == Kinds.Timer && f[0].Title == "Tea" && t.State == TimerStates.Done && !f[0].Missed, "timer: rings once at zero (on time, not 'missed')");
            Ok(e.Tick().Count == 0, "timer: rings only once");
            e.PlusMinute(t.Id); Ok(t.Running && Near(t.Remaining(clock.UtcNow), 60, 1e-6) && e.RingingNow().Count == 0, "timer: +1 min on a finished timer runs it again and stops the ringing");
            e.ResetTimer(t.Id); Ok(t.State == TimerStates.Idle && Near(t.Remaining(clock.UtcNow), t.TotalSec, 1e-6), "timer: reset = stopped with its full time");
            var two = e.AddTimer(90, null, true); var three = e.AddTimer(30, "Eggs", true);
            clock.AdvanceSeconds(31); var g = e.Tick();
            Ok(g.Count == 1 && g[0].ItemId == three.Id && two.Running, "timers: several run side by side, each rings on its own");
            Ok(g.Count == 1 && e.Timer(two.Id).Remaining(clock.UtcNow) > 58, "timers: the others keep going");
            var unnamed = e.AddTimer(150, "  ", false); Ok(unnamed.Label == null, "timer: a blank name is no name");
            clock.AdvanceSeconds(60); g = e.Tick(); Ok(g.Count == 1 && g[0].Title == "1.5 min timer", "timer: an unnamed timer is called by its length");
            try { e.AddTimer(0, null, true); Ok(false, "timer: zero length refused"); } catch (ArgumentException) { Ok(true, "timer: zero length refused"); }
            Ok(T.Span(0) == "0:00" && T.Span(59.2) == "1:00" && T.Span(61) == "1:01" && T.Span(3723) == "1:02:03", "time text: 0:00, rounding up, 1:01, 1:02:03");
            Ok(T.Watch(62340) == "1:02.34" && T.Watch(3723450) == "1:02:03.45" && T.Watch(0) == "0:00.00", "stopwatch text: 1:02.34, 1:02:03.45");
            // the stopwatch
            var w = e.Watch; e.WatchStart(); clock.AdvanceSeconds(10.25); e.WatchLap(); clock.AdvanceSeconds(9.5); e.WatchLap();
            e.WatchStop(); clock.AdvanceSeconds(100);
            Ok(Near(w.ElapsedMs(clock.UtcNow), 19750, 0.5) && w.Laps.Count == 2 && Near(w.LapMs(0), 10250, 0.5) && Near(w.LapMs(1), 9500, 0.5), "stopwatch: laps keep their own time; stopped = time stands still");
            Ok(!e.WatchLap(), "stopwatch: no lap while stopped");
            e.WatchStart(); clock.AdvanceSeconds(0.25); Ok(Near(w.ElapsedMs(clock.UtcNow), 20000, 0.5), "stopwatch: start again carries on");
            e.WatchReset(); Ok(!w.Running && w.ElapsedMs(clock.UtcNow) == 0 && w.Laps.Count == 0, "stopwatch: reset");
        }

        // ---------------- alarms
        static void AlarmScheduling()
        {
            // Saturday 28 Nov 2026, 14:05 in London (GMT, = UTC in winter)
            var clock = new FakeClock(U(2026, 11, 28, 14, 5), London); var e = Engine(clock);
            var wd = e.AddAlarm(7, 0, Alarm.Weekdays, "Work", null);
            Ok(T.Utc(wd.NextTicks) == U(2026, 11, 30, 7, 0), "alarm: weekdays from a Saturday -> Monday 07:00");
            var we = e.AddAlarm(9, 30, Alarm.Weekend, null, null);
            Ok(T.Utc(we.NextTicks) == U(2026, 11, 29, 9, 30), "alarm: weekends from Saturday afternoon -> Sunday 09:30");
            var later = e.AddAlarm(18, 0, 0, null, null); var earlier = e.AddAlarm(8, 0, 0, null, null);
            Ok(T.Utc(later.NextTicks) == U(2026, 11, 28, 18, 0) && T.Utc(earlier.NextTicks) == U(2026, 11, 29, 8, 0), "alarm: once = later today, or tomorrow if that time has gone");
            var exact = e.AddAlarm(14, 5, 0, null, null); Ok(T.Utc(exact.NextTicks) == U(2026, 11, 29, 14, 5), "alarm: set for this very minute = tomorrow (never instantly)");
            var tue = e.AddAlarm(6, 0, 1 << (int)DayOfWeek.Tuesday, null, null); Ok(T.Utc(tue.NextTicks) == U(2026, 12, 1, 6, 0), "alarm: one weekday -> next Tuesday");
            Ok(wd.DaysText == "Weekdays" && we.DaysText == "Weekends" && later.DaysText == "Once" && tue.DaysText == "Tue" && new Alarm { Days = 0x15 }.DaysText == "Tue Thu Sun", "alarm: day names");
            Ok(e.NextAlarm() == later, "alarm: the next one to ring");
            e.D.Alarms.Clear();
            var once = e.AddAlarm(14, 10, 0, null, null);
            var daily = e.AddAlarm(14, 10, Alarm.Every, "Daily", null);
            clock.AdvanceSeconds(5 * 60); var f = e.Tick();
            Ok(f.Count == 2 && f.All(x => !x.Missed), "alarm: both ring on time");
            Ok(!once.On && once.NextTicks == 0, "alarm: a once alarm turns itself off after ringing");
            Ok(daily.On && T.Utc(daily.NextTicks) == U(2026, 11, 29, 14, 10), "alarm: a daily alarm moves on to tomorrow");
            Ok(f.Any(x => x.Title == "Alarm 14:10") && f.Any(x => x.Title == "Daily" && x.Text == "Every day"), "alarm: titles (its name, or 'Alarm 14:10')");
            e.SetAlarmOn(daily, false); Ok(daily.NextTicks == 0, "alarm: off = no next ring");
            e.SetAlarmOn(daily, true); Ok(T.Utc(daily.NextTicks) == U(2026, 11, 29, 14, 10), "alarm: back on = rescheduled from now");
            daily.Hour = 20; e.Reschedule(daily); Ok(T.Utc(daily.NextTicks) == U(2026, 11, 28, 20, 10), "alarm: an edited time is rescheduled");
            e.S.Use24h = false; Ok(e.AlarmTitle(new Alarm { Hour = 19, Minute = 5 }) == "Alarm 7:05 PM", "alarm: 12-hour titles");
        }
        static void DstChanges()
        {
            // UK 2026: clocks go forward Sun 29 Mar 01:00 GMT -> 02:00 BST; back Sun 25 Oct 02:00 BST -> 01:00 GMT
            var a = new Alarm { Hour = 1, Minute = 30, Days = Alarm.Every };
            Ok(Schedule.Next(a, U(2026, 3, 28, 12, 0), London) == U(2026, 3, 29, 1, 0), "DST spring: 01:30 doesn't exist -> rings when the clocks jump (02:00 BST = 01:00 UTC)");
            Ok(Schedule.Next(a, U(2026, 3, 29, 1, 0), London) == U(2026, 3, 30, 0, 30), "DST spring: the day after is 01:30 BST again (00:30 UTC)");
            var first = Schedule.Next(a, U(2026, 10, 24, 12, 0), London);
            Ok(first == U(2026, 10, 25, 0, 30), "DST autumn: 01:30 happens twice -> rings the first time (BST, 00:30 UTC)");
            Ok(Schedule.Next(a, first, London) == U(2026, 10, 26, 1, 30), "DST autumn: and not again an hour later - next is Monday 01:30 GMT");
            var seven = new Alarm { Hour = 7, Minute = 0, Days = Alarm.Every };
            Ok(Schedule.Next(seven, U(2026, 3, 28, 8, 0), London) == U(2026, 3, 29, 6, 0) && Schedule.Next(seven, U(2026, 3, 27, 8, 0), London) == U(2026, 3, 28, 7, 0), "DST: 07:00 stays 07:00 on the clock (06:00 UTC in summer, 07:00 in winter)");
            Ok(Schedule.Next(seven, U(2026, 10, 24, 12, 0), London) == U(2026, 10, 25, 7, 0), "DST autumn: 07:00 GMT after the change");
            // US 2026: 8 Mar 02:00 PST -> 03:00 PDT
            var us = new Alarm { Hour = 2, Minute = 30, Days = 0 };
            Ok(Schedule.Next(us, U(2026, 3, 8, 8, 0), Pacific) == U(2026, 3, 8, 10, 0), "DST US: 02:30 on spring-forward day -> 03:00 PDT (10:00 UTC)");
            // the engine across the change: a daily 07:00 alarm rings on the local clock both days
            var clock = new FakeClock(U(2026, 3, 28, 6, 0), London); var e = Engine(clock);
            var al = e.AddAlarm(7, 0, Alarm.Every, null, null);
            clock.Utc = U(2026, 3, 28, 7, 0); var f1 = e.Tick();
            clock.Utc = U(2026, 3, 29, 5, 59); var f2 = e.Tick(); clock.Utc = U(2026, 3, 29, 6, 0); var f3 = e.Tick();
            Ok(f1.Count == 1 && f2.Count == 0 && f3.Count == 1 && !f3[0].Missed, "DST: the engine rings at 07:00 GMT then 07:00 BST (an hour earlier in UTC), never twice");
        }
        static void Zones()
        {
            // London Sunday 29 Nov 2026 12:00 (UTC). An alarm on Tokyo time: Monday 08:00 JST = Sunday 23:00 UTC
            var clock = new FakeClock(U(2026, 11, 29, 12, 0), London); var e = Engine(clock);
            var tk = e.AddAlarm(8, 0, 1 << (int)DayOfWeek.Monday, "Call Kenji", "Tokyo Standard Time");
            Ok(T.Utc(tk.NextTicks) == U(2026, 11, 29, 23, 0), "zone: Monday 08:00 Tokyo time = Sunday 23:00 in London");
            var bad = e.AddAlarm(8, 0, 0, null, "Nowhere Standard Time");
            Ok(T.Utc(bad.NextTicks) == U(2026, 11, 30, 8, 0), "zone: an unknown zone falls back to this PC's");
            // the PC moves to New York: alarms on "this PC's time" follow it, the Tokyo one doesn't move
            var loc = e.AddAlarm(7, 0, Alarm.Every, null, null);
            Ok(T.Utc(loc.NextTicks) == U(2026, 11, 30, 7, 0), "zone: local 07:00 in London");
            clock.Z = NewYork; e.Rezone();
            Ok(T.Utc(loc.NextTicks) == U(2026, 11, 30, 12, 0) && T.Utc(tk.NextTicks) == U(2026, 11, 29, 23, 0), "zone: after a time zone change 07:00 is 07:00 in New York; Tokyo-time alarms stay put");
            Ok(Schedule.OffsetText(TimeSpan.FromHours(5.5)) == "UTC+05:30" && Schedule.OffsetText(TimeSpan.FromHours(-8)) == "UTC-08:00" && Schedule.OffsetText(TimeSpan.Zero) == "UTC", "zone: offset text");
            Ok(Schedule.Diff(TimeSpan.FromHours(9)) == "+9 h" && Schedule.Diff(TimeSpan.FromHours(-4.5)) == "-4 h 30 min" && Schedule.Diff(TimeSpan.Zero) == "Same time", "world clock: difference text");
            Ok(Schedule.City(Tokyo).Length > 0 && Schedule.City(NewYork) == "New York", "world clock: city names");
            Ok(e.AddClock("Tokyo Standard Time", null) && !e.AddClock("Tokyo Standard Time", null) && !e.AddClock("Not A Zone", null) && e.D.Clocks.Count == 1, "world clock: added once, unknown zones refused");
            e.RemoveClock("Tokyo Standard Time"); Ok(e.D.Clocks.Count == 0, "world clock: removed");
            Ok(TimeZoneInfo.GetSystemTimeZones().Count > 50, "world clock: Windows' own zone list (no internet)");
        }

        // ---------------- sleep / wake
        static void SleepWake()
        {
            var clock = new FakeClock(U(2026, 11, 30, 6, 0), London); var e = Engine(clock);
            var a = e.AddAlarm(7, 0, Alarm.Weekdays, "Work", null);
            var t = e.AddTimer(45 * 60, "Bread", true);
            e.Tick(); clock.Utc = U(2026, 11, 30, 6, 30); e.Tick();
            clock.Utc = U(2026, 11, 30, 8, 30);   // asleep from 06:30 to 08:30
            var f = e.Tick();
            var al = f.FirstOrDefault(x => x.Kind == Kinds.Alarm); var tm = f.FirstOrDefault(x => x.Kind == Kinds.Timer);
            Ok(f.Count == 2 && al != null && tm != null, "wake: the alarm and the timer that came due while asleep both ring once");
            Ok(al.Missed && al.MissedNote == "Missed at 07:00 while your PC was asleep", "wake: 'Missed at 07:00 while your PC was asleep'");
            Ok(tm.Missed && tm.MissedNote.StartsWith("Missed at 06:45"), "wake: the timer says when it ended");
            Ok(T.Utc(a.NextTicks) == U(2026, 12, 1, 7, 0), "wake: the alarm carries on from tomorrow");
            Ok(e.Tick().Count == 0, "wake: nothing rings twice");
            // asleep for three days: a daily alarm rings once, not three times
            var d = e.AddAlarm(9, 0, Alarm.Every, "Pills", null); e.Tick();
            clock.Utc = U(2026, 12, 3, 12, 0); f = e.Tick();
            var pills = f.Where(x => x.Title == "Pills").ToList();
            Ok(pills.Count == 1 && pills[0].Missed && pills[0].MissedNote.Contains("09:00") && T.Utc(d.NextTicks) == U(2026, 12, 4, 9, 0), "wake: 3 days asleep -> the daily alarm rings once, then carries on tomorrow");
            Ok(f.Count(x => x.Title == "Work") == 1, "wake: the weekday alarm also rings once for those days");
            // a little late (busy PC, under a minute) is not "missed"
            var soon = e.AddAlarm(12, 1, 0, null, null); clock.Utc = U(2026, 12, 3, 12, 1).AddSeconds(40); f = e.Tick();
            Ok(f.Count == 1 && !f[0].Missed, "wake: 40 s late is on time, not missed");
            // Windows said "resumed" (no big gap seen yet): the note still says asleep
            var r = e.AddReminder(clock.UtcNow.AddMinutes(1), "Stretch"); clock.AdvanceSeconds(80); e.Resumed(); f = e.Tick();
            Ok(f.Count == 1 && f[0].Kind == Kinds.Reminder && f[0].Text == "Stretch" && !f[0].Missed, "wake: a reminder due 20 s ago rings normally");
            // Hallow Clock wasn't running: a new engine on the saved data catches up with a different note
            var data = e.D; data.LastTickTicks = clock.UtcNow.Ticks;
            var late = new Alarm { Id = "a99", Hour = 13, Minute = 0, On = true, NextTicks = U(2026, 12, 3, 13, 0).Ticks }; data.Alarms.Add(late);
            clock.Utc = U(2026, 12, 3, 18, 0);
            var e2 = new ClockEngine(clock, data, new ClockSettings()); f = e2.Tick();
            Ok(f.Count == 1 && f[0].Missed && f[0].MissedNote == "Missed at 13:00 while Hallow Clock wasn't running", "restart: missed while Hallow Clock wasn't running");
            Ok(!late.On, "restart: a missed once-alarm still turns itself off");
            var y = e2.AddAlarm(17, 0, 0, null, null); y.NextTicks = U(2026, 12, 2, 17, 0).Ticks; clock.AdvanceSeconds(5); f = e2.Tick();
            Ok(f.Count == 1 && f[0].MissedNote == "Missed at 17:00 yesterday while your PC was asleep" || f.Count == 1 && f[0].MissedNote.Contains("yesterday"), "wake: 'yesterday' in the note");
            // nobody answered: it stops ringing by itself after 15 minutes
            var n0 = e2.RingingNow().Count; clock.AdvanceSeconds(16 * 60); e2.Tick();
            Ok(n0 > 0 && e2.RingingNow().Count == 0, "ringing: stops by itself after 15 minutes");
        }

        // ---------------- snooze / dismiss
        static void Snoozing()
        {
            var clock = new FakeClock(U(2026, 11, 30, 6, 59), London); var e = Engine(clock); e.S.SnoozeMinutes = 9;
            var a = e.AddAlarm(7, 0, 0, "Up", null);
            clock.Utc = U(2026, 11, 30, 7, 0); var f = e.Tick(); Ok(f.Count == 1 && !a.On, "snooze: the once alarm rang (and is off)");
            Ok(e.Snooze(f[0].Id) == 1 && e.RingingNow().Count == 0 && T.Utc(a.SnoozeTicks) == U(2026, 11, 30, 7, 9), "snooze: rings again in 9 minutes");
            clock.Utc = U(2026, 11, 30, 7, 8); Ok(e.Tick().Count == 0, "snooze: quiet until then");
            clock.Utc = U(2026, 11, 30, 7, 9); f = e.Tick(); Ok(f.Count == 1 && f[0].Text == "Snoozed alarm" && a.SnoozeTicks == 0, "snooze: a snoozed once-alarm rings again even though it's off");
            Ok(e.Dismiss(null) == 1 && e.Tick().Count == 0 && e.RingingNow().Count == 0, "dismiss: stops it for good");
            var t = e.AddTimer(60, "Tea", true); clock.AdvanceSeconds(60); f = e.Tick();
            e.Snooze(t.Id); Ok(t.Running && Near(t.Remaining(clock.UtcNow), 540, 1e-6), "snooze: a timer runs again for the snooze time");
            var r = e.AddReminder(clock.UtcNow.AddMinutes(1), "Bins"); clock.AdvanceSeconds(60); f = e.Tick();
            Ok(f.Count == 1 && e.D.Reminders.Count == 0, "reminder: rings and leaves the list");
            e.Snooze(null); Ok(e.D.Reminders.Count == 1 && e.D.Reminders[0].Text == "Bins" && e.D.Reminders[0].Id == r.Id, "snooze: a reminder comes back with its words");
            var rep = e.AddAlarm(clock.Local.Hour, clock.Local.Minute, Alarm.Every, null, null);
            Ok(rep.On, "snooze: a repeating alarm stays on");
            e.S.SnoozeMinutes = 5; clock.Utc = T.Utc(rep.NextTicks); f = e.Tick(); var due = T.Utc(rep.NextTicks);
            e.Snooze(f.First(x => x.ItemId == rep.Id).Id);
            Ok(T.Utc(rep.SnoozeTicks) == clock.UtcNow.AddMinutes(5) && T.Utc(rep.NextTicks) == due, "snooze: a repeating alarm keeps tomorrow's ring while snoozed");
            Ok(e.NextAlarm() == rep, "snooze: a snoozed alarm counts as the next one");
            Ok(e.Dismiss("nothing") == 0 && e.Snooze("nothing") == 0, "dismiss / snooze: an unknown id does nothing");
        }

        // ---------------- reminder sentences (Saturday 28 Nov 2026, 14:05)
        static void Parsing()
        {
            var now = new DateTime(2026, 11, 28, 14, 5, 0);
            Func<string, RemindResult> P = s => Remind.Parse(s, now);
            Action<string, DateTime, string> Is = (s, due, text) => { var r = P(s); Ok(r.Ok && r.Due == due && r.Text == text, "parse: \"" + s + "\" -> " + due.ToString("ddd HH:mm:ss", CultureInfo.InvariantCulture) + " \"" + text + "\"" + (r.Ok ? (r.Due == due && r.Text == text ? "" : "  (got " + r.Due.ToString("ddd d HH:mm:ss", CultureInfo.InvariantCulture) + " \"" + r.Text + "\")") : "  (" + r.Error + ")")); };
            Is("remind me in 30 min to stretch", now.AddMinutes(30), "Stretch");
            Is("in 20 min", now.AddMinutes(20), "Reminder");
            Is("in 1h30 pizza", now.AddMinutes(90), "Pizza");
            Is("in 1 hour 15 minutes check the oven", now.AddMinutes(75), "Check the oven");
            Is("20m check oven", now.AddMinutes(20), "Check oven");
            Is("in half an hour call back", now.AddMinutes(30), "Call back");
            Is("in an hour and a half leave", now.AddMinutes(90), "Leave");
            Is("in 90 seconds tea", now.AddSeconds(90), "Tea");
            Is("in 2.5 hours", now.AddMinutes(150), "Reminder");
            Is("in ten minutes", now.AddMinutes(10), "Reminder");
            Is("remind me to take 2 pills in 30 min", now.AddMinutes(30), "Take 2 pills");
            Is("at 9pm call mum", new DateTime(2026, 11, 28, 21, 0, 0), "Call mum");
            Is("call mum at 9pm", new DateTime(2026, 11, 28, 21, 0, 0), "Call mum");
            Is("Remind me to call mum at 9 PM", new DateTime(2026, 11, 28, 21, 0, 0), "Call mum");
            Is("at 9 feed the cat", new DateTime(2026, 11, 28, 21, 0, 0), "Feed the cat");
            Is("at 1pm lunch", new DateTime(2026, 11, 29, 13, 0, 0), "Lunch");
            Is("at 21:30 raid", new DateTime(2026, 11, 28, 21, 30, 0), "Raid");
            Is("at 9:45 pm", new DateTime(2026, 11, 28, 21, 45, 0), "Reminder");
            Is("tomorrow 8:00 bins out", new DateTime(2026, 11, 29, 8, 0, 0), "Bins out");
            Is("tomorrow at 8am gym", new DateTime(2026, 11, 29, 8, 0, 0), "Gym");
            Is("dentist tomorrow at 10:15", new DateTime(2026, 11, 29, 10, 15, 0), "Dentist");
            Is("tomorrow", new DateTime(2026, 11, 29, 9, 0, 0), "Reminder");
            Is("friday at 6pm pay rent", new DateTime(2026, 12, 4, 18, 0, 0), "Pay rent");
            Is("on monday 9am standup", new DateTime(2026, 11, 30, 9, 0, 0), "Standup");
            Is("saturday 10am market", new DateTime(2026, 12, 5, 10, 0, 0), "Market");
            Is("tonight at 10 check the oven", new DateTime(2026, 11, 28, 22, 0, 0), "Check the oven");
            Is("at noon lunch", new DateTime(2026, 11, 29, 12, 0, 0), "Lunch");
            Is("at midnight new patch", new DateTime(2026, 11, 29, 0, 0, 0), "New patch");
            Is("8pm stream starts", new DateTime(2026, 11, 28, 20, 0, 0), "Stream starts");
            Is("reminder: at 23:00 back up saves", new DateTime(2026, 11, 28, 23, 0, 0), "Back up saves");
            foreach (var bad in new[] { "buy milk", "", "   ", "at 25:00", "at 13pm", "at 9:75", "today at 9am", "remind me" })
            { var r = P(bad); Ok(!r.Ok && !string.IsNullOrEmpty(r.Error), "parse: \"" + bad + "\" -> a helpful error (" + r.Error + ")"); }
            var engine = Engine(new FakeClock(U(2026, 11, 28, 14, 5), London)); string err;
            var rr = engine.AddReminder("in 30 min stretch", out err);
            Ok(rr != null && T.Utc(rr.DueTicks) == U(2026, 11, 28, 14, 35) && rr.Text == "Stretch", "parse: the engine turns the sentence into a reminder (UTC)");
            Ok(engine.AddReminder("whenever", out err) == null && err != null, "parse: the engine passes the error back");
        }
        static void EntryBoxes()
        {
            Ok(Entry.Duration("25") == 1500 && Entry.Duration("2.5") == 150 && Entry.Duration("1:30") == 90 && Entry.Duration("1:02:03") == 3723, "timer box: 25, 2.5, 1:30, 1:02:03");
            Ok(Entry.Duration("1h30") == 5400 && Entry.Duration("1h 30m") == 5400 && Entry.Duration("90s") == 90 && Entry.Duration("45 sec") == 45 && Entry.Duration("2h") == 7200, "timer box: 1h30, 1h 30m, 90s, 45 sec, 2h");
            Ok(Entry.Duration("abc") == 0 && Entry.Duration("") == 0 && Entry.Duration("0") == 0 && Entry.Duration("1:75") == 0 && Entry.Duration("-5") == 0, "timer box: nonsense = 0");
            int h, m;
            Ok(Entry.ClockTime("7:30 pm", out h, out m) && h == 19 && m == 30, "alarm box: 7:30 pm");
            Ok(Entry.ClockTime("0730", out h, out m) && h == 7 && m == 30 && Entry.ClockTime("19.05", out h, out m) && h == 19 && m == 5 && Entry.ClockTime("7", out h, out m) && h == 7 && m == 0, "alarm box: 0730, 19.05, 7");
            Ok(Entry.ClockTime("12am", out h, out m) && h == 0 && Entry.ClockTime("12pm", out h, out m) && h == 12, "alarm box: 12am = 00, 12pm = 12");
            Ok(!Entry.ClockTime("25:00", out h, out m) && !Entry.ClockTime("7:61", out h, out m) && !Entry.ClockTime("13pm", out h, out m) && !Entry.ClockTime("soon", out h, out m), "alarm box: nonsense refused");
        }

        // ---------------- where alerts go
        static void Routing()
        {
            var s = new ClockSettings(); s.Fix();
            var one = Monitors.Parse("\\\\.\\DISPLAY1 0 0 2560 1440 primary");
            var two = Monitors.Parse("\\\\.\\DISPLAY1 0 0 2560 1440 primary\n\\\\.\\DISPLAY2 2560 0 1920 1080");
            var r = Router.Decide(s, false, two, null, true);
            Ok(r.Way == Way.Card && r.Monitor.Device.EndsWith("DISPLAY1") && r.Sound && r.Volume == 70 && r.Repeats == 15, "route: not gaming -> the card on the main monitor, sound repeating (60 s)");
            s.Normal = NormalStyles.Toast;
            Ok(Router.Decide(s, false, two, null, true).Way == Way.Toast, "route: not gaming + 'Windows notification' -> a toast");
            Ok(Router.Decide(s, false, two, null, false).Way == Way.Card, "route: toasts unavailable -> the card instead");
            r = Router.Decide(s, true, two, two[0], true);
            Ok(r.Way == Way.Popup && r.Monitor.Device.EndsWith("DISPLAY2"), "route: gaming on the main monitor -> the card on the other monitor (never a toast)");
            Ok(r.Sound && r.Volume == 40 && r.Repeats == 1, "route: gaming -> one quieter sound, never repeated");
            r = Router.Decide(s, true, two, two[1], true);
            Ok(r.Way == Way.Popup && r.Monitor.Primary, "route: game on the second monitor -> the card on the main one");
            r = Router.Decide(s, true, two, null, true);
            Ok(r.Way == Way.Popup && r.Monitor.Device.EndsWith("DISPLAY2"), "route: game's monitor unknown -> the main one counts as the game's");
            r = Router.Decide(s, true, one, one[0], true);
            Ok(r.Way == Way.Banner && r.Monitor == one[0] && r.Corner == Corners.TopRight, "route: one monitor -> a quiet banner, top-right of the game's screen");
            s.BannerCorner = Corners.TopLeft; Ok(Router.Decide(s, true, one, one[0], true).Corner == Corners.TopLeft, "route: the banner corner setting");
            s.GameOtherMonitor = false; Ok(Router.Decide(s, true, two, two[0], true).Way == Way.Banner, "route: 'other monitor' off -> banner even with two");
            s.GameSound = false; Ok(!Router.Decide(s, true, one, one[0], true).Sound, "route: in-game sound off -> silent");
            s.GameSound = true; s.GameVolume = 0; Ok(!Router.Decide(s, true, one, one[0], true).Sound, "route: in-game volume 0 -> silent");
            s.Sound = Tones.Silent; Ok(!Router.Decide(s, false, one, null, true).Sound, "route: sound 'Silent' -> silent everywhere");
            Ok(Router.Decide(s, false, new List<Mon>(), null, false).Way == Way.Card, "route: no monitors known -> still the card");
            Ok(Monitors.Other(two, two[0]).Device.EndsWith("DISPLAY2") && Monitors.Other(one, one[0]) == null, "monitors: 'another monitor' needs two");
            var three = Monitors.Parse("\\\\.\\DISPLAY1 0 0 2560 1440 primary\n\\\\.\\DISPLAY3 -1920 0 1920 1080\n\\\\.\\DISPLAY2 2560 0 1920 1080");
            Ok(Monitors.Other(three, three[0]).Device.EndsWith("DISPLAY2"), "monitors: with three, the lowest-numbered free one");
        }
        static void Placement()
        {
            var mons = Monitors.Parse("\\\\.\\DISPLAY1 0 0 2560 1440 primary\n\\\\.\\DISPLAY2 -1920 200 1920 1080");
            bool allClear = true, inside = true;
            foreach (var m in mons)
                foreach (var corner in Corners.All)
                    foreach (var margin in new[] { 0, 24, 160, 5000 })
                        foreach (var size in new[] { new[] { 200, 80 }, new[] { 360, 180 }, new[] { 440, 60 } })
                        {
                            var p = Monitors.Place(m, corner, size[0], size[1], margin, margin);
                            var box = new Rect(p.X, p.Y, size[0], size[1]);
                            if (box.IntersectsWith(Monitors.Centre(m))) allClear = false;
                            if (box.Left < m.X || box.Top < m.Y || box.Right > m.X + m.W || box.Bottom > m.Y + m.H) inside = false;
                        }
            Ok(allClear, "overlay / banner: never over the middle of a screen (every corner, margin and size, also a 5000 px margin)");
            Ok(inside, "overlay / banner: always inside its monitor");
            var p1 = Monitors.Place(mons[0], Corners.TopRight, 200, 80, 24, 24);
            Ok(p1.X == 2560 - 24 - 200 && p1.Y == 24, "overlay: top-right by default, 24 px in");
            var p2 = Monitors.Place(mons[0], Corners.BottomLeft, 200, 80, 24, 24);
            Ok(p2.X == 24 && p2.Y == 1440 - 48 - 24 - 80, "overlay: bottom-left sits above the taskbar (work area)");
            var p3 = Monitors.Place(mons[0], "middle", 200, 80, 24, 24);
            Ok(p3.X == p1.X && p3.Y == p1.Y, "overlay: an unknown corner (e.g. 'middle') = top-right");
            var s = new ClockSettings(); s.OverlayCorner = "centre"; s.Fix(); Ok(s.OverlayCorner == Corners.TopRight && !s.Overlay, "settings: the overlay is off by default and has no 'centre'");
        }

        // ---------------- sounds
        static void Sounds()
        {
            foreach (var t in Tones.Builtin)
            {
                var w = Tones.Make(t, 100); var q = Tones.Make(t, 25);
                Ok(w.Length > 4000 && System.Text.Encoding.ASCII.GetString(w, 0, 4) == "RIFF" && Tones.Peak(w) > 10000 && Near(Tones.Peak(q), Tones.Peak(w) / 4.0, Tones.Peak(w) * 0.02), "sound: " + t + " is a real WAV, and volume 25% is a quarter as loud");
            }
            var s = new ClockSettings(); s.Fix();
            Ok(Tones.For(s, null, 0) == null, "sound: volume 0 = nothing plays");
            s.Sound = Tones.Silent; Ok(Tones.For(s, null, 80) == null, "sound: Silent = nothing plays");
            Ok(Tones.For(s, Tones.Bell, 80) != null, "sound: an alarm's own sound wins over the default");
            var wav = Path.Combine(Dir, "my sound.wav");
            File.WriteAllBytes(wav, Tones.Wav(Enumerable.Range(0, 4410).Select(i => (short)(i % 2 == 0 ? 20000 : -20000)).ToArray(), 44100, 1));
            s.Sound = Tones.Custom; s.CustomWav = wav;
            var c = Tones.For(s, null, 50);
            Ok(c != null && Near(Tones.Peak(c), 10000, 2), "sound: your .wav plays at your volume (scaled in its samples)");
            s.CustomWav = Path.Combine(Dir, "missing.wav");
            Ok(Tones.Peak(Tones.For(s, null, 100)) == Tones.Peak(Tones.Make(Tones.Chime, 100)), "sound: a missing .wav falls back to the chime");
            var txt = Path.Combine(Dir, "not a sound.wav"); File.WriteAllText(txt, "hello");
            s.CustomWav = txt; Ok(Tones.For(s, null, 100) != null, "sound: a broken .wav falls back to the chime");
            var s2 = new ClockSettings { Sound = Tones.Custom, CustomWav = null }; s2.Fix(); Ok(s2.Sound == Tones.Chime, "settings: 'my .wav' with no file = the chime");
            var s3 = new ClockSettings { Sound = "kazoo", Volume = 300, SnoozeMinutes = 0, Presets = new List<int> { 0, 5, 5, 99999 } }; s3.Fix();
            Ok(s3.Sound == Tones.Chime && s3.Volume == 100 && s3.SnoozeMinutes == 1 && s3.Presets.SequenceEqual(new[] { 5 }), "settings: bad values are fixed");
        }

        // ---------------- saved and loaded
        static void Persistence()
        {
            var clock = new FakeClock(U(2026, 11, 28, 14, 5), London); var e = Engine(clock);
            var run = e.AddTimer(600, "Pizza", true); var paused = e.AddTimer(300, "Tea", true); clock.AdvanceSeconds(60); e.Pause(paused.Id);
            var a = e.AddAlarm(7, 0, Alarm.Weekdays, "Work", null); var tk = e.AddAlarm(8, 0, 2, "Kenji", "Tokyo Standard Time"); tk.SnoozeTicks = clock.UtcNow.AddMinutes(4).Ticks; tk.Sound = Tones.Bell;
            var r = e.AddReminder(clock.UtcNow.AddMinutes(30), "Stretch \"now\" \u2014 caf\u00E9");
            e.WatchStart(); clock.AdvanceSeconds(12); e.WatchLap(); e.AddClock("Tokyo Standard Time", "Kenji's"); e.AddClock("Eastern Standard Time", null);
            e.Tick();
            var f = Path.Combine(Dir, "clock.json");
            e.D.SaveTo(f);
            var back = ClockData.LoadFrom(f);
            Ok(back.ToJson() == e.D.ToJson(), "save / load: everything comes back exactly (timers, alarms, zones, snooze, reminders, stopwatch, clocks)");
            Ok(back.Timers.Count == 2 && back.Alarms.Count == 2 && back.Reminders.Count == 1 && back.Clocks.Count == 2 && back.Stopwatch.Laps.Count == 1 && back.Reminders[0].Text == r.Text, "save / load: counts and text (quotes, accents)");
            // a restart: the running timer kept running, and rings on time
            clock.AdvanceSeconds(600);
            var e2 = new ClockEngine(clock, back, new ClockSettings());
            var fired = e2.Tick();
            Ok(fired.Any(x => x.Title == "Pizza") && e2.Timer(paused.Id).State == TimerStates.Paused && Near(e2.Timer(paused.Id).Remaining(clock.UtcNow), 240, 1e-6), "restart: a running timer kept running (and rang), a paused one stayed paused");
            Ok(Near(e2.Watch.ElapsedMs(clock.UtcNow), 612000, 1), "restart: the stopwatch kept counting");
            var id = e2.AddTimer(60, null, false).Id; Ok(id != run.Id && id != paused.Id && int.Parse(id.Substring(1)) > 3, "restart: new ids never clash with saved ones");
            File.WriteAllText(f, "{ not json");
            var broken = ClockData.LoadFrom(f); Ok(broken.Timers.Count == 0 && broken.Alarms.Count == 0, "load: a broken file = start empty (no crash)");
            Ok(ClockData.LoadFrom(Path.Combine(Dir, "nope.json")).Alarms.Count == 0, "load: no file = start empty");
            var weird = new ClockData { Timers = null, Alarms = new List<Alarm> { new Alarm { Hour = 40, Minute = -3, Days = 0xFFF } }, Stopwatch = null }; weird.Fix();
            Ok(weird.Timers != null && weird.Stopwatch != null && weird.Alarms[0].Hour == 23 && weird.Alarms[0].Minute == 0 && weird.Alarms[0].Days == Alarm.Every, "load: bad saved values are fixed");
            // settings round trip in the test folder
            var s = ClockSettings.Load(); s.Volume = 33; s.Overlay = true; s.OverlayCorner = Corners.BottomLeft; s.Presets = new List<int> { 3, 7 }; s.Save();
            var s2 = ClockSettings.Load(); Ok(s2.Volume == 33 && s2.Overlay && s2.OverlayCorner == Corners.BottomLeft && s2.Presets.SequenceEqual(new[] { 3, 7 }), "settings: saved and loaded in the test folder");
            s2.Volume = 70; s2.Overlay = false; s2.OverlayCorner = Corners.TopRight; s2.Presets = new List<int> { 5, 10, 15, 30 }; s2.Save();
        }

        // ---------------- an alert end to end through the controller (recording notifier, fake game state, fake monitors)
        static void DeliverPath()
        {
            var clock = new FakeClock(U(2026, 11, 28, 20, 0), London);
            var rec = new RecordingNotifier();
            var c = new Controller(false, clock, rec, new ClockData());
            bool gaming = true; var mons = Monitors.Parse("\\\\.\\DISPLAY1 0 0 2560 1440 primary\n\\\\.\\DISPLAY2 2560 0 1920 1080");
            c.GamingNow = () => gaming; c.MonitorsNow = () => mons; c.GameMonitorNow = m => m[0]; c.ToastsWork = () => true;
            c.E.AddTimer(60, "Tea", true); clock.AdvanceSeconds(60); lock (c.Gate) c.E.Tick();
            Ok(rec.Shown.Count == 1 && rec.Shown[0].Item2.Way == Way.Popup && rec.Shown[0].Item2.Monitor.Device.EndsWith("DISPLAY2"), "deliver: gaming with two monitors -> the card on the other monitor");
            Ok(rec.Sounds == 1 && rec.LastRepeats == 1 && rec.LastPeak > 0 && rec.LastPeak < Tones.Peak(Tones.Make(c.S.Sound, c.S.Volume)), "deliver: one short sound, quieter than outside games");
            mons = Monitors.Parse("\\\\.\\DISPLAY1 0 0 2560 1440 primary");
            c.E.AddReminder(clock.UtcNow.AddMinutes(1), "Stretch"); clock.AdvanceSeconds(60); lock (c.Gate) c.E.Tick();
            Ok(rec.Shown.Count == 2 && rec.Shown[1].Item2.Way == Way.Banner && rec.Shown[1].Item2.Corner == Corners.TopRight, "deliver: gaming on one monitor -> the top-corner banner");
            gaming = false; c.S.Normal = NormalStyles.Toast;
            c.E.AddReminder(clock.UtcNow.AddMinutes(1), "Bins"); clock.AdvanceSeconds(60); lock (c.Gate) c.E.Tick();
            Ok(rec.Shown.Count == 3 && rec.Shown[2].Item2.Way == Way.Toast && rec.LastRepeats > 1, "deliver: after the game -> a toast with the repeating sound");
            Ok(c.Routes.Count == 3, "deliver: routes recorded");
            Ok(c.Dismiss(null) == 3 && rec.Log.Count(l => l.StartsWith("hide ")) == 3 && rec.Stops >= 1, "dismiss: the cards close and the sound stops");
            var p = new Alert { Id = "q", Kind = Kinds.Timer, Title = "X" };
            Ok(new ClockSettings().GameOtherMonitor && Router.Decide(new ClockSettings(), true, mons, null, true).Way != Way.Toast, "deliver: never a toast during a game");
        }

        // ---------------- the family pipe and status.json
        static void PipeAndStatus()
        {
            var clock = new FakeClock(U(2026, 11, 28, 14, 5), London);
            var rec = new RecordingNotifier();
            var c = new Controller(false, clock, rec, new ClockData());
            Func<string, string> C = c.Command;
            Ok(Regex.IsMatch(C("ping"), "^ok \\{\"app\":\"Clock\",\"version\":\"" + Regex.Escape(Program.Version) + "\""), "pipe: ping");
            var tr = C("timer 10 Pizza oven"); Ok(Regex.IsMatch(tr, "^ok \\{\"id\":\"t\\d+\",\"seconds\":600\\}$"), "pipe: timer 10 Pizza oven -> " + tr);
            var tid = Regex.Match(tr, "\"(t\\d+)\"").Groups[1].Value;
            Ok(c.E.Timer(tid).Label == "Pizza oven" && c.E.Timer(tid).Running, "pipe: the timer runs with its label");
            Ok(C("timer 2.5").StartsWith("ok ") && C("timer 0").StartsWith("error ") && C("timer abc").StartsWith("error ") && C("timer").StartsWith("error ") && C("timer 99999").StartsWith("error "), "pipe: timer minutes checked (2.5 ok; 0, abc, nothing, 99999 refused)");
            var rr = C("remind 30 stretch your legs"); Ok(rr == "ok {\"id\":\"r3\",\"due\":\"2026-11-28T14:35:00\"}", "pipe: remind 30 stretch -> " + rr);
            var r2 = C("remind in 20 min to drink water"); Ok(r2.Contains("2026-11-28T14:25:00"), "pipe: remind with a sentence -> " + r2);
            var r3 = C("remind tomorrow 8:00 bins"); Ok(r3.Contains("2026-11-29T08:00:00"), "pipe: remind tomorrow 8:00 -> " + r3);
            Ok(C("remind buy milk").StartsWith("error Say when"), "pipe: remind with no time -> a helpful error");
            Ok(C("remind").StartsWith("error "), "pipe: remind with nothing -> error");
            Ok(C("stopwatch start").Contains("\"running\":true"), "pipe: stopwatch start");
            clock.AdvanceSeconds(5); Ok(C("stopwatch lap").Contains("\"laps\":1"), "pipe: stopwatch lap");
            clock.AdvanceSeconds(2); var st = C("stopwatch stop"); Ok(st.Contains("\"running\":false") && st.Contains("\"ms\":7000"), "pipe: stopwatch stop -> " + st);
            Ok(C("stopwatch").Contains("\"ms\":7000") && C("stopwatch reset").Contains("\"ms\":0,\"laps\":0") && C("stopwatch lap").StartsWith("error "), "pipe: stopwatch state / reset / lap while stopped");
            Ok(C("stopwatch dance").StartsWith("error use stopwatch"), "pipe: stopwatch with a bad word");
            Ok(C("pause " + tid) == "ok" && c.E.Timer(tid).State == TimerStates.Paused, "pipe: pause <id>");
            Ok(C("pause " + tid).StartsWith("error "), "pipe: pausing a paused timer -> error");
            Ok(C("plus " + tid) == "ok" && Near(c.E.Timer(tid).Remaining(clock.UtcNow), 653, 1), "pipe: plus <id> = +1 min");
            Ok(C("resume " + tid) == "ok" && c.E.Timer(tid).Running, "pipe: resume <id>");
            Ok(C("resume t999").StartsWith("error no such"), "pipe: an unknown id -> error");
            c.E.AddAlarm(7, 0, Alarm.Weekdays, "Work secret", null);
            var list = C("list");
            Ok(list.StartsWith("ok {\"timers\":[") && list.Contains("Pizza oven") && list.Contains("Work secret") && list.Contains("stretch your legs") && list.Contains("\"stopwatch\":{"), "pipe: list has timers, alarms, reminders and the stopwatch (with labels, for Hallow Remote)");
            // status: counts only
            var status = c.StatusJson();
            Ok(!status.Contains("Pizza") && !status.Contains("Work secret") && !status.Contains("stretch") && !status.Contains("bins") && !status.Contains("water"), "status: no labels or reminder texts");
            Ok(status.Contains("\"app\":\"Clock\"") && status.Contains("\"timers\":2") && status.Contains("\"timersRunning\":2") && status.Contains("\"alarms\":1") && status.Contains("\"reminders\":3") && status.Contains("\"stopwatchRunning\":false"), "status: the counts -> " + status);
            Ok(Regex.Matches(status, "\":\"").Count <= 4, "status: only app / version / updated / look are strings");
            Ok(C("status") == "ok " + c.StatusJson() || C("status").StartsWith("ok {\"app\":\"Clock\""), "pipe: status = status.json");
            Family.WriteStatus(c.StatusJson());
            var sf = Path.Combine(Dir, "status.json"); var stxt = File.Exists(sf) ? File.ReadAllText(sf) : "";
            Ok(stxt.Contains("\"timers\":2") && !stxt.Contains("Pizza"), "status.json: written in the test folder, counts only");
            // ringing: dismiss / snooze over the pipe
            clock.Utc = U(2026, 11, 28, 14, 25).AddSeconds(30); lock (c.Gate) c.E.Tick();   // both timers and the 14:25 reminder are due
            int ringing = c.E.RingingNow().Count;
            Ok(ringing == 3, "pipe: three things ringing (2 timers + the reminder)");
            var aid = c.E.RingingNow()[0].Id;
            Ok(C("snooze " + aid) == "ok {\"snoozed\":1,\"minutes\":9}", "pipe: snooze <id>");
            Ok(C("dismiss") == "ok {\"dismissed\":2}" && c.E.RingingNow().Count == 0, "pipe: dismiss (all)");
            Ok(C("cancel " + tid) == "ok" && c.E.Timer(tid) == null, "pipe: cancel <id>");
            Ok(C("open timers") == "ok" && C("open nowhere").StartsWith("error use open [timers|alarms|stopwatch|reminders|clocks|settings]"), "pipe: open <page> (test mode shows no window)");
            var menu = C("menu");
            Ok(menu.StartsWith("ok {\"app\":\"Clock\",\"items\":[") && menu.Contains("\"timer5\"") && menu.Contains("Start the stopwatch") && menu.Contains("\"overlay\""), "pipe: menu for Hallow Hub's icon");
            int before = c.E.D.Timers.Count;
            Ok(C("invoke timer5") == "ok" && c.E.D.Timers.Count == before + 1, "pipe: invoke timer5 starts a 5 minute timer");
            Ok(C("invoke stopwatch") == "ok" && c.E.Watch.Running && C("invoke stopwatch") == "ok" && !c.E.Watch.Running, "pipe: invoke stopwatch toggles it");
            Ok(C("invoke nonsense").StartsWith("error ") && C("invoke timerX").StartsWith("error "), "pipe: invoke with a bad id");
            Ok(C("fly away") == "error unknown command" && C("") == "error no command", "pipe: unknown / empty");
            // a real pipe round trip (this test's own pipe name, never the real app's)
            var name = Family.PipeName("Clock");
            Ok(name.StartsWith("HallowFamily.Clock." + Environment.UserName + ".test"), "pipe: test mode has its own pipe name");
            Family.Serve("Clock", c.Command);
            string reply = null; for (int i = 0; i < 20 && reply == null; i++) { reply = Family.Send("Clock", "ping", 3000); if (reply == null) Thread.Sleep(100); }
            Ok(reply != null && reply.StartsWith("ok {\"app\":\"Clock\""), "pipe: a real round trip (ping)");
            var tr2 = Family.Send("Clock", "timer 3 Over the pipe", 3000);
            Ok(tr2 != null && tr2.StartsWith("ok {\"id\":\"t") && c.E.D.Timers.Any(t => t.Label == "Over the pipe"), "pipe: timer over the real pipe");
            Ok(Family.Send("Clock", "status", 3000).StartsWith("ok {\"app\":\"Clock\""), "pipe: status over the real pipe");
            c.SaveNow(); Ok(File.Exists(Paths.DataFile) && ClockData.LoadFrom(Paths.DataFile).Timers.Any(t => t.Label == "Over the pipe"), "save: clock.json in the test folder");
        }

        static void CrashScrub()
        {
            var s = Crash.NoPaths("Could not find file 'C:\\Users\\bob\\Music\\wake up.wav'. at X in D:\\src\\Hallow\\App.cs:line 4; \\\\server\\share\\x");
            Ok(!s.Contains("bob") && !s.Contains("Music") && !s.Contains("server") && s.Contains("<path>"), "crash: paths are scrubbed -> " + s);
            Ok(!Crash.NoPaths("bad file alarm.wav").Contains("alarm.wav"), "crash: sound file names are scrubbed");
        }

        // ---------------- the pages draw in dark and light (no window shown)
        static void Pages()
        {
            Snap.On = true;
            foreach (var light in new[] { false, true })
            {
                Look.IsLight = light; Accent.Hex = Accent.Own; Program.LoadTheme(Application.Current);
                var c = Snaps.Seeded(); var mw = new MainWindow(c);
                foreach (var p in Controller.PageIds)
                {
                    mw.Go(p); var file = Path.Combine(Dir, "page-" + p + (light ? "-light" : "-dark") + ".png");
                    bool ok = true; string err = null;
                    try { Snap.Save(mw, file, 1000, 0); } catch (Exception e) { ok = false; err = e.Message; }
                    Ok(ok && File.Exists(file) && new FileInfo(file).Length > 5000, "page: " + p + " draws in " + (light ? "light" : "dark") + (err != null ? " (" + err + ")" : ""));
                }
                mw.CloseForReal();
                var mini = Cards.Mini(c.E, 85); mini.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Ok(mini.DesiredSize.Width > 100 && mini.DesiredSize.Width < 400, "overlay: small (" + Math.Round(mini.DesiredSize.Width) + " px wide)");
                var banner = Cards.Banner(new Alert { Kind = Kinds.Reminder, Title = "Reminder", Text = new string('x', 400) }); banner.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Ok(banner.DesiredSize.Width <= 441 && banner.DesiredSize.Height < 80, "banner: one line even with a long reminder (" + Math.Round(banner.DesiredSize.Width) + " x " + Math.Round(banner.DesiredSize.Height) + ")");
            }
            Look.IsLight = false; Snap.On = false;
            var dark = Accent.Themed("<x c=\"#16121C\"/>"); Look.IsLight = true; var lightX = Accent.Themed("<x c=\"#16121C\"/>"); Look.IsLight = false;
            Ok(dark.Contains("#16121C") && lightX.Contains(Look.LBg), "look: the light palette swaps the dark background");
        }

        static void Cleanup()
        {
            try
            {
                foreach (var f in Directory.GetFiles(Dir)) try { File.Delete(f); } catch { }
                var cr = Path.Combine(Dir, "crashes"); if (Directory.Exists(cr)) { foreach (var f in Directory.GetFiles(cr)) try { File.Delete(f); } catch { } try { Directory.Delete(cr); } catch { } }
                Directory.Delete(Dir);
            }
            catch { }
        }
    }
}
