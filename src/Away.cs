// Hallow Clock 1.5 - the Missed list: a small "while you were away" history of the timers, alarms and reminders that rang while
// you weren't there to see them - the PC was locked or asleep, Hallow Clock wasn't running, a game was in front (so it was only a
// quiet banner), nobody touched the PC for a while, or it rang for 15 minutes with no answer. Kept in clock.json on this PC only
// (never in status.json, never over the pipe, never to Hallow Remote), for 24 hours. When you're back (unlocked, the game closed,
// the mouse moved) Hallow Clock says once what you missed; the window shows a bar until you look at the list.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace HallowClock
{
    public static class AwayWhy
    {
        public const string Asleep = "asleep", Closed = "closed", Locked = "locked", Game = "game", Idle = "idle", Unanswered = "unanswered";
        // how the list says it
        public static string Text(string why)
        {
            switch (why)
            {
                case Asleep: return "while your PC was asleep";
                case Closed: return "while Hallow Clock wasn't running";
                case Locked: return "while your PC was locked";
                case Game: return "during a game";
                case Idle: return "while you were away from the PC";
                case Unanswered: return "nobody answered - it stopped by itself";
            }
            return "while you were away";
        }
    }

    [DataContract]
    public class AwayEntry
    {
        [DataMember] public string Kind, ItemId, Title, Text, Why;
        [DataMember] public string AlertId;          // the ring it came from (with FiredTicks: one entry per ring)
        [DataMember] public long DueTicks, FiredTicks;   // UTC
        [DataMember] public bool Told;               // said once you were back (or the ring itself said "missed" while you were there)
        [DataMember] public bool Seen;               // you looked at the list (or closed its bar)
        // what the list shows: a reminder's words / the timer's or alarm's name, and the line under it
        public string Name { get { return Kind == Kinds.Reminder && !string.IsNullOrWhiteSpace(Text) ? Text : Title; } }
        public string Sub { get { return Kind == Kinds.Reminder ? null : Text; } }
        public string Icon { get { return ItemId != null && ItemId.StartsWith("d") ? "calendar-days" : Kind == Kinds.Alarm ? "bell" : Kind == Kinds.Reminder ? "note-sticky" : "hourglass-half"; } }
    }

    // pure: the list itself (kept on ClockData.Away), the reasons and the words. Everything takes the time in - no clock of its own.
    public static class AwayLog
    {
        public const double KeepHours = 24;
        public const int Max = 100;   // a day of rings is never this many; the oldest go first
        // who's not there right now (null = you're here): locked beats a game beats idle
        public const double IdleMinutes = 5;
        public static string Presence(bool locked, bool gaming, double idleSeconds)
        {
            if (locked) return AwayWhy.Locked;
            if (gaming) return AwayWhy.Game;
            if (idleSeconds >= IdleMinutes * 60) return AwayWhy.Idle;
            return null;
        }
        // why a ring goes on the list (null = it doesn't: you were there and it was on time). A ring that was late because the PC
        // slept / Hallow Clock wasn't running says so, even when the PC woke up locked.
        public static string Why(Alert a, string presence)
        {
            if (a == null) return null;
            if (a.Missed) return a.MissedWhy == AwayWhy.Closed ? AwayWhy.Closed : AwayWhy.Asleep;
            return presence;
        }
        public static AwayEntry Add(List<AwayEntry> list, Alert a, string why, bool told)
        {
            if (list == null || a == null || why == null) return null;
            var e = Find(list, a);
            if (e != null) return e;
            e = new AwayEntry { Kind = a.Kind, ItemId = a.ItemId, Title = a.Title, Text = a.Text, Why = why, AlertId = a.Id, DueTicks = a.DueUtc.Ticks, FiredTicks = a.FiredUtc.Ticks, Told = told };
            list.Add(e);
            while (list.Count > Max) list.RemoveAt(0);
            return e;
        }
        public static AwayEntry Find(List<AwayEntry> list, Alert a)
        {
            if (list == null || a == null) return null;
            return list.FirstOrDefault(x => x.AlertId == a.Id && x.FiredTicks == a.FiredUtc.Ticks);
        }
        // older than 24 h = gone; returns how many went
        public static int Prune(List<AwayEntry> list, DateTime nowUtc)
        {
            if (list == null) return 0;
            var cut = nowUtc.AddHours(-KeepHours).Ticks;
            return list.RemoveAll(x => x == null || x.FiredTicks <= cut || x.FiredTicks <= 0);
        }
        // newest first
        public static List<AwayEntry> Recent(List<AwayEntry> list, DateTime nowUtc)
        {
            if (list == null) return new List<AwayEntry>();
            var cut = nowUtc.AddHours(-KeepHours).Ticks;
            return list.Where(x => x != null && x.FiredTicks > cut).OrderByDescending(x => x.FiredTicks).ToList();
        }
        // "1 alarm rang while you were away." / "2 timers and 1 reminder rang while you were away." / "1 alarm, 2 timers and 1 reminder ..."
        public static string Summary(IEnumerable<AwayEntry> entries)
        {
            var l = (entries ?? Enumerable.Empty<AwayEntry>()).Where(x => x != null).ToList();
            if (l.Count == 0) return "Nothing rang while you were away.";
            var bits = new List<string>();
            Action<string, string> count = (kind, word) => { var n = l.Count(x => x.Kind == kind); if (n > 0) bits.Add(n + " " + word + (n == 1 ? "" : "s")); };
            count(Kinds.Alarm, "alarm"); count(Kinds.Timer, "timer"); count(Kinds.Reminder, "reminder");
            var said = bits.Count == 1 ? bits[0] : string.Join(", ", bits.Take(bits.Count - 1)) + " and " + bits[bits.Count - 1];
            return said + (l.All(x => x.Why == AwayWhy.Game) ? " rang during your game." : " rang while you were away.");
        }
    }
}
