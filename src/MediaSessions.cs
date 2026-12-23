// Hallow Clock 1.6 - pausing what's playing for the sleep timer WITHOUT ever starting anything. Windows' own media sessions (the
// ones the volume flyout shows, Windows.Media.Control - like Hallow Remote) are asked first: each session that reports Playing is
// told to pause; paused / stopped ones are left alone. Only when a playing session won't pause itself does the play / pause key go
// out - and only if the session the key goes to (Windows' current one) is playing right then, so the key can only pause. If the
// list of sessions can't be read at all, nothing is done. Tests, test mode and --snap never come here (FakePower + stand-ins).
using System;
using System.Collections.Generic;
using System.Threading;
using Windows.Foundation;
using Windows.Media.Control;

namespace HallowClock
{
    // one media session, or a stand-in in tests
    public interface IMediaSession
    {
        bool Playing { get; }
        bool TryPause();   // true = it paused
    }

    public static class MediaPause
    {
        // all = every session (null = Windows' list isn't available: nothing is done); current = the one the media key goes to.
        // key = sends the play / pause key. Returns how many were paused.
        public static int Run(IList<IMediaSession> all, IMediaSession current, Func<bool> key)
        {
            if (all == null) return 0;
            int paused = 0; bool refused = false;
            foreach (var s in all)
            {
                if (s == null || !IsPlaying(s)) continue;
                bool ok; try { ok = s.TryPause(); } catch { ok = false; }
                if (ok) paused++; else refused = true;
            }
            // a playing session that wouldn't pause: the key, only if the one it goes to is playing now (so it can only pause it)
            if (refused && key != null && current != null && IsPlaying(current))
            {
                bool sent; try { sent = key(); } catch { sent = false; }
                if (sent) paused++;
            }
            return paused;
        }
        static bool IsPlaying(IMediaSession s) { try { return s.Playing; } catch { return false; } }
    }

    // a made-up player for tests: playing or not, may refuse to pause; the key toggles it like a real one would
    public class FakeMediaSession : IMediaSession
    {
        public bool IsPlaying, Refuses; public int PauseCalls;
        public FakeMediaSession(bool playing) { IsPlaying = playing; }
        public bool Playing { get { return IsPlaying; } }
        public bool TryPause() { PauseCalls++; if (Refuses) return false; IsPlaying = false; return true; }
    }

    // Windows' real sessions (only ever from RealPower, which is blocked in test mode and --snap)
    public static class MediaSessions
    {
        class Real : IMediaSession
        {
            readonly GlobalSystemMediaTransportControlsSession s;
            public Real(GlobalSystemMediaTransportControlsSession s) { this.s = s; }
            public bool Playing
            {
                get { var i = s.GetPlaybackInfo(); return i != null && i.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; }
            }
            public bool TryPause() { return Wait(s.TryPauseAsync(), 1500); }
        }
        static T Wait<T>(IAsyncOperation<T> op, int ms)
        {
            var t0 = Environment.TickCount;
            while (op.Status == AsyncStatus.Started && Environment.TickCount - t0 < ms) Thread.Sleep(5);
            return op.Status == AsyncStatus.Completed ? op.GetResults() : default(T);
        }
        public static int PausePlaying(Func<bool> key)
        {
            GlobalSystemMediaTransportControlsSessionManager m;
            try { m = Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync(), 2500); } catch { m = null; }
            if (m == null) return MediaPause.Run(null, null, key);   // can't see what's playing: do nothing
            var all = new List<IMediaSession>();
            try { foreach (var s in m.GetSessions()) all.Add(new Real(s)); } catch { return 0; }
            IMediaSession current = null;
            try { var c = m.GetCurrentSession(); if (c != null) current = new Real(c); } catch { }
            return MediaPause.Run(all, current, key);
        }
    }
}
