// Hallow Clock - quick reminders from a sentence: "remind me in 30 min to stretch", "in 1h30 pizza", "20m tea", "at 9pm call mum",
// "tomorrow 8:00 bins out", "friday at 6pm pay rent", "in half an hour", "tonight at 10 check the oven"; 1.4: "in the morning" (9:00),
// "in the afternoon" (15:00), "in the evening" (19:00), "tonight" (20:00), "tomorrow morning", "next week" (same weekday, 9:00),
// "on 3 Dec at 9", "on 24 December"; 1.5: "the day after tomorrow", "in 2 weeks" (also "in 2 weeks at 9"), "friday next week".
// Works on this PC only (no
// online service): the time phrase is found, taken out, and what's left is the reminder's text.
using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace HallowClock
{
    public class RemindResult
    {
        public bool Ok; public DateTime Due; public string Text, Error;
        public string When;   // the phrase that was understood ("in 30 min", "at 9pm")
        public bool HasDate, HasTime;   // 1.7 (countdowns): a day was said / a time of day was said (else 9:00 was filled in)
    }

    public static class Remind
    {
        const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static readonly Regex Prefix = new Regex(@"^\s*(?:please\s+)?(?:(?:set\s+(?:a\s+)?)?remind(?:er)?(?:\s+me)?|reminder)\b\s*[:,\-]?\s*", I);
        const string Num = @"\d+(?:[.,]\d+)?|an?|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|fifteen|twenty|thirty|forty|forty-five|fifty|sixty|ninety";
        const string Unit = @"hours?|hrs?|h|minutes?|mins?|m|seconds?|secs?|s|days?|d|weeks?|wks?|w|fortnights?";   // 1.5: weeks, a fortnight
        static readonly Regex Relative = new Regex(@"(?:\bin\s+|^\s*)(?:(?<half>half\s+an?\s+hour)|(?<qtr>(?:a\s+)?quarter\s+(?:of\s+)?an?\s+hour)|(?<n>" + Num + @")\s*(?<u>" + Unit + @")(?![a-z])(?:\s*(?:and\s+)?(?:(?<half2>a\s+half)|(?<n2>\d+)\s*(?<u2>minutes?|mins?|m)?(?![a-z])))?)", I);
        const string Time = @"(?<named>noon|midday|midnight)|(?<h>\d{1,2})(?:[:.](?<mm>\d{2}))?\s*(?<ap>a\.?m\.?|p\.?m\.?)?";
        static readonly Regex AtTime = new Regex(@"(?:\bat\s+|@\s*)(?:" + Time + @")(?![\d:])", I);
        static readonly Regex BareTime = new Regex(@"\b(?:(?<named>noon|midday|midnight)|(?<h>\d{1,2}):(?<mm>\d{2})\s*(?<ap>a\.?m\.?|p\.?m\.?)?|(?<h>\d{1,2})\s*(?<ap>a\.?m\.?|p\.?m\.?))(?![\w:])", I);
        // 1.4: "next week", "this afternoon", and a part of the day after a day ("tomorrow morning", "friday evening", "next week night")
        // 1.5: "the day after tomorrow", "friday next week" / "next week friday" / "next week on friday" (the Friday of next week -
        // weeks start on Monday)
        const string Wd = @"monday|tuesday|wednesday|thursday|friday|saturday|sunday";
        static readonly Regex Day = new Regex(@"\b(?:(?:on|next|this)\s+)?(?<day>(?<dat>(?:the\s+)?day\s+after\s+(?:tomorrow|tmrw))|(?<nw>" + Wd + @")\s+(?:of\s+)?next\s+week|next\s+week\s+(?:on\s+)?(?<nw>" + Wd + @")|next\s+week|tomorrow|tmrw|today|tonight|this\s+evening|this\s+morning|this\s+afternoon|monday|tuesday|wednesday|thursday|friday|saturday|sunday)(?:\s+(?<part>morning|afternoon|evening|night))?\b", I);
        // 1.4: "in the morning" (9:00), "in the afternoon" (15:00), "in the evening" (19:00); "tonight" stays 20:00
        static readonly Regex Part = new Regex(@"\bin\s+the\s+(?<part>morning|afternoon|evening)\b", I);
        // 1.4: a date - "on 3 Dec", "24 December", "the 3rd of December", "on Dec 3", optionally a year ("on 3 Dec 2027")
        const string Month = @"jan(?:uary)?|feb(?:ruary)?|mar(?:ch)?|apr(?:il)?|may|june?|july?|aug(?:ust)?|sept?(?:ember)?|oct(?:ober)?|nov(?:ember)?|dec(?:ember)?";
        static readonly Regex DateRx = new Regex(@"\b(?:on\s+)?(?:the\s+)?(?<d>\d{1,2})(?:st|nd|rd|th)?\s+(?:of\s+)?(?<mon>" + Month + @")\b\.?(?:,?\s+(?<y>20\d\d)\b)?" +
            @"|\bon\s+(?<mon>" + Month + @")\b\.?\s+(?<d>\d{1,2})(?:st|nd|rd|th)?\b(?!\s*(?:[ap]\.?m\b|[:.]\d))(?:,?\s+(?<y>20\d\d)\b)?", I);
        static int MonthOf(string m)
        {
            var k = (m ?? "").ToLowerInvariant(); if (k.Length > 3) k = k.Substring(0, 3);
            return Array.IndexOf(new[] { "jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec" }, k) + 1;
        }
        static int PartHour(string part) { return part == "morning" ? 9 : part == "afternoon" ? 15 : part == "evening" ? 19 : 20; }
        static readonly Regex Connector = new Regex(@"^(?:\s|,|:|-|\bto\b|\bthat\b|\babout\b|\bme\b|\bfor\b)+|(?:\s|,|:|-|\bto\b|\bat\b|\bon\b|\bin\b)+$", I);

        static double Word(string w)
        {
            w = (w ?? "").Trim().ToLowerInvariant().Replace(',', '.');
            double d; if (double.TryParse(w, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
            switch (w)
            {
                case "a": case "an": case "one": return 1; case "two": return 2; case "three": return 3; case "four": return 4; case "five": return 5; case "six": return 6;
                case "seven": return 7; case "eight": return 8; case "nine": return 9; case "ten": return 10; case "eleven": return 11; case "twelve": return 12; case "fifteen": return 15;
                case "twenty": return 20; case "thirty": return 30; case "forty": return 40; case "forty-five": return 45; case "fifty": return 50; case "sixty": return 60; case "ninety": return 90;
            }
            return double.NaN;
        }
        static double UnitSeconds(string u)
        {
            u = (u ?? "").ToLowerInvariant();
            if (u.StartsWith("h")) return 3600; if (u.StartsWith("d")) return 86400; if (u.StartsWith("s")) return 1;
            if (u.StartsWith("w")) return 7 * 86400; if (u.StartsWith("f")) return 14 * 86400;   // 1.5
            return 60;
        }

        public static RemindResult Parse(string sentence, DateTime nowLocal)
        {
            var r = new RemindResult();
            var s = (sentence ?? "").Trim();
            s = Prefix.Replace(s, "", 1);
            if (s.Length == 0) return Fail("Say when, and what: \"in 20 min stretch\", \"at 9pm call mum\" or \"tomorrow 8:00 bins\".");
            nowLocal = new DateTime(nowLocal.Year, nowLocal.Month, nowLocal.Day, nowLocal.Hour, nowLocal.Minute, nowLocal.Second);

            // 1) "in 20 min", "in 1h30", "20m ...", "in half an hour", "in an hour and a half"
            var m = Relative.Match(s);
            int relDays = 0; Match rel = Match.Empty;
            if (m.Success)
            {
                // 1.5: whole days / weeks with a time of day after them ("in 2 weeks at 9", "in 3 days in the evening") = that day, at
                // that time; without one it stays "this time then", as before
                var n0 = Word(m.Groups["n"].Value); var us0 = UnitSeconds(m.Groups["u"].Value);
                if (!m.Groups["half"].Success && !m.Groups["qtr"].Success && !m.Groups["half2"].Success && !m.Groups["n2"].Success && us0 >= 86400 &&
                    !double.IsNaN(n0) && n0 >= 1 && n0 == Math.Floor(n0) && n0 * us0 <= 366 * 86400.0)
                {
                    var rest0 = s.Remove(m.Index, m.Length);
                    if ((AtTime.IsMatch(rest0) || BareTime.IsMatch(rest0) || Part.IsMatch(rest0)) && !DateRx.IsMatch(rest0) && !Day.IsMatch(rest0))
                    { relDays = (int)(n0 * us0 / 86400); rel = m; s = s.Substring(0, m.Index) + new string(' ', m.Length) + s.Substring(m.Index + m.Length); }
                }
            }
            if (m.Success && relDays == 0)
            {
                double sec;
                if (m.Groups["half"].Success) sec = 1800;
                else if (m.Groups["qtr"].Success) sec = 900;
                else
                {
                    var n = Word(m.Groups["n"].Value); if (double.IsNaN(n)) return Fail("I didn't get that number.");
                    var us = UnitSeconds(m.Groups["u"].Value); sec = n * us;
                    if (m.Groups["half2"].Success) sec += us / 2;
                    else if (m.Groups["n2"].Success) sec += Word(m.Groups["n2"].Value) * (us >= 3600 ? 60 : us >= 60 && !m.Groups["u2"].Success ? 1 : 60);
                }
                if (sec < 1) return Fail("That's no time at all - try \"in 5 min\".");
                if (sec > 366 * 86400.0) return Fail("That's more than a year away - use an alarm instead.");
                r.Due = nowLocal.AddSeconds(Math.Round(sec)); r.When = m.Value.Trim();
                r.HasDate = true; r.HasTime = sec % 86400 != 0;   // 1.7
                r.Text = TextOf(s.Remove(m.Index, m.Length));
                r.Ok = true; return r;
            }

            // 2) a day and / or a clock time
            var dt = DateRx.Match(s);   // 1.4: a date wins over a day word
            var dm = dt.Success ? Match.Empty : Day.Match(s);
            var pm_ = Part.Match(s);
            var tm = AtTime.Match(s);
            if (!tm.Success) tm = BareTime.Match(s);
            if (!dm.Success && !tm.Success && !dt.Success && !pm_.Success) return Fail("Say when: \"in 20 min\", \"at 9pm\", \"tomorrow 8:00\" or \"on 3 Dec at 9\".");
            string day = dm.Success ? Regex.Replace(dm.Groups["day"].Value.ToLowerInvariant(), @"\s+", " ") : null;
            // the part of the day: "tomorrow morning", "in the afternoon", "this evening", "tonight"
            string part = dm.Success && dm.Groups["part"].Success ? dm.Groups["part"].Value.ToLowerInvariant() : null;
            if (part == null && day != null) part = day == "tonight" ? "night" : day == "this evening" ? "evening" : day == "this morning" ? "morning" : day == "this afternoon" ? "afternoon" : null;
            if (part == null && pm_.Success) part = pm_.Groups["part"].Value.ToLowerInvariant();
            else if (pm_.Success) pm_ = Match.Empty;   // "tomorrow morning ... in the evening": the first one counts, the other stays in the words
            int hour = -1, minute = 0; bool ap = false, pm = false, named = false;
            if (tm.Success)
            {
                if (tm.Groups["named"].Success)
                {
                    named = true; var nm = tm.Groups["named"].Value.ToLowerInvariant();
                    hour = nm == "midnight" ? 0 : 12;
                }
                else
                {
                    hour = int.Parse(tm.Groups["h"].Value, CultureInfo.InvariantCulture);
                    if (tm.Groups["mm"].Success) minute = int.Parse(tm.Groups["mm"].Value, CultureInfo.InvariantCulture);
                    if (tm.Groups["ap"].Success) { ap = true; pm = tm.Groups["ap"].Value.ToLowerInvariant().StartsWith("p"); }
                }
                if (minute > 59) return Fail("Minutes go up to 59.");
                if (ap) { if (hour < 1 || hour > 12) return Fail("With am / pm the hour is 1 to 12."); hour = hour % 12 + (pm ? 12 : 0); }
                else if (hour > 23) return Fail("Hours go up to 23.");
            }
            DateTime date = nowLocal.Date; bool weekday = false;
            int dMon = 0, dDay = 0, dYear = 0;
            if (dt.Success)
            {
                // 1.4: "on 3 Dec" - this year's, or next year's once it has gone (a year given = that one only)
                dMon = MonthOf(dt.Groups["mon"].Value); dDay = int.Parse(dt.Groups["d"].Value, CultureInfo.InvariantCulture);
                if (dt.Groups["y"].Success) dYear = int.Parse(dt.Groups["y"].Value, CultureInfo.InvariantCulture);
                if (dMon < 1 || dDay < 1 || dDay > (dMon == 2 ? 29 : DateTime.DaysInMonth(2001, dMon))) return Fail("There's no " + dDay + " " + CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(Math.Max(1, dMon)) + ".");
                var y = dYear > 0 ? dYear : nowLocal.Year;
                while (dDay > DateTime.DaysInMonth(y, dMon)) { if (dYear > 0) return Fail("There's no 29 February in " + y + "."); y++; }   // 29 Feb: the next leap year
                date = new DateTime(y, dMon, dDay);
            }
            else if (relDays > 0) date = date.AddDays(relDays);   // 1.5: "in 2 weeks at 9"
            else if (dm.Groups["dat"].Success) date = date.AddDays(2);   // 1.5: the day after tomorrow
            else if (dm.Groups["nw"].Success)
            {
                // 1.5: "friday next week" = that day in next week (Monday to Sunday) - on a Friday that's a week today, on a
                // Saturday or Sunday it's the coming Friday
                DayOfWeek want; Enum.TryParse(dm.Groups["nw"].Value, true, out want);
                var monday = date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
                date = monday.AddDays(7 + ((int)want + 6) % 7);
            }
            else if (day == "tomorrow" || day == "tmrw") date = date.AddDays(1);
            else if (day == "next week") date = date.AddDays(7);   // 1.4: the same weekday next week
            else if (day != null && day != "today" && day != "tonight" && !day.StartsWith("this"))
            {
                DayOfWeek want; Enum.TryParse(day, true, out want); weekday = true;
                int add = ((int)want - (int)date.DayOfWeek + 7) % 7; date = date.AddDays(add);
            }
            bool evening = part != null && part != "morning";   // afternoon / evening / night: "at 7" = 19:00
            if (hour < 0) hour = part != null ? PartHour(part) : 9;
            else if (!ap && !named)
            {
                if (evening && hour < 12) hour += 12;
                else if (day == null && part == null && !dt.Success && relDays == 0 && hour >= 1 && hour <= 12)
                {
                    // "at 9" with no am / pm: whichever 9 comes next
                    var a1 = date.AddHours(hour == 12 ? 12 : hour).AddMinutes(minute);        // morning (12 = noon)
                    var a2 = date.AddHours(hour == 12 ? 24 : hour + 12).AddMinutes(minute);   // evening (12 = midnight)
                    var pick = a1 > nowLocal ? a1 : a2 > nowLocal ? a2 : a1.AddDays(1);
                    date = pick.Date; hour = pick.Hour; minute = pick.Minute;
                }
            }
            var due = date.AddHours(hour).AddMinutes(minute);
            if (due <= nowLocal)
            {
                if (dt.Success)
                {
                    if (dYear > 0) return Fail("That date has already gone.");
                    var y = date.Year + 1; while (dDay > DateTime.DaysInMonth(y, dMon)) y++;
                    due = new DateTime(y, dMon, dDay).AddHours(hour).AddMinutes(minute);   // 1.4: next year's
                }
                else if (day == null) due = due.AddDays(1);
                else if (weekday) due = due.AddDays(7);
                else return Fail("That time has already gone today.");
            }
            if (due > nowLocal.AddYears(5)) return Fail("That's more than five years away.");
            r.Due = due; r.Ok = true;
            r.HasDate = dt.Success || dm.Success || relDays > 0; r.HasTime = tm.Success || part != null;   // 1.7
            // take the phrases out (the later one first, so the earlier index stays right)
            var cut = s;
            var parts = new[] { rel, dt, dm, pm_, tm }.Where(x => x.Success).OrderByDescending(x => x.Index).ToList();
            int lastStart = int.MaxValue;
            foreach (var p in parts) { if (p.Index + p.Length <= lastStart) { cut = cut.Remove(p.Index, p.Length); lastStart = p.Index; } }
            r.When = string.Join(" ", parts.OrderBy(x => x.Index).Select(x => x.Value.Trim()));
            r.Text = TextOf(cut);
            return r;
        }
        static string TextOf(string rest)
        {
            var t = Regex.Replace(rest ?? "", @"\s+", " ").Trim();
            for (int i = 0; i < 3; i++) t = Connector.Replace(t, "").Trim();
            if (t.Length == 0) return "Reminder";
            return char.ToUpper(t[0], CultureInfo.CurrentCulture) + t.Substring(1);
        }
        static RemindResult Fail(string why) { return new RemindResult { Ok = false, Error = why }; }
    }

    // what you type in the window's boxes
    public static class Entry
    {
        // a timer's length -> seconds (0 = not understood): "25" (minutes), "2.5", "1:30" (m:ss), "1:02:03", "1h30", "1h 30m", "90s", "45 sec"
        public static double Duration(string text)
        {
            var s = (text ?? "").Trim().ToLowerInvariant().Replace(',', '.');
            if (s.Length == 0) return 0;
            double d;
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d > 0 && d <= 6000 ? d * 60 : 0;
            var c = Regex.Match(s, @"^(?:(\d{1,3}):)?(\d{1,3}):(\d{2})$");
            if (c.Success)
            {
                int h = c.Groups[1].Success ? int.Parse(c.Groups[1].Value) : 0, m = int.Parse(c.Groups[2].Value), sec = int.Parse(c.Groups[3].Value);
                if (sec > 59 || (c.Groups[1].Success && m > 59)) return 0;
                var total = h * 3600.0 + m * 60 + sec; return total > 0 && total <= 360000 ? total : 0;
            }
            var u = Regex.Match(s, @"^(?:(\d+(?:\.\d+)?)\s*h(?:ours?|rs?)?)?\s*(?:(\d+(?:\.\d+)?)\s*m(?:in(?:ute)?s?)?)?\s*(?:(\d+(?:\.\d+)?)\s*s(?:ec(?:ond)?s?)?)?$");
            if (u.Success && (u.Groups[1].Success || u.Groups[2].Success || u.Groups[3].Success))
            {
                Func<int, double> g = n => u.Groups[n].Success ? double.Parse(u.Groups[n].Value, CultureInfo.InvariantCulture) : 0;
                var total = g(1) * 3600 + g(2) * 60 + g(3);
                // "1h30" = 1 h 30 min
                return total > 0 && total <= 360000 ? total : 0;
            }
            var hm = Regex.Match(s, @"^(\d+)\s*h\s*(\d{1,2})$");
            if (hm.Success) { var total = int.Parse(hm.Groups[1].Value) * 3600.0 + int.Parse(hm.Groups[2].Value) * 60; return total > 0 && total <= 360000 ? total : 0; }
            return 0;
        }
        // an alarm's time: "7", "7:30", "07.30", "0730", "7:30 pm", "7pm", "19:05" -> hour / minute (false = not understood)
        public static bool ClockTime(string text, out int hour, out int minute)
        {
            hour = minute = 0;
            var s = (text ?? "").Trim().ToLowerInvariant();
            var m = Regex.Match(s, @"^(\d{1,2})(?:[:.h]?(\d{2}))?\s*(a\.?m\.?|p\.?m\.?)?$");
            if (!m.Success) return false;
            hour = int.Parse(m.Groups[1].Value); if (m.Groups[2].Success) minute = int.Parse(m.Groups[2].Value);
            if (minute > 59) return false;
            if (m.Groups[3].Success)
            {
                if (hour < 1 || hour > 12) return false;
                hour = hour % 12 + (m.Groups[3].Value.StartsWith("p") ? 12 : 0);
            }
            return hour <= 23;
        }
        // 1.6: an alarm's days in one word - "once", "daily" / "everyday", "weekdays", "weekends", or days "mon,wed,fri" / "mon-fri"
        // / "sat+sun" -> the Alarm.Days bits (false = not days)
        public static bool Days(string text, out int days)
        {
            days = 0; var s = (text ?? "").Trim().ToLowerInvariant();
            switch (s)
            {
                case "once": case "one-off": return true;
                case "daily": case "everyday": case "every-day": case "always": days = Alarm.Every; return true;
                case "weekdays": case "workdays": days = Alarm.Weekdays; return true;
                case "weekends": case "weekend": days = Alarm.Weekend; return true;
            }
            var names = new[] { "sun", "mon", "tue", "wed", "thu", "fri", "sat" };
            Func<string, int> day = w => { for (int i = 0; i < 7; i++) if (w.Length >= 2 && (names[i].StartsWith(w) || (w.Length >= 3 && w.StartsWith(names[i])))) return i; return -1; };
            var parts = s.Split(new[] { ',', '+', '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;
            foreach (var p in parts)
            {
                var r = p.Split('-');
                if (r.Length == 2)
                {
                    int a = day(r[0]), b = day(r[1]); if (a < 0 || b < 0) return false;
                    for (int i = a; ; i = (i + 1) % 7) { days |= 1 << i; if (i == b) break; }
                }
                else if (r.Length == 1) { int d = day(p); if (d < 0) return false; days |= 1 << d; }
                else return false;
            }
            return days != 0;
        }
    }
}