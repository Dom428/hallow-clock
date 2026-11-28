# Hallow Clock - roadmap

## 1.1 (this)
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
- **Hallow Overlay line**: show the next timer in Hallow Overlay's in-game line (status.json already has `nextTimerSeconds`).
- **Edit in place**: rename a timer, change an alarm's time / days without deleting it.
- **Alarm per-sound picker** in the window (the data and pipe already carry a per-alarm sound).
- **Gentle wake**: alarm volume ramps up over 30 s (outside games only).
- **Hotkey** (optional, off by default) to dismiss / snooze while gaming - must never be a key games use.
- **Pomodoro** preset (25 / 5 cycles) built on timers.
- **Remote push**: tell Hallow Remote when something rings (today Remote polls `list`).
- **More sentence forms**: "in the morning", "next week", dates ("on 3 Dec at 9").
- **Missed list**: a small "while you were away" history (local only, last 24 h).
