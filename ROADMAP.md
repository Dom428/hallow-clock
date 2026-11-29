# Hallow Clock - roadmap

## 1.2.1 (this)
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
- **Hub / Setup / Remote** wiring (see README "What the other Hallow apps need").
- **Hallow Overlay line (Overlay side)**: Hallow Overlay reads the status.json fields above and shows the countdown (its own repo).
- **Hotkey** (optional, off by default) to dismiss / snooze while gaming - must never be a key games use.
- **Pomodoro** preset (25 / 5 cycles) built on timers.
- **Remote push**: tell Hallow Remote when something rings (today Remote polls `list`).
- **More sentence forms**: "in the morning", "next week", dates ("on 3 Dec at 9").
- **Missed list**: a small "while you were away" history (local only, last 24 h).
- **Undo delete** for timers / alarms / reminders (today the x / Delete removes at once, as in 1.0).
