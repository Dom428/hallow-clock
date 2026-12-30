# Hallow Clock

Timers, alarms, a stopwatch and quick reminders that **work around your games**. A Hallow family app for Windows 10 / 11.

**What's new in 1.8:**
- A new look: neutral black or clean white, rounder corners, and the pages as icons in a slim bar on the left (hover for the name).
  Settings is at the bottom of the bar, and the time now is at the bottom left. A small number on Missed says how many you haven't seen.

**What's new in 1.7:**
- **Countdowns** (new page, Ctrl+7): days until a release, a trip, a birthday. A name, a date, a time if you like, and "Every year".
  Type the date in its box (`19 Nov`, `19 Nov 2026`, `2026-11-19`, `friday`, `in 10 days`) or all in the name (`GTA on 19 November`,
  `Trip in 3 weeks`, `Mum's birthday 3 May every year`). The next one is at the top; the last day shows hours and minutes; passed
  ones say how long ago, and "Clear passed" removes them. Days are counted on the calendar, so summer time or another time zone
  never makes them one off. 29 February every year is 28 February in years without a 29th.
- **A quiet notice on the day** (a switch on each countdown): at its time, or 9:00 without one, with one short sound. During a game
  it follows the same rules as every alert.
- **Sequences** (Timers page): steps that follow each other for 1 to 99 rounds - 30 s work / 10 s rest x 8, or wash 40 min, then
  dryer 60 min. Each change is a short banner with one sound; the card shows the step, what's next, the round and what's left in
  all, with Pause, Skip step and Stop. "Wait for me first" on a step rings and waits until you press Start step. Saved to use
  again; right after sleep and a restart, like timers. A change after a step under a minute isn't sent to your phone.
- The "World clocks" tab is now called "World" (the page is the same), and Missed is Ctrl+8.
- Switches, tabs and option buttons work for screen readers and other accessibility tools.

