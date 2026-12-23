// Hallow Clock 1.6 tests: world clocks by city / zone search (the city table, abbreviations, offsets), day / night, pins in the tray
// tooltip; the time zone converter (DST gaps and repeats, day changes, both hemispheres); focus sessions per day (counted only when a
// round runs to its end, kept 90 days, the game guard); the sleep timer (media / screens / sleep / shut down, the 60 s countdown,
// cancel, waiting for a game, nothing at all after sleep or a restart) - always the recording FakePower, never the real one; the
// alarm pipe command with days; the new pages in dark and light. Same rules as ClockTests.cs: a FAKE clock, test mode, temp files.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace HallowClock.Tests
{
    public static partial class Run
    {
        // ---------------- 1.6: the city table and search
        static void World16()
        {
            var missing = Places.All.Where(p => Places.Find(p.Zone) == null).Select(p => p.City + " (" + p.Zone + ")").ToList();
            Ok(missing.Count == 0, "world: every city in the table has a Windows time zone on this PC" + (missing.Count > 0 ? " - missing: " + string.Join(", ", missing) : ""));
            Ok(Places.All.Length >= 150 && Places.All.Select(p => p.City).Distinct().Count() == Places.All.Length, "world: " + Places.All.Length + " cities, no name twice");
            Ok(Places.Abbrev.Values.All(z => Places.Find(z) != null), "world: every abbreviation points at a real zone");
            Ok(Places.Fold("S\u00E3o Paulo") == "sao paulo" && Places.Fold("St. John's") == "st johns" && Places.Fold("  Ho  Chi-Minh ") == "ho chi minh", "world: names fold (accents, punctuation, spaces)");

            Func<string, List<ZoneHit>> S = q => Places.Search(q, 8);
            Ok(S("tok").Count > 0 && S("tok")[0].Name == "Tokyo" && S("tok")[0].Zone == "Tokyo Standard Time", "search: \"tok\" -> Tokyo first");
            Ok(S("New York")[0].Name == "New York" && S("new york")[0].Zone == "Eastern Standard Time", "search: \"New York\" -> New York (Eastern)");
            Ok(S("sao paulo")[0].Name == "S\u00E3o Paulo" && S("S\u00C3O").Any(h => h.Name == "S\u00E3o Paulo"), "search: without or with the accent -> S\u00E3o Paulo");
            Ok(S("york")[0].Name == "New York", "search: a word inside a name (\"york\")");
            Ok(S("brazil").Any(h => h.Name == "Rio de Janeiro") && S("brazil").Any(h => h.Name == "Manaus"), "search: a country lists its cities");
            Ok(S("pst")[0].Zone == "Pacific Standard Time" && S("CET")[0].Zone == "W. Europe Standard Time" && S("jst")[0].Zone == "Tokyo Standard Time", "search: abbreviations (pst, CET, jst)");
            Ok(S("utc+9").Any(h => h.Zone == "Tokyo Standard Time") && S("+5:30").Any(h => h.Zone == "India Standard Time") && S("gmt-3:30").Any(h => h.Zone == "Newfoundland Standard Time"), "search: offsets (utc+9, +5:30, gmt-3:30)");
            Ok(S("pacific").Any(h => h.Zone == "Pacific Standard Time") && S("romance").Any(h => h.Zone == "Romance Standard Time"), "search: Windows' zone names (pacific, romance)");
            Ok(S("").Count == 0 && S("   ").Count == 0 && S("qqzzxx").Count == 0, "search: blank / nonsense = nothing");
            Ok(Places.Search("a", 5).Count == 5 && Places.Search("tokyo", 0).Count == 0, "search: at most max results");
            TimeSpan off;
            Ok(Places.Offset("utc+5:30", out off) && off == new TimeSpan(5, 30, 0) && Places.Offset("GMT-8", out off) && off == TimeSpan.FromHours(-8) && Places.Offset("+14", out off) && Places.Offset("utc\u22125", out off) && off == TimeSpan.FromHours(-5), "search: offset words (utc+5:30, GMT-8, +14, a real minus sign)");
            Ok(!Places.Offset("+15", out off) && !Places.Offset("utc+5:75", out off) && !Places.Offset("tokyo", out off) && !Places.Offset("", out off), "search: not offsets (+15, +5:75, words)");
            // fast enough for every key press, with a big table
            var sw = Stopwatch.StartNew(); int n = 0;
            foreach (var q in new[] { "t", "to", "tok", "lon", "new", "s", "sa", "san", "ber", "utc+1", "pst", "europe", "x", "au", "mel" }) for (int i = 0; i < 40; i++) n += Places.Search(q, 8).Count;
            sw.Stop();
            Ok(sw.ElapsedMilliseconds < 3000 && n > 0, "search: 600 searches in " + sw.ElapsedMilliseconds + " ms");

            // clocks: the same zone under two names, the same name twice refused, remove one, move, pins
            var clock = new FakeClock(U(2026, 11, 28, 21, 40), London); var e = Engine(clock);
            Ok(e.AddClock("Tokyo Standard Time", "Tokyo") && e.AddClock("Tokyo Standard Time", "Osaka") && !e.AddClock("Tokyo Standard Time", "tokyo") && !e.AddClock("Tokyo Standard Time", null), "clocks: Tokyo and Osaka both (one zone); Tokyo twice refused");
            Ok(e.D.Clocks[0].Label == null && e.D.Clocks[1].Label == "Osaka", "clocks: a name that's the zone's own city isn't stored twice");
            Ok(!e.AddClock("Not A Zone", "X") && !e.AddClock(null, "X"), "clocks: an unknown zone is refused");
            e.AddClock("Eastern Standard Time", "New York"); e.AddClock("AUS Eastern Standard Time", "Sydney"); e.AddClock("India Standard Time", null);
            Ok(e.RemoveClock("Tokyo Standard Time", "Osaka") && e.D.Clocks.Count == 4 && e.D.Clocks.Any(x => x.Zone == "Tokyo Standard Time"), "clocks: removing Osaka keeps Tokyo");
            Ok(e.MoveClock("India Standard Time", null, -1) && e.D.Clocks[2].Zone == "India Standard Time" && !e.MoveClock("Tokyo Standard Time", null, -1), "clocks: move left (and not past the start)");
            Ok(e.PinClock("Tokyo Standard Time", null, true) && e.PinClock("Eastern Standard Time", "New York", true) && e.PinClock("India Standard Time", null, true), "pins: three pinned");
            Ok(!e.PinClock("AUS Eastern Standard Time", "Sydney", true) && !e.D.Clocks.Single(x => x.Zone == "AUS Eastern Standard Time").Pinned, "pins: a fourth is refused (" + ClockEngine.MaxPins + " fit in the tooltip)");
            Ok(e.PinnedLine() == "Tokyo 06:40 \u00B7 New York 16:40 \u00B7 New Delhi 03:10", "pins: the tooltip line in clock order (" + e.PinnedLine() + ")");
            e.PinClock("India Standard Time", null, false);
            Ok(e.PinClock("AUS Eastern Standard Time", "Sydney", true) && e.PinnedLine().Contains("Sydney 08:40"), "pins: unpin one, another fits (Sydney in summer time, +11)");
            Ok((int)e.StatusNumbers()["worldClocksPinned"] == 3 && !e.StatusNumbers().Keys.Any(k => k.Contains("Tokyo")), "status.json: how many are pinned, never which");
            // saved and back; a 1.5 file loads unpinned
            var file = Path.Combine(Dir, "world16.json"); e.D.SaveTo(file); var back = ClockData.LoadFrom(file);
            Ok(back.Clocks.Count(x => x.Pinned) == 3 && back.Clocks.Select(x => x.Zone + x.Label).SequenceEqual(e.D.Clocks.Select(x => x.Zone + x.Label)), "clocks: pins and order saved and loaded");
            File.WriteAllText(file, "{\"Clocks\":[{\"Zone\":\"Tokyo Standard Time\",\"Label\":null}],\"NextId\":1}");
            back = ClockData.LoadFrom(file); Ok(back.Clocks.Count == 1 && !back.Clocks[0].Pinned, "clocks: a 1.5 file loads (not pinned)");
            File.Delete(file);

            // the tray tooltip (controller, test mode)
            var ctl = new Controller(false, clock, new RecordingNotifier(), new ClockData()); ctl.RemotePush = line => null;
            ctl.E.AddClock("Tokyo Standard Time", null); ctl.E.AddClock("Eastern Standard Time", null); ctl.E.PinClock("Tokyo Standard Time", null, true); ctl.E.PinClock("Eastern Standard Time", null, true);
            var tip = ctl.TrayText();
            Ok(tip == "Hallow Clock\nTokyo 06:40 \u00B7 New York 16:40", "tray: the pinned clocks on their own line (" + tip.Replace("\n", " / ") + ")");
            ctl.E.AddTimer(600, "Tea", true); tip = ctl.TrayText();
            Ok(tip.StartsWith("Hallow Clock - timer 10:00\n") && tip.EndsWith("New York 16:40"), "tray: a timer first, the clocks under it");
            ctl.E.PinClock("Tokyo Standard Time", null, false); ctl.E.PinClock("Eastern Standard Time", null, false);
            foreach (var z in new[] { "Pacific Standard Time", "India Standard Time", "Romance Standard Time" }) { var nm = "A very long place name in " + z; ctl.E.AddClock(z, nm); ctl.E.PinClock(z, ctl.E.D.Clocks.Last().Label, true); }
            tip = ctl.TrayText(); Ok(tip.Length <= Controller.TipMax && tip.EndsWith("\u2026"), "tray: never over " + Controller.TipMax + " characters (cut with \u2026)");

            // day / night
            Ok(DayParts.Of(L(2026, 1, 5, 7, 0)) == DayParts.Morning && DayParts.Of(L(2026, 1, 5, 13, 0)) == DayParts.Afternoon && DayParts.Of(L(2026, 1, 5, 18, 30)) == DayParts.Evening && DayParts.Of(L(2026, 1, 5, 23, 0)) == DayParts.Night && DayParts.Of(L(2026, 1, 5, 3, 0)) == DayParts.Night, "day parts: morning / afternoon / evening / night");
            Ok(DayParts.Daylight(L(2026, 1, 5, 12, 0)) && !DayParts.Daylight(L(2026, 1, 5, 22, 0)) && !DayParts.Daylight(L(2026, 1, 5, 5, 59)), "day parts: sun up 6:00-18:59");
            Ok(DayParts.WorkHours(L(2026, 1, 5, 10, 0)) && !DayParts.WorkHours(L(2026, 1, 10, 10, 0)) && !DayParts.WorkHours(L(2026, 1, 5, 17, 0)), "day parts: working hours on a weekday only");
        }

        // ---------------- 1.6: the converter
        static void Convert16()
        {
            var nowUtc = U(2026, 11, 28, 21, 40);   // Saturday
            Func<string, TimeZoneInfo> Z = id => TimeZoneInfo.FindSystemTimeZoneById(id);
            var to = new List<Tuple<string, TimeZoneInfo>> { Tuple.Create("Tokyo", Tokyo), Tuple.Create("New York", NewYork), Tuple.Create("Auckland", Z("New Zealand Standard Time")), Tuple.Create("Los Angeles", Pacific), Tuple.Create("Delhi", Z("India Standard Time")) };
            Func<ConvertResult, string, ConvertRow> R = (r, name) => r.Rows.FirstOrDefault(x => x.Name == name);
            var a = ZoneConvert.At("9:00", "2026-11-30", London, nowUtc, to);
            Ok(a.Ok && a.Rows.Count == 6 && a.Rows[0].Source && a.Rows[0].Name == "London" && a.Utc == U(2026, 11, 30, 9, 0), "convert: London 09:00 Mon 30 Nov = 09:00 UTC, six rows");
            Ok(R(a, "Tokyo").Local == L(2026, 11, 30, 18, 0) && R(a, "Tokyo").DayDiff == 0 && R(a, "New York").Local == L(2026, 11, 30, 4, 0) && R(a, "Auckland").Local == L(2026, 11, 30, 22, 0) && R(a, "Auckland").Summer && R(a, "Delhi").Local == L(2026, 11, 30, 14, 30), "convert: Tokyo 18:00, New York 04:00, Auckland 22:00 (summer time), Delhi 14:30");
            var b = ZoneConvert.At("20:00", "2026-11-30", London, nowUtc, to);
            Ok(R(b, "Tokyo").Local == L(2026, 12, 1, 5, 0) && R(b, "Tokyo").DayDiff == 1 && ZoneConvert.DayText(1) == "next day", "convert: London 20:00 = Tokyo 05:00 the next day");
            var c = ZoneConvert.At("8:00 am", "2026-12-01", Tokyo, nowUtc, to);
            Ok(R(c, "Los Angeles").Local == L(2026, 11, 30, 15, 0) && R(c, "Los Angeles").DayDiff == -1 && ZoneConvert.DayText(-1) == "day before", "convert: Tokyo 08:00 = Los Angeles 15:00 the day before");
            // DST: the weeks the US and the UK are out of step
            var d1 = ZoneConvert.At("12:00", "2027-03-01", London, nowUtc, to); var d2 = ZoneConvert.At("12:00", "2027-03-20", London, nowUtc, to); var d3 = ZoneConvert.At("12:00", "2027-04-05", London, nowUtc, to);
            Ok(R(d1, "New York").Local.Hour == 7 && R(d2, "New York").Local.Hour == 8 && R(d3, "New York").Local.Hour == 7 && R(d2, "New York").Summer && !d2.Rows[0].Summer, "convert: London noon = New York 07:00, 08:00 in the out-of-step weeks (US summer time first), 07:00 again");
            var sy = ZoneConvert.At("12:00", "2027-01-15", Z("AUS Eastern Standard Time"), nowUtc, new[] { Tuple.Create("London", London) });
            var sy2 = ZoneConvert.At("12:00", "2027-07-15", Z("AUS Eastern Standard Time"), nowUtc, new[] { Tuple.Create("London", London) });
            Ok(R(sy, "London").Local == L(2027, 1, 15, 1, 0) && sy.Rows[0].Summer && R(sy2, "London").Local == L(2027, 7, 15, 3, 0) && !sy2.Rows[0].Summer, "convert: Sydney noon = London 01:00 in January (Sydney summer), 03:00 in July (London summer)");
            // a time the clocks skip / repeat
            var gap = ZoneConvert.At("1:30", "2027-03-28", London, nowUtc, to);
            Ok(gap.Ok && gap.Note != null && gap.Note.Contains("doesn't happen") && gap.FromLocal == L(2027, 3, 28, 2, 0) && gap.Utc == U(2027, 3, 28, 1, 0), "convert: 01:30 on the UK spring day doesn't happen - said, shown as 02:00 (" + gap.Note + ")");
            var rep = ZoneConvert.At("1:30", "2026-10-25", London, nowUtc, to);
            Ok(rep.Ok && rep.Note != null && rep.Note.Contains("happens twice") && rep.Utc == U(2026, 10, 25, 0, 30) && rep.Rows[0].Summer, "convert: 01:30 on the UK autumn day happens twice - said, the first one (" + rep.Note + ")");
            var ny = ZoneConvert.At("2:30", "2027-03-14", NewYork, nowUtc, new[] { Tuple.Create("London", London) });
            Ok(ny.Ok && ny.Note != null && ny.FromLocal == L(2027, 3, 14, 3, 0) && R(ny, "London").Local == L(2027, 3, 14, 7, 0), "convert: New York 02:30 on its spring day -> 03:00 EDT = London 07:00");
            Ok(ZoneConvert.At("9:00", "2026-11-30", London, nowUtc, to).Note == null, "convert: an ordinary time has no note");
            // blank = now; errors
            var now = ZoneConvert.At("", "", London, nowUtc, to);
            Ok(now.Ok && now.Utc == U(2026, 11, 28, 21, 40) && R(now, "Tokyo").Local == L(2026, 11, 29, 6, 40), "convert: blank time and day = now");
            Ok(!ZoneConvert.At("25:00", "", London, nowUtc, to).Ok && !ZoneConvert.At("9", "blursday", London, nowUtc, to).Ok && !ZoneConvert.At("9", "", null, nowUtc, to).Ok, "convert: a bad time, day or zone = a helpful error");
            Ok(ZoneConvert.At("9", "", London, nowUtc, new[] { Tuple.Create("London", London), Tuple.Create("Here", London) }).Rows.Count == 2, "convert: the from zone isn't listed twice under its own name");
            // days
            DateTime day; var sat = new DateTime(2026, 11, 28);
            Ok(ZoneConvert.Day("tomorrow", sat, out day) && day == sat.AddDays(1) && ZoneConvert.Day("Friday", sat, out day) && day == new DateTime(2026, 12, 4) && ZoneConvert.Day("sat", sat, out day) && day == sat, "convert days: tomorrow, friday (the coming one), today's weekday = today");
            Ok(ZoneConvert.Day("2027-03-28", sat, out day) && day == new DateTime(2027, 3, 28) && ZoneConvert.Day("28 Mar", sat, out day) && day == new DateTime(2027, 3, 28) && ZoneConvert.Day("Dec 25", sat, out day) && day == new DateTime(2026, 12, 25), "convert days: 2027-03-28, 28 Mar (gone = next year), Dec 25");
            Ok(ZoneConvert.Day("28th March 2027", sat, out day) && day == new DateTime(2027, 3, 28) && ZoneConvert.Day("1 nov", sat, out day) && day == new DateTime(2026, 11, 1) && ZoneConvert.Day("", sat, out day) && day == sat && !ZoneConvert.Day("soon", sat, out day), "convert days: 28th March 2027, 1 nov (under a month ago stays), blank = today, words = no");
        }

        // ---------------- 1.6: focus sessions per day
        static void Focus16()
        {
            var clock = new FakeClock(U(2026, 11, 30, 8, 0), London); var e = Engine(clock);
            e.S.PomoFocus = 25; e.S.PomoShort = 5; e.S.PomoLong = 15; e.S.PomoRounds = 2;
            Ok(e.FocusToday().Sessions == 0 && e.FocusStreak() == 0 && e.FocusLast(7).Count == 7 && e.FocusLast(7).Last().Date == "2026-11-30", "focus: nothing yet; the last 7 days end today");
            e.StartPomodoro(); clock.AdvanceSeconds(1500); e.Tick();
            Ok(e.FocusToday().Sessions == 1 && Near(e.FocusToday().Minutes, 25, 1e-6), "focus: a round that ran to its end counts (1 session, 25 min)");
            clock.AdvanceSeconds(300); e.Tick();
            Ok(e.FocusToday().Sessions == 1, "focus: a break doesn't count");
            var t = e.Timer(e.Pomodoro.TimerId); e.PlusMinute(t.Id); clock.AdvanceSeconds(1560); e.Tick();
            Ok(e.FocusToday().Sessions == 2 && Near(e.FocusToday().Minutes, 51, 1e-6), "focus: +1 min counts the minute too (26 min)");
            clock.AdvanceSeconds(900); e.Tick();   // the long break
            clock.AdvanceSeconds(600); e.NextPomodoro(true);
            Ok(e.FocusToday().Sessions == 2, "focus: a round skipped with Next part isn't counted");
            e.StopPomodoro(); e.StartPomodoro(); clock.AdvanceSeconds(1000); e.StopPomodoro();
            Ok(e.FocusToday().Sessions == 2, "focus: a stopped round isn't counted");
            Ok((int)e.StatusNumbers()["focusToday"] == 2 && (int)e.StatusNumbers()["focusMinutesToday"] == 51, "status.json: focusToday / focusMinutesToday (numbers only)");
            // the day it ended on (this PC's calendar): a round ending just after midnight counts for the new day
            clock.SetLocal(L(2026, 11, 30, 23, 50)); e.StartPomodoro(); clock.AdvanceSeconds(1500); e.Tick();
            Ok(e.FocusOn(new DateTime(2026, 12, 1)).Sessions == 1 && e.FocusOn(new DateTime(2026, 11, 30)).Sessions == 2, "focus: counted on the day it ended (00:15 = the next day)");
            Ok(e.FocusStreak() == 2, "focus: a 2-day streak");
            clock.Advance(TimeSpan.FromDays(1)); Ok(e.FocusStreak() == 2 && e.FocusToday().Sessions == 0, "focus: no session yet today keeps yesterday's streak");
            clock.Advance(TimeSpan.FromDays(1)); Ok(e.FocusStreak() == 0, "focus: a day without one ends it");
            var week = e.FocusLast(7);
            Ok(week.Count == 7 && week.Sum(x => x.Sessions) == 3 && week[week.Count - 3].Sessions == 1, "focus: the last 7 days add up (3)");
            // kept 90 days; saved and back; a 1.5 file has none
            for (int i = 0; i < 120; i++) e.CountFocus(U(2026, 1, 1, 12, 0).AddDays(i), 1500);
            Ok(e.D.Pomodoro.Days.Count == PomodoroData.FocusDaysKept && e.D.Pomodoro.Days.All(x => string.CompareOrdinal(x.Date, "2026-02-02") >= 0) && !e.D.Pomodoro.Days.Any(x => x.Date == "2026-02-01") && e.D.Pomodoro.Days.Any(x => x.Date == "2026-12-01"), "focus: the last 90 days are kept (the oldest go)");
            var file = Path.Combine(Dir, "focus16.json"); e.D.SaveTo(file); var back = ClockData.LoadFrom(file);
            Ok(back.Pomodoro.Days.Count == e.D.Pomodoro.Days.Count && back.Pomodoro.Days.Any(x => x.Date == "2026-11-30" && x.Sessions == 2 && Near(x.Minutes, 51, 1e-6)), "focus: saved and loaded back");
            File.WriteAllText(file, "{\"Timers\":[],\"Pomodoro\":{\"On\":false,\"Phase\":\"focus\",\"Round\":1}}");
            back = ClockData.LoadFrom(file); Ok(back.Pomodoro.Days != null && back.Pomodoro.Days.Count == 0, "focus: a 1.5 file loads with no sessions");
            File.Delete(file);

            // the game guard: a focus round ending during a game is a quiet banner (one monitor) / the card on the other monitor - never focus
            var gc = new FakeClock(U(2026, 11, 30, 9, 0), London);
            var ctl = new Controller(false, gc, new RecordingNotifier(), new ClockData()); ctl.RemotePush = line => null;
            ctl.GamingNow = () => true; ctl.E.Tick();
            ctl.Command("pomodoro start"); gc.AdvanceSeconds(25 * 60); lock (ctl.Gate) ctl.E.Tick();
            Ok(ctl.Routes.Count == 1 && ctl.Routes[0].Way == Way.Banner && ctl.Routes[0].Repeats == 1, "focus: a round ending during a game = a quiet banner, one short sound (" + (ctl.Routes.Count > 0 ? ctl.Routes[0].ToString() : "none") + ")");
            ctl.MonitorsNow = () => Monitors.Parse("\\\\.\\DISPLAY1 0 0 2560 1440 primary\n\\\\.\\DISPLAY2 2560 0 1920 1080");
            ctl.GameMonitorNow = m => m.First(x => x.Primary);
            gc.AdvanceSeconds(5 * 60); lock (ctl.Gate) ctl.E.Tick();
            Ok(ctl.Routes.Count == 2 && ctl.Routes[1].Way == Way.Popup && ctl.Routes[1].Monitor.Device.EndsWith("DISPLAY2"), "focus: ...or the card on the other monitor (" + ctl.Routes[ctl.Routes.Count - 1] + ")");
            var st = ctl.Command("pomodoro status");
            Ok(st.Contains("\"today\":1") && st.Contains("\"streak\":1") && ctl.StatusJson().Contains("\"focusToday\":1"), "pipe: pomodoro status has today / streak; status.json focusToday");
            ctl.Command("pomodoro stop");
            Ok(ctl.Command("open focus") == "ok" && ctl.Command("invoke focus") == "ok", "pipe: open focus, invoke focus");
        }

        // ---------------- 1.6: the sleep timer (pure)
        static void Sleep16()
        {
            var now = U(2026, 11, 30, 22, 0);
            var s = new SleepTimer();
            Ok(s.Step(now, false).Count == 0 && !s.On, "sleep: off = nothing");
            bool threw = false; try { s.Start(now, 30, false, SleepThen.None); } catch (ArgumentException) { threw = true; }
            Ok(threw && !s.On, "sleep: nothing to do (no media, then nothing) is refused");
            threw = false; try { s.Start(now, 0, true, SleepThen.None); } catch (ArgumentException) { threw = true; }
            Ok(threw, "sleep: 0 minutes is refused");
            // media only
            s.Start(now, 30, true, SleepThen.None);
            Ok(s.On && Near(s.Left(now.AddMinutes(10)), 1200, 1e-6) && s.Step(now.AddMinutes(29.9), false).Count == 0, "sleep: counts down, nothing before its time");
            var l = s.Step(now.AddMinutes(30), false);
            Ok(l.SequenceEqual(new[] { SleepActs.Media, SleepActs.Ended }) && !s.On && s.Note.Contains("paused"), "sleep: at its time = pause what's playing, done (" + string.Join(",", l) + ")");
            // screens
            s.Start(now, 10, true, SleepThen.Screens); l = s.Step(now.AddMinutes(10), false);
            Ok(l.SequenceEqual(new[] { SleepActs.Media, SleepActs.Screens, SleepActs.Ended }) && !s.On, "sleep: media then the screens off - no countdown needed");
            s.Start(now, 10, false, SleepThen.Screens); l = s.Step(now.AddMinutes(10), false);
            Ok(l.SequenceEqual(new[] { SleepActs.Screens, SleepActs.Ended }), "sleep: screens only");
            // sleep: media now, then the 60 s countdown, then sleep
            s.Start(now, 20, true, SleepThen.Sleep); var end = now.AddMinutes(20);
            l = s.Step(end, false);
            Ok(l.SequenceEqual(new[] { SleepActs.Media, SleepActs.Countdown }) && s.On && s.Counting && Near(s.CountdownLeft(end), 60, 1e-6), "sleep: at its time = media paused, a 60 s countdown starts");
            Ok(s.Step(end.AddSeconds(30), false).Count == 0 && s.Step(end.AddSeconds(59.5), false).Count == 0 && s.Counting, "sleep: nothing during the countdown (media not paused twice)");
            Ok(!s.Add(end, 15), "sleep: no +15 min in the countdown");
            l = s.Step(end.AddSeconds(60), false);
            Ok(l.SequenceEqual(new[] { SleepActs.Sleep }) && !s.On && !s.Counting, "sleep: after 60 s = sleep (once)");
            Ok(s.Step(end.AddSeconds(61), false).Count == 0, "sleep: ...and never again");
            // cancel in the countdown
            s.Start(now, 20, false, SleepThen.Shutdown); s.Step(end, false);
            Ok(s.Counting && s.Cancel("x") && !s.On && s.Step(end.AddSeconds(90), false).Count == 0, "sleep: Cancel in the countdown = nothing happens");
            // shut down; "now" from the card
            s.Start(now, 20, false, SleepThen.Shutdown); s.Step(end, false);
            l = s.Now(end.AddSeconds(5));
            Ok(l.SequenceEqual(new[] { SleepActs.Shutdown }) && !s.On, "sleep: Shut down now from the countdown");
            Ok(s.Now(end).Count == 0, "sleep: \"now\" does nothing when there's no countdown");
            // a game: sleep waits for it to close, then counts down
            s.Start(now, 20, true, SleepThen.Sleep);
            l = s.Step(end, true);
            Ok(l.SequenceEqual(new[] { SleepActs.Media }) && s.Held && !s.Counting, "game: media paused, sleep waits for the game");
            Ok(s.Step(end.AddMinutes(30), true).Count == 0 && s.Held, "game: still waiting while it runs (even long after)");
            l = s.Step(end.AddMinutes(31), false);
            Ok(l.SequenceEqual(new[] { SleepActs.Countdown }) && s.Counting && !s.Held, "game: closed = the 60 s countdown starts");
            l = s.Step(end.AddMinutes(31).AddSeconds(20), true);
            Ok(l.Count == 0 && s.Held && !s.Counting, "game: one starting in the countdown stops it (waiting again)");
            s.Step(end.AddMinutes(40), false); l = s.Step(end.AddMinutes(41), false);
            Ok(l.SequenceEqual(new[] { SleepActs.Sleep }), "game: ...and it counts down again after");
            s.Start(now, 20, false, SleepThen.Screens);
            Ok(s.Step(end, true).Count == 0 && s.Held && s.Step(end.AddMinutes(5), false).SequenceEqual(new[] { SleepActs.Screens, SleepActs.Ended }), "game: the screens stay on during a game, go off after it");
            s.Start(now, 20, true, SleepThen.None);
            Ok(s.Step(end, true).SequenceEqual(new[] { SleepActs.Media, SleepActs.Ended }), "game: pausing media alone doesn't wait");
            // late (the PC slept / Hallow Clock was closed): nothing at all
            s.Start(now, 20, true, SleepThen.Shutdown);
            l = s.Step(end.AddMinutes(SleepTimer.LateMinutes + 1), false);
            Ok(l.SequenceEqual(new[] { SleepActs.Ended }) && !s.On && s.Note.Contains("nothing was done"), "late: ended while asleep = nothing is done (no media key, no shut down)");
            s.Start(now, 20, false, SleepThen.Sleep); s.Step(end, false);
            l = s.Step(end.AddMinutes(SleepTimer.LateMinutes + 2), false);
            Ok(l.SequenceEqual(new[] { SleepActs.Ended }) && !s.On, "late: the countdown ran out while asleep = nothing is done");
            // +15 min
            s.Start(now, 20, true, SleepThen.None);
            Ok(s.Add(now, 15) && Near(s.Left(now), 35 * 60, 1e-6) && s.Step(end, false).Count == 0, "sleep: +15 min moves its time");
            s.Cancel(null);
            Ok(SleepTimer.Plan(true, SleepThen.Sleep) == "Pauses what's playing, then puts the PC to sleep" && SleepTimer.Plan(false, SleepThen.Shutdown) == "Shuts the PC down" && SleepTimer.Plan(true, SleepThen.None) == "Pauses what's playing", "sleep words: the plan in a sentence");
            Ok(SleepThen.Valid("banana") == SleepThen.None && SleepThen.Valid(SleepThen.Shutdown) == SleepThen.Shutdown, "sleep words: unknown = nothing more");
        }

        // ---------------- 1.6: the sleep timer through the controller (test mode: the recording FakePower - nothing really happens)
        static void SleepCtl16()
        {
            var clock = new FakeClock(U(2026, 11, 30, 22, 0), London);
            var ctl = new Controller(false, clock, new RecordingNotifier(), new ClockData()); ctl.RemotePush = line => null;
            bool gaming = false; ctl.GamingNow = () => gaming; ctl.E.Tick();
            Ok(ctl.Power is FakePower && ctl.FakePower != null && !(ctl.Power is RealPower), "sleep: test mode uses the recording stand-in, never the real power calls");
            var r = ctl.Command("sleep 1 media sleep");
            Ok(r.StartsWith("ok ") && r.Contains("\"on\":true") && r.Contains("\"then\":\"sleep\"") && ctl.E.Sleep.On, "pipe: sleep 1 media sleep (" + r + ")");
            Ok(ctl.StatusJson().Contains("\"sleepTimerOn\":true") && ctl.StatusJson().Contains("\"sleepTimerSeconds\":60"), "status.json: sleepTimerOn / sleepTimerSeconds");
            clock.AdvanceSeconds(61); ctl.SleepStep();
            Ok(ctl.FakePower.Done.SequenceEqual(new[] { SleepActs.Media }) && ctl.CountdownsShown == 1 && ctl.StatusJson().Contains("\"sleepCountdown\":true"), "sleep: media paused (stand-in), the countdown shown, status says so");
            Ok(ctl.TrayText().Contains("Going to sleep in 1:00"), "tray: the countdown in the tooltip");
            r = ctl.Command("sleep cancel");
            clock.AdvanceSeconds(120); ctl.SleepStep();
            Ok(r.StartsWith("ok ") && !ctl.E.Sleep.On && !ctl.FakePower.Done.Contains(SleepActs.Sleep), "pipe: sleep cancel in the countdown = no sleep");
            Ok(ctl.Command("sleep cancel").StartsWith("error"), "pipe: cancel when off = error");
            // shut down after the countdown (the stand-in records it; nothing shuts down)
            ctl.Command("sleep 1 nomedia shutdown"); clock.AdvanceSeconds(60); ctl.SleepStep(); clock.AdvanceSeconds(60); ctl.SleepStep();
            Ok(ctl.FakePower.Done.Last() == SleepActs.Shutdown && ctl.FakePower.Done.Count(x => x == SleepActs.Media) == 1 && !ctl.E.Sleep.On, "sleep: shut down after the countdown (recorded only)");
            // a game holds it
            gaming = true; ctl.Command("sleep 1 screens"); clock.AdvanceSeconds(61); ctl.SleepStep();
            Ok(ctl.E.Sleep.Held && !ctl.FakePower.Done.Contains(SleepActs.Screens) && ctl.Command("sleep").Contains("\"waitingForGame\":true"), "sleep: during a game the screens wait (pipe says waitingForGame)");
            gaming = false; ctl.SleepStep();
            Ok(ctl.FakePower.Done.Last() == SleepActs.Screens && !ctl.E.Sleep.On, "sleep: the game closed = the screens go off");
            // pipe words, add, errors
            Ok(ctl.Command("sleep 0").StartsWith("error") && ctl.Command("sleep 10 nomedia none").StartsWith("error") && ctl.Command("sleep 10 banana").StartsWith("error") && ctl.Command("sleep 2000").StartsWith("error"), "pipe: sleep 0 / nothing to do / unknown word / over a day = errors");
            ctl.Command("sleep 10"); r = ctl.Command("sleep add 5");
            Ok(r.Contains("\"seconds\":900") && r.Contains("\"media\":true") && r.Contains("\"then\":\"none\""), "pipe: sleep 10 (media by default) + sleep add 5 = 15 min");
            Ok(ctl.S.SleepMinutes == 10 && ctl.S.SleepMedia && ctl.S.SleepThen == SleepThen.None, "sleep: the last choice is remembered for the tray item");
            // the tray / Hub menu
            var menu = ctl.MenuItems().Cast<Dictionary<string, object>>().Select(x => (string)x["id"]).ToList();
            Ok(menu.Contains("sleep-cancel") && !menu.Contains("sleep10"), "menu: Cancel the sleep timer while it's on");
            Ok(ctl.Invoke("sleep-cancel") == null && !ctl.E.Sleep.On, "menu: invoke sleep-cancel");
            menu = ctl.MenuItems().Cast<Dictionary<string, object>>().Select(x => (string)x["id"]).ToList();
            Ok(menu.Contains("sleep10") && ctl.Invoke("sleep10") == null && ctl.E.Sleep.On && ctl.Invoke("sleep0") == "unknown item", "menu: Sleep timer 10 min (the last length) starts it");
            ctl.CancelSleep();
            // a restart cancels it (it's never saved)
            Ok(!ctl.E.D.ToJson().ToLowerInvariant().Contains("sleep"), "sleep: never saved in clock.json (a restart cancels it)");
            // settings: older files load the defaults; bad values are fixed
            var sf = Path.Combine(Dir, "settings.json"); File.WriteAllText(sf, "{\"Volume\":50,\"SleepThen\":\"explode\",\"SleepMinutes\":99999}");
            var ls = ClockSettings.Load(); Ok(ls.Volume == 50 && ls.SleepThen == SleepThen.None && ls.SleepMinutes == 24 * 60 && ls.SleepMedia, "settings: odd sleep values are fixed");
            File.WriteAllText(sf, "{\"Volume\":50}"); ls = ClockSettings.Load();
            Ok(ls.SleepMinutes == 30 && ls.SleepMedia && ls.SleepThen == SleepThen.None, "settings: a 1.5 settings file loads the sleep defaults (30 min, pause media)");
            File.Delete(sf);
        }

        // ---------------- 1.6: alarms over the pipe with days
        static void Alarms16()
        {
            int d;
            Ok(Entry.Days("weekdays", out d) && d == Alarm.Weekdays && Entry.Days("Weekends", out d) && d == Alarm.Weekend && Entry.Days("daily", out d) && d == Alarm.Every && Entry.Days("once", out d) && d == 0, "days: weekdays / weekends / daily / once");
            Ok(Entry.Days("mon,wed,fri", out d) && d == ((1 << 1) | (1 << 3) | (1 << 5)) && Entry.Days("mon-fri", out d) && d == Alarm.Weekdays && Entry.Days("sat+sun", out d) && d == Alarm.Weekend, "days: mon,wed,fri / mon-fri / sat+sun");
            Ok(Entry.Days("fri-mon", out d) && d == ((1 << 5) | (1 << 6) | (1 << 0) | (1 << 1)) && Entry.Days("tue/thu", out d) && d == ((1 << 2) | (1 << 4)) && Entry.Days("Tuesday,Thursday", out d) && d == ((1 << 2) | (1 << 4)), "days: fri-mon wraps the weekend; tue/thu; full names");
            Ok(!Entry.Days("banana", out d) && !Entry.Days("", out d) && !Entry.Days("m", out d) && !Entry.Days("mon-", out d) && !Entry.Days("gym", out d), "days: words that aren't days");
            var clock = new FakeClock(U(2026, 11, 28, 14, 5), London);
            var ctl = new Controller(false, clock, new RecordingNotifier(), new ClockData()); ctl.RemotePush = line => null;
            var r = ctl.Command("alarm 7:30 weekdays Gym");
            var a = ctl.E.D.Alarms.LastOrDefault();
            Ok(r.StartsWith("ok ") && a != null && a.Hour == 7 && a.Minute == 30 && a.Days == Alarm.Weekdays && a.Label == "Gym" && r.Contains("\"days\":\"Weekdays\"") && r.Contains("\"next\":\"2026-11-30T07:30:00\""), "pipe: alarm 7:30 weekdays Gym -> Monday 07:30 (" + r + ")");
            r = ctl.Command("alarm 10pm Read a book"); a = ctl.E.D.Alarms.Last();
            Ok(r.StartsWith("ok ") && a.Hour == 22 && a.Days == 0 && a.Label == "Read a book", "pipe: alarm 10pm Read a book -> once, the words are its name");
            r = ctl.Command("alarm 6:45 mon,thu"); a = ctl.E.D.Alarms.Last();
            Ok(r.StartsWith("ok ") && a.Days == ((1 << 1) | (1 << 4)) && a.Label == null && a.DaysText == "Mon Thu", "pipe: alarm 6:45 mon,thu (no name)");
            Ok(ctl.Command("alarm").StartsWith("error") && ctl.Command("alarm 25:00").StartsWith("error") && ctl.Command("alarm soon").StartsWith("error"), "pipe: alarm with no / a bad time = error");
            Ok(ctl.Command("list").Contains("\"label\":\"Gym\"") && ctl.Command("list").Contains("\"worldClocks\":[]") && ctl.Command("list").Contains("\"sleep\":{"), "pipe: list has the alarm, worldClocks and sleep");
        }

        // ---------------- 1.6: the new pages in dark and light, full width and the narrowest
        static void Pages16()
        {
            Snap.On = true;
            foreach (var light in new[] { false, true })
            {
                Look.IsLight = light; Accent.Hex = Accent.Own; Program.LoadTheme(Application.Current);
                var look = light ? "-light" : "-dark";
                var c = Snaps.Seeded(); c.E.Dismiss(null); Snaps.Seed16(c); var mw = new MainWindow(c);
                Action<string, string> draw = (page, name) =>
                {
                    foreach (var w in new[] { 1000.0, mw.MinWidth })
                    {
                        mw.Go(page); var file = Path.Combine(Dir, "p16-" + name + "-" + w + look + ".png");
                        bool ok = true; string err = null;
                        try { Snap.Save(mw, file, w, 0); } catch (Exception ex) { ok = false; err = ex.Message; }
                        Ok(ok && File.Exists(file) && new FileInfo(file).Length > 5000, "page 1.6: " + name + " draws at " + w + " px in " + look.Substring(1) + (err != null ? " (" + err + ")" : ""));
                    }
                };
                draw("clocks", "clocks"); draw("focus", "focus"); draw("timers", "sleep");
                mw.Go("clocks"); var texts = Texts(mw.Content as DependencyObject);
                Ok(texts.Contains("Tokyo") && texts.Contains("Osaka") && texts.Any(t => t.StartsWith("Night") || t.StartsWith("Morning") || t.StartsWith("Evening") || t.StartsWith("Afternoon")) && texts.Any(t => t.Contains("UTC+09:00")), "page 1.6: the clocks show day / night and the offset");
                Ok(texts.Contains("CONVERT A TIME") && texts.Any(t => t.StartsWith("Here (London)")), "page 1.6: the converter is under the clocks");
                mw.ClockSearch = "sao"; mw.Go("clocks"); texts = Texts(mw.Content as DependencyObject);
                Ok(texts.Contains("S\u00E3o Paulo") && texts.Contains("Add"), "page 1.6: typing in the search lists S\u00E3o Paulo with Add");
                Ok(mw.AddClockHit(Places.Search("sao", 1)[0]) && c.E.D.Clocks.Any(x => x.Zone == "E. South America Standard Time") && mw.ClockSearch == "", "page 1.6: Add puts the clock in (and clears the search)");
                mw.ClockSearch = "qqzzxx"; mw.Go("clocks"); texts = Texts(mw.Content as DependencyObject);
                Ok(texts.Any(t => t.StartsWith("Nothing called")), "page 1.6: a search that finds nothing says so");
                mw.ClockSearch = ""; mw.ConvTime = "9:00"; mw.ConvDay = "2026-11-30"; mw.ConvFrom = "Tokyo Standard Time";
                var cr = mw.ConvertNow();
                Ok(cr.Ok && cr.Rows[0].Name == "Tokyo" && cr.Rows.Any(x => x.Name == "Here (London)" && x.Local == L(2026, 11, 30, 0, 0)), "page 1.6: convert from Tokyo 09:00 = 00:00 here");
                mw.ConvTime = ""; mw.ConvDay = ""; mw.ConvFrom = "";
                mw.Go("focus"); texts = Texts(mw.Content as DependencyObject);
                Ok(texts.Contains("TODAY") && texts.Contains("3") && texts.Contains("Start focus") && texts.Any(t => t.StartsWith("Last 30 days:")), "page 1.6: Focus shows today's sessions and Start focus");
                mw.Go("timers"); texts = Texts(mw.Content as DependencyObject);
                Ok(texts.Contains("Start sleep timer") && texts.Contains("30 min"), "page 1.6: the sleep timer card on Timers");
                // the countdown bar on every page
                c.E.StartSleep(1, true, SleepThen.Sleep); ((FakeClock)c.E.Clock).AdvanceSeconds(61); c.SleepStep();
                mw.Go("alarms"); texts = Texts(mw.Content as DependencyObject);
                Ok(texts.Any(t => t.StartsWith("Going to sleep in")) && texts.Contains("Cancel") && texts.Contains("Sleep now"), "page 1.6: the countdown bar shows on every page with Cancel / Sleep now");
                draw("alarms", "countdown");
                c.CancelSleep(); mw.Go("alarms");
                Ok(!Texts(mw.Content as DependencyObject).Any(t => t.StartsWith("Going to sleep")), "page 1.6: Cancel takes the bar away");
                // keys
                Ok(mw.PageKey(Key.D4, ModifierKeys.Control) && mw.Page == "focus" && mw.PageKey(Key.OemComma, ModifierKeys.Control) && mw.Page == "settings" && !mw.PageKey(Key.D4, ModifierKeys.None) && !mw.PageKey(Key.D9, ModifierKeys.Control), "keys: Ctrl+4 = Focus, Ctrl+, = Settings (plain 4 / Ctrl+9 do nothing)");
                // a lot of clocks still draws quickly
                foreach (var z in TimeZoneInfo.GetSystemTimeZones().Take(60)) c.E.AddClock(z.Id, null);
                var sw = Stopwatch.StartNew(); mw.Go("clocks"); Snap.Save(mw, Path.Combine(Dir, "p16-many" + look + ".png"), 1000, 0); sw.Stop();
                Ok(c.E.D.Clocks.Count >= 60 && sw.ElapsedMilliseconds < 8000, "page 1.6: " + c.E.D.Clocks.Count + " world clocks + the converter draw in " + sw.ElapsedMilliseconds + " ms");
                mw.CloseForReal();
            }
            Look.IsLight = false; Snap.On = false; Program.LoadTheme(Application.Current);
        }

        // ---------------- 1.6: the sleep timer pauses only what is playing - it never starts anything (made-up players only)
        static void Media16()
        {
            int keys = 0; Func<bool> key = () => { keys++; return true; };
            var p = new FakeMediaSession(true);
            Ok(MediaPause.Run(new List<IMediaSession> { p }, p, key) == 1 && !p.IsPlaying && keys == 0, "media: playing -> paused (asked to pause, no key)");
            var q = new FakeMediaSession(false);
            Ok(MediaPause.Run(new List<IMediaSession> { q }, q, key) == 0 && !q.IsPlaying && q.PauseCalls == 0 && keys == 0, "media: paused -> stays paused (not touched, no key)");
            Ok(MediaPause.Run(new List<IMediaSession>(), null, key) == 0 && keys == 0, "media: no session -> nothing");
            Ok(MediaPause.Run(null, null, key) == 0 && keys == 0, "media: Windows' list not available -> nothing (no blind key)");
            var a = new FakeMediaSession(true); var b = new FakeMediaSession(false); var c2 = new FakeMediaSession(true);
            Ok(MediaPause.Run(new List<IMediaSession> { a, b, c2 }, b, key) == 2 && !a.IsPlaying && !b.IsPlaying && !c2.IsPlaying && b.PauseCalls == 0 && keys == 0, "media: two playing + one paused -> both paused, the paused one untouched");
            var r = new FakeMediaSession(true) { Refuses = true };
            Ok(MediaPause.Run(new List<IMediaSession> { r }, r, key) == 1 && keys == 1, "media: a playing one that won't pause -> the key once (it's the current one and playing)");
            keys = 0; var r2 = new FakeMediaSession(true) { Refuses = true }; var idle = new FakeMediaSession(false);
            Ok(MediaPause.Run(new List<IMediaSession> { r2, idle }, idle, key) == 0 && keys == 0 && !idle.IsPlaying, "media: ...but not when the key would go to a paused one (it would start it)");
            Ok(MediaPause.Run(new List<IMediaSession> { r2 }, null, key) == 0 && keys == 0, "media: ...nor with no current session");
            // through the controller (FakePower with made-up players)
            var clock = new FakeClock(U(2026, 11, 30, 22, 0), London);
            var ctl = new Controller(false, clock, new RecordingNotifier(), new ClockData()); ctl.RemotePush = line => null; ctl.GamingNow = () => false; ctl.E.Tick();
            var fp = ctl.FakePower; var player = new FakeMediaSession(true); fp.Sessions = new List<FakeMediaSession> { player }; fp.Current = player;
            ctl.Command("sleep 1"); clock.AdvanceSeconds(61); ctl.SleepStep();
            Ok(!player.IsPlaying && fp.KeysSent == 0 && ctl.E.Sleep.Note.Contains("paused what was playing"), "sleep: the playing player is paused, no key");
            ctl.Command("sleep 1"); clock.AdvanceSeconds(61); ctl.SleepStep();
            Ok(!player.IsPlaying && fp.KeysSent == 0 && player.PauseCalls == 1 && ctl.E.Sleep.Note.Contains("nothing was playing"), "sleep: already paused -> stays paused, and it says nothing was playing");
            fp.Sessions = new List<FakeMediaSession>(); fp.Current = null; ctl.Command("sleep 1 media screens"); clock.AdvanceSeconds(61); ctl.SleepStep();
            Ok(fp.KeysSent == 0 && fp.Done.Last() == SleepActs.Screens && ctl.E.Sleep.Note.Contains("turned the screens off (nothing was playing)"), "sleep: no player at all -> nothing paused, the screens still go off");
            Ok(!(ctl.Power is RealPower), "media: tests never reach Windows' real media sessions");
        }
    }
}
