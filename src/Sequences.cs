// Hallow Clock 1.7 - timer sequences (interval timers): named steps with lengths, repeated for some rounds (30 s work / 10 s rest
// x 8, wash 40 min -> dryer 60 min). Like the timers, a running step is kept as the moment it ends (UTC): the next one starts at
// that moment, not when it was noticed, so nothing drifts, and after sleep or a restart it's exactly where it would have been - with
// one alert for where it is now, not one for every step that went by. A step can wait for you ("wait for me"): the sequence stops
// there, also while the PC sleeps, until you say go. A change to the next step is a short banner with one sound; a step that waits
// for you, and the end, ring like a timer. All of them go where alerts go (never focus in a game).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace HallowClock
{
    [DataContract]
    public class SeqStep
    {
        [DataMember] public string Name;
        [DataMember] public double Sec;
        [DataMember] public bool Wait;     // wait for me before this step
    }
    public static class RunStates { public const string Running = "running", Paused = "paused", Waiting = "waiting"; }
    [DataContract]
    public class SeqRun
    {
        [DataMember] public string State = RunStates.Running;
        [DataMember] public int Step, Round = 1;   // Step from 0, Round from 1
        [DataMember] public long EndTicks;          // UTC, while running
        [DataMember] public double LeftSec;         // while paused / waiting
    }
    [DataContract]
    public class Sequence
    {
        public const int MaxSteps = 20, MaxRounds = 99, MaxCount = 50; public const double MaxStepSec = 24 * 3600;
        [DataMember] public string Id, Name;
        [DataMember] public List<SeqStep> Steps = new List<SeqStep>();
        [DataMember] public int Rounds = 1;
        [DataMember] public SeqRun Run;            // null = not running
        [DataMember] public long SnoozeTicks;      // UTC: "ready?" / "done" rings again then (0 = no)

        public double RoundSec { get { return Steps.Sum(x => x.Sec); } }
        public double TotalSec { get { return RoundSec * Rounds; } }
        public SeqStep Now { get { return Run == null ? null : Steps[Run.Step]; } }
        // the step after a place (false = that was the last one)
        bool After(ref int step, ref int round)
        {
            if (++step < Steps.Count) return true;
            step = 0; if (++round <= Rounds) return true;
            return false;
        }
        public SeqStep Next { get { if (Run == null) return null; int i = Run.Step, r = Run.Round; return After(ref i, ref r) ? Steps[i] : null; } }
        public double StepLeft(DateTime now)
        {
            if (Run == null) return 0;
            return Run.State == RunStates.Running ? Math.Max(0, (T.Utc(Run.EndTicks) - now).TotalSeconds) : Math.Max(0, Run.LeftSec);
        }
        // everything still to come (time spent waiting for you isn't known, so isn't in it)
        public double TotalLeft(DateTime now) { return Run == null ? 0 : StepLeft(now) + Steps.Skip(Run.Step + 1).Sum(x => x.Sec) + (Rounds - Run.Round) * RoundSec; }
        public double Progress(DateTime now) { var s = Now; return s == null || s.Sec <= 0 ? 0 : Math.Max(0, Math.Min(1, 1 - StepLeft(now) / s.Sec)); }

        // ---- the moves (all pure: the time comes in)
        void Enter(int step, int round, DateTime from) { Run.Step = step; Run.Round = round; Run.State = RunStates.Running; Run.EndTicks = from.AddSeconds(Steps[step].Sec).Ticks; Run.LeftSec = 0; }
        void WaitAt(int step, int round, string state) { Run.Step = step; Run.Round = round; Run.State = state; Run.EndTicks = 0; Run.LeftSec = Steps[step].Sec; }
        // pressing Start means you're there: the very first step never waits
        public bool Start(DateTime now) { if (Run != null || Steps.Count == 0) return false; Run = new SeqRun(); SnoozeTicks = 0; Enter(0, 1, now); return true; }
        public bool Pause(DateTime now) { if (Run == null || Run.State != RunStates.Running) return false; Run.LeftSec = StepLeft(now); Run.EndTicks = 0; Run.State = RunStates.Paused; return true; }
        // carries on after Pause, or starts the step that waits for you
        public bool Go(DateTime now)
        {
            if (Run == null || Run.State == RunStates.Running) return false;
            Run.EndTicks = now.AddSeconds(Run.LeftSec).Ticks; Run.LeftSec = 0; Run.State = RunStates.Running; SnoozeTicks = 0; return true;
        }
        public bool Stop() { if (Run == null) return false; Run = null; SnoozeTicks = 0; return true; }
        // to the next step now; after the last one it's over. A step that waits for you still does; paused stays paused.
        public bool Skip(DateTime now)
        {
            if (Run == null) return false;
            int i = Run.Step, r = Run.Round; SnoozeTicks = 0;
            if (!After(ref i, ref r)) { Run = null; return true; }
            if (Run.State == RunStates.Paused) WaitAt(i, r, RunStates.Paused);
            else if (Steps[i].Wait) WaitAt(i, r, RunStates.Waiting);
            else Enter(i, r, now);
            return true;
        }
        // what happened since the last look: null = nothing, else where it stands now (Run null = over). changedAt = when that began.
        public bool Advance(DateTime now, out DateTime changedAt)
        {
            changedAt = now; bool any = false;
            while (Run != null && Run.State == RunStates.Running && T.Utc(Run.EndTicks) <= now)
            {
                any = true; changedAt = T.Utc(Run.EndTicks);
                int i = Run.Step, r = Run.Round;
                if (!After(ref i, ref r)) Run = null;
                else if (Steps[i].Wait) WaitAt(i, r, RunStates.Waiting);
                else Enter(i, r, changedAt);
            }
            return any;
        }
        // from a file: false = nothing usable in it
        public bool Fix()
        {
            if (Steps == null) return false;
            Steps.RemoveAll(x => x == null || double.IsNaN(x.Sec) || x.Sec < 1);
            if (Steps.Count == 0) return false;
            if (Steps.Count > MaxSteps) Steps.RemoveRange(MaxSteps, Steps.Count - MaxSteps);
            foreach (var x in Steps) { x.Sec = Math.Min(MaxStepSec, x.Sec); x.Name = ClockEngine.Clean(x.Name, 40) ?? "Step"; }
            Rounds = Math.Max(1, Math.Min(MaxRounds, Rounds)); Name = ClockEngine.Clean(Name, 60) ?? "Sequence";
            if (Run != null && (Run.Step < 0 || Run.Step >= Steps.Count || Run.Round < 1 || Run.Round > Rounds || double.IsNaN(Run.LeftSec) ||
                !(Run.State == RunStates.Running && Run.EndTicks > 0 && Run.EndTicks < DateTime.MaxValue.Ticks / 2 || Run.State == RunStates.Paused || Run.State == RunStates.Waiting))) Run = null;
            if (SnoozeTicks < 0) SnoozeTicks = 0;
            return true;
        }

        // ---- the words
        // "30 s", "1 min 30 s", "40 min", "1 h 10 min"
        public static string Len(double sec)
        {
            var s = (long)Math.Round(sec); var l = new List<string>();
            if (s >= 3600) l.Add(s / 3600 + " h"); if (s / 60 % 60 > 0) l.Add(s / 60 % 60 + " min"); if (s % 60 > 0) l.Add(s % 60 + " s");
            return l.Count == 0 ? "0 s" : string.Join(" ", l);
        }
        // the same as it's typed in the editor ("30s", "1m30s", "40m", "1h10m")
        public static string Typed(double sec) { return Len(sec).Replace(" min", "m").Replace(" h", "h").Replace(" s", "s").Replace(" ", ""); }
        public static string Plan(IList<SeqStep> steps, int rounds)
        {
            var shown = string.Join(" \u2192 ", steps.Take(6).Select(x => (x.Wait ? "(wait) " : "") + x.Name + " " + Len(x.Sec))) + (steps.Count > 6 ? " \u2192 ..." : "");
            return shown + (rounds > 1 ? "  \u00D7 " + rounds : "") + "  \u00B7  " + Len(steps.Sum(x => x.Sec) * rounds) + " in all";
        }
        public string RoundText { get { return Run == null || Rounds < 2 ? "" : "Round " + Run.Round + " of " + Rounds; } }
    }

    public class SequenceSpec
    {
        public string Name; public int Rounds = 1; public List<SeqStep> Steps = new List<SeqStep>();
        // the editor's boxes -> a sequence (null + what's wrong). A length is typed like a timer's: 30s, 0:30, 40 (minutes), 1h10.
        public static SequenceSpec Read(string name, string rounds, IList<Tuple<string, string, bool>> rows, out string error)
        {
            error = null; var s = new SequenceSpec { Name = ClockEngine.Clean(name, 60) ?? "Sequence" };
            int n; if (!int.TryParse((rounds ?? "").Trim(), System.Globalization.NumberStyles.None, T.Inv, out n) || n < 1 || n > Sequence.MaxRounds) { error = "Rounds go from 1 to " + Sequence.MaxRounds + "."; return null; }
            s.Rounds = n;
            if (rows == null || rows.Count == 0) { error = "Add at least one step."; return null; }
            if (rows.Count > Sequence.MaxSteps) { error = "At most " + Sequence.MaxSteps + " steps."; return null; }
            for (int i = 0; i < rows.Count; i++)
            {
                var sec = Math.Round(Entry.Duration(rows[i].Item2));
                if (sec < 1 || sec > Sequence.MaxStepSec) { error = "Step " + (i + 1) + ": couldn't read that length - try 30s, 1:30, 40 (minutes) or 1h10 (up to 24 hours)."; return null; }
                s.Steps.Add(new SeqStep { Name = ClockEngine.Clean(rows[i].Item1, 40) ?? "Step " + (i + 1), Sec = sec, Wait = rows[i].Item3 });
            }
            return s;
        }
    }

    // ---------------- the engine's part
    public partial class ClockEngine
    {
        public Sequence SequenceById(string id) { return D.Sequences.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase)); }
        public Sequence AddSequence(SequenceSpec s)
        {
            if (s == null || s.Steps.Count == 0 || D.Sequences.Count >= Sequence.MaxCount) return null;
            var q = new Sequence { Id = NewId("s"), Name = s.Name, Rounds = s.Rounds, Steps = s.Steps };
            if (!q.Fix()) return null;
            D.Sequences.Add(q); Change(); return q;
        }
        // only while it isn't running (the steps under a running one don't change)
        public bool EditSequence(string id, SequenceSpec s)
        {
            var q = SequenceById(id); if (q == null || q.Run != null || s == null || s.Steps.Count == 0) return false;
            q.Name = s.Name; q.Rounds = s.Rounds; q.Steps = s.Steps; q.SnoozeTicks = 0; q.Fix(); DismissItem(id); Change(); return true;
        }
        bool Move(string id, Func<Sequence, bool> f) { var q = SequenceById(id); if (q == null || !f(q)) return false; DismissItem(id); Change(); return true; }
        public bool SeqStart(string id) { return Move(id, q => q.Start(Now)); }
        public bool SeqPause(string id) { return Move(id, q => q.Pause(Now)); }
        public bool SeqGo(string id) { return Move(id, q => q.Go(Now)); }
        public bool SeqSkip(string id) { return Move(id, q => q.Skip(Now)); }
        public bool SeqStop(string id) { return Move(id, q => q.Stop()); }

        public const double PushStepSec = 60;   // a change after a shorter step isn't sent to your phone (an interval timer would flood it)
        Alert SequenceAlert(Sequence q, double endedSec, DateTime due, DateTime now, string why)
        {
            Alert a;
            if (q.Run == null) a = Make(Kinds.Timer, q.Id, q.Name, "All done" + (q.Rounds > 1 ? " - " + q.Rounds + " rounds" : ""), due, now, why);
            else
            {
                var step = q.Now; var round = q.RoundText.Length > 0 ? "  \u00B7  " + q.RoundText.ToLowerInvariant() : ""; var next = q.Next;
                if (q.Run.State == RunStates.Waiting) a = Make(Kinds.Timer, q.Id, q.Name, "Ready for " + step.Name + "? It waits for you" + round, due, now, why);
                else
                {
                    a = Make(Kinds.Timer, q.Id, step.Name, Sequence.Len(step.Sec) + round, due, now, why);
                    a.Brief = true; a.Sub = q.Name + (next == null ? "  \u00B7  the last step" : "  \u00B7  next: " + next.Name);
                }
            }
            a.Sequence = true; a.NoPush = a.Brief && endedSec < PushStepSec;
            return a;
        }
        bool TickSequences(DateTime now, string why, List<Alert> fired)
        {
            bool changed = false;
            foreach (var q in D.Sequences)
            {
                if (q.SnoozeTicks > 0 && T.Utc(q.SnoozeTicks) <= now)
                {
                    var at = T.Utc(q.SnoozeTicks); q.SnoozeTicks = 0; changed = true;
                    if (q.Run == null || q.Run.State == RunStates.Waiting) fired.Add(SequenceAlert(q, 0, at, now, why));
                    continue;
                }
                var was = q.Now; DateTime due;
                if (!q.Advance(now, out due)) continue;
                changed = true; DismissItem(q.Id);
                fired.Add(SequenceAlert(q, was.Sec, due, now, why));
            }
            return changed;
        }

        // snooze for the 1.7 items: the same notice again later (true = it was one of them)
        bool Snooze17(Alert x, DateTime until)
        {
            var c = CountdownById(x.ItemId); if (c != null) { c.SnoozeTicks = until.Ticks; return true; }
            var q = SequenceById(x.ItemId); if (q != null) { if (q.Run == null || q.Run.State == RunStates.Waiting) q.SnoozeTicks = until.Ticks; return true; }
            return x.Sequence || x.Quiet;   // it has been removed since: nothing to ring again
        }
    }
}