**What's new in 1.6:**
- **World clocks by city**: type a city, country, zone name, abbreviation or offset (`tok`, `Brazil`, `pacific`, `cet`, `utc+5:30`)
  and pick from the list - about 190 cities in Hallow Clock's own table plus every zone Windows knows (no internet). Each clock
  shows night / morning / afternoon / evening (sun or moon), Today / Tomorrow / Yesterday, working hours, the difference from you,
  its UTC offset and summer time. The same zone can be added under two names (Tokyo and Osaka). More (...) on a clock: **pin to the
  tray** (up to 3 show in the tray icon's tooltip), move left / right, remove.
- **Time zone converter** under the clocks: a time (`9:00`, `3pm`, blank = now), a day (`tomorrow`, `friday`, `28 Mar`,
  `2027-03-28`) and a zone; it shows that moment in all your clocks with "next day" / "day before". Summer time is followed, and a
  time the clocks skip or repeat on a DST day is said in plain words ("01:30 doesn't happen in London on 28 Mar ...").
- **Focus page** (Ctrl+4): the pomodoro with a big countdown, round dots and its lengths, plus focus **sessions per day** - today,
  the last 7 days (a small chart), a streak and the last 30 days. A session counts when a focus round runs to its end (not when
  skipped or stopped); 90 days kept in clock.json. Rings around games like every timer.
- **Sleep timer** (Timers page, tray menu, pipe `sleep`): after 15 min to 24 h, pause what's playing (only what Windows says is playing - it never starts anything) and / or turn the
  screens off, sleep or shut down the PC. **Sleep and shut down always show a 60 s countdown** (a card bottom-right and a bar in
  the window) with Cancel; during a game the screens / sleep / shut down wait until it closes; if the PC was asleep or Hallow
  Clock was closed when it was due, nothing is done. Never saved - a restart cancels it.
- **Alarms**: Weekdays / Weekends / Every day / Once buttons in the new-alarm form; pipe `alarm <time> [days] [name]`
  (`alarm 7:30 weekdays Gym`, `alarm 6:45 mon,thu`, `alarm 10pm Read`).
- Ctrl+1 ... Ctrl+8 switch tabs, Ctrl+, opens Settings.

**What's new in 1.5:**
- **Missed list** ("while you were away"): timers, alarms and reminders that rang while you weren't there to see them - the PC
  was locked or asleep, Hallow Clock wasn't running, a game was in front (so it was only a quiet banner), nobody touched the PC
  for 5 minutes, or it rang for 15 minutes with no answer. When you're back (unlocked, the game closed, the mouse moved) Hallow
  Clock says it once ("2 alarms and 1 timer rang while you were away.") in a tray balloon (or Hallow Hub's notice; click it for the
  list), and the window shows a "See them" bar until you've looked. The new **Missed** page lists each one, newest first, with
  why and when (and when it was due, if it rang late); "Missed (3)" on its tab counts the ones you haven't seen; Clear the list.
  Kept in clock.json **on this PC only, for 24 hours** - never in status.json, never over the pipe, never sent to Hallow Remote or
  your phone. Pipe `open missed`.
- **More reminder sentences**: `the day after tomorrow` (9:00 unless a time is given: `the day after tomorrow at 3pm`, `... morning`),
  `in 2 weeks` / `in two weeks` / `in a week` / `in a fortnight` (the same time then, like `in 3 days`) and, with a time,
  `in 2 weeks at 9` (that day at 09:00; also `in 3 days at 8am`, `in a week in the evening`), `friday next week` / `next week friday`
  / `next week on friday` / `friday of next week` (that day in next week, 9:00 unless a time is given). Weeks go Monday to Sunday,
  so on a Friday "friday next week" is a week today, and on a Saturday or Sunday it's the coming Friday. Month and year ends, 29
  February and DST changes are handled like every other time (the wall-clock time stays; a time the clocks skip rings when they
  jump).

**What's new in 1.4:**
- **Undo delete**: after the x / Delete on a timer, alarm or reminder, a "Deleted timer "Tea". Undo" bar shows at the top of the
  window for 8 seconds (Undo, or Ctrl+Z outside a text box; pipe `undo`). Undo puts it back exactly as it was: same place in the
  list, same settings, and a running timer is still counting (it never stopped). While it's deleted it can't ring; if its time
  came in those few seconds, it rings as soon as it's back. Only the last delete can be undone. Deleting a pomodoro's timer and
  undoing it starts the pomodoro again where it was.
- **More reminder sentences**: `in the morning` (9:00), `in the afternoon` (15:00), `in the evening` (19:00), `tonight` (20:00,
  as before), `this afternoon`, `tomorrow morning` / `afternoon` / `evening` / `night`, `friday morning`, `next week` (the same
  weekday next week, 9:00 unless a time is given: `next week at 3pm`), and dates: `on 3 Dec at 9`, `on 24 December`,
  `the 3rd of December`, `on Dec 3`, `on 3 Dec 2027`. With a part of the day, "at 7" means 7 in that part (`at 7 in the evening`
  = 19:00). A time that has gone rolls to the next one, as before (`in the morning` at 14:00 = tomorrow 9:00; `on 28 Nov at 9`
  once that's gone = next year's). "this morning" / "today" after the time has gone still say so.

**What's new in 1.3.1:** Questions and messages (like "Install Hallow Clock v1.4 now?") show as Hallow's own card over the
window, in light or dark, with clear buttons ("Install update" / "Not now") instead of a plain Windows Yes / No box. Esc or Enter
picks the safe choice; nothing else changes.

**What's new in 1.3:**
- **Pomodoro**: 25 min focus and 5 min breaks, a 15 min long break after 4 rounds, then round 1 again - until you stop it (all
  four numbers and "start the next part by itself" in Settings). Each part is an ordinary timer ("Focus 2 of 4", "Short break",
  "Long break"), so it pauses, takes +1 min, shows in the mini overlay and Hallow Overlay, and rings around games like any timer.
  Start / Next part / Stop on the Timers page, "Start a pomodoro" in the tray (and Hallow Hub's icon), pipe `pomodoro`.
- **A notice on your phone**: when something rings, Hallow Clock tells Hallow Remote (one line on its family pipe), and Remote
  turns it into a notice for Hallow Remote for Android - if Remote runs and its Phone app switches allow it. Settings > Your phone
  (on). The name / reminder's words go to your own phone only, never into a log.
- **Hotkeys while gaming** (off by default): dismiss or snooze what's ringing with Ctrl+Alt+Shift + a key (D / S by default; D, S,
  X, Z, F9-F12) without leaving the game. Registered with Windows only while the switch is on; a combo another app holds is
  said in words, never taken.
- status.json: `pomodoroOn`, `pomodoroRound`, `pomodoroRounds`, `pomodoroBreak`, `hotkeys`, `tellRemote` (numbers / yes-no only).

**What's new in 1.2.2:** Update prompts show the full version number (e.g. v1.4.1).

**What's new in 1.2.1:** Cleaner wording: Hallow's own names on everyday screens; what powers it is under Settings > About.

**What's new in 1.2:**
- **Edit in place**: rename a timer (it keeps counting); change an alarm's time, days, name, time zone, sound and gentle wake
  without deleting it (same alarm, same place - the change takes effect for the next ring); change a reminder's words and / or
  its time ("at 9pm", "tomorrow 8:00", "in 20 min"). Everything survives a restart.
- **A sound for each alarm**, picked in the window, with a **Preview** button (default = the sound in Settings).
- **Gentle wake** (off by default, per alarm): the alarm starts quiet and reaches full volume after 30 s. Outside games only.
- **Duplicate** an alarm, **skip its next ring** (and undo that), and **every N days** repeats (every 2 to 30 days).
- **Quick +5 / +10 / +15** in the tray (and Hallow Hub's icon) and over the pipe (`quick 5`): more time on the ringing or next
  timer, or a new timer when none runs.
- **status.json for Hallow Overlay's in-game line**: the next timer's end time and length, paused / ringing timer counts and the
  next alarm as Unix times (numbers only - still no labels). See "For Hallow Overlay" below.
- Fixed: the embedded app manifest named its assembly "Hallow.Paint"; it's "Hallow.Clock" now.

**What's new in 1.1:** a cleaner, calmer look matching Hallow Hub - text tabs along the top instead of the sidebar (the time now
and Settings behind the gear on the right), borderless cards, quiet ghost buttons with one accent action per page, quiet day pills
and a slim status bar. Same features, settings, pipe commands and status.json.

- **Timers**: as many as you like, each with a name. Presets (5 / 10 / 15 / 30 min, editable), or type a length: `25`, `1:30`,
  `1h30`, `90s`. Pause, resume, +1 min, reset, rename (pen, or double-click the name). They keep running with the window closed
  and through a restart. Quick +5 / +10 / +15 from the tray.
- **Alarms**: once, on the weekdays you pick, or every N days, with a name. Optionally on another time zone's clock ("Mon 08:00
  Tokyo time"). Their own sound (with Preview) and an optional gentle wake. Edit (pen) in place; More (...) has Duplicate, Skip /
  Don't skip the next ring, and Delete. Snooze (1 to 30 min). Saved, survive restarts, and ring after sleep. Changing the time,
  days or zone switches the alarm on and drops a snooze or skip; changing only the name, sound or gentle wake keeps the rest.
- **Stopwatch** with laps (fastest / slowest marked). Keeps counting with the window closed.
- **Quick reminders** typed the way you'd say them: `in 30 min to stretch`, `in 1h30 pizza`, `20m tea`, `at 9pm call mum`,
  `tomorrow 8:00 bins out`, `friday at 6pm pay rent`, `tonight at 10 check the oven`; 1.4: `tomorrow morning gym`,
  `call mum in the evening`, `next week dentist`, `on 3 Dec at 9 dentist`, `on 24 December`; 1.5: `the day after tomorrow`,
  `in 2 weeks at 9 dentist`, `friday next week pay rent`. A live preview shows what was understood.
  Parsed on this PC - no online service. Edit a reminder (pen): new words and / or a new time ("at 9pm"; blank keeps it).
- **Missed** (1.5): what rang while you were away (locked, asleep, not running, in a game, away from the PC, no answer), the last
  24 hours, on this PC only.
- **World clocks** from Windows' own time zone list and a city table (no internet): search by city, country, zone or offset, day / night,
  the difference from you and "summer time" when it applies, up to 3 pinned to the tray tooltip; a time zone converter (1.6).
- **Focus** (1.6): the pomodoro on its own page with sessions per day, the last 7 days and a streak.
- **Sleep timer** (1.6): pause media and / or screens off / sleep / shut down after a while - sleep and shut down after a 60 s countdown.
- **Countdowns** (1.7): days until a date, once or every year, with an optional quiet notice on the day.
- **Sequences** (1.7): named steps one after another, repeated for some rounds, with a sound at each change and an optional wait for you.
- **Mini timer overlay** (optional): running timers, sequences and the stopwatch in a small always-on-top box. Click-through, never takes
  focus, only in a corner you pick (top-right by default) on the monitor you pick - it can't be put over the middle of a screen.

## During a full-screen game

Hallow Clock **never takes focus** from a game and **never minimises** it.

| Situation | What you get |
|---|---|
| Not gaming | Hallow Clock's card (top-right of the main monitor) with Dismiss / Snooze / Open, or a Windows notification if you prefer. The sound repeats until you answer (up to "Keep ringing for"). |
| Gaming, 2+ monitors | The card on **another monitor** (like Hallow Gear's pop-up): no focus change, you can click Dismiss / Snooze on it without leaving the game. |
| Gaming, one monitor | A **quiet banner** in the top corner of the game's screen (click-through, hides after a few seconds). |
| Sound in a game | Optional, **one short sound** on the default audio device at its own (quieter) volume. Never repeated. |

"Gaming" = a game from a game library folder runs (Steam libraries, XboxGames, Epic, Riot, EA, Ubisoft, `<drive>:\Games` - the same
rule as Hallow Display / Net) or Windows says a full-screen app is in front. The cards and the banner are their own
`WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST` windows shown with `SW_SHOWNOACTIVATE`, answering `WM_MOUSEACTIVATE` with
`MA_NOACTIVATE`; nothing ever touches the game's window. Windows' and the game's volume are never changed - the sound's own samples
are scaled.

## Sleep, wake and restarts

Every time is kept in UTC and turned into a wall time with the time zone's own rules, so DST changes are right:

- An alarm at a time the clocks skip in spring (e.g. 01:30 in the UK on the last Sunday of March) rings when the clocks jump.
- An alarm at a time that happens twice in autumn rings the **first** time only.
- 07:00 stays 07:00 on your clock across a DST change, and follows you if you change the PC's time zone (alarms set on another
  zone's time stay on that zone).
- Anything that came due while the PC slept rings as soon as it wakes, **once**, with a note: "Missed at 07:00 while your PC was
  asleep". A daily alarm missed for three days rings once, then carries on from tomorrow. The same after Hallow Clock wasn't running
  ("... while Hallow Clock wasn't running").
- Something nobody answers stops ringing by itself after 15 minutes.

## Sounds

Built-in tones made on this PC (Chime, Bell, Beep, Digital alarm, Soft pulse, Rising - nothing downloaded), your own 16-bit PCM
`.wav` (read from where it is, up to 8 MB; a file that can't be read falls back to the chime), or Silent. Volume 0-100.
Each alarm can have its own sound (it wins over the default, also when the default is Silent). **Gentle wake** (per alarm, off by
default): outside games the repeats go from 15% to the full volume over 30 s; in a game it stays one short sound.

## The Hallow family

- **Single instance** in the tray, or in **Hallow Hub's one Hallow icon** (`tray-host` / `menu` / `invoke`, same as Mixer / Clips / Net).
  Balloons go through Hub's `notify Clock` when Hub hosts the icon.
- **Look**: `theme.json` (`%APPDATA%\Hallow\theme.json`) light / dark / system + the Hallow accent; the app's own Look setting wins.
  Own accent: mint `#4FD8C4`.
- **Toasts**: AppUserModelID `Hallow.Clock` on its own Start menu shortcut (set at start, only when the shortcut points at this exe),
  like Hallow Gear / Net. Silent toasts - Hallow Clock plays its own sound at your volume. Never during a game.
- **Crash reports**: `%APPDATA%\HallowClock\crashes\`, newest 20, stay on this PC; paths and file names are scrubbed out; never a
  label or reminder text.
- **Updates**: from GitHub releases of `Dom428/hallow-clock`; asks first, checks the zip's SHA-256 against GitHub's.
- **Per-monitor DPI v2** manifest (embedded). Runs as you - no admin, no service, no driver. **No registry writes** (start with
  Windows is Hallow Setup's job; the installer only writes its own Settings > Apps entry).

### Family pipe `HallowFamily.Clock.<user>` and `HallowClock.exe --cmd <line>`

Only this Windows user can open the pipe; never over the network. `--cmd` prints the reply; exit code 0 = ok, 1 = error, 2 = not running.

| Command | Reply |
|---|---|
| `ping` | `ok {"app":"Clock","version":"1.8","look":"dark"}` |
| `status` | `ok` + the same JSON as status.json |
| `open [timers\|alarms\|stopwatch\|focus\|reminders\|clocks\|countdowns\|missed\|settings]` | `ok` (`missed`: 1.5, `focus`: 1.6, `countdowns`: 1.7) |
| `alarm <time> [days] [name]` | `ok {"id":"a7","days":"Weekdays","next":"2026-11-30T07:30:00"}` (1.6) - days: `once` `daily` `weekdays` `weekends` `mon,wed,fri` `mon-fri` |
| `sleep [<min> [media\|nomedia] [none\|screens\|sleep\|shutdown]]` | `ok {"on":true,"seconds":1800,...}` (1.6); `sleep` = status, `sleep cancel`, `sleep add <min>` |
| `timer <minutes> [label]` | `ok {"id":"t3","seconds":600}` - starts a new timer (minutes 0.1-6000, `2.5` ok) |
| `remind <minutes> <text>` | `ok {"id":"r2","due":"2026-11-28T21:40:00"}` |
| `remind <sentence>` | same - `remind in 20 min to stretch`, `remind at 9pm call mum`, `remind tomorrow 8:00 bins` |
| `stopwatch [start\|stop\|lap\|reset]` | `ok {"running":true,"ms":12345,"laps":2}` |
| `list` | `ok {"timers":[...],"alarms":[...],"reminders":[...],"stopwatch":{...},"ringing":[...]}` - **with** labels (this user's pipe only) |
| `pause\|resume\|plus\|reset\|cancel <id>` | `ok` (`plus` = +1 min, `plus <id> 5` = +5 min; `cancel` also removes reminders / alarms) |
| `undo` | `ok timer` / `ok alarm` / `ok reminder` - puts back the last one removed, within 8 s (1.4); `error nothing to undo` |
| `quick <minutes>` | `ok {"id":"t3","extended":true,"seconds":540}` - more time on the ringing / next timer, or a new timer when none runs |
| `rename <id> <name>` | `ok` - a timer's or alarm's name, or a reminder's words (same id) |
| `skip\|unskip <alarm id>` | `ok {"next":"2026-12-01T07:00:00"}` - skip the next ring of a repeating alarm / put it back |
| `duplicate <alarm id>` | `ok {"id":"a7"}` - a copy just below it |
| `sound <alarm id> <tone>` | `ok` - `chime\|bell\|beep\|digital\|soft\|rise\|custom\|silent\|default` |
| `pomodoro [start|stop|next|status]` | `ok {"on":true,"phase":"focus","round":1,"rounds":4,"id":"t3","state":"running","seconds":1500,"focus":25,"short":5,"long":15,"auto":true}` (1.3; `next` = the next part now) |
| `dismiss [id]`, `snooze [id]` | `ok {"dismissed":2}` / `ok {"snoozed":1,"minutes":9}` - all ringing, or one |
| `menu`, `invoke <id>` | Hallow Hub's icon menu (`open`, `timer5`..., `quick5` / `quick10` / `quick15`, `stopwatch`, `pomodoro` (1.3), `overlay`, `dismiss`, `snooze`, `alarms`, `reminders`, `settings`) |
| `quit` | `ok`, saves and exits |

### status.json (`%APPDATA%\HallowClock\status.json`) - counts and states only

`app, version, updated, running, timers, timersRunning, nextTimerSeconds, nextTimerEndsUnixMs, nextTimerTotalSeconds,
timersPaused, ringingTimers, alarms, alarmsOn, nextAlarmMinutes, nextAlarmUnixMs, reminders, ringing, stopwatchRunning, laps,
worldClocks, gaming, overlay, trayHosted, look, lastCrash`; 1.3: `pomodoroOn` (bool), `pomodoroRound` (number or null), `pomodoroRounds`,
`pomodoroBreak` (bool), `hotkeys` (bool: registered now), `tellRemote` (bool); 1.6: `focusToday`, `focusMinutesToday`, `sleepTimerOn` (bool),
`sleepTimerSeconds` (number or null), `sleepCountdown` (bool: the 60 s countdown is showing), `worldClocksPinned` (a count - never which);
1.7 (counts only): `countdowns`, `countdownsToday`, `countdownsPassed`, `sequences`, `sequencesRunning`, `sequencesPaused`, `sequencesWaiting`. **Never** a timer / alarm / countdown / sequence / step name, a reminder's words or a game's name.
It's rewritten within about 2 s of any change (and every 5 s anyway). `list` also has each alarm's `sound`, `ramp`, `everyDays`
and `skipping` (1.2), and `pomodoro` (1.3, the same object as the `pomodoro` command).

### For Hallow Overlay (its in-game timer line)

Overlay only needs to **read** `%APPDATA%\HallowClock\status.json` (no pipe call, nothing to change in Hallow Clock):

| Field | Meaning |
|---|---|
| `running` | `false` (or a file older than ~15 s by `updated`) = Hallow Clock isn't running: hide the line |
| `nextTimerEndsUnixMs` | when the running timer that ends next reaches 0, UTC Unix milliseconds; `null` = no timer running |
| `nextTimerSeconds` | the same as seconds left at the moment of writing (for apps that don't want to count down) |
| `nextTimerTotalSeconds` | that timer's full length (for a small progress bar) |
| `timersRunning`, `timersPaused` | how many; "+2" can be shown when more than one runs |
| `ringingTimers`, `ringing` | something is ringing now (timers alone / anything) - e.g. "Time's up" |
| `nextAlarmUnixMs`, `nextAlarmMinutes` | the next alarm (or snooze), UTC Unix ms / minutes from the write; `null` = none |

Suggested line: if `ringingTimers > 0` show "Time's up"; else if `nextTimerEndsUnixMs` is set show the countdown
`max(0, nextTimerEndsUnixMs - nowUtcMs)` as `m:ss` (`h:mm:ss` over an hour), re-reading the file when it changes. All numbers -
there's no label to show (or leak) on stream.

### Hallow Clock -> Hallow Remote (1.3)

When something rings, Hallow Clock sends one line to Hallow Remote's family pipe (`HallowFamily.Remote.<user>`; only while
Settings > Your phone is on; Remote not running = nothing, the reply is ignored):

`clock-ring {"kind":"timer|alarm|reminder","title":"Pizza","text":"Time's up","missed":false,"note":null}`

`title` = the timer / alarm name ("Alarm 07:00", "Focus 1 of 4 done", "Reminder"), `text` = "Time's up", the reminder's words or
the alarm's days, `note` = "Missed at 07:00 while your PC was asleep" when `missed`. Hallow Remote 1.30+ makes it a phone notice
(type `clock` in `api/events`) under its own switches. In test mode (`HALLOW_CLOCK_TESTDIR`) the line goes to Remote's `.test`
pipe only.

### What the other Hallow apps need (not changed in this repo)

- **Hallow Hub**: add `"Clock"` to the family list (`Family.Newer`), an icon (`clock` or `hourglass-half`), a one-line description,
  the status card fields above (all numbers / booleans - 1.3 adds `pomodoroOn` / `pomodoroRound` / `pomodoroRounds` /
  `pomodoroBreak` / `hotkeys` / `tellRemote`), and `"Clock"` in `WithSettings` (`open settings` works). The `menu` reply has a
  `pomodoro` item since 1.3 ("Start a pomodoro" / "Stop the pomodoro"; `invoke pomodoro` toggles it) - nothing to change if Hub
  shows the menu as Clock sends it. Clock answers
  `tray-host` checks and `menu` / `invoke` like its siblings. Clock has no own start-with-Windows (Hub's checkup `NoOwnStartup` list).
- **Hallow Setup**: a `HallowApp { Name = "Clock" }` entry (release `Dom428/hallow-clock`, installs to
  `%LOCALAPPDATA%\Programs\Hallow Clock`, start-with-Windows writes `HallowClock.exe --tray` to HKCU Run as `HallowClock`); the
  uninstaller should run `HallowClock.exe --cmd quit` first (it saves alarms). Data: `%APPDATA%\HallowClock` (settings.json,
  clock.json, status.json, crashes\). Add `hallowclock` to the close-apps list.
- **Hallow Remote**: pipe commands `timer <min> [label]`, `remind <min> <text>` / `remind <sentence>`, `stopwatch start|stop|lap|reset`,
  `list`, `dismiss`, `snooze`, `pause|resume|plus|cancel <id>`; 1.2 adds `quick <min>`, `rename <id> <name>`, `skip|unskip <id>`,
  `duplicate <id>`, `sound <id> <tone>`; 1.3 adds `pomodoro start|stop|next|status`; 1.4 adds `undo` (optional, within 8 s of a `cancel`); 1.5 adds `open missed` (the Missed list itself stays on the PC); 1.6 adds `alarm <time> [days] [name]`, `sleep ...`, `open focus`, `list` -> `worldClocks` (zone, name, pinned, time, offsetMinutes) and `sleep`, `pomodoro status` -> `today` / `todayMinutes` / `streak`; 1.7 adds `open countdowns`, and `cancel` / `undo` also take a countdown's (`d5`) or sequence's (`s6`) id (all optional; `list` doesn't have them). `list` carries labels for the phone; `status`
  doesn't. 1.3: Remote 1.30 takes `clock-ring` (above) and turns it into a phone notice.
- **Hallow Overlay**: an optional "next timer" line reading status.json as described above (done in Hallow Overlay 1.26).
- **Hallow Setup**: nothing new in 1.3 (same files, same `--tray`, no registry writes of its own - the hotkeys aren't stored in
  the registry).

## Build and test

```powershell
.\build.ps1           # HallowClock.exe (C# compiler from .NET Framework 4.8 - nothing to install), copied into package\
.\build.ps1 -Tests    # also tests\ClockTests.exe
.\tests\ClockTests.exe
.\HallowClock.exe --snap .\snaps   # every page + card / banner / overlay, dark and light, as PNGs (fake data, nothing saved)
.\tools\gen-icons.ps1 # src\Icons.g.cs from the sibling repos' Font Awesome data (nothing downloaded)
.\tools\make-icon.ps1 # src\hallow.ico
```

Tests (975) run in **test mode** (`HALLOW_CLOCK_TESTDIR` = a temp folder): a **fake clock** for every time-based check and a
**recording notifier** - no toasts, no sounds, no windows on screen, no tray, its own pipe name and mutex, no update check, no
installed Hallow app started. Covered: timer maths incl. pause / resume / +1 min, stopwatch laps, alarm scheduling (weekdays,
once, UK and US DST gaps and repeats, other time zones, the PC changing zone), sleep / wake and restart catch-up with notes,
snooze / dismiss / auto-stop, the reminder sentence parser (30 sentences + errors) and the entry boxes, game-mode routing (other
monitor / banner / sound / never a toast), corner placement that never reaches a screen's middle, generated tones and .wav
scaling, persistence round trip, pipe commands (direct and over a real pipe), status without labels, crash-path scrubbing, and
every page drawn in dark and light. 1.2: edit in place (the next ring follows; survives a restart; 1.1 files still load),
duplicate, skip next (also across a time zone change), every N days (incl. DST and sleep), quick +5 / +10 / +15, gentle wake and
per-alarm sounds through the recording notifier, the sound preview (a no-op in tests), the new pipe commands and status fields,
and every editor drawn full width and narrow in dark and light. 1.3: the pomodoro (rounds, breaks, the long break, Next part,
not starting by itself, saved / older files, the pipe, the menu, status), the line to Hallow Remote (through a recording stand-in -
also missed notes, switched off, Remote not running / refusing, never in --snap, never the words in the log, test mode only reaches
Remote's `.test` pipe), the hotkeys (off by default; Ctrl+Alt+Shift only; dismiss / snooze during a game; a combo another app holds;
unregistered when switched off or quitting - only ever on a recording stand-in, never a real RegisterHotKey), and the new cards
drawn in dark and light, full width and narrow. 1.4: undo delete and the new sentences. 1.5: the Missed list (each reason through
stand-ins for the lock, a game and idle time - never the real session; listed once, said once when you're back and not before, the
24 h limit to the second, at most 100, saved / 1.4 files, never in status.json or `list`) and the new sentences (each form with a
Friday / Saturday / Sunday / Monday today, month and year ends, 29 February, the UK and US DST changes), the Missed page and its bar
drawn in dark and light, full width and narrow. 1.6: every city in the table has a zone on this PC, search (prefix, words, accents,
countries, abbreviations, offsets, speed), pins and the tooltip length, the converter (day changes, UK / US / Sydney DST, skipped and
repeated times, day words), focus sessions (counted only at a round's end, the day it ended, streak, 90 days, 1.5 files, the game
guard), the sleep timer step by step (countdown, cancel, a game, late = nothing) and through the controller with a recording
stand-in only - the real media sessions, screens, sleep and shut down are never called in tests or --snap -, `alarm` with days, and the Pausing media: playing -> paused, paused -> left alone, no player -> nothing, the key only as a fallback when the session it goes to is playing.
Clocks / Focus / sleep pages and the countdown bar in dark and light, full width and narrow. 1.7: countdowns (every half hour around the
summer time changes in four zones, the last day, 29 February, the notice once, typed dates and wrong ones) and sequences (exact step
times, pause / skip / stop, waiting, asleep and restarted in the middle, damaged files, the game rules, no names in status.json), their
pages, and all the tabs fitting in the narrowest window. Files a test makes are deleted by name.

Package: `package\` (`INSTALL.bat`, `Install.ps1`, `Uninstall.ps1`, `README.txt`, `HallowClock.exe`, Font Awesome licence).

Icons: Font Awesome Free 7.3.1 by Fonticons, Inc. - CC BY 4.0 (FontAwesome-LICENSE.txt).
