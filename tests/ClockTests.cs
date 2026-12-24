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
    public static partial class Run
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
                EditInPlace();
                AlarmExtras();
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; Program.LoadTheme(app);
                DeliverPath();
                PipeAndStatus();
                GentleWake();
                PipeAndOverlay12();
                CrashScrub();
                Pages();
                EditorPages();
                Pomodoro13();
                RemotePush13();
                Hotkeys13();
                Pages13();
                Dialogs131();
                Undo14();
                Parsing14();
                Pages14();
                Away15();      // 1.5
                Back15();
                Parsing15();
                Pages15();
                World16();     // 1.6
                Convert16();
                Focus16();
                Sleep16();
                SleepCtl16();
                Media16();
                Alarms16();
                Pages16();
                Countdowns17();   // 1.7
                Notices17();
                Typed17();
                Sequences17();
                Deliver17();
                Pages17();
            }
            catch (Exception e) { fail++; Console.WriteLine("FAIL exception: " + e); }
            Family.Stopping = true;
            Cleanup();
            Ok(Updater.Ver(new Version(1, 4)) == "1.4" && Updater.Ver(new Version(1, 4, 1)) == "1.4.1" && Updater.Ver(new Version(1, 4, 0)) == "1.4", "1.2.2: update prompts show the full version number (1.4 -> 1.4, 1.4.1 -> 1.4.1, 1.4.0 -> 1.4)");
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
            Ok(C("open timers") == "ok" && C("open nowhere").StartsWith("error use open [timers|alarms|stopwatch|focus|reminders|clocks|countdowns|missed|settings]"), "pipe: open <page> (test mode shows no window)");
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

        // ---------------- 1.2: edit in place (the next ring follows, and it survives a restart)
        static void EditInPlace()
        {
            // Saturday 28 Nov 2026, 14:05 in London
            var clock = new FakeClock(U(2026, 11, 28, 14, 5), London); var e = Engine(clock);
            var t = e.AddTimer(600, "Pizza", true); clock.AdvanceSeconds(100);
            Ok(e.RenameTimer(t.Id, "  Garlic bread ") && t.Label == "Garlic bread" && t.Running && Near(t.Remaining(clock.UtcNow), 500, 1e-6), "edit: rename a running timer - it keeps counting");
            Ok(e.RenameTimer(t.Id, "   ") && t.Label == null && !e.RenameTimer("t999", "x"), "edit: a blank name = no name; an unknown id does nothing");
            clock.AdvanceSeconds(500); var f = e.Tick(); Ok(f.Count == 1 && f[0].Title == "10 min timer", "edit: the ring uses the new name (here: none, so its length)");

            var a = e.AddAlarm(7, 0, Alarm.Weekdays, "Work", null); var order = e.D.Alarms.IndexOf(a); var id = a.Id;
            Ok(T.Utc(a.NextTicks) == U(2026, 11, 30, 7, 0), "edit: Work rings Monday 07:00 to begin with");
            var sp = AlarmSpec.Of(a); sp.Hour = 6; sp.Minute = 45; sp.Days = 1 << (int)DayOfWeek.Sunday; sp.Label = "Early"; sp.Zone = null; sp.Sound = Tones.Bell; sp.Ramp = true;
            Ok(e.EditAlarm(id, sp), "edit: alarm edited");
            Ok(a.Id == id && e.D.Alarms.IndexOf(a) == order && e.D.Alarms.Count == 1, "edit: same id, same place - not deleted and re-added");
            Ok(a.Hour == 6 && a.Minute == 45 && a.Label == "Early" && a.Sound == Tones.Bell && a.Ramp && T.Utc(a.NextTicks) == U(2026, 11, 29, 6, 45), "edit: new time, days, name, sound, gentle wake -> the next ring is Sunday 06:45");
            sp = AlarmSpec.Of(a); sp.Zone = "Tokyo Standard Time"; sp.Days = 1 << (int)DayOfWeek.Monday; sp.Hour = 8; sp.Minute = 0; e.EditAlarm(id, sp);
            Ok(T.Utc(a.NextTicks) == U(2026, 11, 29, 23, 0), "edit: a new zone - Monday 08:00 Tokyo time = Sunday 23:00 London");
            e.SetAlarmOn(a, false); sp = AlarmSpec.Of(a); sp.Label = "Kenji"; e.EditAlarm(id, sp);
            Ok(!a.On && a.NextTicks == 0 && a.Label == "Kenji", "edit: only the name changed -> an off alarm stays off");
            sp = AlarmSpec.Of(a); sp.Hour = 9; e.EditAlarm(id, sp);
            Ok(a.On && T.Utc(a.NextTicks) == U(2026, 11, 30, 0, 0), "edit: a new time switches it on (Monday 09:00 Tokyo)");
            a.SnoozeTicks = clock.UtcNow.AddMinutes(5).Ticks; sp = AlarmSpec.Of(a); sp.Sound = Tones.Beep; e.EditAlarm(id, sp);
            Ok(a.SnoozeTicks > 0 && a.Sound == Tones.Beep, "edit: a new sound alone keeps a snooze");
            sp = AlarmSpec.Of(a); sp.Minute = 30; e.EditAlarm(id, sp);
            Ok(a.SnoozeTicks == 0 && T.Utc(a.NextTicks) == U(2026, 11, 30, 0, 30), "edit: a new time drops the snooze and rings at the new time");
            sp = AlarmSpec.Of(a); sp.Sound = "kazoo"; e.EditAlarm(id, sp); Ok(a.Sound == null, "edit: an unknown sound = the default");
            Ok(!e.EditAlarm("a999", sp), "edit: an unknown alarm does nothing");
            // the next ring is the edited one
            var b = e.AddAlarm(14, 30, Alarm.Every, "Daily", null); sp = AlarmSpec.Of(b); sp.Hour = 14; sp.Minute = 40; sp.Label = "Tea break"; e.EditAlarm(b.Id, sp);
            clock.Utc = U(2026, 11, 28, 14, 30); Ok(e.Tick().Count(x => x.ItemId == b.Id) == 0, "edit: the old time doesn't ring");
            clock.Utc = U(2026, 11, 28, 14, 40); f = e.Tick(); Ok(f.Count(x => x.ItemId == b.Id && x.Title == "Tea break") == 1, "edit: the new time rings, with the new name");

            var r = e.AddReminder(clock.UtcNow.AddMinutes(30), "Stretch"); string err;
            Ok(e.EditReminder(r.Id, "Stretch and water", null, out err) && r.Text == "Stretch and water" && T.Utc(r.DueTicks) == U(2026, 11, 28, 15, 10), "edit: reminder words only - same time");
            Ok(e.EditReminder(r.Id, "", "at 9pm", out err) && r.Text == "Stretch and water" && T.Utc(r.DueTicks) == U(2026, 11, 28, 21, 0), "edit: reminder time only (\"at 9pm\") - same words");
            Ok(e.EditReminder(r.Id, null, "tomorrow 8:00 bins out", out err) && r.Text == "Bins out" && T.Utc(r.DueTicks) == U(2026, 11, 29, 8, 0), "edit: a time box with words sets both when the words box is blank");
            Ok(!e.EditReminder(r.Id, "x", "whenever", out err) && err != null && r.Text == "Bins out", "edit: a time it can't read -> a helpful error, nothing changed");
            Ok(!e.EditReminder("r999", "x", null, out err) && err != null, "edit: an unknown reminder -> error");
            clock.Utc = U(2026, 11, 29, 8, 0); f = e.Tick(); Ok(f.Count(x => x.Kind == Kinds.Reminder && x.Text == "Bins out") == 1, "edit: the reminder rings at its new time with its new words");

            // survives a restart
            var t2 = e.AddTimer(300, "Old", false); e.RenameTimer(t2.Id, "New");
            var c2 = e.AddAlarm(new AlarmSpec { Hour = 7, Minute = 30, EveryDays = 3, Label = "Plants", Sound = Tones.Soft, Ramp = true }); e.SkipNext(c2.Id);
            var r2 = e.AddReminder(clock.UtcNow.AddHours(2), "Before"); e.EditReminder(r2.Id, "After", "in 3 hours", out err);
            var file = Path.Combine(Dir, "edit12.json"); e.D.SaveTo(file); var back = ClockData.LoadFrom(file); File.Delete(file);
            var ba = back.Alarms.First(x => x.Id == c2.Id);
            Ok(back.Timers.First(x => x.Id == t2.Id).Label == "New" && ba.Label == "Plants" && ba.Sound == Tones.Soft && ba.Ramp && ba.EveryDays == 3 && ba.From == c2.From && ba.SkipTicks == c2.SkipTicks && ba.NextTicks == c2.NextTicks
                && back.Reminders.First(x => x.Id == r2.Id).Text == "After" && back.Reminders.First(x => x.Id == r2.Id).DueTicks == U(2026, 11, 29, 11, 0).Ticks, "edit: renamed / edited / skipping / every-N-days items survive a restart");
            // an older (1.1) clock.json without the new fields loads as before
            var old = "{\"Alarms\":[{\"Days\":62,\"Hour\":7,\"Id\":\"a1\",\"Label\":\"Work\",\"Minute\":0,\"NextTicks\":" + U(2026, 11, 30, 7, 0).Ticks + ",\"On\":true,\"SnoozeTicks\":0,\"Sound\":null,\"Zone\":null}],\"NextId\":2}";
            File.WriteAllText(file, old); var ol = ClockData.LoadFrom(file); File.Delete(file);
            Ok(ol.Alarms.Count == 1 && ol.Alarms[0].EveryDays == 0 && !ol.Alarms[0].Ramp && ol.Alarms[0].SkipTicks == 0 && ol.Alarms[0].Repeats && ol.Alarms[0].DaysText == "Weekdays", "load: a 1.1 clock.json loads (no gentle wake, no skip, by days)");
        }

        // ---------------- 1.2: duplicate, skip next, every N days, quick +5 / +10 / +15
        static void AlarmExtras()
        {
            var clock = new FakeClock(U(2026, 11, 28, 14, 5), London); var e = Engine(clock);
            var w = e.AddAlarm(new AlarmSpec { Hour = 7, Minute = 0, Days = Alarm.Weekdays, Label = "Work", Sound = Tones.Bell, Ramp = true });
            var other = e.AddAlarm(9, 0, 0, null, null);
            var d = e.DuplicateAlarm(w.Id);
            Ok(d != null && d.Id != w.Id && e.D.Alarms.IndexOf(d) == e.D.Alarms.IndexOf(w) + 1 && e.D.Alarms.Count == 3, "duplicate: a new alarm with its own id, just below the original");
            Ok(d.Label == "Work" && d.Days == Alarm.Weekdays && d.Sound == Tones.Bell && d.Ramp && d.On && d.NextTicks == w.NextTicks, "duplicate: same time, days, name, sound and gentle wake");
            var sp = AlarmSpec.Of(d); sp.Hour = 8; e.EditAlarm(d.Id, sp); Ok(w.Hour == 7 && d.Hour == 8, "duplicate: editing the copy leaves the original alone");
            Ok(e.DuplicateAlarm("a999") == null, "duplicate: an unknown id does nothing");

            // skip next: Work rings Mon 30 Nov 07:00 -> skipped, so Tue 1 Dec
            Ok(e.SkipNext(w.Id) && T.Utc(w.SkipTicks) == U(2026, 11, 30, 7, 0) && T.Utc(w.NextTicks) == U(2026, 12, 1, 7, 0), "skip: Monday's ring is skipped, the next is Tuesday");
            Ok(!e.SkipNext(w.Id), "skip: only one skip at a time");
            Ok(!e.SkipNext(other.Id), "skip: a once alarm can't skip (switch it off instead)");
            Ok(e.Unskip(w.Id) && w.SkipTicks == 0 && T.Utc(w.NextTicks) == U(2026, 11, 30, 7, 0), "skip: don't skip -> Monday again");
            e.SkipNext(w.Id);
            clock.Utc = U(2026, 11, 30, 7, 0); var f = e.Tick();
            Ok(!f.Any(x => x.ItemId == w.Id) && w.SkipTicks == 0, "skip: Monday 07:00 stays quiet (and the skip clears itself)");
            clock.Utc = U(2026, 12, 1, 7, 0); f = e.Tick();
            Ok(f.Count(x => x.ItemId == w.Id) == 1 && T.Utc(w.NextTicks) == U(2026, 12, 2, 7, 0), "skip: Tuesday rings, then it carries on as usual");
            e.SkipNext(w.Id); var sp2 = AlarmSpec.Of(w); sp2.Minute = 15; e.EditAlarm(w.Id, sp2);
            Ok(w.SkipTicks == 0 && T.Utc(w.NextTicks) == U(2026, 12, 1, 7, 15), "skip: changing the time drops the skip (07:15 is still to come today)");
            e.SkipNext(w.Id); clock.Z = NewYork; e.Rezone();
            Ok(w.SkipTicks > 0 && T.Utc(w.SkipTicks) == U(2026, 12, 1, 12, 15) && T.Utc(w.NextTicks) == U(2026, 12, 2, 12, 15), "skip: still skipping the next one after the PC changes time zone");
            clock.Z = London;

            // every N days (counted from the first day it rings)
            clock.Utc = U(2026, 11, 28, 14, 5);
            var p = e.AddAlarm(new AlarmSpec { Hour = 18, Minute = 0, EveryDays = 3, Label = "Plants" });
            Ok(p.From == "2026-11-28" && T.Utc(p.NextTicks) == U(2026, 11, 28, 18, 0) && p.DaysText == "Every 3 days" && p.Repeats, "every 3 days: starts today (18:00 is still to come)");
            var q = e.AddAlarm(new AlarmSpec { Hour = 9, Minute = 0, EveryDays = 2 });
            Ok(q.From == "2026-11-29" && T.Utc(q.NextTicks) == U(2026, 11, 29, 9, 0), "every 2 days: 09:00 has gone today -> starts tomorrow");
            var rings = new List<DateTime>();
            for (var at = U(2026, 11, 28, 18, 0); at < U(2026, 12, 12, 0, 0); at = at.AddHours(1)) { clock.Utc = at; if (e.Tick().Any(x => x.ItemId == p.Id)) rings.Add(at); }
            Ok(rings.SequenceEqual(new[] { U(2026, 11, 28, 18, 0), U(2026, 12, 1, 18, 0), U(2026, 12, 4, 18, 0), U(2026, 12, 7, 18, 0), U(2026, 12, 10, 18, 0) }), "every 3 days: rings 28 Nov, 1, 4, 7, 10 Dec (" + rings.Count + " rings)");
            // across the spring DST change: stays 07:00 on the clock, still 3 days apart
            var dc = new FakeClock(U(2026, 3, 26, 12, 0), London); var de = Engine(dc);
            var dst = de.AddAlarm(new AlarmSpec { Hour = 7, Minute = 0, EveryDays = 3 });
            Ok(dst.From == "2026-03-27" && Schedule.Next(dst, U(2026, 3, 27, 8, 0), London) == U(2026, 3, 30, 6, 0), "every 3 days: across the DST change it's 07:00 BST three days later (06:00 UTC)");
            // asleep for a week: rings once, then carries on from the right day
            clock.Utc = U(2026, 12, 12, 0, 0); e.Tick(); var nextBefore = T.Utc(p.NextTicks);
            Ok(nextBefore == U(2026, 12, 13, 18, 0), "every 3 days: the next after 10 Dec is 13 Dec");
            clock.Utc = U(2026, 12, 20, 12, 0); f = e.Tick();
            Ok(f.Count(x => x.ItemId == p.Id) == 1 && f.First(x => x.ItemId == p.Id).Missed && T.Utc(p.NextTicks) == U(2026, 12, 22, 18, 0), "every 3 days: missed while asleep rings once, then 22 Dec (still on the 3-day beat)");
            var fx = new ClockData { Alarms = new List<Alarm> { new Alarm { Id = "a1", EveryDays = 1, From = "2026-01-01" }, new Alarm { Id = "a2", EveryDays = 9999 }, new Alarm { Id = "a3", Sound = "kazoo" } } }; fx.Fix();
            Ok(fx.Alarms[0].EveryDays == 0 && fx.Alarms[0].From == null && fx.Alarms[1].EveryDays == Alarm.MaxEveryDays && fx.Alarms[2].Sound == null, "load: bad every-N / sound values are fixed");

            // quick +5 / +10 / +15
            var qc = new FakeClock(U(2026, 11, 28, 14, 5), London); var qe = Engine(qc); bool ext;
            var n1 = qe.Quick(5, out ext);
            Ok(!ext && n1.Running && Near(n1.Remaining(qc.UtcNow), 300, 1e-6) && qe.D.Timers.Count == 1, "quick: +5 with no timer running = a new 5 minute timer");
            qe.AddTimer(1200, "Long", true); qc.AdvanceSeconds(60);
            var n2 = qe.Quick(10, out ext);
            Ok(ext && n2.Id == n1.Id && Near(n1.Remaining(qc.UtcNow), 840, 1e-6) && qe.D.Timers.Count == 2, "quick: +10 goes on the timer that ends next");
            qc.AdvanceSeconds(840); qe.Tick(); Ok(qe.RingingNow().Count == 1, "quick: that timer rings");
            var n3 = qe.Quick(15, out ext);
            Ok(ext && n3.Id == n1.Id && n1.Running && Near(n1.Remaining(qc.UtcNow), 900, 1e-6) && qe.RingingNow().Count == 0, "quick: +15 on a ringing timer runs it again for 15 min and stops the ringing");
            Ok(qe.PlusMinutes(n1.Id, 5) && Near(n1.Remaining(qc.UtcNow), 1200, 1e-6) && !qe.PlusMinutes(n1.Id, 0), "plus: +N minutes on a timer (0 refused)");
        }

        // ---------------- 1.2: gentle wake, the per-alarm sound and the preview (never a sound in tests)
        static void GentleWake()
        {
            var s = new ClockSettings(); s.Fix();
            var ramp = Tones.Ramp(s, Tones.Bell, 80);
            var peaks = ramp.Select(Tones.Peak).ToList();
            Ok(ramp.Count == 8 && peaks.Zip(peaks.Skip(1), (x, y) => y > x).All(b => b), "gentle wake: 8 steps (30 s / 4 s), each louder than the last");
            Ok(Near(peaks[0], Tones.Peak(Tones.Make(Tones.Bell, 12)), peaks.Last() * 0.02) && Near(peaks.Last(), Tones.Peak(Tones.Make(Tones.Bell, 80)), peaks.Last() * 0.01), "gentle wake: from 15% up to the full volume");
            Ok(Tones.Ramp(s, Tones.Silent, 80) == null && Tones.Ramp(s, null, 0) == null, "gentle wake: silent stays silent");
            Ok(!new Alarm().Ramp && !new AlarmSpec().Ramp, "gentle wake: off by default");

            var clock = new FakeClock(U(2026, 11, 28, 20, 0), London); var rec = new RecordingNotifier();
            var c = new Controller(false, clock, rec, new ClockData());
            bool gaming = false; var one = Monitors.Parse("\\\\.\\DISPLAY1 0 0 2560 1440 primary");
            c.GamingNow = () => gaming; c.MonitorsNow = () => one; c.GameMonitorNow = m => m[0]; c.ToastsWork = () => false;
            var a = c.E.AddAlarm(new AlarmSpec { Hour = 20, Minute = 1, Days = Alarm.Every, Sound = Tones.Bell, Ramp = true });
            clock.Utc = U(2026, 11, 28, 20, 1); lock (c.Gate) c.E.Tick();
            var r = c.Routes.Last();
            Ok(r.Ramp && rec.LastSeries != null && rec.LastSeries.Count == 8 && rec.LastSeries[0] < rec.LastSeries[7] && rec.LastRepeats == 15, "gentle wake: outside games the alarm's sound builds up (recorded, not played)");
            Ok(rec.LastPeak == Tones.Peak(Tones.Make(Tones.Bell, c.S.Volume)), "gentle wake: it ends at the alarm volume, with the alarm's own sound");
            c.Dismiss(null); gaming = true;
            clock.Utc = U(2026, 11, 29, 20, 1); lock (c.Gate) c.E.Tick();
            Ok(!c.Routes.Last().Ramp && rec.LastSeries == null && rec.LastRepeats == 1, "gentle wake: never in a game - one short sound as always");
            c.Dismiss(null); gaming = false;
            var plain = c.E.AddAlarm(new AlarmSpec { Hour = 20, Minute = 5, Sound = Tones.Beep }); c.S.Sound = Tones.Silent;
            clock.Utc = U(2026, 11, 29, 20, 5); var before = rec.Sounds; lock (c.Gate) c.E.Tick();
            Ok(rec.Sounds == before + 1 && rec.LastSeries == null && rec.LastPeak == Tones.Peak(Tones.Make(Tones.Beep, c.S.Volume)), "alarm sound: its own sound plays even when the default is Silent");
            c.Dismiss(null); c.S.Sound = Tones.Chime; c.E.SetAlarmOn(a, false);
            c.E.SetAlarmSound(plain.Id, Tones.Silent); c.E.SetAlarmOn(plain, true); clock.Utc = U(2026, 11, 30, 20, 5); before = rec.Sounds; lock (c.Gate) c.E.Tick();
            Ok(rec.Sounds == before && !c.Routes.Last().Sound, "alarm sound: an alarm set to Silent rings without a sound");
            c.Dismiss(null);
            before = rec.Sounds; var pv = c.Previews;
            Ok(!c.Preview(Tones.Bell, 80) && !c.Preview(null, 80) && c.Previews == pv + 2 && rec.Sounds == before, "preview: a no-op in tests (asked for twice, nothing played)");
        }

        // ---------------- 1.2: pipe commands, the tray's quick items and status.json for Hallow Overlay
        static void PipeAndOverlay12()
        {
            var clock = new FakeClock(U(2026, 11, 28, 14, 5), London); var rec = new RecordingNotifier();
            var c = new Controller(false, clock, rec, new ClockData());
            Func<string, string> C = c.Command;
            var q = C("quick 5"); Ok(Regex.IsMatch(q, "^ok \\{\"id\":\"t\\d+\",\"extended\":false,\"seconds\":300\\}$"), "pipe: quick 5 with no timer -> a new timer: " + q);
            var tid = Regex.Match(q, "\"(t\\d+)\"").Groups[1].Value;
            q = C("quick 10"); Ok(q.Contains("\"extended\":true") && q.Contains("\"seconds\":900") && c.E.D.Timers.Count == 1, "pipe: quick 10 -> +10 min on that timer: " + q);
            Ok(C("quick").StartsWith("error ") && C("quick 0").StartsWith("error ") && C("quick lots").StartsWith("error "), "pipe: quick needs minutes");
            Ok(C("plus " + tid + " 5") == "ok" && Near(c.E.Timer(tid).Remaining(clock.UtcNow), 1200, 1e-6) && C("plus " + tid + " zero").StartsWith("error "), "pipe: plus <id> 5");
            Ok(C("plus " + tid) == "ok" && Near(c.E.Timer(tid).Remaining(clock.UtcNow), 1260, 1e-6), "pipe: plus <id> is still +1 min");
            Ok(C("rename " + tid + " Lasagne") == "ok" && c.E.Timer(tid).Label == "Lasagne", "pipe: rename a timer");
            var a = c.E.AddAlarm(7, 0, Alarm.Weekdays, "Work", null);
            Ok(C("rename " + a.Id + " Office") == "ok" && a.Label == "Office" && T.Utc(a.NextTicks) == U(2026, 11, 30, 7, 0), "pipe: rename an alarm (its schedule stays)");
            var rr = C("remind 30 stretch"); var rid = Regex.Match(rr, "\"(r\\d+)\"").Groups[1].Value;
            Ok(C("rename " + rid + " stretch your legs") == "ok" && c.E.ReminderById(rid).Text == "stretch your legs" && C("rename " + rid).StartsWith("error "), "pipe: rename a reminder's words (blank refused)");
            Ok(C("rename x9 hello").StartsWith("error no such"), "pipe: rename an unknown id");
            var sk = C("skip " + a.Id); Ok(sk == "ok {\"next\":\"2026-12-01T07:00:00\"}", "pipe: skip -> next is Tuesday: " + sk);
            Ok(C("skip " + a.Id).StartsWith("error ") && C("unskip " + a.Id) == "ok {\"next\":\"2026-11-30T07:00:00\"}", "pipe: skip twice refused; unskip puts Monday back");
            var du = C("duplicate " + a.Id); Ok(Regex.IsMatch(du, "^ok \\{\"id\":\"a\\d+\"\\}$") && c.E.D.Alarms.Count == 2, "pipe: duplicate -> " + du);
            Ok(C("sound " + a.Id + " bell") == "ok" && a.Sound == Tones.Bell && C("sound " + a.Id + " default") == "ok" && a.Sound == null && C("sound " + a.Id + " kazoo").StartsWith("error use sound") && C("sound a999 bell") == "error no such alarm", "pipe: sound <id> <tone|default>");
            c.E.SetAlarmSound(a.Id, Tones.Soft); c.E.SkipNext(a.Id);
            var list = C("list");
            Ok(list.Contains("\"sound\":\"soft\"") && list.Contains("\"ramp\":false") && list.Contains("\"everyDays\":0") && list.Contains("\"skipping\":\"2026-11-30T07:00:00\""), "pipe: list has each alarm's sound, gentle wake, every-N and skip");
            // the tray / Hub menu: quick items
            var menu = C("menu");
            Ok(menu.Contains("\"quick5\"") && menu.Contains("\"quick10\"") && menu.Contains("\"quick15\"") && menu.Contains("+5 min on the next timer"), "menu: +5 / +10 / +15 (on the next timer while one runs)");
            Ok(C("invoke quick15") == "ok" && Near(c.E.Timer(tid).Remaining(clock.UtcNow), 2160, 1e-6), "invoke quick15: +15 min on the running timer");
            Ok(C("invoke quickX").StartsWith("error "), "invoke: a bad quick id");
            // status.json for Hallow Overlay: numbers only, a countdown it can run between writes
            var st = c.StatusJson();
            var endMs = ClockEngine.UnixMs(T.Utc(c.E.Timer(tid).EndTicks));
            Ok(st.Contains("\"nextTimerSeconds\":2160") && st.Contains("\"nextTimerEndsUnixMs\":" + endMs) && st.Contains("\"nextTimerTotalSeconds\":") && st.Contains("\"timersPaused\":0") && st.Contains("\"ringingTimers\":0"), "status: the next timer's end (Unix ms) and length for Hallow Overlay -> " + st);
            Ok(endMs == (long)(U(2026, 11, 28, 14, 41) - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds, "status: nextTimerEndsUnixMs is UTC (14:41:00)");
            Ok(st.Contains("\"nextAlarmUnixMs\":") && !st.Contains("Lasagne") && !st.Contains("Office") && !st.Contains("stretch") && Regex.Matches(st, "\":\"").Count <= 4, "status: still no labels, still only app / version / updated / look as strings");
            c.E.Pause(tid); st = c.StatusJson();
            Ok(st.Contains("\"nextTimerEndsUnixMs\":null") && st.Contains("\"timersPaused\":1") && st.Contains("\"nextTimerSeconds\":null"), "status: a paused timer isn't counted down (Overlay hides the line)");
            c.E.Resume(tid); clock.Utc = T.Utc(c.E.Timer(tid).EndTicks); lock (c.Gate) c.E.Tick(); st = c.StatusJson();
            Ok(st.Contains("\"ringingTimers\":1") && st.Contains("\"ringing\":2"), "status: a ringing timer is counted apart from the reminder ringing with it (Overlay can say \"time's up\")");
            Ok(Regex.IsMatch(C("ping"), "\"version\":\"" + Regex.Escape(Program.Version) + "\""), "pipe: ping says " + Program.Version);
            Ok(MainWindow.PoweredBy.Any(l => l.Contains("GitHub releases")) && MainWindow.PoweredBy.Any(l => l.Contains("Font Awesome Free") && l.Contains("FontAwesome-LICENSE.txt")), "about: what powers Hallow Clock credits the update source and the icons");   // 1.2.1
        }

        // ---------------- 1.2: the editors draw in dark and light, full width and narrow
        static void EditorPages()
        {
            Snap.On = true;
            foreach (var light in new[] { false, true })
            {
                Look.IsLight = light; Accent.Hex = Accent.Own; Program.LoadTheme(Application.Current);
                var c = Snaps.Seeded(); var mw = new MainWindow(c);
                var targets = new[] { Tuple.Create("alarms", c.E.D.Alarms[0].Id), Tuple.Create("alarms", c.E.D.Alarms.First(x => x.EveryDays >= 2).Id), Tuple.Create("timers", c.E.D.Timers[1].Id), Tuple.Create("reminders", c.E.D.Reminders[0].Id) };
                foreach (var tg in targets)
                    foreach (var w in new[] { 1000.0, mw.MinWidth })
                    {
                        mw.Go(tg.Item1); mw.Edit(tg.Item2);
                        var file = Path.Combine(Dir, "edit-" + tg.Item2 + "-" + w + (light ? "-light" : "-dark") + ".png");
                        bool ok = true; string err = null;
                        try { Snap.Save(mw, file, w, 0); } catch (Exception e) { ok = false; err = e.Message; }
                        Ok(ok && mw.Editing == tg.Item2 && File.Exists(file) && new FileInfo(file).Length > 5000, "page: the " + tg.Item1 + " editor (" + tg.Item2 + ") draws at " + w + " px in " + (light ? "light" : "dark") + (err != null ? " (" + err + ")" : ""));
                    }
                mw.Go("timers"); Ok(mw.Editing == null, "page: going to another page closes the editor");
                mw.Edit(c.E.D.Alarms[0].Id); mw.StopEditing(); Ok(mw.Editing == null, "page: cancel closes the editor, nothing changed");
                Ok(c.Previews == 0, "page: drawing the sound picker plays nothing");
                mw.CloseForReal();
            }
            Look.IsLight = false; Snap.On = false;
            Ok(Icons.Has("pen") && Icons.Has("ellipsis") && Icons.Has("clone") && Icons.Has("forward-step") && Icons.Has("volume-low") && Icons.ForLabel("Edit") == "pen" && Icons.ForLabel("More") == "ellipsis", "icons: edit / more / duplicate / skip / preview");
        }

        // ---------------- 1.3: the pomodoro (built on timers; fake clock)
        static void Pomodoro13()
        {
            var clock = new FakeClock(U(2026, 11, 30, 9, 0), London); var e = Engine(clock);
            e.S.PomoFocus = 25; e.S.PomoShort = 5; e.S.PomoLong = 15; e.S.PomoRounds = 2;
            Ok(!e.Pomodoro.On && e.StatusNumbers()["pomodoroOn"].Equals(false), "pomodoro: off until started");
            var t = e.StartPomodoro();
            Ok(e.Pomodoro.On && t.Running && t.Label == "Focus 1 of 2" && Near(t.Remaining(clock.UtcNow), 1500, 1e-6) && e.D.Timers.Count == 1, "pomodoro: start = a running 25 min timer called \"Focus 1 of 2\"");
            clock.AdvanceSeconds(1500); var f = e.Tick();
            var b1 = e.Timer(e.Pomodoro.TimerId);
            Ok(f.Count == 1 && f[0].Kind == Kinds.Timer && f[0].Title == "Focus 1 of 2 done" && f[0].Text == "Short break - 5 min, started", "pomodoro: focus ends -> rings \"Focus 1 of 2 done\" / \"Short break - 5 min, started\": " + (f.Count > 0 ? f[0].Title + " / " + f[0].Text : "none"));
            Ok(b1 != null && b1.Running && b1.Label == "Short break" && Near(b1.Remaining(clock.UtcNow), 300, 1e-6) && e.D.Timers.Count == 1 && e.Timer(t.Id) == null, "pomodoro: the short break replaces the focus timer (one timer, 5 min, running)");
            Ok(e.Pomodoro.Break && (bool)e.StatusNumbers()["pomodoroBreak"] && (int)e.StatusNumbers()["pomodoroRound"] == 1, "pomodoro: status says break, round 1");
            clock.AdvanceSeconds(300); f = e.Tick(); var t2 = e.Timer(e.Pomodoro.TimerId);
            Ok(f.Count == 1 && f[0].Title == "Short break done" && t2.Label == "Focus 2 of 2" && t2.Running && Near(t2.TotalSec, 1500, 1e-6), "pomodoro: the break ends -> focus round 2");
            clock.AdvanceSeconds(1500); f = e.Tick(); var lb = e.Timer(e.Pomodoro.TimerId);
            Ok(f.Count == 1 && lb.Label == "Long break" && Near(lb.TotalSec, 900, 1e-6) && e.Pomodoro.Phase == Phases.Long, "pomodoro: after the last round -> the 15 min long break");
            clock.AdvanceSeconds(900); f = e.Tick();
            Ok(f.Count == 1 && e.Timer(e.Pomodoro.TimerId).Label == "Focus 1 of 2" && e.Pomodoro.Round == 1, "pomodoro: after the long break -> round 1 again");
            // Next part (skip), and pause works on its timer like on any other
            var cur = e.Timer(e.Pomodoro.TimerId); e.Pause(cur.Id); clock.AdvanceSeconds(3000);
            Ok(e.Tick().Count == 0 && cur.State == TimerStates.Paused, "pomodoro: its timer pauses like any timer (nothing rings while paused)");
            var sk = e.NextPomodoro(true);
            Ok(sk.Label == "Short break" && sk.Running && e.D.Timers.Count == 1, "pomodoro: Next part skips to the break");
            // not starting by itself
            e.S.PomoAuto = false; clock.AdvanceSeconds(300); f = e.Tick(); var w = e.Timer(e.Pomodoro.TimerId);
            Ok(f.Count == 1 && f[0].Text == "Focus 2 of 2 next - press Start" && w.State == TimerStates.Idle && w.Label == "Focus 2 of 2", "pomodoro: auto off -> the next part waits for Start");
            clock.AdvanceSeconds(5000); Ok(e.Tick().Count == 0, "pomodoro: ...and doesn't ring while it waits");
            // other timers are left alone
            var pizza = e.AddTimer(600, "Pizza", true); clock.AdvanceSeconds(600); f = e.Tick();
            Ok(f.Count == 1 && f[0].Title == "Pizza" && e.Pomodoro.On && e.Timer(e.Pomodoro.TimerId).State == TimerStates.Idle, "pomodoro: an ordinary timer still rings as before, the pomodoro untouched");
            // stop / remove its timer
            var pid = e.Pomodoro.TimerId;
            Ok(e.StopPomodoro() && !e.Pomodoro.On && e.Timer(pid) == null && e.Timer(pizza.Id) != null && !e.StopPomodoro(), "pomodoro: Stop removes only its own timer");
            e.StartPomodoro(); Ok(e.Cancel(e.Pomodoro.TimerId) && !e.Pomodoro.On, "pomodoro: removing its timer (x) stops it");
            // saved and loaded; an older clock.json (no Pomodoro) loads as off
            e.StartPomodoro(); e.NextPomodoro(true);
            var file = Path.Combine(Dir, "pomo.json"); e.D.SaveTo(file); var back = ClockData.LoadFrom(file);
            Ok(back.Pomodoro.On && back.Pomodoro.Phase == Phases.Short && back.Pomodoro.TimerId == e.Pomodoro.TimerId && back.Timers.Any(x => x.Id == back.Pomodoro.TimerId), "pomodoro: survives a restart");
            File.WriteAllText(file, "{\"Timers\":[],\"Alarms\":[],\"Reminders\":[],\"NextId\":4}");
            var old = ClockData.LoadFrom(file);
            Ok(old.Pomodoro != null && !old.Pomodoro.On && old.Pomodoro.Phase == Phases.Focus, "pomodoro: a 1.2 clock.json loads with it off");
            File.WriteAllText(file, "{\"Timers\":[],\"Pomodoro\":{\"On\":true,\"Phase\":\"short\",\"Round\":2,\"TimerId\":\"t99\"}}");
            Ok(!ClockData.LoadFrom(file).Pomodoro.On, "pomodoro: a pomodoro whose timer is gone loads as off");
            File.Delete(file);
            // settings: 1.2 settings files get the 1.3 defaults; nonsense is clamped
            var sf = Path.Combine(Dir, "settings.json");
            File.WriteAllText(sf, "{\"Sound\":\"bell\",\"Volume\":55}");
            var s12 = ClockSettings.Load();
            Ok(s12.Volume == 55 && s12.TellRemote && s12.PomoFocus == 25 && s12.PomoShort == 5 && s12.PomoLong == 15 && s12.PomoRounds == 4 && s12.PomoAuto && !s12.Hotkeys && s12.HotkeyDismiss == "D" && s12.HotkeySnooze == "S", "settings: a 1.2 file loads with the 1.3 defaults (Tell Remote on, 25/5/15 x4, hotkeys OFF)");
            File.WriteAllText(sf, "{\"PomoFocus\":0,\"PomoShort\":999,\"PomoRounds\":-3,\"HotkeyDismiss\":\"Q\",\"HotkeySnooze\":\"D\",\"Hotkeys\":true}");
            var bad = ClockSettings.Load();
            Ok(bad.PomoFocus == 1 && bad.PomoShort == 60 && bad.PomoRounds == 1 && bad.HotkeyDismiss == "D" && bad.HotkeySnooze == "S", "settings: pomodoro numbers clamped; an unknown key -> D; never the same combo twice");
            File.Delete(sf);
            // the pipe and the menu
            var c = new Controller(false, new FakeClock(U(2026, 11, 30, 9, 0), London), new RecordingNotifier(), new ClockData());
            c.RemotePush = l => null;
            Func<string, string> C = c.Command;
            Ok(C("pomodoro").StartsWith("ok {\"on\":false") && C("pomodoro next").StartsWith("error ") && C("pomodoro stop").StartsWith("error ") && C("pomodoro dance").StartsWith("error use pomodoro"), "pipe: pomodoro status / next and stop while off / a bad word");
            var ps = C("pomodoro start");
            Ok(ps.StartsWith("ok {\"on\":true,\"phase\":\"focus\",\"round\":1,\"rounds\":4,\"id\":\"t") && ps.Contains("\"seconds\":1500"), "pipe: pomodoro start -> " + ps);
            Ok(C("pomodoro next").Contains("\"phase\":\"short\"") && C("list").Contains("\"pomodoro\":{\"on\":true,\"phase\":\"short\""), "pipe: pomodoro next; list has the pomodoro");
            var st = c.StatusJson();
            Ok(st.Contains("\"pomodoroOn\":true") && st.Contains("\"pomodoroRound\":1") && st.Contains("\"pomodoroBreak\":true") && st.Contains("\"pomodoroRounds\":4") && Regex.Matches(st, "\":\"").Count <= 4, "status: pomodoroOn / Round / Rounds / Break - numbers and yes / no only");
            var menu = C("menu");
            Ok(menu.Contains("\"pomodoro\"") && menu.Contains("Stop the pomodoro") && C("invoke pomodoro") == "ok" && !c.E.Pomodoro.On && C("menu").Contains("Start a pomodoro") && C("invoke pomodoro") == "ok" && c.E.Pomodoro.On, "menu: Start a pomodoro / Stop the pomodoro (tray and Hallow Hub's icon)");
            Ok(C("pomodoro stop").Contains("\"on\":false") && c.E.D.Timers.Count == 0, "pipe: pomodoro stop");
        }

        // ---------------- 1.3: something rings -> one line to Hallow Remote (a recording stand-in; never the real Remote)
        static void RemotePush13()
        {
            Ok(Family.PipeName("Remote") == "HallowFamily.Remote." + Environment.UserName + ".test" && Family.PipeName("Hub").EndsWith(".test"), "pipe: in test mode the other apps' pipes are the family's .test ones (never the real Remote / Hub)");
            var clock = new FakeClock(U(2026, 11, 30, 9, 0), London); var rec = new RecordingNotifier();
            var c = new Controller(false, clock, rec, new ClockData());
            var sent = new List<string>(); c.RemotePush = l => { lock (sent) sent.Add(l); return "ok {\"phones\":1}"; };
            Func<int, bool> wait = n => { for (int i = 0; i < 100; i++) { lock (sent) if (sent.Count >= n) return true; Thread.Sleep(20); } return false; };
            c.E.AddReminder(clock.UtcNow.AddMinutes(1), "Stretch your secret legs"); clock.AdvanceSeconds(60); lock (c.Gate) c.E.Tick();
            Ok(wait(1), "remote: a ring sends one line to Hallow Remote");
            string line; lock (sent) line = sent[0];
            Ok(line.StartsWith("clock-ring {") && line.Contains("\"kind\":\"reminder\"") && line.Contains("\"title\":\"Reminder\"") && line.Contains("\"text\":\"Stretch your secret legs\"") && line.Contains("\"missed\":false"), "remote: clock-ring {kind, title, text, missed} -> " + line);
            Ok(line.IndexOf('\n') < 0 && Controller.RemoteLine(new Alert { Kind = Kinds.Timer, Title = "a\nb", Text = "x" }).IndexOf('\n') < 0, "remote: always one line");
            for (int i = 0; i < 50 && c.LastPush == null; i++) Thread.Sleep(20);
            Ok(c.LastPush == "ok", "remote: the reply is noted (ok)");
            var log = Path.Combine(Dir, "notice.log"); var logText = File.Exists(log) ? File.ReadAllText(log) : "";
            Ok(!logText.Contains("secret") && !logText.Contains("Stretch"), "remote: the reminder's words never go into the log");
            // missed while asleep: the note goes along
            c.E.AddAlarm(9, 5, 0, "Work", null); clock.AdvanceSeconds(3600); lock (c.Gate) { c.E.Resumed(); c.E.Tick(); }
            Ok(wait(2), "remote: a missed alarm is sent too");
            lock (sent) line = sent[1];
            Ok(line.Contains("\"kind\":\"alarm\"") && line.Contains("\"missed\":true") && line.Contains("Missed at 09:05"), "remote: ...with missed and its note -> " + line);
            // switched off in Settings: nothing is sent
            c.S.TellRemote = false; c.E.AddTimer(30, "Tea", true); clock.AdvanceSeconds(30); lock (c.Gate) c.E.Tick(); Thread.Sleep(300);
            lock (sent) Ok(sent.Count == 2, "remote: Tell Hallow Remote off -> nothing sent");
            // Remote not running / refusing: the alert still shows as usual
            c.S.TellRemote = true; c.LastPush = null; c.RemotePush = l => null;
            int shown = rec.Shown.Count; c.E.AddTimer(30, "Eggs", true); clock.AdvanceSeconds(30); lock (c.Gate) c.E.Tick();
            for (int i = 0; i < 50 && c.LastPush == null; i++) Thread.Sleep(20);
            Ok(rec.Shown.Count == shown + 1 && c.LastPush == "not running", "remote: Hallow Remote not running -> the alert shows as always (noted: not running)");
            c.LastPush = null; c.RemotePush = l => "error Notices on the phone are off"; c.E.AddTimer(30, "Rice", true); clock.AdvanceSeconds(30); lock (c.Gate) c.E.Tick();
            for (int i = 0; i < 50 && c.LastPush == null; i++) Thread.Sleep(20);
            Ok(c.LastPush == "error", "remote: Remote refusing (its switches) -> noted as error, nothing else");
            Ok(c.StatusJson().Contains("\"tellRemote\":true"), "status: tellRemote");
            // --snap never sends
            var snap = new Controller(true, new FakeClock(U(2026, 11, 30, 9, 0), London), new RecordingNotifier(), new ClockData());
            int snapSent = 0; snap.RemotePush = l => { snapSent++; return "ok"; };
            snap.E.AddTimer(30, "x", true); ((FakeClock)snap.E.Clock).AdvanceSeconds(30); snap.E.Tick(); Thread.Sleep(200);
            Ok(snapSent == 0, "remote: --snap never sends anything");
        }

        // ---------------- 1.3: hotkeys while gaming - a recording stand-in only, never a real RegisterHotKey
        static void Hotkeys13()
        {
            Ok(!new ClockSettings().Hotkeys, "hotkeys: off by default");
            Ok(GameKeys.Mods == (GameKeys.ModCtrl | GameKeys.ModAlt | GameKeys.ModShift) && GameKeys.Keys.All(k => GameKeys.Vk(k) != 0) && GameKeys.Vk("D") == 0x44 && GameKeys.Vk("F10") == 0x79 && GameKeys.Vk("") == 0, "hotkeys: always Ctrl+Alt+Shift + a listed key (D = 0x44, F10 = 0x79)");
            Ok(GameKeys.Text("D") == "Ctrl+Alt+Shift+D" && GameKeys.Text("") == "Off" && GameKeys.Valid("f9", "D") == "F9" && GameKeys.Valid("Q", "D") == "D" && GameKeys.Valid("", "D") == "", "hotkeys: names and the key check");
            var clock = new FakeClock(U(2026, 11, 30, 20, 0), London); var rec = new RecordingNotifier();
            var c = new Controller(false, clock, rec, new ClockData()); c.RemotePush = l => null;
            c.ApplyKeys();
            Ok(c.FakeKeys == null && !c.Keys.On, "hotkeys: switch off -> nothing registered (not even a stand-in window)");
            c.S.Hotkeys = true; c.ApplyKeys();
            var fk = c.FakeKeys;
            Ok(fk != null && fk.Live.Count == 2 && fk.Live[GameKeys.DismissId] == 0x44 && fk.Live[GameKeys.SnoozeId] == 0x53 && fk.Log.All(l => !l.StartsWith("register ") || l.Contains(" " + (GameKeys.Mods | GameKeys.ModNoRepeat) + " ")), "hotkeys: on -> Ctrl+Alt+Shift+D and +S (no auto-repeat), on the stand-in");
            Ok(c.StatusJson().Contains("\"hotkeys\":true") && c.Keys.Registered.SequenceEqual(new[] { "Ctrl+Alt+Shift+D", "Ctrl+Alt+Shift+S" }), "status: hotkeys true");
            // pressing them while something rings (the game case: a banner on one monitor)
            c.GamingNow = () => true;
            c.E.AddTimer(60, "Tea", true); clock.AdvanceSeconds(60); lock (c.Gate) c.E.Tick();
            Ok(c.E.RingingNow().Count == 1 && rec.Shown.Last().Item2.Way == Way.Banner, "hotkeys: something rings during a game (the banner)");
            fk.Press(GameKeys.SnoozeId);
            Ok(c.E.RingingNow().Count == 0 && c.KeyAnswers == 1 && c.E.D.Timers[0].Running && Near(c.E.D.Timers[0].Remaining(clock.UtcNow), c.S.SnoozeMinutes * 60, 1e-6), "hotkeys: the snooze combo snoozes it (rings again in " + c.S.SnoozeMinutes + " min)");
            clock.AdvanceSeconds(c.S.SnoozeMinutes * 60); lock (c.Gate) c.E.Tick();
            fk.Press(GameKeys.DismissId);
            Ok(c.E.RingingNow().Count == 0 && c.KeyAnswers == 2 && rec.Log.Count(l => l.StartsWith("hide ")) >= 2, "hotkeys: the dismiss combo dismisses (the banner goes)");
            fk.Press(GameKeys.DismissId);
            Ok(c.KeyAnswers == 2, "hotkeys: nothing ringing -> a press does nothing");
            // another app has the combo: said in words, the other one still works
            c.S.HotkeySnooze = "F10"; fk.TakenVks.Add(GameKeys.Vk("F10")); var prob = c.Keys.Apply(c.S);
            Ok(prob != null && prob.Contains("Ctrl+Alt+Shift+F10") && prob.Contains("another app") && fk.Live.ContainsKey(GameKeys.DismissId) && !fk.Live.ContainsKey(GameKeys.SnoozeId), "hotkeys: a combo another app holds -> \"" + prob + "\"; dismiss still registered");
            c.S.HotkeySnooze = "X"; Ok(c.Keys.Apply(c.S) == null && fk.Live[GameKeys.SnoozeId] == 0x58, "hotkeys: another key -> registered");
            c.S.HotkeyDismiss = ""; c.Keys.Apply(c.S); Ok(!fk.Live.ContainsKey(GameKeys.DismissId) && fk.Live.ContainsKey(GameKeys.SnoozeId), "hotkeys: one set to Off is unregistered");
            c.S.Hotkeys = false; c.ApplyKeys();
            Ok(fk.Live.Count == 0 && !c.Keys.On && c.StatusJson().Contains("\"hotkeys\":false"), "hotkeys: switch off -> everything unregistered at once");
            c.S.Hotkeys = true; c.S.HotkeyDismiss = "D"; c.ApplyKeys(); c.Keys.Off();
            Ok(fk.Live.Count == 0, "hotkeys: quitting unregisters them");
            // --snap: never
            var snap = new Controller(true, new FakeClock(U(2026, 11, 30, 20, 0), London), new RecordingNotifier(), new ClockData()); snap.S.Hotkeys = true; snap.ApplyKeys();
            Ok(snap.FakeKeys == null && !snap.Keys.On, "hotkeys: --snap registers nothing");
        }

        // ---------------- 1.3: the pomodoro card and the new Settings cards draw in dark and light, full width and narrow
        static void Pages13()
        {
            Snap.On = true;
            foreach (var light in new[] { false, true })
            {
                Look.IsLight = light; Accent.Hex = Accent.Own; Program.LoadTheme(Application.Current);
                var c = Snaps.Seeded(); var mw = new MainWindow(c);
                Action<string, string> draw = (page, what) =>
                {
                    foreach (var w in new[] { 1000.0, mw.MinWidth })
                    {
                        mw.Go(page); var file = Path.Combine(Dir, "p13-" + what + "-" + w + (light ? "-light" : "-dark") + ".png");
                        bool ok = true; string err = null;
                        try { Snap.Save(mw, file, w, 0); } catch (Exception e) { ok = false; err = e.Message; }
                        Ok(ok && File.Exists(file) && new FileInfo(file).Length > 5000, "page: " + what + " draws at " + w + " px in " + (light ? "light" : "dark") + (err != null ? " (" + err + ")" : ""));
                    }
                };
                draw("timers", "pomodoro-off");
                c.E.StartPomodoro(); draw("timers", "pomodoro-focus");
                c.E.NextPomodoro(true); draw("timers", "pomodoro-break");
                c.S.Hotkeys = true; c.Keys.Problem = "Ctrl+Alt+Shift+F10 is already used by another app - pick another key."; draw("settings", "settings-hotkeys");
                Ok(c.FakeKeys == null, "page: drawing Settings with the hotkeys on registers nothing");
                mw.CloseForReal();
            }
            Look.IsLight = false; Snap.On = false;
        }


        // ---------------- 1.3.1: Hallow's own dialog instead of Windows' MessageBox
        static void Dialogs131()
        {
            // no MessageBox.Show anywhere in src (Hallow's own Ask instead) - fails if one comes back
            var src = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(Run).Assembly.Location), "..", "src"));
            var hits = Directory.Exists(src) ? Directory.GetFiles(src, "*.cs").Where(f => File.ReadAllText(f).Contains("MessageBox" + ".Show")).Select(Path.GetFileName).ToList() : null;
            Ok(hits != null && hits.Count == 0, "1.3.1: no Windows MessageBox in src (" + (hits == null ? "src not found" : string.Join(", ", hits)) + ")");
            foreach (var light in new[] { false, true })
            {
                Look.IsLight = light; Accent.Hex = Accent.Own; Program.LoadTheme(Application.Current);
                var a = new Ask("Install Hallow Clock v1.4 now?", "It downloads ...", "Install update", "Not now", false);
                Ok(a.Safe == a.Cancel && (string)a.Verb.Content == "Install update" && (string)a.Cancel.Content == "Not now", "1.3.1: the dialog has verb buttons and the safe one is focused first (" + (light ? "light" : "dark") + ")");
                Ok(a.Press(System.Windows.Input.Key.Escape) && !a.Result, "1.3.1: Esc = the safe choice");
                a.Result = true; Ok(a.Press(System.Windows.Input.Key.Enter) && !a.Result, "1.3.1: Enter with the safe button focused = the safe choice");
                Ok(!a.Press(System.Windows.Input.Key.A), "1.3.1: other keys are left alone");
                a.Card.Measure(new Size(360, double.PositiveInfinity));
                Ok(a.Card.DesiredSize.Width <= 360 && a.Card.DesiredSize.Height < 400, "1.3.1: the card fits a narrow window (" + Math.Round(a.Card.DesiredSize.Width) + " x " + Math.Round(a.Card.DesiredSize.Height) + ")");
                var bg = ((SolidColorBrush)Ui.Res("Panel")).Color; var txt = ((SolidColorBrush)Ui.Res("Text")).Color;
                Ok(Look.Contrast(Look.H(bg), Look.H(txt)) >= 4.5, "1.3.1: the card's text is readable in " + (light ? "light" : "dark"));
                var d = new Ask("Delete?", "x", "Delete for good", "Cancel", true);
                var red = ((SolidColorBrush)d.Verb.Background).Color;
                Ok(red.R > 0xB0 && red.G < 0x60 && d.Safe == d.Cancel && Look.Contrast(Look.H(red), "#FFFFFF") >= 4.5, "1.3.1: a destructive verb is red (white text readable) and Cancel keeps the focus");
                var t = new Ask("Hallow Clock", "Something to say", "Close", null, false);
                Ok(t.Cancel == null && t.Safe == t.Verb && t.Press(System.Windows.Input.Key.Escape) && !t.Result, "1.3.1: a message has one button and Esc closes it");
                a.Close(); d.Close(); t.Close();
            }
            Look.IsLight = false; Program.LoadTheme(Application.Current);
            Ask asked = null;
            Ask.Answer = q => { asked = q; return true; };
            Ok(Ask.Confirm(null, "Q?", "words", "Do it", "Cancel", false) && asked != null && asked.Heading == "Q?" && asked.Text == "words", "1.3.1: Confirm returns the verb (true) the same way MessageBox's Yes did");
            Ask.Answer = q => false;
            Ok(!Ask.Confirm(null, "Q?", "words", "Do it", "Cancel", false), "1.3.1: Confirm returns false for the safe choice");
            Ask.Answer = null;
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
