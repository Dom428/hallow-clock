// Hallow Clock settings: %APPDATA%\HallowClock\settings.json; timers, alarms, reminders, the stopwatch and world clocks are in
// clock.json next to it (also status.json and crashes\ there). Nothing leaves this PC.
// Developer tests: HALLOW_CLOCK_TESTDIR = the data folder; its own pipe and mutex, no tray, no toasts, no sounds, no overlays on screen
// (alerts go to notice.log), no update check.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace HallowClock
{
    public static class Paths
    {
        static string Env(string n) { var v = Environment.GetEnvironmentVariable(n); return string.IsNullOrWhiteSpace(v) ? null : v.Trim(); }
        public static string TestDir { get { var t = Env("HALLOW_CLOCK_TESTDIR"); return t == null ? null : Path.GetFullPath(t).TrimEnd('\\'); } }
        public static bool TestMode { get { return TestDir != null; } }
        public static string Dir { get { return TestDir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HallowClock"); } }
        public static string DataFile { get { return Path.Combine(Dir, "clock.json"); } }
    }

    // how an alert shows outside games
    public static class NormalStyles
    {
        public const string Card = "card";     // Hallow Clock's own card (top-right of the main monitor, never takes focus) with Snooze / Dismiss
        public const string Toast = "toast";   // a Windows notification (falls back to the card when notifications are off for Hallow Clock)
    }
    public static class Corners
    {
        public const string TopRight = "top-right", TopLeft = "top-left", BottomRight = "bottom-right", BottomLeft = "bottom-left";
        public static readonly string[] All = { TopRight, TopLeft, BottomRight, BottomLeft };
        public static string Valid(string c, string fallback) { return All.Contains(c ?? "") ? c : fallback; }
        public static string Label(string c)
        {
            switch (c) { case TopLeft: return "Top left"; case BottomRight: return "Bottom right"; case BottomLeft: return "Bottom left"; }
            return "Top right";
        }
    }

    [DataContract]
    public class ClockSettings
    {
        public static bool Frozen;   // --snap: never saved
        static string FilePath { get { return Path.Combine(Paths.Dir, "settings.json"); } }

        // ---- sound
        [DataMember] public string Sound = Tones.Chime;      // a built-in tone, or Tones.Custom (then CustomWav)
        [DataMember] public string CustomWav;                // a .wav you picked (read when it plays; never copied anywhere)
        [DataMember] public int Volume = 70;                 // 0..100 (scales the sound's own samples - Windows' volume is never changed)
        [DataMember] public int RingSeconds = 60;            // outside games the sound repeats this long (or until you dismiss)
        // ---- alerts outside games
        [DataMember] public string Normal = NormalStyles.Card;
        // ---- during a full-screen game
        [DataMember] public bool GameOtherMonitor = true;    // the card on another monitor when there is one
        [DataMember] public string BannerCorner = Corners.TopRight;   // one monitor: a quiet banner in this corner of the game's screen
        [DataMember] public bool GameSound = true;           // one short sound on the default device (never repeats in a game)
        [DataMember] public int GameVolume = 40;
        [DataMember] public int BannerSeconds = 8;
        // ---- snooze
        [DataMember] public int SnoozeMinutes = 9;
        // ---- the mini timer overlay
        [DataMember] public bool Overlay;                    // off until you switch it on
        [DataMember] public string OverlayCorner = Corners.TopRight;
        [DataMember] public string OverlayMonitor = "auto";  // "auto" = the main monitor, or a device name (\\.\DISPLAY2)
        [DataMember] public int OverlayMarginX = 24, OverlayMarginY = 24;
        [DataMember] public int OverlayOpacity = 85;
        // ---- clock
        [DataMember] public bool Use24h = true;
        [DataMember] public List<int> Presets = new List<int> { 5, 10, 15, 30 };
        // ---- family
        [DataMember] public bool UseHallowIcon = true;
        [DataMember] public bool UseHallowAccent = true;
        [DataMember] public string Look = HallowClock.Look.Follow;
        [DataMember] public string LastUpdateCheck;
        [DataMember] public string LastCrashShown;
        [DataMember] public bool TrayHintShown;
        // ---- 1.3 (older settings files load with these defaults)
        [DataMember] public bool TellRemote = true;          // when something rings, one line to Hallow Remote: a notice on your phone (Remote's own switches decide)
        [DataMember] public int PomoFocus = 25, PomoShort = 5, PomoLong = 15, PomoRounds = 4;   // pomodoro: minutes, and focus rounds before the long break
        [DataMember] public bool PomoAuto = true;            // the next part starts by itself (else it waits for Start)
        [DataMember] public bool Hotkeys;                    // off until you switch it on: Ctrl+Alt+Shift+<key> dismisses / snoozes while gaming
        [DataMember] public string HotkeyDismiss = "D", HotkeySnooze = "S";   // GameKeys.Keys, "" = that one off
        // ---- 1.6 the sleep timer's last choices (older settings files load with these defaults)
        [DataMember] public int SleepMinutes = 30;
        [DataMember] public bool SleepMedia = true;            // pause what's playing (only playing media sessions; never starts anything)
        [DataMember] public string SleepThen = HallowClock.SleepThen.None;   // then: nothing / the screens off / sleep / shut down

        [OnDeserializing] void Defaults(StreamingContext c)
        {
            Sound = Tones.Chime; Volume = 70; RingSeconds = 60; Normal = NormalStyles.Card; GameOtherMonitor = true; BannerCorner = Corners.TopRight; GameSound = true; GameVolume = 40;
            BannerSeconds = 8; SnoozeMinutes = 9; OverlayCorner = Corners.TopRight; OverlayMonitor = "auto"; OverlayMarginX = 24; OverlayMarginY = 24; OverlayOpacity = 85;
            Use24h = true; UseHallowIcon = true; UseHallowAccent = true; Look = HallowClock.Look.Follow;
            TellRemote = true; PomoFocus = 25; PomoShort = 5; PomoLong = 15; PomoRounds = 4; PomoAuto = true; Hotkeys = false; HotkeyDismiss = "D"; HotkeySnooze = "S";   // 1.3
            SleepMinutes = 30; SleepMedia = true; SleepThen = HallowClock.SleepThen.None;   // 1.6
        }

        public void Fix()
        {
            if (!Tones.Valid(Sound)) Sound = Tones.Chime;
            if (Sound == Tones.Custom && string.IsNullOrWhiteSpace(CustomWav)) Sound = Tones.Chime;
            Volume = Clamp(Volume, 0, 100); GameVolume = Clamp(GameVolume, 0, 100);
            RingSeconds = Clamp(RingSeconds, 5, 600); BannerSeconds = Clamp(BannerSeconds, 3, 60);
            if (Normal != NormalStyles.Card && Normal != NormalStyles.Toast) Normal = NormalStyles.Card;
            BannerCorner = Corners.Valid(BannerCorner, Corners.TopRight); OverlayCorner = Corners.Valid(OverlayCorner, Corners.TopRight);
            if (string.IsNullOrWhiteSpace(OverlayMonitor)) OverlayMonitor = "auto";
            OverlayMarginX = Clamp(OverlayMarginX, 0, 400); OverlayMarginY = Clamp(OverlayMarginY, 0, 400); OverlayOpacity = Clamp(OverlayOpacity, 30, 100);
            SnoozeMinutes = Clamp(SnoozeMinutes, 1, 60);
            if (Presets == null || Presets.Count == 0) Presets = new List<int> { 5, 10, 15, 30 };
            Presets = Presets.Where(p => p >= 1 && p <= 24 * 60).Distinct().OrderBy(p => p).Take(8).ToList();
            if (Presets.Count == 0) Presets = new List<int> { 5, 10, 15, 30 };
            Look = HallowClock.Look.Normalize(Look);
            // 1.3
            PomoFocus = Clamp(PomoFocus, 1, 180); PomoShort = Clamp(PomoShort, 1, 60); PomoLong = Clamp(PomoLong, 1, 120); PomoRounds = Clamp(PomoRounds, 1, 12);
            HotkeyDismiss = GameKeys.Valid(HotkeyDismiss, "D"); HotkeySnooze = GameKeys.Valid(HotkeySnooze, "S");
            if (HotkeySnooze != "" && HotkeySnooze == HotkeyDismiss) HotkeySnooze = HotkeyDismiss == "S" ? "D" : "S";   // never the same combo twice
            SleepMinutes = Clamp(SleepMinutes, 1, 24 * 60); SleepThen = HallowClock.SleepThen.Valid(SleepThen); if (!SleepMedia && SleepThen == HallowClock.SleepThen.None) SleepMedia = true;   // 1.6
        }
        static int Clamp(int v, int lo, int hi) { return Math.Max(lo, Math.Min(hi, v)); }

        static DataContractJsonSerializer Ser() { return new DataContractJsonSerializer(typeof(ClockSettings), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }); }
        public static ClockSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    using (var f = File.OpenRead(FilePath)) { var s = (ClockSettings)Ser().ReadObject(f); if (s != null) { s.Fix(); return s; } }
            }
            catch { }
            var d = new ClockSettings(); d.Fix(); return d;
        }
        static readonly object saveLock = new object();
        public void Save()
        {
            if (Frozen) return;
            lock (saveLock)
            {
                try
                {
                    Directory.CreateDirectory(Paths.Dir);
                    var tmp = FilePath + ".tmp";
                    using (var f = File.Create(tmp)) Ser().WriteObject(f, this);
                    if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
                }
                catch { }
            }
        }
    }
}
