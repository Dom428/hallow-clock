// Hallow Clock 1.7 - countdowns to a date: "days until" a game release, a trip, a birthday. A countdown is a calendar date (and
// maybe a time of day) on this PC's clock - never a stored number of hours - so days are counted on the calendar: a day with 23 or
// 25 hours (summer time) or a new time zone can't make it one off. The hours and minutes of the last day are real time (UTC).
// Yearly ones carry on by themselves; 29 February is 28 February in the years that don't have it. The optional notice on the day
// comes at its time (9:00 without one), once, and goes where every alert goes (never focus in a game); one short sound, no repeat.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;

namespace HallowClock
{
    [DataContract]
    public class Countdown
    {
        [DataMember] public string Id, Name;
        [DataMember] public string Date;          // "yyyy-MM-dd" on this PC's calendar (yearly: the first one)
        [DataMember] public int Hour = -1, Minute;   // -1 = no time (the whole day)
        [DataMember] public bool Yearly, Notify;
        [DataMember] public long NextTicks;       // UTC of the next notice, 0 = none
        [DataMember] public string Told;          // the last day a notice was given for (so a new time zone can't give it twice)
        [DataMember] public long SnoozeTicks;     // UTC, 0 = not snoozed
        [OnDeserializing] void Defaults(StreamingContext c) { Hour = -1; }
        public bool HasTime { get { return Hour >= 0; } }
        public DateTime Day { get { return Schedule.FromDate(Date, DateTime.MinValue); } }
    }

    // what the forms hand in
    public class CountdownSpec
    {
        public string Name; public DateTime Day; public int Hour = -1, Minute; public bool Yearly, Notify;
        public bool HasTime { get { return Hour >= 0; } }
    }

    // where a countdown stands at one moment
    public class CountdownView
    {
        public DateTime Day;            // the day counted to (a yearly one: this time round)
        public DateTime MomentUtc;      // its time (the day's start without one)
        public int Days;                // calendar days from today (0 = today, below 0 = gone)
        public bool Passed;             // gone and not coming back
        public bool Today { get { return Days == 0; } }
        public string Big, Sub;         // "25 days" / "3 h 20 min" / "Today" / "4 days ago", and the line under it
    }

    // pure: everything takes the time and the zone in
    public static class Countdowns
    {
        public const int NoticeHour = 9;   // the notice of a countdown without a time
        public const int MinYear = 1900, MaxYear = 2200, MaxCount = 200;
        // the yearly day in a year: 29 February = the 28th when there's no 29th
        public static DateTime InYear(DateTime first, int year) { return new DateTime(year, first.Month, Math.Min(first.Day, DateTime.DaysInMonth(year, first.Month))); }
        // the day counted to, seen from "today": once = its day; yearly = the first one that isn't before today
        public static DateTime Occurrence(Countdown c, DateTime today)
        {
            var first = c.Day; if (!c.Yearly || first >= today.Date) return first;
            var d = InYear(first, today.Year);
            return d >= today.Date ? d : InYear(first, today.Year + 1);
        }
        static DateTime Wall(Countdown c, DateTime day, int hourWithout) { return day.AddHours(c.HasTime ? c.Hour : hourWithout).AddMinutes(c.HasTime ? c.Minute : 0); }
        // the next notice strictly after a moment (null = none)
        public static DateTime? NextNotice(Countdown c, DateTime afterUtc, TimeZoneInfo tz)
        {
            if (!c.Notify) return null;
            var from = Schedule.ToLocal(afterUtc, tz).Date;
            for (int i = 0; i < 3; i++)
            {
                var day = Occurrence(c, from); var utc = Schedule.ToUtc(Wall(c, day, NoticeHour), tz);
                if (utc > afterUtc && (c.Told == null || string.CompareOrdinal(Key(day), c.Told) > 0)) return utc;
                if (!c.Yearly) return null;
                from = day.AddDays(1);
            }
            return null;
        }
        public static string Key(DateTime day) { return day.ToString("yyyy-MM-dd", T.Inv); }

