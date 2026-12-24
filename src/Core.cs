// Hallow Clock - the clock itself: timers (pause / resume / +1 min), alarms (one-off or by weekday, snooze, any time zone), the
// stopwatch with laps, quick reminders and world clocks. Every time is kept in UTC ticks and turned into a local time with the
// time zone's own rules (so DST changes are right), and everything reads the time from an IClock - the tests use a fake one.
// Sleep / wake: anything that came due while the PC slept (or while Hallow Clock wasn't running) fires as soon as it's back, once,
// with a "missed while asleep" note. A repeating alarm that missed several days fires once, then carries on from today.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace HallowClock
{
    // ---------------------------------------------------------------- time source
    public interface IClock { DateTime UtcNow { get; } TimeZoneInfo Zone { get; } }
    public class SystemClock : IClock
    {
        public DateTime UtcNow { get { return DateTime.UtcNow; } }
        public TimeZoneInfo Zone { get { return TimeZoneInfo.Local; } }
    }
    public class FakeClock : IClock
    {
        public DateTime Utc; public TimeZoneInfo Z;
        public FakeClock(DateTime utc, TimeZoneInfo zone) { Utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc); Z = zone ?? TimeZoneInfo.Utc; }
        public DateTime UtcNow { get { return Utc; } }
        public TimeZoneInfo Zone { get { return Z; } }
        public void Advance(TimeSpan t) { Utc = Utc.Add(t); }
        public void AdvanceSeconds(double s) { Utc = Utc.AddSeconds(s); }
        public DateTime Local { get { return TimeZoneInfo.ConvertTimeFromUtc(Utc, Z); } }
        // a local wall time in the fake clock's zone -> set the clock to it
        public void SetLocal(DateTime local) { Utc = Schedule.ToUtc(local, Z); }
    }

    public static class T
    {
        public static DateTime Utc(long ticks) { return new DateTime(ticks, DateTimeKind.Utc); }
        public static long Ticks(DateTime utc) { return utc.Ticks; }
        public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        // "4:05", "1:02:03", "0:09"
        public static string Span(double seconds)
        {
            var s = (long)Math.Ceiling(Math.Max(0, seconds - 1e-6));
            long h = s / 3600, m = (s / 60) % 60, sec = s % 60;
            return h > 0 ? h + ":" + m.ToString("00") + ":" + sec.ToString("00") : m + ":" + sec.ToString("00");
        }
        // the stopwatch: "1:02.34", "1:02:03.45"
        public static string Watch(double ms)
        {
            var total = (long)Math.Floor(Math.Max(0, ms) / 10);   // hundredths
            long cs = total % 100, s = (total / 100) % 60, m = (total / 6000) % 60, h = total / 360000;
            return (h > 0 ? h + ":" + m.ToString("00") : m.ToString()) + ":" + s.ToString("00") + "." + cs.ToString("00");
        }
        public static string Clock(DateTime local, bool h24) { return local.ToString(h24 ? "HH:mm" : "h:mm tt", Inv); }
        public static string Minutes(double min) { return min == Math.Floor(min) ? ((int)min).ToString(Inv) : min.ToString("0.#", Inv); }
    }

    // ---------------------------------------------------------------- what's saved
    public static class TimerStates { public const string Idle = "idle", Running = "running", Paused = "paused", Done = "done"; }

    [DataContract]
    public class ClockTimer
    {
        [DataMember] public string Id, Label;
        [DataMember] public double TotalSec;     // what it was set to (+ every added minute)
        [DataMember] public double LeftSec;      // what's left while paused / not started
        [DataMember] public long EndTicks;       // UTC, while running
        [DataMember] public string State = TimerStates.Idle;

        public bool Running { get { return State == TimerStates.Running; } }
        public double Remaining(DateTime nowUtc)
        {
            if (State == TimerStates.Running && EndTicks > 0) return Math.Max(0, (T.Utc(EndTicks) - nowUtc).TotalSeconds);
            if (State == TimerStates.Done) return 0;
            return Math.Max(0, LeftSec);
        }
        public void Start(DateTime nowUtc)
        {
            if (State == TimerStates.Running) return;
            if (State == TimerStates.Done || LeftSec <= 0) LeftSec = TotalSec;
            EndTicks = nowUtc.AddSeconds(LeftSec).Ticks; State = TimerStates.Running;
        }
        public void Pause(DateTime nowUtc)
        {
            if (State != TimerStates.Running) return;
            LeftSec = Remaining(nowUtc); EndTicks = 0; State = TimerStates.Paused;
        }
        public void Resume(DateTime nowUtc) { if (State == TimerStates.Paused || State == TimerStates.Idle) Start(nowUtc); }
        // +1 minute: running = ends a minute later; paused / idle = a minute more left; done (ringing) = runs again for that minute
        public void Add(DateTime nowUtc, double seconds)
        {
            TotalSec += seconds;
            if (State == TimerStates.Running) EndTicks = T.Utc(EndTicks).AddSeconds(seconds).Ticks;
            else if (State == TimerStates.Done) { LeftSec = seconds; EndTicks = nowUtc.AddSeconds(seconds).Ticks; State = TimerStates.Running; }
            else LeftSec += seconds;
        }
        public void Reset() { State = TimerStates.Idle; LeftSec = TotalSec; EndTicks = 0; }
        public double Progress(DateTime nowUtc) { return TotalSec <= 0 ? 0 : Math.Max(0, Math.Min(1, 1 - Remaining(nowUtc) / TotalSec)); }
    }

    [DataContract]
    public class Alarm
    {
        [DataMember] public string Id, Label;
        [DataMember] public int Hour, Minute;
        [DataMember] public int Days;            // bit 0 = Sunday ... bit 6 = Saturday; 0 = once (the next time that time comes round)
        [DataMember] public bool On = true;
        [DataMember] public string Zone;         // a Windows time zone id, null = this PC's
        [DataMember] public long NextTicks;      // UTC of the next ring (worked out from the zone's rules)
        [DataMember] public long SnoozeTicks;    // UTC, 0 = not snoozed
        [DataMember] public string Sound;        // null = the default sound
        // 1.2 (all off / empty in older files, which load as before)
        [DataMember] public int EveryDays;       // 2..365 = every N days counted from From (Days is then ignored); 0 = by Days
        [DataMember] public string From;         // "yyyy-MM-dd" on the alarm's clock: the first day of an every-N-days alarm
        [DataMember] public long SkipTicks;      // UTC of the one ring that's skipped (0 = none); clears itself once that time has gone
        [DataMember] public bool Ramp;           // gentle wake: outside games the sound starts quiet and builds up over Tones.RampSeconds
        public const int MaxEveryDays = 365;
        public bool Repeats { get { return Days != 0 || EveryDays >= 2; } }
        public static readonly int Weekdays = 0x3E, Weekend = 0x41, Every = 0x7F;
        public bool On_(DayOfWeek d) { return (Days & (1 << (int)d)) != 0; }
        public string DaysText
        {
            get
            {
                if (EveryDays >= 2) return "Every " + EveryDays + " days";
                if (Days == 0) return "Once"; if (Days == Every) return "Every day"; if (Days == Weekdays) return "Weekdays"; if (Days == Weekend) return "Weekends";
                var names = new[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" }; var l = new List<string>();
                for (int i = 1; i <= 7; i++) { var d = i % 7; if ((Days & (1 << d)) != 0) l.Add(names[d]); }
                return string.Join(" ", l);
            }
        }
    }

    // what the alarm forms (new and edit) hand in
    public class AlarmSpec
    {
        public int Hour, Minute, Days, EveryDays; public string Label, Zone, Sound; public bool Ramp;
        public static AlarmSpec Of(Alarm a) { return new AlarmSpec { Hour = a.Hour, Minute = a.Minute, Days = a.Days, EveryDays = a.EveryDays, Label = a.Label, Zone = a.Zone, Sound = a.Sound, Ramp = a.Ramp }; }
    }

    [DataContract]
    public class Reminder
    {
        [DataMember] public string Id, Text;
        [DataMember] public long DueTicks, CreatedTicks;
    }

    [DataContract]
    public class StopwatchData
    {
        [DataMember] public bool Running;
        [DataMember] public long StartTicks;               // UTC of the last start
        [DataMember] public double AccumMs;                // time before the last start
        [DataMember] public List<double> Laps = new List<double>();   // the total time at each lap press
        public double ElapsedMs(DateTime nowUtc) { return AccumMs + (Running ? Math.Max(0, (nowUtc - T.Utc(StartTicks)).TotalMilliseconds) : 0); }
        public void Start(DateTime nowUtc) { if (Running) return; StartTicks = nowUtc.Ticks; Running = true; }
        public void Stop(DateTime nowUtc) { if (!Running) return; AccumMs = ElapsedMs(nowUtc); Running = false; StartTicks = 0; }
        public bool Lap(DateTime nowUtc) { if (!Running) return false; if (Laps == null) Laps = new List<double>(); Laps.Add(ElapsedMs(nowUtc)); if (Laps.Count > 999) Laps.RemoveAt(0); return true; }
        public void Reset() { Running = false; StartTicks = 0; AccumMs = 0; if (Laps == null) Laps = new List<double>(); Laps.Clear(); }
        // lap n's own length (n = 0 is the first)
        public double LapMs(int n) { if (Laps == null || n < 0 || n >= Laps.Count) return 0; return Laps[n] - (n == 0 ? 0 : Laps[n - 1]); }
    }

    [DataContract]
    public class WorldClock
    {
        [DataMember] public string Zone, Label;   // Windows time zone id; Label null = the zone's city names
        [DataMember] public bool Pinned;          // 1.6: shown in the tray icon's tooltip (at most ClockEngine.MaxPins)
        public string Name(TimeZoneInfo tz) { return string.IsNullOrWhiteSpace(Label) ? Schedule.City(tz) : Label; }
        // the same clock: its zone, and its name (a blank name matches the zone's own city name too)
        public bool Is(string zone, string label)
        {
            if (Zone != zone) return false;
            if (string.Equals(Label ?? "", label ?? "", StringComparison.OrdinalIgnoreCase)) return true;
            var tz = Label == null && label != null ? Places.Find(zone) : null;
            return tz != null && string.Equals(Schedule.City(tz), label.Trim(), StringComparison.OrdinalIgnoreCase);
        }
    }
    // 1.6: focus sessions per day (a focus round that ran to its end), on this PC's calendar
    [DataContract]
    public class FocusDay
    {
        [DataMember] public string Date;      // "yyyy-MM-dd"
        [DataMember] public int Sessions;
        [DataMember] public double Minutes;
    }

    // 1.3: the pomodoro - focus / short break rounds, then a long break, each one an ordinary timer (TimerId) that the next replaces
    public static class Phases { public const string Focus = "focus", Short = "short", Long = "long"; }
    [DataContract]
    public class PomodoroData
    {
        [DataMember] public bool On;
        [DataMember] public string Phase = Phases.Focus;
        [DataMember] public int Round = 1;          // the focus round now (or the one just finished, during its break)
        [DataMember] public string TimerId;         // the timer running this part
        [DataMember] public List<FocusDay> Days = new List<FocusDay>();   // 1.6: sessions per day, the last FocusDaysKept days (missing in older files = none)
        public const int FocusDaysKept = 90;
        public static List<FocusDay> Keep(List<FocusDay> l) { return l.Count <= FocusDaysKept ? l : l.OrderBy(x => x.Date, StringComparer.Ordinal).Skip(l.Count - FocusDaysKept).ToList(); }
        public bool Break { get { return Phase == Phases.Short || Phase == Phases.Long; } }
    }

    [DataContract]
    public class ClockData
    {
        [DataMember] public List<ClockTimer> Timers = new List<ClockTimer>();
        [DataMember] public List<Alarm> Alarms = new List<Alarm>();
        [DataMember] public List<Reminder> Reminders = new List<Reminder>();
        [DataMember] public StopwatchData Stopwatch = new StopwatchData();
        [DataMember] public List<WorldClock> Clocks = new List<WorldClock>();
        [DataMember] public int NextId = 1;
        [DataMember] public long LastTickTicks;   // UTC of the last check (so a restart knows what it missed)
        [DataMember] public PomodoroData Pomodoro = new PomodoroData();   // 1.3 (missing in older files = off)
        [DataMember] public List<AwayEntry> Away = new List<AwayEntry>();   // 1.5: the Missed list, last 24 h (missing in older files = empty)
        [DataMember] public List<Countdown> Countdowns = new List<Countdown>();   // 1.7 (missing in older files = none)
        [DataMember] public List<Sequence> Sequences = new List<Sequence>();      // 1.7

        public void Fix()
        {
            if (Timers == null) Timers = new List<ClockTimer>(); if (Alarms == null) Alarms = new List<Alarm>(); if (Reminders == null) Reminders = new List<Reminder>();
            if (Stopwatch == null) Stopwatch = new StopwatchData(); if (Stopwatch.Laps == null) Stopwatch.Laps = new List<double>(); if (Clocks == null) Clocks = new List<WorldClock>();
            Timers.RemoveAll(t => t == null || t.TotalSec <= 0); Alarms.RemoveAll(a => a == null); Reminders.RemoveAll(r => r == null || r.DueTicks <= 0); Clocks.RemoveAll(c => c == null || string.IsNullOrEmpty(c.Zone));
            foreach (var t in Timers) { if (t.State == null) t.State = TimerStates.Idle; if (t.State == TimerStates.Running && t.EndTicks <= 0) t.Reset(); }
            foreach (var a in Alarms)
            {
                a.Hour = Math.Max(0, Math.Min(23, a.Hour)); a.Minute = Math.Max(0, Math.Min(59, a.Minute)); a.Days &= Alarm.Every;
                a.EveryDays = a.EveryDays < 2 ? 0 : Math.Min(Alarm.MaxEveryDays, a.EveryDays); if (a.EveryDays == 0) a.From = null;
                if (a.Sound != null && !Tones.Valid(a.Sound)) a.Sound = null;
            }
            if (Away == null) Away = new List<AwayEntry>(); Away.RemoveAll(x => x == null || x.FiredTicks <= 0);
            if (Pomodoro == null) Pomodoro = new PomodoroData();
            if (Pomodoro.Phase != Phases.Short && Pomodoro.Phase != Phases.Long) Pomodoro.Phase = Phases.Focus;
            if (Pomodoro.Round < 1) Pomodoro.Round = 1;
            if (Pomodoro.Days == null) Pomodoro.Days = new List<FocusDay>();   // 1.6
            Pomodoro.Days.RemoveAll(x => x == null || x.Sessions <= 0 || x.Date == null);
            Pomodoro.Days = PomodoroData.Keep(Pomodoro.Days);
            if (Pomodoro.On && !Timers.Any(t => t.Id == Pomodoro.TimerId)) { Pomodoro.On = false; Pomodoro.TimerId = null; }   // its timer was removed
            // 1.7
            if (Countdowns == null) Countdowns = new List<Countdown>(); if (Sequences == null) Sequences = new List<Sequence>();
            Countdowns.RemoveAll(x => x == null || x.Id == null || x.Day.Year < HallowClock.Countdowns.MinYear || x.Day.Year > HallowClock.Countdowns.MaxYear);
            foreach (var x in Countdowns) { x.Hour = Math.Max(-1, Math.Min(23, x.Hour)); x.Minute = Math.Max(0, Math.Min(59, x.Minute)); if (string.IsNullOrWhiteSpace(x.Name)) x.Name = "Countdown"; }
            Sequences.RemoveAll(x => x == null || x.Id == null || !x.Fix());
            int max = 0;
            foreach (var id in Timers.Select(x => x.Id).Concat(Alarms.Select(x => x.Id)).Concat(Reminders.Select(x => x.Id)).Concat(Countdowns.Select(x => x.Id)).Concat(Sequences.Select(x => x.Id)))
            { int n; if (id != null && id.Length > 1 && int.TryParse(id.Substring(1), out n)) max = Math.Max(max, n); }
            if (NextId <= max) NextId = max + 1;
        }

        static DataContractJsonSerializer Ser() { return new DataContractJsonSerializer(typeof(ClockData), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }); }
        public static ClockData LoadFrom(string path)
        {
            try
            {
                if (File.Exists(path))
                    using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { var d = (ClockData)Ser().ReadObject(f); if (d != null) { d.Fix(); return d; } }
            }
            catch { }
            var e = new ClockData(); e.Fix(); return e;
        }
        static readonly object saveLock = new object();
        public void SaveTo(string path)
        {
            lock (saveLock)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    var tmp = path + ".tmp";
                    using (var f = File.Create(tmp)) Ser().WriteObject(f, this);
                    if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
                }
                catch { }
            }
        }
        public string ToJson() { using (var ms = new MemoryStream()) { Ser().WriteObject(ms, this); return Encoding.UTF8.GetString(ms.ToArray()); } }
    }

    // ---------------------------------------------------------------- alarm times
    public static class Schedule
    {
        // a wall time in a zone -> UTC. A time that doesn't exist (the hour the clocks skip in spring) rings when the clocks jump
        // (the first minute after the gap); a time that happens twice (the hour repeated in autumn) rings the first time only.
        public static DateTime ToUtc(DateTime local, TimeZoneInfo tz)
        {
            local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
            if (tz.IsInvalidTime(local))
            {
                var probe = new DateTime(local.Year, local.Month, local.Day, local.Hour, local.Minute, 0);
                for (int i = 0; i < 24 * 60 && tz.IsInvalidTime(probe); i++) probe = probe.AddMinutes(1);
                local = probe;
            }
            if (tz.IsAmbiguousTime(local))
            {
                var offs = tz.GetAmbiguousTimeOffsets(local);
                var first = offs.Max();   // the larger offset = the earlier moment (still summer time)
                return DateTime.SpecifyKind(local - first, DateTimeKind.Utc);
            }
            return TimeZoneInfo.ConvertTimeToUtc(local, tz);
        }
        public static DateTime ToLocal(DateTime utc, TimeZoneInfo tz) { return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), tz); }

        // the first ring strictly after afterUtc
        public static DateTime Next(Alarm a, DateTime afterUtc, TimeZoneInfo tz)
        {
            var localNow = ToLocal(afterUtc, tz);
            if (a.EveryDays >= 2)
            {
                // 1.2: every N days - the days N apart from From (on the alarm's own clock, so a DST change doesn't shift it)
                var anchor = FromDate(a.From, localNow.Date);
                var start = anchor > localNow.Date ? anchor : localNow.Date;
                for (int i = 0; i <= a.EveryDays + 1; i++)
                {
                    var day = start.AddDays(i);
                    if ((day - anchor).Days % a.EveryDays != 0) continue;
                    var utc = ToUtc(day.AddHours(a.Hour).AddMinutes(a.Minute), tz);
                    if (utc > afterUtc) return utc;
                }
                return afterUtc.AddDays(1);
            }
            for (int i = 0; i <= 8; i++)
            {
                var day = localNow.Date.AddDays(i);
                if (a.Days != 0 && !a.On_(day.DayOfWeek)) continue;
                var utc = ToUtc(day.AddHours(a.Hour).AddMinutes(a.Minute), tz);
                if (utc > afterUtc) return utc;
            }
            return afterUtc.AddDays(1);   // can't happen (every week has the day), but never "never"
        }
        public static DateTime FromDate(string s, DateTime fallback)
        {
            DateTime d; return DateTime.TryParseExact(s ?? "", "yyyy-MM-dd", T.Inv, DateTimeStyles.None, out d) ? d.Date : fallback.Date;
        }
        public static TimeZoneInfo Zone(string id, TimeZoneInfo fallback)
        {
            if (string.IsNullOrEmpty(id)) return fallback;
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { return fallback; }
        }
        // "UTC+05:30", "UTC-08:00", "UTC"
        public static string OffsetText(TimeSpan o)
        {
            if (o == TimeSpan.Zero) return "UTC";
            var sign = o < TimeSpan.Zero ? "-" : "+"; o = o.Duration();
            return "UTC" + sign + o.Hours.ToString("00") + ":" + o.Minutes.ToString("00");
        }
        // how a world clock compares: "+8 h", "-5 h 30 min", "Same time"
        public static string Diff(TimeSpan d)
        {
            if (d == TimeSpan.Zero) return "Same time";
            var sign = d < TimeSpan.Zero ? "-" : "+"; d = d.Duration();
            return sign + (int)d.TotalHours + " h" + (d.Minutes != 0 ? " " + d.Minutes + " min" : "");
        }
        // a short name for a zone ("Tokyo", "London", "New York")
        public static string City(TimeZoneInfo tz)
        {
            var n = tz.DisplayName ?? tz.Id; var i = n.IndexOf(") ");
            var cities = i >= 0 ? n.Substring(i + 2) : n;
            var first = cities.Split(',')[0].Trim();
            switch (tz.Id)
            {
                case "Eastern Standard Time": return "New York"; case "Pacific Standard Time": return "Los Angeles"; case "Central Standard Time": return "Chicago"; case "Mountain Standard Time": return "Denver";
                case "GMT Standard Time": return "London"; case "Tokyo Standard Time": return "Tokyo"; case "AUS Eastern Standard Time": return "Sydney"; case "India Standard Time": return "New Delhi";
                case "China Standard Time": return "Beijing"; case "W. Europe Standard Time": return "Berlin"; case "Romance Standard Time": return "Paris"; case "Russian Standard Time": return "Moscow";
                case "Korea Standard Time": return "Seoul"; case "Singapore Standard Time": return "Singapore"; case "E. South America Standard Time": return "S\u00E3o Paulo"; case "UTC": return "UTC";
            }
            return first.Length > 0 ? first : tz.Id;
        }
    }

    // ---------------------------------------------------------------- something ringing
    public static class Kinds { public const string Timer = "timer", Alarm = "alarm", Reminder = "reminder"; }
    public class Alert
    {
        public string Id, Kind, ItemId, Title, Text;   // Title: "Tea" / "Alarm 07:00" / "Reminder"; Text: the reminder's words or a note
        public DateTime FiredUtc, DueUtc;
        public bool Missed;                            // came due while the PC slept / Hallow Clock wasn't running
        public string MissedNote;                      // "Missed at 07:00 while your PC was asleep"
        public string MissedWhy;                       // 1.5: AwayWhy.Asleep / AwayWhy.Closed when Missed
        // 1.7
        public bool Quiet;                             // rings, but the sound plays once (a countdown's day)
        public bool Brief;                             // a banner that goes by itself, nothing to answer (a sequence's next step)
        public string Sub;                             // the banner's second line
        public bool Sequence, NoPush;                  // from a timer sequence; not sent to Hallow Remote
        public string Icon { get { return Quiet ? "calendar-days" : Kind == Kinds.Alarm ? "bell" : Kind == Kinds.Reminder ? "note-sticky" : "hourglass-half"; } }
    }

    // ---------------------------------------------------------------- the engine
    public partial class ClockEngine
    {
        public readonly IClock Clock;
        public ClockData D;
        public readonly ClockSettings S;
        public readonly List<Alert> Ringing = new List<Alert>();
        public event Action<Alert> Fired;
        public event Action Changed;          // something to save / redraw
        public const double GapSeconds = 90;      // ticks further apart than this = the PC slept (or the clock was changed)
        public const double MissedSeconds = 60;   // a ring this late counts as missed
        public const double AutoDismissMinutes = 15;
        long lastTick; bool first = true, resumed; int alertSeq;

        public ClockEngine(IClock clock, ClockData data, ClockSettings settings) { Clock = clock; D = data ?? new ClockData(); D.Fix(); S = settings ?? new ClockSettings(); }
        public DateTime Now { get { return Clock.UtcNow; } }
        public DateTime LocalNow { get { return Schedule.ToLocal(Now, Clock.Zone); } }
        public TimeZoneInfo ZoneOf(Alarm a) { return Schedule.Zone(a.Zone, Clock.Zone); }
        void Change() { var h = Changed; if (h != null) try { h(); } catch { } }
        string NewId(string prefix) { return prefix + (D.NextId++); }

        // Windows says the PC woke up: the next tick treats late rings as "missed while asleep"
        public void Resumed() { resumed = true; }

        // ---- 1.5 the Missed list ("while you were away"): who's not there right now (AwayWhy.Locked / Game / Idle; null = you're
        // here). The controller hands in the real one (the session lock, a game, no input for a while); tests hand in their own.
        public Func<string> Presence;
        public string PresenceNow() { var p = Presence; if (p == null) return null; try { return p(); } catch { return null; } }
        public List<AwayEntry> AwayList() { return AwayLog.Recent(D.Away, Now); }
        public int AwayUnseen() { return AwayList().Count(x => !x.Seen); }
        // the ones not said yet - and from now on they have been (once you're back)
        public List<AwayEntry> TakeUntold()
        {
            var l = AwayList().Where(x => !x.Told).ToList();
            foreach (var x in l) x.Told = true;
            if (l.Count > 0) Change(); return l;
        }
        public void SeeAway() { var any = false; foreach (var x in D.Away.Where(x => !x.Seen || !x.Told)) { x.Seen = true; x.Told = true; any = true; } if (any) Change(); }
        public int ClearAway() { var n = D.Away.Count; D.Away.Clear(); if (n > 0) Change(); return n; }

        // checks everything that's due; returns what fired this time
        public List<Alert> Tick()
        {
            var now = Now; var fired = new List<Alert>();
            string why = null;
            if (first) { first = false; if (D.LastTickTicks > 0 && (now - T.Utc(D.LastTickTicks)).TotalSeconds > GapSeconds) why = "closed"; }
            else if (lastTick > 0 && (now - T.Utc(lastTick)).TotalSeconds > GapSeconds) why = "asleep";
            if (resumed) { resumed = false; if (why == null) why = "asleep"; }
            lastTick = now.Ticks; D.LastTickTicks = now.Ticks;
            bool changed = false;

            foreach (var t in D.Timers.ToList())
                if (t.State == TimerStates.Running && t.EndTicks > 0 && T.Utc(t.EndTicks) <= now)
                {
                    var due = T.Utc(t.EndTicks); t.State = TimerStates.Done; t.LeftSec = 0; t.EndTicks = 0; changed = true;
                    if (D.Pomodoro.On && t.Id == D.Pomodoro.TimerId)
                    {
                        // 1.3: a pomodoro part ended - the next one takes its place (running by itself unless PomoAuto is off)
                        if (D.Pomodoro.Phase == Phases.Focus) CountFocus(due, t.TotalSec);   // 1.6: a focus round that ran to its end
                        var title = PomoLabel() + " done"; var next = NextPomodoro(S.PomoAuto);
                        fired.Add(Make(Kinds.Timer, t.Id, title, PomoLabel() + (next.Running ? " - " + T.Minutes(Math.Round(next.TotalSec / 60.0, 1)) + " min, started" : " next - press Start"), due, now, why));
                        continue;
                    }
                    fired.Add(Make(Kinds.Timer, t.Id, string.IsNullOrWhiteSpace(t.Label) ? T.Minutes(Math.Round(t.TotalSec / 60.0, 1)) + " min timer" : t.Label, "Time's up", due, now, why));
                }
            foreach (var a in D.Alarms.ToList())
            {
                var tz = ZoneOf(a);
                if (a.SkipTicks > 0 && T.Utc(a.SkipTicks) <= now) { a.SkipTicks = 0; changed = true; }   // the skipped ring's time has gone
                if (a.SnoozeTicks > 0 && T.Utc(a.SnoozeTicks) <= now)
                {
                    var due = T.Utc(a.SnoozeTicks); a.SnoozeTicks = 0; changed = true;
                    fired.Add(Make(Kinds.Alarm, a.Id, AlarmTitle(a), "Snoozed alarm", due, now, why));
                    continue;
                }
                if (!a.On) continue;
                if (a.NextTicks <= 0) { a.NextTicks = Schedule.Next(a, now, tz).Ticks; changed = true; continue; }
                if (T.Utc(a.NextTicks) <= now)
                {
                    var due = T.Utc(a.NextTicks); changed = true;
                    if (a.Repeats) a.NextTicks = Schedule.Next(a, now, tz).Ticks; else { a.On = false; a.NextTicks = 0; }
                    fired.Add(Make(Kinds.Alarm, a.Id, AlarmTitle(a), a.Repeats ? a.DaysText : null, due, now, why));
                }
            }
            foreach (var r in D.Reminders.ToList())
                if (T.Utc(r.DueTicks) <= now)
                {
                    D.Reminders.Remove(r); changed = true;
                    fired.Add(Make(Kinds.Reminder, r.Id, "Reminder", r.Text, T.Utc(r.DueTicks), now, why));
                }
            if (TickCountdowns(now, why, fired)) changed = true;   // 1.7
            if (TickSequences(now, why, fired)) changed = true;
            // nobody answered for a while: it stops ringing by itself
            List<Alert> stopped;
            lock (Ringing) { stopped = Ringing.Where(x => (now - x.FiredUtc).TotalMinutes >= AutoDismissMinutes).ToList(); foreach (var x in stopped) Ringing.Remove(x); }
            if (stopped.Count > 0) changed = true;
            if (lastDeleted != null && LastDeleted == null) changed = true;   // 1.4: the undo bar's time is up
            // 1.5: the Missed list - what rang while you weren't there, and what nobody answered; older than 24 h goes
            if (AwayLog.Prune(D.Away, now) > 0) changed = true;
            foreach (var x in stopped) if (AwayLog.Find(D.Away, x) == null) { AwayLog.Add(D.Away, x, AwayWhy.Unanswered, false); changed = true; }
            if (fired.Count > 0)
            {
                string here = PresenceNow();
                foreach (var f in fired)
                {
                    var w = AwayLog.Why(f, here);
                    if (w != null && f.Sequence) D.Away.RemoveAll(x => x.ItemId == f.ItemId && x.Kind == f.Kind);   // 1.7: a sequence is on the list once, with its latest step
                    // a late ring while you're here says "Missed at 07:00 ..." on its own card - that's been said already
                    if (w != null) { AwayLog.Add(D.Away, f, w, f.Missed && here == null); changed = true; }
                }
            }
            foreach (var f in fired) { if (!f.Brief) lock (Ringing) Ringing.Add(f); var h = Fired; if (h != null) try { h(f); } catch { } }
            if (changed || fired.Count > 0) Change();
            return fired;
        }
        Alert Make(string kind, string itemId, string title, string text, DateTime due, DateTime now, string why)
        {
            var a = new Alert { Id = "x" + (++alertSeq), Kind = kind, ItemId = itemId, Title = title, Text = text, DueUtc = due, FiredUtc = now };
            if ((now - due).TotalSeconds > MissedSeconds)
            {
                a.Missed = true;
                var when = Schedule.ToLocal(due, Clock.Zone); var today = Schedule.ToLocal(now, Clock.Zone).Date;
                var at = T.Clock(when, S.Use24h) + (when.Date == today ? "" : when.Date == today.AddDays(-1) ? " yesterday" : " on " + when.ToString("ddd d MMM", T.Inv));
                a.MissedNote = "Missed at " + at + (why == "closed" ? " while Hallow Clock wasn't running" : " while your PC was asleep");
                a.MissedWhy = why == "closed" ? AwayWhy.Closed : AwayWhy.Asleep;
            }
            return a;
        }
        public string AlarmTitle(Alarm a)
        {
            var t = new DateTime(2000, 1, 1, a.Hour, a.Minute, 0);
            return string.IsNullOrWhiteSpace(a.Label) ? "Alarm " + T.Clock(t, S.Use24h) : a.Label;
        }

        // ---- timers
        public ClockTimer AddTimer(double seconds, string label, bool start)
        {
            if (seconds <= 0 || double.IsNaN(seconds)) throw new ArgumentException("A timer needs some time on it.");
            seconds = Math.Min(seconds, 100 * 3600);
            var t = new ClockTimer { Id = NewId("t"), Label = Clean(label, 60), TotalSec = seconds, LeftSec = seconds, State = TimerStates.Idle };
            if (start) t.Start(Now);
            D.Timers.Add(t); Change(); return t;
        }
        public ClockTimer Timer(string id) { return D.Timers.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)); }
        public bool Pause(string id) { var t = Timer(id); if (t == null || !t.Running) return false; t.Pause(Now); Change(); return true; }
        public bool Resume(string id) { var t = Timer(id); if (t == null) return false; if (t.State == TimerStates.Done) t.Reset(); t.Start(Now); DismissItem(id); Change(); return true; }
        public bool PlusMinute(string id) { return PlusMinutes(id, 1); }
        public bool PlusMinutes(string id, double minutes)
        {
            var t = Timer(id); if (t == null || minutes <= 0 || double.IsNaN(minutes)) return false;
            t.Add(Now, Math.Min(minutes, 6000) * 60); DismissItem(id); Change(); return true;
        }
        // 1.2: a new name in place (blank = no name: it's called by its length); the countdown isn't touched
        public bool RenameTimer(string id, string label) { var t = Timer(id); if (t == null) return false; t.Label = Clean(label, 60); Change(); return true; }
        // 1.2 quick "+5 / +10 / +15": more time on the timer that's ringing (or the running one that ends next); with none, a new timer
        public ClockTimer QuickTarget()
        {
            var now = Now; var ring = RingingNow().Where(x => x.Kind == Kinds.Timer).Select(x => Timer(x.ItemId)).FirstOrDefault(x => x != null);
            return ring ?? D.Timers.Where(x => x.Running).OrderBy(x => x.Remaining(now)).FirstOrDefault();
        }
        public ClockTimer Quick(double minutes, out bool extended)
        {
            if (minutes <= 0 || double.IsNaN(minutes)) throw new ArgumentException("A quick timer needs some minutes.");
            var t = QuickTarget(); extended = t != null;
            if (t != null) { PlusMinutes(t.Id, minutes); return t; }
            return AddTimer(minutes * 60, null, true);
        }
        public bool ResetTimer(string id) { var t = Timer(id); if (t == null) return false; t.Reset(); DismissItem(id); Change(); return true; }
        public bool Cancel(string id)
        {
            // 1.4: what's removed is kept for UndoSeconds (the window's "Deleted timer. Undo" bar, pipe "undo"); out of the lists it
            // can't ring, and Undo puts it back where it was, as it was (a running timer's end time is untouched, so it kept counting)
            var u = new Deleted { AtUtc = Now };
            u.Index = D.Timers.FindIndex(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
            if (u.Index >= 0) { u.Kind = Kinds.Timer; u.Timer = D.Timers[u.Index]; }
            else
            {
                u.Index = D.Alarms.FindIndex(a => string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase));
                if (u.Index >= 0) { u.Kind = Kinds.Alarm; u.Alarm = D.Alarms[u.Index]; }
                else
                {
                    u.Index = D.Reminders.FindIndex(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase));
                    if (u.Index >= 0) { u.Kind = Kinds.Reminder; u.Reminder = D.Reminders[u.Index]; }
                    else if ((u.Countdown = CountdownById(id)) != null) { u.Kind = "countdown"; u.Index = D.Countdowns.IndexOf(u.Countdown); }   // 1.7
                    else if ((u.Sequence = SequenceById(id)) != null) { u.Kind = "sequence"; u.Index = D.Sequences.IndexOf(u.Sequence); }
                }
            }
            if (D.Pomodoro.On && string.Equals(D.Pomodoro.TimerId, id, StringComparison.OrdinalIgnoreCase)) { D.Pomodoro.On = false; D.Pomodoro.TimerId = null; u.Pomodoro = true; }   // 1.3: its timer removed = the pomodoro stops
            var n = D.Timers.RemoveAll(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)) + D.Reminders.RemoveAll(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase))
                + D.Alarms.RemoveAll(a => string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase)) + D.Countdowns.RemoveAll(x => x == u.Countdown) + D.Sequences.RemoveAll(x => x == u.Sequence);
            if (u.Kind != null) lastDeleted = u;
            DismissItem(id); if (n > 0) Change(); return n > 0;
        }

        // ---- 1.4 undo delete: only the last delete, for UndoSeconds
        public class Deleted
        {
            public string Kind; public int Index; public DateTime AtUtc; public bool Pomodoro;
            public ClockTimer Timer; public Alarm Alarm; public Reminder Reminder; public Countdown Countdown; public Sequence Sequence;   // 1.7: the last two
            public string Id { get { return Timer != null ? Timer.Id : Alarm != null ? Alarm.Id : Reminder != null ? Reminder.Id : Countdown != null ? Countdown.Id : Sequence != null ? Sequence.Id : null; } }
        }
        public const double UndoSeconds = 8;
        Deleted lastDeleted;
        // the delete that can still be undone (null = none, or its time is up)
        public Deleted LastDeleted
        {
            get { if (lastDeleted != null && (Now - lastDeleted.AtUtc).TotalSeconds > UndoSeconds) lastDeleted = null; return lastDeleted; }
        }
        public void ForgetUndo() { if (lastDeleted != null) { lastDeleted = null; Change(); } }
        // puts the last deleted item back: same place in its list, same settings. Returns its kind ("timer" / "alarm" / "reminder"),
        // null = nothing to undo. Anything that came due in the few seconds it was gone rings on the next tick.
        public string Undo()
        {
            var u = LastDeleted; if (u == null) return null;
            lastDeleted = null;
            if (u.Timer != null)
            {
                if (Timer(u.Timer.Id) == null) D.Timers.Insert(Math.Max(0, Math.Min(u.Index, D.Timers.Count)), u.Timer);
                if (u.Pomodoro && !D.Pomodoro.On) { D.Pomodoro.On = true; D.Pomodoro.TimerId = u.Timer.Id; }
            }
            else if (u.Alarm != null) { if (AlarmById(u.Alarm.Id) == null) D.Alarms.Insert(Math.Max(0, Math.Min(u.Index, D.Alarms.Count)), u.Alarm); }
            else if (u.Reminder != null) { if (ReminderById(u.Reminder.Id) == null) D.Reminders.Insert(Math.Max(0, Math.Min(u.Index, D.Reminders.Count)), u.Reminder); }
            else if (u.Countdown != null) { if (CountdownById(u.Countdown.Id) == null) D.Countdowns.Insert(Math.Max(0, Math.Min(u.Index, D.Countdowns.Count)), u.Countdown); }   // 1.7
            else if (u.Sequence != null) { if (SequenceById(u.Sequence.Id) == null) D.Sequences.Insert(Math.Max(0, Math.Min(u.Index, D.Sequences.Count)), u.Sequence); }
            Change(); return u.Kind;
        }

        // ---- 1.3 the pomodoro: focus (PomoFocus min) and short breaks (PomoShort) for PomoRounds rounds, then a long break (PomoLong),
        // then round 1 again - until it's stopped. Each part is an ordinary timer ("Focus 2 of 4", "Short break", "Long break") that
        // pauses, takes +1 min and shows on the overlay like any other; when it ends the next part replaces it.
        public PomodoroData Pomodoro { get { return D.Pomodoro; } }
        public string PomoLabel()
        {
            var p = D.Pomodoro;
            return p.Phase == Phases.Short ? "Short break" : p.Phase == Phases.Long ? "Long break" : "Focus " + p.Round + " of " + S.PomoRounds;
        }
        double PomoSeconds() { var p = D.Pomodoro; return 60.0 * (p.Phase == Phases.Short ? S.PomoShort : p.Phase == Phases.Long ? S.PomoLong : S.PomoFocus); }
        ClockTimer PomoTimer(bool start)
        {
            var t = new ClockTimer { Id = NewId("t"), Label = PomoLabel(), TotalSec = PomoSeconds(), LeftSec = PomoSeconds(), State = TimerStates.Idle };
            if (start) t.Start(Now);
            D.Timers.Add(t); D.Pomodoro.TimerId = t.Id; return t;
        }
        void DropPomoTimer() { var id = D.Pomodoro.TimerId; if (id != null) { D.Timers.RemoveAll(x => x.Id == id); DismissItem(id); } D.Pomodoro.TimerId = null; }
        public ClockTimer StartPomodoro()
        {
            if (D.Pomodoro.On) DropPomoTimer();
            D.Pomodoro.On = true; D.Pomodoro.Phase = Phases.Focus; D.Pomodoro.Round = 1;
            var t = PomoTimer(true); Change(); return t;
        }
        public bool StopPomodoro()
        {
            if (!D.Pomodoro.On) return false;
            DropPomoTimer(); D.Pomodoro.On = false; Change(); return true;
        }
        // the next part (also "Next part" in the window / pipe): focus -> a short break (the long one after the last round);
        // a break -> the next focus round (after the long break: round 1 again)
        public ClockTimer NextPomodoro(bool start)
        {
            var p = D.Pomodoro; if (!p.On) return null;
            DropPomoTimer();
            if (p.Phase == Phases.Focus) p.Phase = p.Round >= S.PomoRounds ? Phases.Long : Phases.Short;
            else { p.Round = p.Phase == Phases.Long ? 1 : Math.Min(p.Round + 1, S.PomoRounds); p.Phase = Phases.Focus; }
            var t = PomoTimer(start); Change(); return t;
        }

        // ---- 1.6 focus sessions per day (this PC's calendar): counted when a focus round runs to its end (not when it's skipped)
        public void CountFocus(DateTime endedUtc, double seconds)
        {
            var key = Schedule.ToLocal(endedUtc, Clock.Zone).Date.ToString("yyyy-MM-dd", T.Inv);
            var d = D.Pomodoro.Days.FirstOrDefault(x => x.Date == key);
            if (d == null) { d = new FocusDay { Date = key }; D.Pomodoro.Days.Add(d); }
            d.Sessions++; d.Minutes += Math.Round(seconds / 60.0, 1);
            D.Pomodoro.Days = PomodoroData.Keep(D.Pomodoro.Days);
            Change();
        }
        public FocusDay FocusOn(DateTime localDay)
        {
            var key = localDay.Date.ToString("yyyy-MM-dd", T.Inv);
            return D.Pomodoro.Days.FirstOrDefault(x => x.Date == key) ?? new FocusDay { Date = key };
        }
        public FocusDay FocusToday() { return FocusOn(LocalNow.Date); }
        // the last n days, oldest first, today last (days without a session = 0)
        public List<FocusDay> FocusLast(int n) { var today = LocalNow.Date; n = Math.Max(1, n); return Enumerable.Range(0, n).Select(i => FocusOn(today.AddDays(i - n + 1))).ToList(); }
        // days in a row (ending today, or yesterday if none yet today) with at least one session
        public int FocusStreak()
        {
            var day = LocalNow.Date; if (FocusOn(day).Sessions == 0) day = day.AddDays(-1);
            int n = 0; while (n < PomodoroData.FocusDaysKept && FocusOn(day).Sessions > 0) { n++; day = day.AddDays(-1); }
            return n;
        }

        // ---- 1.6 the sleep timer (memory only - a restart cancels it)
        public readonly SleepTimer Sleep = new SleepTimer();
        public void StartSleep(double minutes, bool media, string then) { Sleep.Start(Now, minutes, media, then); Change(); }
        public bool CancelSleep() { var ok = Sleep.Cancel("Sleep timer cancelled."); if (ok) Change(); return ok; }
        public bool AddSleep(double minutes) { var ok = Sleep.Add(Now, minutes); if (ok) Change(); return ok; }
        public List<string> SleepStep(bool gaming) { var was = SleepShape(); var l = Sleep.Step(Now, gaming); if (l.Count > 0 || SleepShape() != was) Change(); return l; }
        public List<string> SleepNow() { var l = Sleep.Now(Now); if (l.Count > 0) Change(); return l; }
        public string SleepShape() { return Sleep.On + "|" + Sleep.Held + "|" + Sleep.CountdownTicks + "|" + Sleep.Acted + "|" + Sleep.EndTicks; }

        // ---- alarms
        public Alarm AddAlarm(int hour, int minute, int days, string label, string zone)
        {
            return AddAlarm(new AlarmSpec { Hour = hour, Minute = minute, Days = days, Label = label, Zone = zone });
        }
        public Alarm AddAlarm(AlarmSpec s)
        {
            var a = new Alarm { Id = NewId("a"), On = true };
            Apply(a, s);
            a.NextTicks = Schedule.Next(a, Now, ZoneOf(a)).Ticks;
            D.Alarms.Add(a); Change(); return a;
        }
        void Apply(Alarm a, AlarmSpec s)
        {
            a.Hour = Math.Max(0, Math.Min(23, s.Hour)); a.Minute = Math.Max(0, Math.Min(59, s.Minute)); a.Days = s.Days & Alarm.Every;
            a.EveryDays = s.EveryDays < 2 ? 0 : Math.Min(Alarm.MaxEveryDays, s.EveryDays);
            a.Label = Clean(s.Label, 60); a.Zone = string.IsNullOrEmpty(s.Zone) ? null : s.Zone;
            a.Sound = Tones.Valid(s.Sound) ? s.Sound : null; a.Ramp = s.Ramp;
            a.From = a.EveryDays >= 2 ? FirstDay(a) : null;
        }
        // every N days starts on the first day that time still comes round (today if it's later today, else tomorrow)
        string FirstDay(Alarm a)
        {
            var tz = ZoneOf(a); var daily = new Alarm { Hour = a.Hour, Minute = a.Minute, Days = Alarm.Every };
            return Schedule.ToLocal(Schedule.Next(daily, Now, tz), tz).Date.ToString("yyyy-MM-dd", T.Inv);
        }
        // 1.2 edit in place: same id, same place in the list. A changed time / days / zone takes effect for the next ring (the alarm
        // switches on; a snooze or a skip is dropped). A changed name, sound or gentle wake alone leaves the schedule as it was.
        public bool EditAlarm(string id, AlarmSpec s)
        {
            var a = AlarmById(id); if (a == null || s == null) return false;
            var before = Tuple.Create(a.Hour, a.Minute, a.Days, a.EveryDays, a.Zone ?? "");
            var from = a.From;
            Apply(a, s);
            if (Tuple.Create(a.Hour, a.Minute, a.Days, a.EveryDays, a.Zone ?? "").Equals(before)) { a.From = from; Change(); return true; }
            a.On = true; Reschedule(a); return true;
        }
        // 1.2: a copy just below the original (on, with the same time, days, zone, sound and gentle wake)
        public Alarm DuplicateAlarm(string id)
        {
            var a = AlarmById(id); if (a == null) return null;
            var copy = new Alarm { Id = NewId("a"), On = true }; Apply(copy, AlarmSpec.Of(a));
            copy.NextTicks = Schedule.Next(copy, Now, ZoneOf(copy)).Ticks;
            D.Alarms.Insert(D.Alarms.IndexOf(a) + 1, copy); Change(); return copy;
        }
        // 1.2: skip the next ring of a repeating alarm (it carries on after that); Unskip puts it back
        public bool SkipNext(string id)
        {
            var a = AlarmById(id); if (a == null || !a.Repeats || !a.On || a.NextTicks <= 0 || a.SkipTicks > 0) return false;
            a.SkipTicks = a.NextTicks; a.NextTicks = Schedule.Next(a, T.Utc(a.NextTicks), ZoneOf(a)).Ticks; Change(); return true;
        }
        public bool Unskip(string id)
        {
            var a = AlarmById(id); if (a == null || a.SkipTicks <= 0) return false;
            if (T.Utc(a.SkipTicks) > Now && a.On) a.NextTicks = a.SkipTicks;
            a.SkipTicks = 0; Change(); return true;
        }
        // null = the default sound
        public bool SetAlarmSound(string id, string sound) { var a = AlarmById(id); if (a == null || (sound != null && !Tones.Valid(sound))) return false; a.Sound = sound; Change(); return true; }
        public Alarm AlarmById(string id) { return D.Alarms.FirstOrDefault(a => string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase)); }
        // after its time, days, zone or on/off changed
        public void Reschedule(Alarm a)
        {
            a.SnoozeTicks = 0; a.SkipTicks = 0;
            a.NextTicks = a.On ? Schedule.Next(a, Now, ZoneOf(a)).Ticks : 0;
            Change();
        }
        public void SetAlarmOn(Alarm a, bool on) { a.On = on; Reschedule(a); }
        // the PC's time zone changed: alarms on "this PC's time" follow it (7:00 stays 7:00 where you are now)
        public void Rezone()
        {
            foreach (var a in D.Alarms.Where(x => x.On && string.IsNullOrEmpty(x.Zone)))
            {
                var first = Schedule.Next(a, Now, ZoneOf(a));
                if (a.SkipTicks > 0) { a.SkipTicks = first.Ticks; first = Schedule.Next(a, first, ZoneOf(a)); }   // 1.2: still skipping the next one
                a.NextTicks = first.Ticks;
            }
            RezoneCountdowns();   // 1.7
            Change();
        }
        public Alarm NextAlarm() { return D.Alarms.Where(a => a.On && a.NextTicks > 0 || a.SnoozeTicks > 0).OrderBy(a => a.SnoozeTicks > 0 ? a.SnoozeTicks : a.NextTicks).FirstOrDefault(); }

        // ---- reminders
        public Reminder AddReminder(DateTime dueUtc, string text)
        {
            var r = new Reminder { Id = NewId("r"), Text = Clean(text, 200), DueTicks = DateTime.SpecifyKind(dueUtc, DateTimeKind.Utc).Ticks, CreatedTicks = Now.Ticks };
            if (string.IsNullOrWhiteSpace(r.Text)) r.Text = "Reminder";
            D.Reminders.Add(r); Change(); return r;
        }
        public Reminder AddReminder(string sentence, out string error)
        {
            var p = Remind.Parse(sentence, LocalNow);
            if (!p.Ok) { error = p.Error; return null; }
            error = null; return AddReminder(Schedule.ToUtc(p.Due, Clock.Zone), p.Text);
        }

        public Reminder ReminderById(string id) { return D.Reminders.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase)); }
        // 1.2 edit in place: new words (blank = keep them) and / or a new time said the usual way ("at 9pm", "tomorrow 8:00",
        // "in 20 min"; blank = keep the time). Same id, so Hallow Remote's list follows it.
        public bool EditReminder(string id, string text, string when, out string error)
        {
            error = null; var r = ReminderById(id);
            if (r == null) { error = "no such reminder"; return false; }
            long due = r.DueTicks;
            if (!string.IsNullOrWhiteSpace(when))
            {
                var p = Remind.Parse(when, LocalNow);
                if (!p.Ok) { error = p.Error; return false; }
                due = Schedule.ToUtc(p.Due, Clock.Zone).Ticks;
                if (string.IsNullOrWhiteSpace(text) && p.Text != "Reminder") text = p.Text;   // "at 9pm call mum" in the time box also sets the words
            }
            var t = Clean(text, 200);
            if (t != null) r.Text = t;
            r.DueTicks = due; Change(); return true;
        }

        // ---- the stopwatch
        public StopwatchData Watch { get { return D.Stopwatch; } }
        public void WatchStart() { D.Stopwatch.Start(Now); Change(); }
        public void WatchStop() { D.Stopwatch.Stop(Now); Change(); }
        public bool WatchLap() { var ok = D.Stopwatch.Lap(Now); if (ok) Change(); return ok; }
        public void WatchReset() { D.Stopwatch.Reset(); Change(); }

        // ---- ringing: dismiss / snooze
        public int Dismiss(string alertId)
        {
            int n; lock (Ringing) n = Ringing.RemoveAll(x => alertId == null || x.Id == alertId || x.ItemId == alertId);
            if (n > 0) Change(); return n;
        }
        void DismissItem(string itemId) { lock (Ringing) Ringing.RemoveAll(x => string.Equals(x.ItemId, itemId, StringComparison.OrdinalIgnoreCase)); }
        // rings again in SnoozeMinutes: an alarm keeps its schedule, a timer runs again for that long, a reminder comes back
        public int Snooze(string alertId)
        {
            List<Alert> l; lock (Ringing) { l = Ringing.Where(x => alertId == null || x.Id == alertId || x.ItemId == alertId).ToList(); foreach (var x in l) Ringing.Remove(x); }
            var until = Now.AddMinutes(S.SnoozeMinutes);
            foreach (var x in l)
            {
                if (Snooze17(x, until)) continue;   // 1.7: a countdown's day, a sequence
                if (x.Kind == Kinds.Alarm) { var a = AlarmById(x.ItemId); if (a != null) a.SnoozeTicks = until.Ticks; }
                else if (x.Kind == Kinds.Timer) { var t = Timer(x.ItemId); if (t != null) { t.LeftSec = S.SnoozeMinutes * 60.0; t.EndTicks = until.Ticks; t.State = TimerStates.Running; } }
                else if (x.Kind == Kinds.Reminder) D.Reminders.Add(new Reminder { Id = x.ItemId, Text = x.Text, DueTicks = until.Ticks, CreatedTicks = Now.Ticks });
            }
            if (l.Count > 0) Change(); return l.Count;
        }
        public List<Alert> RingingNow() { lock (Ringing) return Ringing.ToList(); }

        // ---- world clocks
        // 1.6: the same zone can be there twice under different city names (Tokyo and Osaka); the same name twice can't
        public bool AddClock(string zoneId, string label)
        {
            if (string.IsNullOrEmpty(zoneId)) return false;
            TimeZoneInfo tz; try { tz = TimeZoneInfo.FindSystemTimeZoneById(zoneId); } catch { return false; }
            var l = Clean(label, 40); if (l != null && l == Schedule.City(tz)) l = null;
            var name = l ?? Schedule.City(tz);
            if (D.Clocks.Any(c => c.Zone == zoneId && c.Name(tz).Equals(name, StringComparison.OrdinalIgnoreCase))) return false;
            D.Clocks.Add(new WorldClock { Zone = zoneId, Label = l }); Change(); return true;
        }
        public void RemoveClock(string zoneId) { if (D.Clocks.RemoveAll(c => c.Zone == zoneId) > 0) Change(); }
        public bool RemoveClock(string zoneId, string label) { var n = D.Clocks.RemoveAll(c => c.Is(zoneId, label)); if (n > 0) Change(); return n > 0; }
        // 1.6: pinned clocks show in the tray icon's tooltip; at most MaxPins (pinning another when full = false)
        public const int MaxPins = 3;
        public bool PinClock(string zoneId, string label, bool pin)
        {
            var c = D.Clocks.FirstOrDefault(x => x.Is(zoneId, label)); if (c == null) return false;
            if (pin && !c.Pinned && D.Clocks.Count(x => x.Pinned) >= MaxPins) return false;
            if (c.Pinned != pin) { c.Pinned = pin; Change(); }
            return true;
        }
        // 1.6: move a clock one place left (-1) or right (+1)
        public bool MoveClock(string zoneId, string label, int by)
        {
            var i = D.Clocks.FindIndex(x => x.Is(zoneId, label)); var j = i + by;
            if (i < 0 || j < 0 || j >= D.Clocks.Count) return false;
            var c = D.Clocks[i]; D.Clocks.RemoveAt(i); D.Clocks.Insert(j, c); Change(); return true;
        }
        // "Tokyo 06:40 · New York 16:40" (the pinned ones, in their order; "" = none)
        public string PinnedLine()
        {
            var now = Now; var l = new List<string>();
            foreach (var c in D.Clocks.Where(x => x.Pinned))
            {
                var tz = Places.Find(c.Zone); if (tz == null) continue;
                l.Add(c.Name(tz) + " " + T.Clock(Schedule.ToLocal(now, tz), S.Use24h));
            }
            return string.Join(" \u00B7 ", l);
        }

        // ---- status.json: counts and states only (never a label or a reminder's words)
        public Dictionary<string, object> StatusNumbers()
        {
            var now = Now; var next = NextAlarm();
            long nextT = next == null ? 0 : (next.SnoozeTicks > 0 ? next.SnoozeTicks : next.NextTicks);
            var running = D.Timers.Where(t => t.Running).ToList();
            var first = running.OrderBy(t => t.Remaining(now)).FirstOrDefault();
            return new Dictionary<string, object> {
                { "timers", D.Timers.Count }, { "timersRunning", running.Count },
                { "nextTimerSeconds", running.Count == 0 ? (object)null : (int)Math.Ceiling(running.Min(t => t.Remaining(now))) },
                // 1.2, for Hallow Overlay's in-game line: when the next timer ends (Unix ms, UTC - it can count down smoothly between
                // writes) and its full length (for a progress bar). Numbers only, like everything else here.
                { "nextTimerEndsUnixMs", first == null ? (object)null : UnixMs(T.Utc(first.EndTicks)) },
                { "nextTimerTotalSeconds", first == null ? (object)null : (int)Math.Round(first.TotalSec) },
                { "timersPaused", D.Timers.Count(t => t.State == TimerStates.Paused) },
                { "ringingTimers", RingingNow().Count(x => x.Kind == Kinds.Timer) },
                { "alarms", D.Alarms.Count }, { "alarmsOn", D.Alarms.Count(a => a.On) },
                { "nextAlarmMinutes", nextT == 0 ? (object)null : (int)Math.Ceiling((T.Utc(nextT) - now).TotalMinutes) },
                { "nextAlarmUnixMs", nextT == 0 ? (object)null : UnixMs(T.Utc(nextT)) },
                { "reminders", D.Reminders.Count }, { "ringing", RingingNow().Count },
                { "stopwatchRunning", D.Stopwatch.Running }, { "laps", D.Stopwatch.Laps.Count }, { "worldClocks", D.Clocks.Count },
                // 1.3: the pomodoro - numbers / yes-no only (its round, how many, and whether it's a break now)
                { "pomodoroOn", D.Pomodoro.On }, { "pomodoroRound", D.Pomodoro.On ? (object)D.Pomodoro.Round : null }, { "pomodoroRounds", S.PomoRounds }, { "pomodoroBreak", D.Pomodoro.On && D.Pomodoro.Break },
                // 1.6: focus sessions today, the sleep timer (numbers / yes-no only), how many world clocks are pinned (never which)
                { "focusToday", FocusToday().Sessions }, { "focusMinutesToday", (int)Math.Round(FocusToday().Minutes) },
                { "sleepTimerOn", Sleep.On }, { "sleepTimerSeconds", Sleep.On ? (object)(int)Math.Ceiling(Sleep.Left(now)) : null }, { "sleepCountdown", Sleep.Counting },
                { "worldClocksPinned", D.Clocks.Count(c => c.Pinned) },
                // 1.7: how many countdowns / sequences, and how they stand - never a name or a date
                { "countdowns", D.Countdowns.Count }, { "countdownsToday", D.Countdowns.Count(c => Look(c).Today) }, { "countdownsPassed", D.Countdowns.Count(c => Look(c).Passed) },
                { "sequences", D.Sequences.Count }, { "sequencesRunning", D.Sequences.Count(q => q.Run != null && q.Run.State == RunStates.Running) },
                { "sequencesPaused", D.Sequences.Count(q => q.Run != null && q.Run.State == RunStates.Paused) }, { "sequencesWaiting", D.Sequences.Count(q => q.Run != null && q.Run.State == RunStates.Waiting) },
            };
        }

        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public static long UnixMs(DateTime utc) { return (long)Math.Round((utc - Epoch).TotalMilliseconds); }

        public static string Clean(string s, int max)
        {
            if (s == null) return null;
            var t = new string(s.Where(ch => !char.IsControl(ch)).ToArray()).Trim();
            if (t.Length > max) t = t.Substring(0, max).TrimEnd();
            return t.Length == 0 ? null : t;
        }
    }
}
