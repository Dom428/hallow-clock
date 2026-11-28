// Hallow Clock - quick reminders from a sentence: "remind me in 30 min to stretch", "in 1h30 pizza", "20m tea", "at 9pm call mum",
// "tomorrow 8:00 bins out", "friday at 6pm pay rent", "in half an hour", "tonight at 10 check the oven". Works on this PC only (no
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
    }

    public static class Remind
    {
        const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static readonly Regex Prefix = new Regex(@"^\s*(?:please\s+)?(?:(?:set\s+(?:a\s+)?)?remind(?:er)?(?:\s+me)?|reminder)\b\s*[:,\-]?\s*", I);
        const string Num = @"\d+(?:[.,]\d+)?|an?|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|fifteen|twenty|thirty|forty|forty-five|fifty|sixty|ninety";
        const string Unit = @"hours?|hrs?|h|minutes?|mins?|m|seconds?|secs?|s|days?|d";
        static readonly Regex Relative = new Regex(@"(?:\bin\s+|^\s*)(?:(?<half>half\s+an?\s+hour)|(?<qtr>(?:a\s+)?quarter\s+(?:of\s+)?an?\s+hour)|(?<n>" + Num + @")\s*(?<u>" + Unit + @")(?![a-z])(?:\s*(?:and\s+)?(?:(?<half2>a\s+half)|(?<n2>\d+)\s*(?<u2>minutes?|mins?|m)?(?![a-z])))?)", I);
        const string Time = @"(?<named>noon|midday|midnight)|(?<h>\d{1,2})(?:[:.](?<mm>\d{2}))?\s*(?<ap>a\.?m\.?|p\.?m\.?)?";
        static readonly Regex AtTime = new Regex(@"(?:\bat\s+|@\s*)(?:" + Time + @")(?![\d:])", I);
        static readonly Regex BareTime = new Regex(@"\b(?:(?<named>noon|midday|midnight)|(?<h>\d{1,2}):(?<mm>\d{2})\s*(?<ap>a\.?m\.?|p\.?m\.?)?|(?<h>\d{1,2})\s*(?<ap>a\.?m\.?|p\.?m\.?))(?![\w:])", I);
        static readonly Regex Day = new Regex(@"\b(?:(?:on|next|this)\s+)?(?<day>tomorrow|tmrw|today|tonight|this\s+evening|this\s+morning|monday|tuesday|wednesday|thursday|friday|saturday|sunday)\b", I);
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
            if (u.StartsWith("h")) return 3600; if (u.StartsWith("d")) return 86400; if (u.StartsWith("s")) return 1; return 60;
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
            if (m.Success)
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
                r.Text = TextOf(s.Remove(m.Index, m.Length));
                r.Ok = true; return r;
            }

            // 2) a day and / or a clock time
            var dm = Day.Match(s);
            var tm = AtTime.Match(s);
            if (!tm.Success) tm = BareTime.Match(s);
            if (!dm.Success && !tm.Success) return Fail("Say when: \"in 20 min\", \"at 9pm\" or \"tomorrow 8:00\".");
            string day = dm.Success ? Regex.Replace(dm.Groups["day"].Value.ToLowerInvariant(), @"\s+", " ") : null;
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
            if (day == "tomorrow" || day == "tmrw") date = date.AddDays(1);
            else if (day != null && day != "today" && day != "tonight" && !day.StartsWith("this"))
            {
                DayOfWeek want; Enum.TryParse(day, true, out want); weekday = true;
                int add = ((int)want - (int)date.DayOfWeek + 7) % 7; date = date.AddDays(add);
            }
            bool evening = day == "tonight" || day == "this evening";
            if (hour < 0) hour = evening ? (day == "tonight" ? 20 : 19) : 9;
            else if (!ap && !named)
            {
                if (evening && hour < 12) hour += 12;
                else if (day == null && hour >= 1 && hour <= 12)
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
                if (day == null) due = due.AddDays(1);
                else if (weekday) due = due.AddDays(7);
                else return Fail("That time has already gone today.");
            }
            r.Due = due; r.Ok = true;
            // take both phrases out (the later one first, so the earlier index stays right)
            var cut = s;
            var parts = new[] { dm, tm }.Where(x => x.Success).OrderByDescending(x => x.Index).ToList();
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
    }
}