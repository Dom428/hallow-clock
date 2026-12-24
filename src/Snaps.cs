// Hallow Clock - "--snap <folder>": every page, the alert card, the in-game banner and the mini overlay drawn to PNGs in dark and
// light, from made-up timers / alarms / reminders on a fake clock. Nothing is saved, no window is shown, no sound plays.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HallowClock
{
    public static class Snaps
    {
        public static readonly DateTime WhenUtc = new DateTime(2026, 11, 28, 21, 40, 0, DateTimeKind.Utc);
        public static TimeZoneInfo Zone { get { return Schedule.Zone("GMT Standard Time", TimeZoneInfo.Utc); } }

        public static void All(Application app, string dir)
        {
            Directory.CreateDirectory(dir);
            foreach (var light in new[] { false, true })
            {
                Look.IsLight = light; Accent.Hex = Accent.Own; Program.LoadTheme(app);
                var look = light ? "light" : "dark";
                var c = Seeded();
                var mw = new MainWindow(c);
                Action<string, string> shot = (page, name) => { mw.FormMessage = null; mw.Go(page); Snap.Save(mw, Path.Combine(dir, name + "-" + look + ".png"), 1000, 0); };
                shot("timers", "timers");
                shot("alarms", "alarms");
                shot("stopwatch", "stopwatch");
                shot("reminders", "reminders");
                shot("clocks", "clocks");
                shot("settings", "settings");
                // the narrowest the window goes (MinWidth): nothing may be cut off
                Action<string> narrow = page => { mw.FormMessage = null; mw.Go(page); Snap.Save(mw, Path.Combine(dir, page + "-narrow-" + look + ".png"), mw.MinWidth, 0); };
                narrow("timers"); narrow("alarms"); narrow("settings");
                narrow("reminders");
                // 1.2: the editors in place (full width and the narrowest)
                Action<string, string, string> edit = (page, id, name) =>
                {
                    mw.FormMessage = null; mw.Go(page); mw.Edit(id);
                    Snap.Save(mw, Path.Combine(dir, name + "-" + look + ".png"), 1000, 0);
                    Snap.Save(mw, Path.Combine(dir, name + "-narrow-" + look + ".png"), mw.MinWidth, 0);
                    mw.StopEditing();
                };
                edit("alarms", c.E.D.Alarms.First(a => a.Label == "Wind down").Id, "alarm-edit");
                edit("alarms", c.E.D.Alarms.First(a => a.EveryDays >= 2).Id, "alarm-edit-every");
                edit("timers", c.E.D.Timers.First(t => t.Label == "Tea").Id, "timer-rename");
                edit("reminders", c.E.D.Reminders.OrderBy(r => r.DueTicks).Skip(1).First().Id, "reminder-edit");
                c.E.Dismiss(null);
                shot("timers", "timers-quiet");
                // 1.4: the undo bar just after a delete (Tea removed), full width and the narrowest; then Tea comes back
                c.E.Cancel(c.E.D.Timers.First(t => t.Label == "Tea").Id);
                shot("timers", "undo"); mw.Go("timers"); Snap.Save(mw, Path.Combine(dir, "undo-narrow-" + look + ".png"), mw.MinWidth, 0);
                c.E.Undo();
                // 1.3: a pomodoro running (its card + its timer) and on a break; the new Settings cards with the hotkeys on (one taken by another app)
                Action<string, string> both = (page, name) => { shot(page, name); mw.FormMessage = null; mw.Go(page); Snap.Save(mw, Path.Combine(dir, name + "-narrow-" + look + ".png"), mw.MinWidth, 0); };
                var pt = c.E.StartPomodoro(); pt.EndTicks = T.Utc(pt.EndTicks).AddSeconds(-(7 * 60 + 12)).Ticks;   // 7:12 into the first focus round
                both("timers", "pomodoro");
                c.E.NextPomodoro(true); both("timers", "pomodoro-break");
                c.S.Hotkeys = true; c.S.HotkeySnooze = "F10"; c.Keys.Problem = GameKeys.Prefix + "F10 is already used by another app - pick another key.";
                both("settings", "settings-13");
                c.S.Hotkeys = false; c.S.HotkeySnooze = "S"; c.Keys.Problem = null; c.E.StopPomodoro();
                // 1.5: the Missed list - first the bar on another page (nothing looked at yet), then the page itself, then empty
                c.E.Dismiss(null); SeedAway(c);
                both("timers", "missed-bar");
                both("missed", "missed");
                c.E.ClearAway(); shot("missed", "missed-empty");
                // 1.6: world clocks (pins, day / night), the search with results, the converter on a DST day; Focus; the sleep timer
                var empty16 = Seeded(); var mwE = new MainWindow(empty16); empty16.E.Dismiss(null); empty16.E.D.Clocks.Clear();
                mwE.Go("clocks"); Snap.Save(mwE, Path.Combine(dir, "clocks-empty-" + look + ".png"), 1000, 0);
                mwE.Go("focus"); Snap.Save(mwE, Path.Combine(dir, "focus-empty-" + look + ".png"), 1000, 0); mwE.CloseForReal();
                Seed16(c);
                both("clocks", "clocks16");
                mw.ClockSearch = "san"; both("clocks", "clocks-search");
                mw.ClockSearch = ""; mw.ConvTime = "1:30"; mw.ConvDay = "2027-03-28"; mw.ConvFrom = "GMT Standard Time"; both("clocks", "convert-dst");
                mw.ConvTime = "9:00"; mw.ConvDay = "monday"; mw.ConvFrom = "Tokyo Standard Time"; shot("clocks", "convert");
                mw.ConvTime = ""; mw.ConvDay = ""; mw.ConvFrom = "";
                both("focus", "focus");
                var fp = c.E.StartPomodoro(); fp.EndTicks = T.Utc(fp.EndTicks).AddSeconds(-(11 * 60 + 40)).Ticks; c.E.NextPomodoro(true); c.E.NextPomodoro(true);   // round 2, 11:40 in
                var fp2 = c.E.Timer(c.E.Pomodoro.TimerId); fp2.EndTicks = T.Utc(fp2.EndTicks).AddSeconds(-(11 * 60 + 40)).Ticks;
                both("focus", "focus-running");
                c.E.StopPomodoro();
                both("timers", "sleep-off");
                // (the sleep timer's own times are moved, not the clock - the timers on the page stay as they are)
                c.E.StartSleep(45, true, SleepThen.Sleep); c.E.Sleep.EndTicks = c.E.Now.AddSeconds(31 * 60 + 40).Ticks;
                both("timers", "sleep-on");
                c.E.Sleep.EndTicks = c.E.Now.Ticks; c.SleepStep(); c.E.Sleep.CountdownTicks = c.E.Now.AddSeconds(42).Ticks;
                both("alarms", "sleep-countdown");
                Piece(SleepCards.Countdown(SleepThen.Sleep, 42, null, null), Path.Combine(dir, "sleep-card-" + look + ".png"), 380);
                Piece(SleepCards.Countdown(SleepThen.Shutdown, 9, null, null), Path.Combine(dir, "shutdown-card-" + look + ".png"), 380);
                c.CancelSleep();
                c.E.StartSleep(30, true, SleepThen.Shutdown); c.E.Sleep.EndTicks = c.E.Now.Ticks; c.GamingNow = () => true; c.SleepStep(); c.GamingNow = () => false;
                both("timers", "sleep-game");
                c.CancelSleep();
                Snaps17(c, mw, dir, look, both);
                // 1.3.1: Hallow's own dialog (no more Windows MessageBox) - "Install update" over Settings, full width and the narrowest
                mw.FormMessage = null; mw.Go("settings");
                Dialog(mw, new Ask("Install Hallow Clock v1.4 now?", "It downloads from Hallow's release page, checks the file, and reopens by itself. Your timers, alarms and settings are kept.", "Install update", "Not now", false), Path.Combine(dir, "dialog-update-" + look + ".png"), 1000);
                Dialog(mw, new Ask("Install Hallow Clock v1.4 now?", "It downloads from Hallow's release page, checks the file, and reopens by itself. Your timers, alarms and settings are kept.", "Install update", "Not now", false), Path.Combine(dir, "dialog-update-narrow-" + look + ".png"), mw.MinWidth);
                mw.CloseForReal();
                // the small windows, each on a stand-in for a game's screen corner
                var ring = Ringing(c);
                Piece(Cards.Alert(ring[0], c.S.SnoozeMinutes, null, null, () => { }), Path.Combine(dir, "card-" + look + ".png"), 380);
                Piece(Cards.Alert(ring[1], c.S.SnoozeMinutes, null, null, null), Path.Combine(dir, "card-missed-" + look + ".png"), 380);
                Piece(Cards.Banner(ring[0]), Path.Combine(dir, "banner-" + look + ".png"), 480);
                Piece(Cards.Banner(ring[2]), Path.Combine(dir, "banner-reminder-" + look + ".png"), 480);
                Piece(Cards.Mini(c.E, c.S.OverlayOpacity), Path.Combine(dir, "overlay-" + look + ".png"), 0);
            }
            Console.WriteLine("Snapshots in " + dir);
        }
        // 1.7: countdowns (full, empty, the editor), sequences (saved, the editor, running, waiting for you), their banner / card / overlay
        static void Snaps17(Controller c, MainWindow mw, string dir, string look, Action<string, string> both)
        {
            c.E.Dismiss(null);
            mw.Go("countdowns"); Snap.Save(mw, Path.Combine(dir, "countdowns-empty-" + look + ".png"), 1000, 0);
            Seed17(c);
            both("countdowns", "countdowns");
            mw.Edit(c.E.D.Countdowns[1].Id); Snap.Save(mw, Path.Combine(dir, "countdown-edit-" + look + ".png"), mw.MinWidth, 0); mw.StopEditing();
            both("timers", "sequences");
            mw.Edit(MainWindow.NewSeq); mw.SeqEdit.Rows[1].Wait = true; both("timers", "sequence-edit"); mw.StopEditing();
            var work = c.E.D.Sequences[0]; var wash = c.E.D.Sequences[1];
            // (the runs' own times are moved, not the clock)
            c.E.SeqStart(work.Id); work.Run.Round = 3; work.Run.EndTicks = c.E.Now.AddSeconds(12).Ticks;
            c.E.SeqStart(wash.Id); wash.Run.EndTicks = c.E.Now.AddSeconds(-1).Ticks; c.E.Tick();
            both("timers", "sequence-running");
            var ready = c.E.RingingNow().First(x => x.Sequence);
            Piece(Cards.Alert(ready, c.S.SnoozeMinutes, null, null, () => { }, () => { }), Path.Combine(dir, "sequence-card-" + look + ".png"), 380);
            Piece(Cards.Banner(new Alert { Kind = Kinds.Timer, Title = "Rest", Text = "10 s  \u00B7  round 3 of 8", Brief = true, Sub = "Workout  \u00B7  next: Work" }), Path.Combine(dir, "sequence-banner-" + look + ".png"), 480);
            Piece(Cards.Mini(c.E, c.S.OverlayOpacity), Path.Combine(dir, "sequence-overlay-" + look + ".png"), 0);
            c.E.SeqStop(work.Id); c.E.SeqStop(wash.Id);
        }
        // made-up countdowns and sequences
        public static void Seed17(Controller c)
        {
            var e = c.E; var today = e.LocalNow.Date;
            Action<string, DateTime, int, bool> cd = (name, day, hour, yearly) => e.AddCountdown(new CountdownSpec { Name = name, Day = day, Hour = hour, Yearly = yearly, Notify = true });
            cd("Trip to Lisbon", today.AddDays(20), 6, false); cd("Mum\u2019s birthday", new DateTime(1961, 5, 3), -1, true); cd("Concert", today.AddDays(1), 20, false);
            cd("Space game release", today.AddDays(355), -1, false); cd("Moved in", today.AddDays(-46), -1, false); cd("Exam", today.AddDays(-1), 9, false); cd("Lena\u2019s birthday", new DateTime(1994, today.Month, today.Day), -1, true);
            e.AddSequence(new SequenceSpec { Name = "Workout", Rounds = 8, Steps = { new SeqStep { Name = "Work", Sec = 30 }, new SeqStep { Name = "Rest", Sec = 10 } } });
            e.AddSequence(new SequenceSpec { Name = "Laundry", Rounds = 1, Steps = { new SeqStep { Name = "Wash", Sec = 2400 }, new SeqStep { Name = "Dryer", Sec = 3600, Wait = true } } });
        }
        // 1.3.1: a dialog card on its dimmed backdrop over the page that's open, as it shows over the window
        static void Dialog(MainWindow mw, Ask a, string path, double width)
        {
            var under = mw.Content as UIElement; mw.Content = null;
            a.MarkSafe(); var card = a.Card; ((Grid)a.Content).Children.Remove(card); a.Close();
            var g = new Grid(); g.Children.Add(under); g.Children.Add(new Border { Background = Ask.DimBrush() }); g.Children.Add(card);
            var w = new Window { Content = g, Background = mw.Background, Foreground = mw.Foreground, FontFamily = mw.FontFamily, FontSize = mw.FontSize };
            Snap.Save(w, path, width, 640);
            g.Children.Clear(); w.Content = null; mw.Content = under;
        }
        // one card on a dark "game" backdrop (the banner and the overlay sit over games), padded so nothing touches the edge
        static void Piece(FrameworkElement el, string path, double width)
        {
            el.HorizontalAlignment = HorizontalAlignment.Left;
            var back = new Border { Padding = new Thickness(20), Child = el, Background = new LinearGradientBrush(Color.FromRgb(0x24, 0x3B, 0x55), Color.FromRgb(0x5A, 0x3A, 0x2A), 30) };
            var w = new Window { Content = back, Background = Brushes.Transparent, FontFamily = new FontFamily("Segoe UI") };
            back.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var wd = width > 0 ? width : Math.Ceiling(back.DesiredSize.Width) + 2;
            Snap.Save(w, path, wd, 0);
        }
        static List<Alert> Ringing(Controller c)
        {
            return new List<Alert> {
                new Alert { Id = "s1", Kind = Kinds.Timer, ItemId = "t1", Title = "Pizza", Text = "Time's up", FiredUtc = WhenUtc, DueUtc = WhenUtc },
                new Alert { Id = "s2", Kind = Kinds.Alarm, ItemId = "a1", Title = "Work", Text = "Weekdays", FiredUtc = WhenUtc, DueUtc = WhenUtc.AddHours(-14.6), Missed = true, MissedNote = "Missed at 07:00 while your PC was asleep" },
                new Alert { Id = "s3", Kind = Kinds.Reminder, ItemId = "r9", Title = "Reminder", Text = "Stretch and drink some water", FiredUtc = WhenUtc, DueUtc = WhenUtc },
            };
        }

        // 1.6: Osaka next to Tokyo, two clocks pinned to the tray, and made-up focus sessions (3 today, some over the last weeks)
        public static void Seed16(Controller c)
        {
            var e = c.E;
            e.AddClock("Tokyo Standard Time", "Osaka");
            e.PinClock("Tokyo Standard Time", null, true); e.PinClock("Eastern Standard Time", null, true);
            var today = Schedule.ToLocal(e.Now, e.Clock.Zone).Date;
            var past = new[] { 0, 4, 2, 0, 5, 3, 1, 2, 0, 4, 3, 2, 6, 1 };   // days ago 1..14
            for (int i = 0; i < past.Length; i++) for (int k = 0; k < past[i]; k++) e.CountFocus(Schedule.ToUtc(today.AddDays(-(i + 1)).AddHours(10 + k), e.Clock.Zone), 25 * 60);
            for (int k = 0; k < 3; k++) e.CountFocus(Schedule.ToUtc(today.AddHours(9 + k), e.Clock.Zone), 25 * 60);
        }

        // 1.5: made-up Missed entries over the last day (one of each reason)
        public static void SeedAway(Controller c)
        {
            var now = c.E.Now; int n = 0;
            Action<string, string, string, string, DateTime, DateTime, string> add = (kind, item, title, text, due, fired, why) =>
                AwayLog.Add(c.E.D.Away, new Alert { Id = "m" + (++n), Kind = kind, ItemId = item, Title = title, Text = text, DueUtc = due, FiredUtc = fired }, why, false);
            var today7 = Schedule.ToUtc(Schedule.ToLocal(now, c.E.Clock.Zone).Date.AddHours(7), c.E.Clock.Zone);
            add(Kinds.Alarm, "a1", "Wind down", "Every day", now.AddHours(-23.5), now.AddHours(-23.25), AwayWhy.Unanswered);
            add(Kinds.Alarm, "a2", "Work", "Weekdays", today7, today7.AddMinutes(42), AwayWhy.Asleep);
            add(Kinds.Timer, "t7", "Bread", "Time's up", now.AddHours(-2), now.AddHours(-2), AwayWhy.Locked);
            add(Kinds.Timer, "t8", "Eggs", "Time's up", now.AddMinutes(-80), now.AddMinutes(-80), AwayWhy.Idle);
            add(Kinds.Reminder, "r7", "Reminder", "Call mum about Sunday lunch", now.AddMinutes(-45), now.AddMinutes(-45), AwayWhy.Game);
            foreach (var x in c.E.D.Away) x.Told = true;
        }

        // a controller on made-up data (memory only - never saved)
        public static Controller Seeded()
        {
            var clock = new FakeClock(WhenUtc.AddMinutes(-20), Zone);
            var d = new ClockData();
            var c = new Controller(true, clock, new RecordingNotifier(), d);
            var e = c.E;
            var pizza = e.AddTimer(15 * 60, "Pizza", true);
            var laundry = e.AddTimer(45 * 60, "Laundry", true);
            var tea = e.AddTimer(4 * 60, "Tea", false);
            clock.AdvanceSeconds(90); tea.Start(clock.UtcNow); clock.AdvanceSeconds(90); tea.Pause(clock.UtcNow);
            var eggs = e.AddTimer(7 * 60, null, false);
            e.AddTimer(10 * 60, "Break", false);
            // the stopwatch: 4 laps
            e.WatchStart();
            foreach (var s in new[] { 62.4, 58.9, 61.7, 57.2 }) { clock.AdvanceSeconds(s); e.WatchLap(); }
            clock.Utc = WhenUtc.AddSeconds(-372 + 900 - 900);   // Pizza has 6:12 left at the snapshot's moment
            clock.Utc = T.Utc(pizza.EndTicks).AddSeconds(-372);   // Pizza has 6:12 left at the snapshot's moment
            // alarms
            var work = e.AddAlarm(7, 0, Alarm.Weekdays, "Work", null); e.SkipNext(work.Id);   // 1.2: skipping Monday
            e.AddAlarm(new AlarmSpec { Hour = 18, Minute = 30, EveryDays = 3, Label = "Water the plants", Sound = Tones.Soft });   // 1.2: every 3 days, own sound
            e.AddAlarm(9, 30, Alarm.Weekend, null, null);
            var once = e.AddAlarm(6, 15, 0, "Airport taxi", null); e.SetAlarmOn(once, false);
            e.AddAlarm(8, 0, 1 << (int)DayOfWeek.Monday, "Call Kenji", "Tokyo Standard Time");
            var sn = e.AddAlarm(new AlarmSpec { Hour = 22, Minute = 0, Days = Alarm.Every, Label = "Wind down", Sound = Tones.Bell, Ramp = true }); sn.SnoozeTicks = clock.UtcNow.AddMinutes(7).Ticks;
            // reminders
            string err;
            e.AddReminder("in 25 min to stretch and drink some water", out err);
            e.AddReminder("tomorrow 8:00 bins out", out err);
            e.AddReminder("friday at 6pm pay the rent", out err);
            e.AddReminder("remind me at 11pm back up the save files", out err);
            // world clocks
            foreach (var z in new[] { "Eastern Standard Time", "Pacific Standard Time", "Tokyo Standard Time", "AUS Eastern Standard Time", "India Standard Time", "W. Europe Standard Time" }) e.AddClock(z, null);
            // one timer rings (Laundry, ended a moment ago)
            laundry.EndTicks = clock.UtcNow.AddSeconds(-1).Ticks;
            e.Tick();
            c.S.Overlay = true;
            return c;
        }
    }
}