        public static CountdownView Look(Countdown c, DateTime nowUtc, TimeZoneInfo tz, bool h24)
        {
            var today = Schedule.ToLocal(nowUtc, tz).Date;
            var v = new CountdownView { Day = Occurrence(c, today) };
            v.MomentUtc = Schedule.ToUtc(Wall(c, v.Day, 0), tz);
            v.Days = (v.Day - today).Days;   // two calendar dates: always whole days
            var left = v.MomentUtc - nowUtc;
            if (v.Days < 0) { v.Passed = true; v.Big = v.Days == -1 ? "Yesterday" : -v.Days + " days ago"; }
            else if (v.Days == 0 && !c.HasTime) v.Big = "Today";
            else if (left <= TimeSpan.Zero) { v.Passed = !c.Yearly; v.Big = left > TimeSpan.FromMinutes(-1) ? "Now" : Span(-left, false) + " ago"; }
            else if (v.Days == 0 || v.Days == 1 && left < TimeSpan.FromHours(24)) v.Big = Span(left, true);   // the last day: hours and minutes
            else v.Big = v.Days + (v.Days == 1 ? " day" : " days");
            var on = v.Days == 0 ? "Today, " : v.Days == 1 ? "Tomorrow, " : "";
            v.Sub = on + v.Day.ToString("ddd d MMM yyyy", T.Inv) + (c.HasTime ? " at " + T.Clock(DateTime.MinValue.AddHours(c.Hour).AddMinutes(c.Minute), h24) : "") + (c.Yearly ? "  \u00B7  every year" : "");
            return v;
        }
        // "3 h 20 min", "45 min" (time left rounds up, time gone rounds down)
        static string Span(TimeSpan t, bool up)
        {
            var m = (int)(up ? Math.Ceiling(t.TotalMinutes - 1e-6) : Math.Floor(t.TotalMinutes));
            if (m < 1) m = 1;
            return m < 60 ? m + " min" : m / 60 + " h" + (m % 60 > 0 ? " " + m % 60 + " min" : "");
        }
        // coming ones first (the next at the top), then the gone ones (the latest first)
        public static List<Countdown> Sorted(IEnumerable<Countdown> l, DateTime nowUtc, TimeZoneInfo tz)
        {
            var all = l.Select(c => Tuple.Create(c, Look(c, nowUtc, tz, true))).ToList();
            return all.Where(x => !x.Item2.Passed).OrderBy(x => x.Item2.MomentUtc).Concat(all.Where(x => x.Item2.Passed).OrderByDescending(x => x.Item2.MomentUtc)).Select(x => x.Item1).ToList();
        }

