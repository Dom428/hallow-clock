// Hallow Clock 1.6 - world clocks you find by city or zone name, and the time zone converter. Everything comes from Windows' own
// time zone list (TimeZoneInfo) plus the small city table below (city -> Windows zone id) - nothing is looked up online.
//   Places.Search("tok")        -> Tokyo (Japan), ...    also zone names ("pacific"), abbreviations ("pst", "cet") and offsets ("utc+9", "+5:30")
//   ZoneConvert.At(...)         -> one wall time in one zone shown in the others; DST gaps / repeats are said in words
//   DayParts.Of(local)          -> morning / afternoon / evening / night, and whether the sun is (roughly) up
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace HallowClock
{
    public class Place
    {
        public string City, Country, Zone;
        public Place(string city, string country, string zone) { City = city; Country = country; Zone = zone; }
    }
    // one search result: what to call the clock, a muted second line, and the Windows zone id
    public class ZoneHit
    {
        public string Name, Detail, Zone; public int Score;
        public override string ToString() { return Name + " (" + Zone + ")"; }
    }

    public static class Places
    {
        // city, country, Windows time zone id (the ids are the same on every Windows 10 / 11 PC)
        public static readonly Place[] All = {
            // the Americas
            new Place("Honolulu", "United States", "Hawaiian Standard Time"), new Place("Anchorage", "United States", "Alaskan Standard Time"),
            new Place("Los Angeles", "United States", "Pacific Standard Time"), new Place("San Francisco", "United States", "Pacific Standard Time"),
            new Place("Seattle", "United States", "Pacific Standard Time"), new Place("San Diego", "United States", "Pacific Standard Time"),
            new Place("Las Vegas", "United States", "Pacific Standard Time"), new Place("Portland", "United States", "Pacific Standard Time"),
            new Place("Vancouver", "Canada", "Pacific Standard Time"), new Place("Tijuana", "Mexico", "Pacific Standard Time (Mexico)"),
            new Place("Phoenix", "United States", "US Mountain Standard Time"), new Place("Denver", "United States", "Mountain Standard Time"),
            new Place("Salt Lake City", "United States", "Mountain Standard Time"), new Place("Calgary", "Canada", "Mountain Standard Time"),
            new Place("Edmonton", "Canada", "Mountain Standard Time"), new Place("Chicago", "United States", "Central Standard Time"),
            new Place("Houston", "United States", "Central Standard Time"), new Place("Dallas", "United States", "Central Standard Time"),
            new Place("Austin", "United States", "Central Standard Time"), new Place("Minneapolis", "United States", "Central Standard Time"),
            new Place("New Orleans", "United States", "Central Standard Time"), new Place("Winnipeg", "Canada", "Central Standard Time"),
            new Place("Regina", "Canada", "Canada Central Standard Time"), new Place("Mexico City", "Mexico", "Central Standard Time (Mexico)"),
            new Place("Guadalajara", "Mexico", "Central Standard Time (Mexico)"), new Place("Monterrey", "Mexico", "Central Standard Time (Mexico)"),
            new Place("Canc\u00FAn", "Mexico", "Eastern Standard Time (Mexico)"), new Place("Guatemala City", "Guatemala", "Central America Standard Time"),
            new Place("San Jos\u00E9", "Costa Rica", "Central America Standard Time"), new Place("San Salvador", "El Salvador", "Central America Standard Time"),
            new Place("New York", "United States", "Eastern Standard Time"), new Place("Washington", "United States", "Eastern Standard Time"),
            new Place("Boston", "United States", "Eastern Standard Time"), new Place("Miami", "United States", "Eastern Standard Time"),
            new Place("Atlanta", "United States", "Eastern Standard Time"), new Place("Philadelphia", "United States", "Eastern Standard Time"),
            new Place("Detroit", "United States", "Eastern Standard Time"), new Place("Toronto", "Canada", "Eastern Standard Time"),
            new Place("Montreal", "Canada", "Eastern Standard Time"), new Place("Ottawa", "Canada", "Eastern Standard Time"),
            new Place("Havana", "Cuba", "Cuba Standard Time"), new Place("Port-au-Prince", "Haiti", "Haiti Standard Time"),
            new Place("Bogot\u00E1", "Colombia", "SA Pacific Standard Time"), new Place("Lima", "Peru", "SA Pacific Standard Time"),
            new Place("Quito", "Ecuador", "SA Pacific Standard Time"), new Place("Panama City", "Panama", "SA Pacific Standard Time"),
            new Place("Caracas", "Venezuela", "Venezuela Standard Time"), new Place("Halifax", "Canada", "Atlantic Standard Time"),
            new Place("San Juan", "Puerto Rico", "SA Western Standard Time"), new Place("La Paz", "Bolivia", "SA Western Standard Time"),
            new Place("Santo Domingo", "Dominican Republic", "SA Western Standard Time"), new Place("Manaus", "Brazil", "Central Brazilian Standard Time"),
            new Place("St. John's", "Canada", "Newfoundland Standard Time"), new Place("Santiago", "Chile", "Pacific SA Standard Time"),
            new Place("Asunci\u00F3n", "Paraguay", "Paraguay Standard Time"), new Place("S\u00E3o Paulo", "Brazil", "E. South America Standard Time"),
            new Place("Rio de Janeiro", "Brazil", "E. South America Standard Time"), new Place("Bras\u00EDlia", "Brazil", "E. South America Standard Time"),
            new Place("Buenos Aires", "Argentina", "Argentina Standard Time"), new Place("Montevideo", "Uruguay", "Montevideo Standard Time"),
            new Place("Fortaleza", "Brazil", "SA Eastern Standard Time"), new Place("Nuuk", "Greenland", "Greenland Standard Time"),
            // Europe and Africa
            new Place("Ponta Delgada", "Azores, Portugal", "Azores Standard Time"), new Place("Praia", "Cape Verde", "Cape Verde Standard Time"),
            new Place("London", "United Kingdom", "GMT Standard Time"), new Place("Manchester", "United Kingdom", "GMT Standard Time"),
            new Place("Edinburgh", "United Kingdom", "GMT Standard Time"), new Place("Dublin", "Ireland", "GMT Standard Time"),
            new Place("Lisbon", "Portugal", "GMT Standard Time"), new Place("Reykjav\u00EDk", "Iceland", "Greenwich Standard Time"),
            new Place("Accra", "Ghana", "Greenwich Standard Time"), new Place("Dakar", "Senegal", "Greenwich Standard Time"),
            new Place("Casablanca", "Morocco", "Morocco Standard Time"), new Place("Berlin", "Germany", "W. Europe Standard Time"),
            new Place("Munich", "Germany", "W. Europe Standard Time"), new Place("Hamburg", "Germany", "W. Europe Standard Time"),
            new Place("Frankfurt", "Germany", "W. Europe Standard Time"), new Place("Amsterdam", "Netherlands", "W. Europe Standard Time"),
            new Place("Rome", "Italy", "W. Europe Standard Time"), new Place("Milan", "Italy", "W. Europe Standard Time"),
            new Place("Vienna", "Austria", "W. Europe Standard Time"), new Place("Zurich", "Switzerland", "W. Europe Standard Time"),
            new Place("Stockholm", "Sweden", "W. Europe Standard Time"), new Place("Oslo", "Norway", "W. Europe Standard Time"),
            new Place("Paris", "France", "Romance Standard Time"), new Place("Madrid", "Spain", "Romance Standard Time"),
            new Place("Barcelona", "Spain", "Romance Standard Time"), new Place("Brussels", "Belgium", "Romance Standard Time"),
            new Place("Copenhagen", "Denmark", "Romance Standard Time"), new Place("Prague", "Czechia", "Central Europe Standard Time"),
            new Place("Budapest", "Hungary", "Central Europe Standard Time"), new Place("Belgrade", "Serbia", "Central Europe Standard Time"),
            new Place("Bratislava", "Slovakia", "Central Europe Standard Time"), new Place("Ljubljana", "Slovenia", "Central Europe Standard Time"),
            new Place("Warsaw", "Poland", "Central European Standard Time"), new Place("Zagreb", "Croatia", "Central European Standard Time"),
            new Place("Sarajevo", "Bosnia and Herzegovina", "Central European Standard Time"), new Place("Lagos", "Nigeria", "W. Central Africa Standard Time"),
            new Place("Algiers", "Algeria", "W. Central Africa Standard Time"), new Place("Kinshasa", "DR Congo", "W. Central Africa Standard Time"),
            new Place("Windhoek", "Namibia", "Namibia Standard Time"), new Place("Athens", "Greece", "GTB Standard Time"),
            new Place("Bucharest", "Romania", "GTB Standard Time"), new Place("Helsinki", "Finland", "FLE Standard Time"),
            new Place("Kyiv", "Ukraine", "FLE Standard Time"), new Place("Riga", "Latvia", "FLE Standard Time"),
            new Place("Tallinn", "Estonia", "FLE Standard Time"), new Place("Vilnius", "Lithuania", "FLE Standard Time"),
            new Place("Sofia", "Bulgaria", "FLE Standard Time"), new Place("Chi\u0219in\u0103u", "Moldova", "E. Europe Standard Time"),
            new Place("Jerusalem", "Israel", "Israel Standard Time"), new Place("Tel Aviv", "Israel", "Israel Standard Time"),
            new Place("Cairo", "Egypt", "Egypt Standard Time"), new Place("Tripoli", "Libya", "Libya Standard Time"),
            new Place("Khartoum", "Sudan", "Sudan Standard Time"), new Place("Johannesburg", "South Africa", "South Africa Standard Time"),
            new Place("Cape Town", "South Africa", "South Africa Standard Time"), new Place("Harare", "Zimbabwe", "South Africa Standard Time"),
            new Place("Beirut", "Lebanon", "Middle East Standard Time"), new Place("Amman", "Jordan", "Jordan Standard Time"),
            new Place("Damascus", "Syria", "Syria Standard Time"), new Place("Istanbul", "T\u00FCrkiye", "Turkey Standard Time"),
            new Place("Ankara", "T\u00FCrkiye", "Turkey Standard Time"), new Place("Moscow", "Russia", "Russian Standard Time"),
            new Place("Saint Petersburg", "Russia", "Russian Standard Time"), new Place("Nairobi", "Kenya", "E. Africa Standard Time"),
            new Place("Addis Ababa", "Ethiopia", "E. Africa Standard Time"),
            // Asia and the Middle East
            new Place("Riyadh", "Saudi Arabia", "Arab Standard Time"), new Place("Kuwait City", "Kuwait", "Arab Standard Time"),
            new Place("Doha", "Qatar", "Arab Standard Time"), new Place("Baghdad", "Iraq", "Arabic Standard Time"),
            new Place("Tehran", "Iran", "Iran Standard Time"), new Place("Dubai", "United Arab Emirates", "Arabian Standard Time"),
            new Place("Abu Dhabi", "United Arab Emirates", "Arabian Standard Time"), new Place("Muscat", "Oman", "Arabian Standard Time"),
            new Place("Baku", "Azerbaijan", "Azerbaijan Standard Time"), new Place("Tbilisi", "Georgia", "Georgian Standard Time"),
            new Place("Yerevan", "Armenia", "Caucasus Standard Time"), new Place("Port Louis", "Mauritius", "Mauritius Standard Time"),
            new Place("Kabul", "Afghanistan", "Afghanistan Standard Time"), new Place("Karachi", "Pakistan", "Pakistan Standard Time"),
            new Place("Lahore", "Pakistan", "Pakistan Standard Time"), new Place("Islamabad", "Pakistan", "Pakistan Standard Time"),
            new Place("Tashkent", "Uzbekistan", "West Asia Standard Time"), new Place("Yekaterinburg", "Russia", "Ekaterinburg Standard Time"),
            new Place("New Delhi", "India", "India Standard Time"), new Place("Mumbai", "India", "India Standard Time"),
            new Place("Bengaluru", "India", "India Standard Time"), new Place("Chennai", "India", "India Standard Time"),
            new Place("Kolkata", "India", "India Standard Time"), new Place("Hyderabad", "India", "India Standard Time"),
            new Place("Colombo", "Sri Lanka", "Sri Lanka Standard Time"), new Place("Kathmandu", "Nepal", "Nepal Standard Time"),
            new Place("Dhaka", "Bangladesh", "Bangladesh Standard Time"), new Place("Yangon", "Myanmar", "Myanmar Standard Time"),
            new Place("Bangkok", "Thailand", "SE Asia Standard Time"), new Place("Hanoi", "Vietnam", "SE Asia Standard Time"),
            new Place("Ho Chi Minh City", "Vietnam", "SE Asia Standard Time"), new Place("Jakarta", "Indonesia", "SE Asia Standard Time"),
            new Place("Novosibirsk", "Russia", "N. Central Asia Standard Time"), new Place("Krasnoyarsk", "Russia", "North Asia Standard Time"),
            new Place("Beijing", "China", "China Standard Time"), new Place("Shanghai", "China", "China Standard Time"),
            new Place("Shenzhen", "China", "China Standard Time"), new Place("Chengdu", "China", "China Standard Time"),
            new Place("Hong Kong", "China", "China Standard Time"), new Place("Singapore", "Singapore", "Singapore Standard Time"),
            new Place("Kuala Lumpur", "Malaysia", "Singapore Standard Time"), new Place("Manila", "Philippines", "Singapore Standard Time"),
            new Place("Taipei", "Taiwan", "Taipei Standard Time"), new Place("Irkutsk", "Russia", "North Asia East Standard Time"),
            new Place("Ulaanbaatar", "Mongolia", "Ulaanbaatar Standard Time"), new Place("Perth", "Australia", "W. Australia Standard Time"),
            new Place("Tokyo", "Japan", "Tokyo Standard Time"), new Place("Osaka", "Japan", "Tokyo Standard Time"),
            new Place("Kyoto", "Japan", "Tokyo Standard Time"), new Place("Seoul", "South Korea", "Korea Standard Time"),
            new Place("Busan", "South Korea", "Korea Standard Time"), new Place("Yakutsk", "Russia", "Yakutsk Standard Time"),
            // Oceania
            new Place("Darwin", "Australia", "AUS Central Standard Time"), new Place("Adelaide", "Australia", "Cen. Australia Standard Time"),
            new Place("Brisbane", "Australia", "E. Australia Standard Time"), new Place("Sydney", "Australia", "AUS Eastern Standard Time"),
            new Place("Melbourne", "Australia", "AUS Eastern Standard Time"), new Place("Canberra", "Australia", "AUS Eastern Standard Time"),
            new Place("Hobart", "Australia", "Tasmania Standard Time"), new Place("Guam", "Guam", "West Pacific Standard Time"),
            new Place("Port Moresby", "Papua New Guinea", "West Pacific Standard Time"), new Place("Vladivostok", "Russia", "Vladivostok Standard Time"),
            new Place("Auckland", "New Zealand", "New Zealand Standard Time"), new Place("Wellington", "New Zealand", "New Zealand Standard Time"),
            new Place("Chatham Islands", "New Zealand", "Chatham Islands Standard Time"), new Place("Suva", "Fiji", "Fiji Standard Time"),
            new Place("Petropavlovsk-Kamchatsky", "Russia", "Russia Time Zone 11"), new Place("Nuku\u02BBalofa", "Tonga", "Tonga Standard Time"),
            new Place("Apia", "Samoa", "Samoa Standard Time"), new Place("Kiritimati", "Kiribati", "Line Islands Standard Time"),
        };

        // short names people type -> a Windows zone (summer and winter names both)
        public static readonly Dictionary<string, string> Abbrev = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "pst", "Pacific Standard Time" }, { "pdt", "Pacific Standard Time" }, { "pt", "Pacific Standard Time" },
            { "mst", "Mountain Standard Time" }, { "mdt", "Mountain Standard Time" }, { "cst", "Central Standard Time" }, { "cdt", "Central Standard Time" },
            { "est", "Eastern Standard Time" }, { "edt", "Eastern Standard Time" }, { "et", "Eastern Standard Time" },
            { "akst", "Alaskan Standard Time" }, { "hst", "Hawaiian Standard Time" }, { "ast", "Atlantic Standard Time" },
            { "gmt", "GMT Standard Time" }, { "bst", "GMT Standard Time" }, { "wet", "GMT Standard Time" }, { "ist", "India Standard Time" },
            { "cet", "W. Europe Standard Time" }, { "cest", "W. Europe Standard Time" }, { "eet", "FLE Standard Time" }, { "eest", "FLE Standard Time" },
            { "msk", "Russian Standard Time" }, { "jst", "Tokyo Standard Time" }, { "kst", "Korea Standard Time" }, { "sgt", "Singapore Standard Time" },
            { "hkt", "China Standard Time" }, { "aest", "AUS Eastern Standard Time" }, { "aedt", "AUS Eastern Standard Time" },
            { "acst", "Cen. Australia Standard Time" }, { "awst", "W. Australia Standard Time" }, { "nzst", "New Zealand Standard Time" },
            { "nzdt", "New Zealand Standard Time" }, { "brt", "E. South America Standard Time" }, { "art", "Argentina Standard Time" },
            { "sast", "South Africa Standard Time" }, { "eat", "E. Africa Standard Time" }, { "wat", "W. Central Africa Standard Time" },
            { "pkt", "Pakistan Standard Time" }, { "ict", "SE Asia Standard Time" }, { "gst", "Arabian Standard Time" }, { "utc", "UTC" }, { "z", "UTC" },
        };

        static Dictionary<string, TimeZoneInfo> zones;
        static Dictionary<string, string> zoneWords;        // zone id -> its names folded once (search is called on every key press)
        static string[][] placeWords;                       // [i] = { city, country } folded
        static Dictionary<string, TimeZoneInfo> Zones()
        {
            var z = zones;
            if (z == null)
            {
                var d = new Dictionary<string, TimeZoneInfo>(StringComparer.OrdinalIgnoreCase); var w = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var tz in TimeZoneInfo.GetSystemTimeZones()) { d[tz.Id] = tz; w[tz.Id] = Fold(tz.DisplayName) + " " + Fold(tz.Id) + " " + Fold(tz.StandardName) + " " + Fold(tz.DaylightName); }
                if (placeWords == null) placeWords = All.Select(p => new[] { Fold(p.City), Fold(p.Country) }).ToArray();
                zoneWords = w; zones = z = d;
            }
            return z;
        }
        public static void Forget() { zones = null; }   // Windows' list changed (a time change event)
        public static TimeZoneInfo Find(string id) { TimeZoneInfo z; return id != null && Zones().TryGetValue(id, out z) ? z : null; }

        // lower case, no accents, no punctuation: "São Paulo" -> "sao paulo", "St. John's" -> "st johns"
        public static string Fold(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var d = s.Normalize(NormalizationForm.FormD); var sb = new StringBuilder(d.Length);
            foreach (var ch in d)
            {
                var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat == UnicodeCategory.NonSpacingMark || cat == UnicodeCategory.ModifierLetter) continue;
                if (char.IsLetterOrDigit(ch) || ch == '+' || ch == ':') sb.Append(char.ToLowerInvariant(ch));
                else if (ch == '\'' || ch == '\u2019' || ch == '.') continue;
                else sb.Append(' ');
            }
            return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        }
        static bool WordStart(string hay, string q) { return hay.StartsWith(q, StringComparison.Ordinal) || hay.Contains(" " + q); }

        // "utc+9", "gmt-5", "+5:30", "utc +05:30" -> that offset (false = not an offset)
        public static bool Offset(string q, out TimeSpan off)
        {
            off = TimeSpan.Zero;
            var m = Regex.Match((q ?? "").Trim().ToLowerInvariant(), @"^(?:utc|gmt)?\s*([+\u2212-])\s*(\d{1,2})(?:[:.]?(\d{2}))?$");
            if (!m.Success) return false;
            int h = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), mi = m.Groups[3].Success ? int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) : 0;
            if (h > 14 || mi > 59) return false;
            off = new TimeSpan(h, mi, 0); if (m.Groups[1].Value != "+") off = off.Negate();
            return true;
        }

        // the best matches first: a city that starts with it, then a word in a city, then countries, then zone names; at most max
        public static List<ZoneHit> Search(string query, int max)
        {
            var q = Fold(query); var hits = new List<ZoneHit>();
            if (q.Length == 0 || max <= 0) return hits;
            var z = Zones();
            Action<string, string, string, int> add = (name, detail, zone, score) =>
            {
                var tz = Find(zone); if (tz == null) return;
                var old = hits.FirstOrDefault(h => h.Name == name && h.Zone == tz.Id);
                if (old != null) { old.Score = Math.Min(old.Score, score); return; }
                hits.Add(new ZoneHit { Name = name, Detail = detail, Zone = tz.Id, Score = score });
            };
            TimeSpan off;
            if (Offset(query, out off))
            {
                foreach (var tz in z.Values.Where(x => x.BaseUtcOffset == off).OrderBy(x => x.DisplayName)) add(Schedule.City(tz), tz.DisplayName, tz.Id, 10);
            }
            string ab; if (Abbrev.TryGetValue(q, out ab)) { var tz = Find(ab); if (tz != null) add(Schedule.City(tz), q.ToUpperInvariant() + "  \u00B7  " + tz.DisplayName, ab, 5); }
            for (int i = 0; i < All.Length; i++)
            {
                var p = All[i]; var c = placeWords[i][0]; var co = placeWords[i][1]; int score;
                if (c == q) score = 0; else if (c.StartsWith(q, StringComparison.Ordinal)) score = 1; else if (WordStart(c, q)) score = 2;
                else if (q.Length >= 3 && c.Contains(q)) score = 4; else if (co == q || (q.Length >= 3 && WordStart(co, q))) score = 6; else continue;
                add(p.City, p.Country, p.Zone, score);
            }
            if (q.Length >= 2)
                foreach (var tz in z.Values)
                {
                    string n; if (!zoneWords.TryGetValue(tz.Id, out n)) continue;
                    if (!WordStart(n, q)) continue;
                    add(Schedule.City(tz), tz.DisplayName, tz.Id, 8);
                }
            return hits.OrderBy(h => h.Score).ThenBy(h => h.Name, StringComparer.OrdinalIgnoreCase).Take(max).ToList();
        }
    }

    // ---------------- the time zone converter
    public class ConvertRow
    {
        public string Name, Zone; public DateTime Local; public int DayDiff; public TimeSpan Offset; public bool Summer, Source;
    }
    public class ConvertResult
    {
        public bool Ok; public string Error, Note; public DateTime Utc, FromLocal; public List<ConvertRow> Rows = new List<ConvertRow>();
    }
    public static class ZoneConvert
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly string[] DateForms = { "yyyy-MM-dd", "d MMM", "d MMMM", "d MMM yyyy", "d MMMM yyyy", "MMM d", "MMMM d", "MMM d yyyy", "MMMM d yyyy", "ddd d MMM", "dddd d MMMM" };
        // a day: blank / today, tomorrow, yesterday, a weekday (the next one, today included), 2027-03-28, 28 Mar, Mar 28, 28 March 2027
        public static bool Day(string text, DateTime today, out DateTime day)
        {
            today = today.Date; day = today;
            var s = Regex.Replace((text ?? "").Trim().ToLowerInvariant().Replace(",", " "), @"\s+", " ");
            s = Regex.Replace(s, @"(\d)(st|nd|rd|th)\b", "$1");
            if (s == "" || s == "today" || s == "now") return true;
            if (s == "tomorrow" || s == "tmrw" || s == "tmr") { day = today.AddDays(1); return true; }
            if (s == "yesterday") { day = today.AddDays(-1); return true; }
            for (int i = 0; i < 7; i++)
            {
                var d = today.AddDays(i); var n = d.ToString("dddd", Inv).ToLowerInvariant();
                if (s == n || s == n.Substring(0, 3) || s == "on " + n) { day = d; return true; }
            }
            DateTime p;
            var t = Inv.TextInfo.ToTitleCase(s);
            if (DateTime.TryParseExact(t, DateForms, Inv, DateTimeStyles.AllowWhiteSpaces, out p))
            {
                // no year given: this year's, or next year's once it's more than a month gone
                if (!Regex.IsMatch(s, @"\d{4}")) { p = new DateTime(today.Year, p.Month, Math.Min(p.Day, DateTime.DaysInMonth(today.Year, p.Month))); if (p < today.AddDays(-31)) p = p.AddYears(1); }
                day = p.Date; return true;
            }
            return false;
        }

        // timeText on dayText in "from" -> the same moment everywhere in "to" (name, zone). Times the clocks skip move to when they
        // jump; times that happen twice are the first one (summer time) - both said in Note. A blank time = now.
        public static ConvertResult At(string timeText, string dayText, TimeZoneInfo from, DateTime nowUtc, IList<Tuple<string, TimeZoneInfo>> to)
        {
            var r = new ConvertResult();
            if (from == null) { r.Error = "Pick a time zone to convert from."; return r; }
            var fromNow = Schedule.ToLocal(nowUtc, from);
            int h, m;
            if (string.IsNullOrWhiteSpace(timeText)) { h = fromNow.Hour; m = fromNow.Minute; }
            else if (!Entry.ClockTime(timeText, out h, out m)) { r.Error = "Couldn't read that time - try 9:30, 21:30 or 9:30 pm."; return r; }
            DateTime day;
            if (!Day(dayText, fromNow.Date, out day)) { r.Error = "Couldn't read that day - try today, tomorrow, friday, 28 Mar or 2027-03-28."; return r; }
            var wall = day.AddHours(h).AddMinutes(m);
            var place = Schedule.City(from);
            r.Utc = Schedule.ToUtc(wall, from);
            r.FromLocal = Schedule.ToLocal(r.Utc, from);
            if (from.IsInvalidTime(wall))
                r.Note = T.Clock(wall, true) + " doesn't happen in " + place + " on " + wall.ToString("d MMM", Inv) + " - the clocks go forward then, so it's shown as " + T.Clock(r.FromLocal, true) + ".";
            else if (from.IsAmbiguousTime(wall))
                r.Note = T.Clock(wall, true) + " happens twice in " + place + " on " + wall.ToString("d MMM", Inv) + " (the clocks go back) - this is the first one, still summer time.";
            r.Rows.Add(Row(place, from, r.Utc, r.FromLocal.Date, true));
            foreach (var t in to ?? new List<Tuple<string, TimeZoneInfo>>())
            {
                if (t == null || t.Item2 == null) continue;
                if (t.Item2.Id == from.Id && r.Rows.Any(x => x.Zone == from.Id && x.Name == (t.Item1 ?? Schedule.City(t.Item2)))) continue;
                r.Rows.Add(Row(t.Item1 ?? Schedule.City(t.Item2), t.Item2, r.Utc, r.FromLocal.Date, false));
            }
            r.Ok = true; return r;
        }
        static ConvertRow Row(string name, TimeZoneInfo tz, DateTime utc, DateTime fromDay, bool source)
        {
            var l = Schedule.ToLocal(utc, tz);
            return new ConvertRow { Name = name, Zone = tz.Id, Local = l, DayDiff = (int)(l.Date - fromDay).TotalDays, Offset = tz.GetUtcOffset(utc), Summer = tz.IsDaylightSavingTime(utc), Source = source };
        }
        public static string DayText(int diff) { return diff == 0 ? "same day" : diff == 1 ? "next day" : diff == -1 ? "day before" : (diff > 0 ? "+" : "") + diff + " days"; }
    }

    // ---------------- day / night on a world clock
    public static class DayParts
    {
        public const string Morning = "Morning", Afternoon = "Afternoon", Evening = "Evening", Night = "Night";
        public static string Of(DateTime local)
        {
            var h = local.Hour;
            if (h >= 5 && h < 12) return Morning; if (h >= 12 && h < 17) return Afternoon; if (h >= 17 && h < 21) return Evening; return Night;
        }
        // roughly when the sun is up (6:00 - 18:59) - for the sun / moon on the card, not an almanac
        public static bool Daylight(DateTime local) { return local.Hour >= 6 && local.Hour < 19; }
        // the usual 9 - 17 working day there (on a weekday)
        public static bool WorkHours(DateTime local) { return local.DayOfWeek != DayOfWeek.Saturday && local.DayOfWeek != DayOfWeek.Sunday && local.Hour >= 9 && local.Hour < 17; }
    }
}
