# Hallow Clock - roadmap

## 1.8 (this)
- The Graphite look: neutral black or clean white, rounder corners, and the pages as icons in a slim bar on the left (hover for the name). No feature change. The icons move closer
  together in a low window, so all of them always show.

## 1.7
- **Countdowns**: a page of days until a date (optional time, every year), sorted by next, passed ones clearable; the date in its own
  box or in the name ("GTA on 19 November"). Stored as a calendar date, so DST and time zones can't make it one off; 29 Feb = 28 Feb in
  ordinary years. Optional quiet notice on the day (once, one sound, the usual game rules).
- **Sequences** (interval timers): up to 20 named steps x 1-99 rounds, chained from each step's exact end (no drift; sleep and restart
  like timers, one alert per catch-up); pause, skip, stop, "Wait for me first"; saved. Changes are self-hiding banners with one sound.
- status.json: counts and states only. Pipe `open countdowns`.
- Switches, tabs and option buttons work for screen readers and other accessibility tools.

## 1.6
- **World clocks by city**: own city table (~190 cities) + every Windows zone, searched by city / country / zone / abbreviation /
  offset; day part (sun / moon), Today / Tomorrow, working hours, offset, summer time; same zone under two names; pin up to 3 to
  the tray tooltip; move left / right. Pins saved in clock.json (1.5 files load unpinned).