        // ---------------- what's typed
        const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static readonly Regex YearlyRx = new Regex(@"\s*\b(?:every\s+year|each\s+year|yearly|annually)\b\s*", I);
        const string DayHelp = "Couldn't read that date - try 19 Nov, 19 Nov 2026, 2026-11-19, friday or in 10 days.";
        // a date: 19 Nov, 19 November 2026, Nov 19, 2026-11-19, 19/11/2026 (only when it can't be the other way round), today,
        // tomorrow, a weekday (the coming one), in 10 days / in 3 weeks. Without a year: the next one (today counts).
        public static bool ReadDay(string text, DateTime today, bool yearly, out DateTime day, out string error)
        {
            day = today = today.Date; error = DayHelp;
            var s = Regex.Replace((text ?? "").ToLowerInvariant().Replace(",", " "), @"\s+", " ").Trim();
            s = Regex.Replace(s, @"^on ", ""); s = Regex.Replace(s, @"^the ", "");
            if (s == "today") return true;
            if (s == "tomorrow") { day = today.AddDays(1); return true; }
            for (int i = 1; i <= 7; i++) { var n = today.AddDays(i).ToString("dddd", T.Inv).ToLowerInvariant(); if (s == n || s == n.Substring(0, 3)) { day = today.AddDays(i); return true; } }
            var rel = Regex.Match(s, @"^in (\d{1,5}) (day|week)s?$");
            if (rel.Success) { day = today.AddDays(int.Parse(rel.Groups[1].Value, T.Inv) * (rel.Groups[2].Value == "week" ? 7 : 1)); return Fits(day.Year, ref error); }
            var iso = Regex.Match(s, @"^(\d{4})[-/.](\d{1,2})[-/.](\d{1,2})$");
            if (iso.Success) return Make(N(iso, 1), N(iso, 2), N(iso, 3), out day, ref error);
            var num = Regex.Match(s, @"^(\d{1,2})[-/.](\d{1,2})[-/.](\d{4})$");
            if (num.Success)
            {
                int a = N(num, 1), b = N(num, 2), y = N(num, 3);
                if (a <= 12 && b <= 12 && a != b) { error = "Day or month first? Write the month as a word: " + a + " " + MonthName(b) + " " + y + " or " + b + " " + MonthName(a) + " " + y + "."; return false; }
                return a > 12 ? Make(y, b, a, out day, ref error) : Make(y, a, b, out day, ref error);
            }
            var m = Regex.Match(s, @"^(?<d>\d{1,2})(?:st|nd|rd|th)? (?:of )?(?<m>[a-z]{3,9})\.?(?: (?<y>\d{4}))?$");
            if (!m.Success) m = Regex.Match(s, @"^(?<m>[a-z]{3,9})\.? (?<d>\d{1,2})(?:st|nd|rd|th)?(?: (?<y>\d{4}))?$");
            if (!m.Success) return false;
            int mon = 0; for (int i = 1; i <= 12; i++) { var n = T.Inv.DateTimeFormat.GetMonthName(i).ToLowerInvariant(); if (n.StartsWith(m.Groups["m"].Value) || m.Groups["m"].Value == "sept" && i == 9) { mon = i; break; } }
            if (mon == 0) return false;
            int d = int.Parse(m.Groups["d"].Value, T.Inv);
            if (m.Groups["y"].Success) return Make(int.Parse(m.Groups["y"].Value, T.Inv), mon, d, out day, ref error);
            if (d < 1 || d > DateTime.DaysInMonth(2000, mon)) { error = "There's no " + d + " " + T.Inv.DateTimeFormat.GetMonthName(mon) + "."; return false; }
            int yr = today.Year; while (d > DateTime.DaysInMonth(yr, mon) || new DateTime(yr, mon, d) < today) yr++;
            day = new DateTime(yr, mon, d); if (yearly) day = LeapBack(day, today);
            return true;
        }
        static int N(Match m, int g) { return int.Parse(m.Groups[g].Value, T.Inv); }
        static string MonthName(int m) { return m < 1 || m > 12 ? "?" : T.Inv.DateTimeFormat.GetAbbreviatedMonthName(m); }
        static bool Fits(int year, ref string error) { if (year >= MinYear && year <= MaxYear) return true; error = "Years go from " + MinYear + " to " + MaxYear + "."; return false; }
        static bool Make(int y, int m, int d, out DateTime day, ref string error)
        {
            day = DateTime.MinValue; if (!Fits(y, ref error)) return false;
            if (m < 1 || m > 12) return false;
            if (d < 1 || d > DateTime.DaysInMonth(y, m)) { error = "There's no " + d + " " + T.Inv.DateTimeFormat.GetMonthName(m) + " in " + y + "."; return false; }
            day = new DateTime(y, m, d); return true;
        }
        // "every year on 29 Feb" with no year typed starts at a leap year that has been, so the next one isn't years away
        static DateTime LeapBack(DateTime day, DateTime today)
        {
            if (day.Month != 2 || day.Day != 29) return day;
            int y = day.Year; while (y > today.Year || !DateTime.IsLeapYear(y) || new DateTime(y, 2, 29) >= today) y--;
            return new DateTime(y, 2, 29);
        }

        // the form -> a countdown. With the Date box empty the name can carry it: "GTA on 19 November", "Mum's birthday 3 May every
        // year", "Trip in 3 weeks", "Concert friday at 8pm" (read by the reminders' own sentence reader).
        public static CountdownSpec Read(string name, string date, string time, bool yearly, bool notify, DateTime nowLocal, out string error)
        {
            error = null; var today = nowLocal.Date;
            var spec = new CountdownSpec { Name = ClockEngine.Clean(name, 200), Yearly = yearly, Notify = notify };
            if (spec.Name == null) { error = "What are you counting down to? Give it a name."; return null; }
            if (!string.IsNullOrWhiteSpace(date)) { if (!ReadDay(date, today, yearly, out spec.Day, out error)) return null; error = null; }
            else
            {
                var words = spec.Name;
                if (YearlyRx.IsMatch(words)) { words = YearlyRx.Replace(words, " ").Trim(); spec.Yearly = true; }
                var p = Remind.Parse(words, today);   // no time in it: the day counts from midnight, so today's date is today
                if (!p.Ok || p.HasTime) p = Remind.Parse(words, nowLocal);
                if (!p.Ok && p.Error != null && p.Error.StartsWith("That's more than")) { error = "That's a long way off - fill in the date instead."; return null; }
                if (!p.Ok || !p.HasDate) { error = p.Ok || p.Error == null || !p.Error.StartsWith("There's no") && !p.Error.StartsWith("That") ? "Which day? Fill in the date, or say it in the name: \"GTA on 19 November\"." : p.Error; return null; }
                if (p.Text == "Reminder") { error = "What are you counting down to? Give it a name."; return null; }
                spec.Name = p.Text; spec.Day = p.Due.Date;
                if (p.HasTime) { spec.Hour = p.Due.Hour; spec.Minute = p.Due.Minute; }
                else if (spec.Day == today && Regex.IsMatch(p.When ?? "", @"\b(?:mon|tues|wednes|thurs|fri|satur|sun)day\b", I)) spec.Day = today.AddDays(7);   // "on friday" on a Friday: the coming one
                if (spec.Yearly) spec.Day = LeapBack(spec.Day, today);
            }
            if (!string.IsNullOrWhiteSpace(time))
            {
                int h, m; if (!Entry.ClockTime(time, out h, out m)) { error = "Couldn't read that time - try 20:00 or 8 pm (or leave it empty)."; return null; }
                spec.Hour = h; spec.Minute = m;
            }
            spec.Name = ClockEngine.Clean(spec.Name, 60);
            return spec;
        }
    }

    // ---------------- the engine's part
    public partial class ClockEngine
    {
        public Countdown CountdownById(string id) { return D.Countdowns.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase)); }
        void PlanNotice(Countdown c) { var n = Countdowns.NextNotice(c, Now, Clock.Zone); c.NextTicks = n.HasValue ? n.Value.Ticks : 0; }
        static void Apply(Countdown c, CountdownSpec s)
        {
            c.Name = Clean(s.Name, 60) ?? "Countdown"; c.Date = Countdowns.Key(s.Day); c.Yearly = s.Yearly; c.Notify = s.Notify;
            c.Hour = s.HasTime ? Math.Min(23, s.Hour) : -1; c.Minute = s.HasTime ? Math.Max(0, Math.Min(59, s.Minute)) : 0;
        }
        // null = the list is full
        public Countdown AddCountdown(CountdownSpec s)
        {
            if (D.Countdowns.Count >= Countdowns.MaxCount) return null;
            var c = new Countdown { Id = NewId("d") }; Apply(c, s); PlanNotice(c);
            D.Countdowns.Add(c); Change(); return c;
        }
        public bool EditCountdown(string id, CountdownSpec s)
        {
            var c = CountdownById(id); if (c == null || s == null) return false;
            var was = c.Date + "|" + c.Hour + ":" + c.Minute + c.Yearly; Apply(c, s);
            if (was != c.Date + "|" + c.Hour + ":" + c.Minute + c.Yearly) { c.Told = null; c.SnoozeTicks = 0; }
            if (!c.Notify) c.SnoozeTicks = 0;
            PlanNotice(c); Change(); return true;
        }
        public CountdownView Look(Countdown c) { return Countdowns.Look(c, Now, Clock.Zone, S.Use24h); }
        public List<Countdown> CountdownsSorted() { return Countdowns.Sorted(D.Countdowns, Now, Clock.Zone); }
        public int ClearPassed()
        {
            var gone = D.Countdowns.Where(c => Look(c).Passed).ToList();
            foreach (var c in gone) { D.Countdowns.Remove(c); DismissItem(c.Id); }
            if (gone.Count > 0) Change(); return gone.Count;
        }
        Alert CountdownAlert(Countdown c, DateTime due, DateTime now, string why, bool again)
        {
            var day = Schedule.FromDate(c.Told, Schedule.ToLocal(due, Clock.Zone).Date); var today = Schedule.ToLocal(now, Clock.Zone).Date;
            var a = Make(Kinds.Reminder, c.Id, "Countdown", c.Name + (day == today ? c.HasTime && !again && (now - due).TotalSeconds <= MissedSeconds ? " - now" : " - today" : " - it was " + day.ToString("ddd d MMM", T.Inv)), due, now, why);
            a.Quiet = true; return a;
        }
        bool TickCountdowns(DateTime now, string why, List<Alert> fired)
        {
            bool changed = false;
            foreach (var c in D.Countdowns)
            {
                if (c.SnoozeTicks > 0 && T.Utc(c.SnoozeTicks) <= now) { var at = T.Utc(c.SnoozeTicks); c.SnoozeTicks = 0; changed = true; fired.Add(CountdownAlert(c, at, now, why, true)); continue; }
                if (c.NextTicks <= 0 || T.Utc(c.NextTicks) > now) continue;
                var due = T.Utc(c.NextTicks); c.Told = Countdowns.Key(Schedule.ToLocal(due, Clock.Zone).Date); changed = true;
                PlanNotice(c);
                fired.Add(CountdownAlert(c, due, now, why, false));
            }
            return changed;
        }
        // another time zone / a new clock: the notice follows this PC's clock (one that's due right now still comes)
        void RezoneCountdowns() { foreach (var c in D.Countdowns) if (c.NextTicks == 0 || T.Utc(c.NextTicks) > Now) PlanNotice(c); }
    }
}