- **Converter**: a time + day in any zone (or here) shown in all clocks, day changes, DST-correct, skipped / repeated times said.
- **Focus page**: the pomodoro on its own tab, sessions per day (counted at a round's end), 7-day chart, streak, 30 days; 90 days kept.
- **Sleep timer**: pauses only playing media sessions (Windows.Media.Control; never starts playback) and / or screens off / sleep / shut down; 60 s cancellable countdown (card + window bar) before sleep
  and shut down; waits for games; nothing done when late (> 5 min); memory only. Tray menu item, pipe `sleep`.
- **Alarms**: preset day buttons; pipe `alarm <time> [days] [name]`. Ctrl+1..8 / Ctrl+, keys.

## 1.5
- **Missed list** ("while you were away"): what rang while the PC was locked / asleep, Hallow Clock wasn't running, a game was in
  front, nobody touched the PC for 5 min, or nobody answered for 15 min. Said once when you're back (tray balloon / Hub notice that
  opens the list; a "See them" bar in the window until you've looked), its own Missed page (newest first, why, when, due) with a
  count on its tab and Clear the list. clock.json only, last 24 h (at most 100) - not in status.json, the pipe or to Remote.
  Pipe `open missed`.
- **Sentences**: "the day after tomorrow", "in 2 weeks" / "in a week" / "in a fortnight" (+ "in 2 weeks at 9", "in 3 days at 8am"),
  "friday next week" / "next week friday" / "next week on friday" / "friday of next week" (Monday-to-Sunday weeks). Tested with a
  Friday / weekend / Monday today, month and year ends, 29 Feb, UK and US DST.

## 1.4
- **Undo delete** for timers / alarms / reminders: a "Deleted timer "Tea". Undo" bar for 8 s after the x / Delete (every page;
  Ctrl+Z; pipe `undo`). Same place in the list, same settings, a running timer still counting; while deleted nothing rings (a
  time that came in the gap rings once it's back). Only the last delete. Undoing a pomodoro's timer restarts the pomodoro.
- **More sentence forms**: "in the morning" (9:00), "in the afternoon" (15:00), "in the evening" (19:00), "tonight" (20:00),
  "this afternoon", "tomorrow morning / afternoon / evening / night", "friday morning", "next week" (same weekday, 9:00 unless a
  time is given), dates "on 3 Dec at 9", "on 24 December", "the 3rd of December", "on Dec 3", "on 3 Dec 2027". Gone times roll to
  the next one (a gone date = next year's; 29 Feb = the next leap year).

## 1.3.1
- Hallow's own dialog instead of Windows' MessageBox (the update question): themed card over the dimmed window, verb buttons,
  safe choice focused, Esc / Enter; a test keeps MessageBox.Show out of src.

## 1.3
- **Pomodoro** preset (25 / 5 cycles, a long break after 4; all configurable, start-by-itself switch) built on timers; pipe `pomodoro`,
  tray / Hub menu item, status `pomodoroOn` / `pomodoroRound` / `pomodoroRounds` / `pomodoroBreak`.
- **Remote push**: `clock-ring {...}` to Hallow Remote when something rings (Remote 1.30 makes it a phone notice); Settings > Your phone.
- **Hotkey** (optional, off by default): Ctrl+Alt+Shift + D / S (or X, Z, F9-F12) dismisses / snoozes while gaming; registered only
  while on; status `hotkeys`.
- Hallow Overlay line (Overlay side) done in Hallow Overlay 1.26.

## 1.2.1
- Cleaner wording: Hallow's own names on everyday screens; what powers it is under Settings > About.

## 1.2
- **Edit in place**: rename a timer; change an alarm's time, days, name, zone, sound and gentle wake without deleting it; edit a
  reminder's words / time. Takes effect for the next ring, survives a restart.
- **Per-alarm sound picker** in the window with a Preview button.
- **Gentle wake** (per alarm, off by default): the sound builds up over 30 s, outside games only.
- **Duplicate** an alarm, **skip the next ring**, **every N days** repeats.
- **Quick +5 / +10 / +15** from the tray / Hub menu and the pipe (`quick`); `plus <id> [minutes]`; pipe `rename`, `skip`,
  `unskip`, `duplicate`, `sound`.
- **Hallow Overlay line (Clock side)**: status.json has the next timer's end (Unix ms) and length, paused / ringing timer counts and
  the next alarm time; documented in README "For Hallow Overlay". It's rewritten within ~2 s of a change.
- Fixed: the app manifest's assembly name (was "Hallow.Paint").

## 1.1
- A cleaner, calmer look matching Hallow Hub: text tabs, borderless cards, quiet buttons, a slim status bar.

## 1.0
- Timers (named, presets, pause / resume / +1 min), alarms (once / weekdays, time zones, snooze), stopwatch with laps,
  sentence reminders, world clocks, optional click-through mini overlay.
- Game-aware alerts: card on another monitor, or a quiet top-corner banner; optional one short sound; never focus, never minimise.
- DST-correct scheduling, sleep / wake and restart catch-up with "missed" notes.
- Family: pipe + `--cmd` (incl. timer / remind / stopwatch / list for Hallow Remote), status.json (counts only), Hub tray hosting,
  theme.json, toasts with AUMID, scrubbed crash reports, GitHub updates, per-monitor DPI.

## Next
- **Hub / Setup** wiring: ~~Hub card~~ done (Hub has a Clock card); still open: Hallow Setup listing.
- **Phone notices need Hallow Remote for Android to know the `clock` notice type** (its own repo): until then Remote 1.30 queues them
  and the phone app skips them.
- Check by hand: the hotkeys in real games (a combo held by another app, a game that grabs the keyboard), the phone notice end to end
  on a real phone.
- ~~**Missed list**: a small "while you were away" history (local only, last 24 h).~~ Done in 1.5.
- ~~Sentences: "friday next week", "in 2 weeks", "the day after tomorrow".~~ Done in 1.5.
- Check by hand: the Missed list's lock / idle detection on a real PC (lock with Win+L while a timer runs; leave the PC 5 min).
- ~~World clocks by city, a converter, focus stats, a sleep timer, alarm days over the pipe.~~ Done in 1.6.
- Check by hand (1.6): the sleep timer's media pause (real players: Spotify, a browser video), screens off, sleep and shut down on a real PC (never run in tests), and the
  pinned clocks in the real tray tooltip (and in Hallow Hub's tray when it hosts Clock).
- Check by hand (1.7): the sounds of a sequence through real speakers, its banner over a real game, and a sequence across a real sleep.
- **Hallow Remote / phone** (their own repos): could show `list` -> `worldClocks` and `sleep`, start a sleep timer with `sleep <min>`,
  set alarms with `alarm <time> [days] [name]` and show `pomodoro status` -> `today` / `streak`. All optional; nothing breaks without it.
