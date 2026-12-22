# Changelog

All notable changes to VISOR are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.4.0] - 2026-12-22

### Added

- **New tracks in the track-location readout** — Laguna Seca 2026
  ([#54](https://github.com/phitz86/visor/issues/54)), Road America 2026 (Full and Bend) and
  Mexico City GP; the catalog now covers 69 layouts. Laguna Seca 2026 uses the corner positions
  of the previous scan until the new one is measured.

### Changed

- **Version 1.4.0.0**; README and user guide updated to match. The guide now gives the
  license as GPLv3; it still said "personal use only".
- **Amber shift cue is timed** — amber now comes on about half a second before the flash, going
  by how fast RPM is climbing, instead of copying the RPM spread of the car's shift lights. In
  some cars and gearings it was on almost all the time. It always shows within 200 RPM of the
  shift point, and never more than 15% below it.
- **Quieter Debug Mode logs** — the telemetry SDK's own Debug lines are logged at most once a
  second each, with a count of the repeats held back. While iRacing pauses its data (loading,
  session changes), "timeout waiting for data ready event" used to be logged about 33 times a
  second. SDK warnings and errors are unaffected.
- **Corner names clear after the corner**
  ([#59](https://github.com/phitz86/visor/issues/59)) — a name goes about a second after you
  leave the corner, or at once if the next corner starts. Named straights show for the length of
  the straight, and stretches without a name are blank: the "Run to …" fillers are gone. Sections
  in `Data\TrackSections.json` have an optional `end` for this; entries without one behave as
  before.
- **Names appear 50 m before the corner on every track**, instead of 1% of the lap, which was
  over 200 m on the Nordschleife.
- **Corner positions rebuilt from measured data** on every layout lovely-track-data covers, at
  its December 2026 version. `tools/import_track_sections.py` checks that each measured corner
  shows its own name before it writes the catalog. On Nürburgring GP, Daytona Road, Long Beach,
  Mid-Ohio and Fuji the corner ends are estimates.

### Fixed

- **Wrong corner names** — Road America showed "Turn 1" through Turn 3 and "Turn 3" from Turn 5
  to Turn 7; Road Atlanta showed "Turn 1" through Turns 2 to 4. Daytona Road's infield and Bus
  Stop, the Nordschleife part of the Nürburgring 24h layout, Le Mans' Dunlop section and
  Okayama's back straight were also out of place.

### Security

- **YamlDotNet 18.1.2** (was 18.1.0), the library that reads iRacing's session info. Earlier
  versions can be made to crash the application by a crafted document
  ([GHSA-r5w3-c3gf-w53h](https://github.com/advisories/GHSA-r5w3-c3gf-w53h)).

## [1.3.1] - 2026-10-17

### Changed

- **Version 1.3.1.0**; README and user guide updated to match.
- **Internal tidy-ups, no change in behaviour** — the settings, config-mode and window code drop
  about 420 lines of repeated boilerplate. The view models share one change-notification base,
  and the radar shares one "clear and fade out" step. Every setting keeps its stored name and
  default, so saved settings carry over. The race-position code drops checks that could never
  fail and a session-change path the overlay's own reset always got to first, and shares its
  lap-distance arithmetic and finishing-place steps instead of repeating them.

### Removed

- **Quieter logs at the finish** — the logging added in 1.1 to chase finishing-position bugs is
  gone, now that those bugs are fixed and covered by tests: the flag-change and race-leader
  lines, the Final Lap and FINISHED latch lines, and several Debug Mode lines about cars joining,
  leaving and losing telemetry (one of which printed `System.Single[]` instead of a number). The
  per-car "frozen at P…" and "holding P…" lines stay, and a car that completes a lap under the
  checkered without being frozen is now logged as a warning.
- **More unused code, no change in behaviour** — members, styles and a colour resource left
  behind by the 1.3.0 rework; a converter that duplicated one built into WPF; and 92 `using`
  lines the project already gets automatically.

## [1.3.0] - 2026-10-17

Not released on its own: these changes first ship in 1.3.1.

### Added

- **Capture of session info that won't parse (debug builds only)** — when iRacing's session info
  (track, drivers, sessions) can't be read, VISOR gets no session data and the HUD never becomes
  ready. The SDK reports the failure but not the text, so debug builds now save any session info
  that fails to parse, with the line and column of the error, to `Diagnostics\SessionYaml` (at
  most five files a run). The files contain every driver's name and iRacing ID. Release builds
  don't collect it.

### Security

- **Build pipeline hardened** — the CI build job now runs with a read-only token, and only the
  signing job (which never runs repository code) can write to the repository. Every GitHub
  Action is pinned to an exact commit, with Dependabot proposing updates. Inno Setup is
  installed at a pinned version, and the build no longer leaves its token in the checkout.
- **Logs no longer identify the PC or Windows user** — the session header drops the machine name,
  and paths under your user profile are written as `%USERPROFILE%\...`, so a log can be shared
  as-is.

### Fixed

- **Radar cars follow a size-preset change** — cars already on the radar kept their old size
  until they left range; they now resize with the radar.
- **Radar grid lines survive a size-preset change** — changing the size with the radar open
  moved all four lane lines to the left edge and crept the distance lines up the radar a
  little further with each change. Each line is now placed from its original position at
  every size.
- **Session info the SDK can't read no longer leaves the HUD blank** — iRacing writes session info
  (track, drivers, sessions) without quoting its values, and a line break, or a colon in a field the
  SDK doesn't quote, made it unreadable: VISOR then got no session data for the whole event. VISOR
  now checks each update, and when the SDK can't read one it reads the session info itself
  (rejoining broken lines and quoting values) until iRacing disconnects, noting it once in the log
  (`[SessionInfo] The SDK could not read this session's info...`). Sessions the SDK reads are
  handled exactly as before.
- **A car whose telemetry stops at the finish keeps its place** — when a car's data stopped under
  the checkered (it went to the garage or lost its connection, but stayed in the session), about
  three seconds later it dropped out of the running order a frame before VISOR's departed-car
  hold looked for it. The car behind then moved up, and two cars could show the same position.
  It is now held at its last place on the frame it drops out (`telemetry stopped during the
  checkered - holding P...` in the log). Mid-race, such a car still makes way as before.
- **Radar no longer leaves "ghost" cars behind** — after a disconnect, a session change or lone
  qualifying, the radar cleared its list of cars but left their shapes on screen. Those stale
  blocks reappeared at their old positions when the radar faded back in, and more piled up with
  every reset.
- **"Exit VISOR" works from a Config window opened with the overlay's ⚙ button** — that window
  wasn't connected to the app, so its Exit button did nothing. All Config windows are now opened
  the same way.
- **A second launch brings VISOR forward again after the Config window is closed** — VISOR kept
  trying to surface the closed Config window instead of the overlay, so pressing a Stream Deck
  launch button a second time did nothing. A radar window closed with Alt+F4 can likewise be
  reopened from the Config window.
- **Error pop-ups can't stack up over the sim** — an unexpected error still gets logged every
  time, but its dialog now appears at most once a minute and never while one is already open.
- **One bad entry in `Data\TrackSections.json` no longer disables the whole catalog** — malformed
  entries, blank match or config keys, and sections without a name or outside the lap are now
  skipped with a warning in the log. A blank config key could previously throw when that track
  loaded.
- **Shift-point model saves can't collide** — the periodic background save and the save on car
  change, disconnect or exit could write the same temporary file at once, and an older save
  could land after a newer one. Saves now take turns, and an older one is skipped.
- **"HUD ready" state is only announced when it changes** — it was re-announced on every
  session-info update.
- **Telemetry frames are handled strictly in order** — each frame used to reach the overlay and
  radar on its own background task, and a later frame could occasionally overtake an earlier
  one. That could cost a Final Lap or FINISHED latch, count a qualifying lap twice, reset the
  track-temperature trend, or glitch a gap or position for a frame. Frames are now queued for
  the display in the order iRacing sends them. If the display ever falls more than four frames
  behind, newer frames are skipped and noted in the log as `[FrameBacklog]`.
- **Upgrading no longer wipes the whole install folder** — Setup used to delete everything in the
  install folder, recursively, before installing the new version. That was harmless in
  `Program Files\VISOR`, but would have emptied any shared folder VISOR had been installed into.
  It now removes only VISOR's own program files (its DLLs, `.deps.json`, `.runtimeconfig.json`
  and `runtimes\` folder), which still clears out DLLs that older versions shipped and this one
  doesn't.
- **No waiting on the display during shutdown** — connection and session-state changes no longer
  block on the display, which could delay exit by up to two seconds.
- **Settings carry over to a new version** — VISOR stores its settings per version, and nothing
  copied them forward, so every update started again from the default window positions and
  options. The first start of a new version now brings the previous version's settings across
  (logged as `Settings carried over from the previous version`).
- **A radar switched on from the Config window can be dragged into place** — with the radar off
  at start-up, turning it on with the Config window open left its drag handle hidden, and it could
  fade out, until the Config window was closed and reopened.
- **Start-up messages reach the log file** — lines logged before the log file opened (such as a
  corrupt-settings recovery) only went to the debugger. They are now written after the header.

### Changed

- **Version 1.3.0.0**; README and user guide updated to match. The guide now gives the radar's
  own size-preset scales, says how to reopen the Configuration Window, notes that installing an
  update replaces `Data\TrackSections.json`, and describes how positions hold at the finish.
- **Internal tidy-ups, no change in behaviour** — named constants replace the session-state,
  flag and pace-car magic numbers; the size-preset scale factors, car-name-to-file-name rules and
  debug-log file naming each live in one place; one table drives the radar's side-zone
  assignment and highlights; and the shift-point learner, the shift-point provider, the relative
  display builder and the position calculator are split into smaller files, none now much over
  500 lines. The radar window now draws its cars from a plain list the radar keeps, instead of
  the radar building the on-screen shapes itself. The overlay and the radar share one drag
  handle and one hookup to the iRacing connection, so both handle config mode, connection
  changes and "HUD ready" the same way; the "Fully connected!" note no longer hides a "Waiting
  for session data..." that replaced it within a second. The position calculator, which works out the running order and finishing positions,
  moves out of the display code into its own `Race` folder. Debug builds only: the radar's zone log
  lines are worded consistently, and captured session info is saved as
  `parse-failure_<time>.yaml`.
- **Tests and checks run on every build** — CI now runs the unit tests (167, up from 59: the new
  ones cover the fuel estimate, the position history behind the gap figures, the track catalog,
  the update check, reading session info, the session snapshot, and the position calculator's
  running order, grid order, lap-counter handling at the line and finishing positions) and checks the track catalog,
  code whitespace and packages with known vulnerabilities, on every push and pull request. Build warnings fail CI, and a release is only
  signed once all of it passes. The tests moved to xUnit.net v3 (v2 is retired), still run
  through the classic test runner so Visual Studio and CI run them the same way.
- **Session info is read as one snapshot per update** — each time iRacing updates the session
  info (drivers, classes, sessions, results), VISOR builds one read-only snapshot of it, and the
  overlay, relative and radar all read that same snapshot for the whole frame. Before, they read
  it piece by piece, under a lock, 20 to 35 times a frame. Each snapshot comes from that update
  alone, so an earlier subsession's schedule and qualifying results no longer linger until a
  disconnect, and an update missing its drivers or sessions is ignored whole rather than
  half-applied. Going from cool-down into the next session now resets the overlay once, not
  twice.
- **Less work per frame** — the relative display reuses ten pre-built colour brushes instead of
  creating up to 1,800 a second, and looks up practice/qualifying positions once per frame
  instead of once per row. The delta bar only signals a redraw when it actually changes.
- **Log file stays open for the session** — VISOR now keeps the log open instead of opening and
  closing it for every line. It stays readable in an editor while VISOR runs, and lines reach
  the disk as soon as each burst of logging finishes.

- **Third-party track data credited in `LICENSE.txt`** — the lovely-track-data turn positions and
  names (CC BY-NC-SA 4.0) are now listed alongside the Symbola font. The README notes that
  Setup replaces `Data\TrackSections.json` on upgrade, so local edits need a backup.

### Removed

- **Unused code and settings plumbing** — about 50 unused members, events and helpers, and the
  unused `System.Management` package (one less DLL in the install folder).
- **Three debug-build loggers whose investigations are finished** — the relative-gap CSV, the 1 Hz
  telemetry CSV and the session-YAML dumps (iRacing's own `.ibt` recordings capture the same
  data). Release builds never ran them. The wet-research and shift-point loggers stay.
- **Stale planning files** — the old file plan, prompt and a raw session dump. The track-identity
  list used by `tools/validate_track_catalog.py` moved to `tools/`.

## [1.2.1] - 2026-10-04

### Added

- **Shift indicator** — the Row 0 gear symbol now tells you when to upshift, the same way in
  every car: gray normally, amber as the shift point approaches (starting the same RPM before it
  as the car's own lights), flashing white/red (5 times a second) at the shift point, and solid
  red at the redline or rev limiter. The cue allows about 0.15 s of reaction time: it comes early
  by however far RPM will climb in that time, so it's noticeably earlier in the low gears, where
  RPM rises fastest, and barely changes in top gear. It stays gray in neutral, reverse and the pits, and top gear only shows the
  limiter. It can be turned off in the Configuration Window.
- **Learned optimal shift points** — VISOR starts from iRacing's shift-light RPM for the car,
  then learns the fastest upshift for each gear from your own full-throttle acceleration (where
  the next gear would pull harder than the current one), and switches a gear over once it has
  seen enough of it. It needs no outside data: what it learns is kept locally per car in
  `%LOCALAPPDATA%\VISOR\ShiftModels`, builds up across sessions, and starts again when iRacing
  updates the car. Saved files are size-capped and validated on load, and anything malformed is
  discarded and relearned. Learning pauses in the pits, on the pit limiter, off track, in replays,
  on a wet track, during wheelspin and while cornering hard (above about 0.3 g sideways, where
  tire side load eats into forward acceleration). On ovals that means learning is slow, but you
  rarely shift there, and the indicator still works from iRacing's shift point.
- **Shift cue steps past an early light** — VISOR won't recommend revs it hasn't seen, so a car
  whose light comes on early could stay stuck on that light. When the data proves a gear still
  pulls harder than the next at the highest RPM seen, the cue now moves later in 250-RPM steps,
  each confirmed by driving up to it, until the real best shift point is learned. It never moves
  the cue earlier than the car's light on that evidence alone.
- **Calibration dot** — a small dot at the gear symbol's lower left shows whether the current
  gear's shift point has stopped moving: red while it's still being worked out, green once it has
  held steady (within 100 RPM) for three minutes of driving, hidden in neutral, reverse and top
  gear, and in any gear whose next gear up you haven't driven (e.g. 5th at a track where you
  never use 6th), since there's nothing to calibrate it against.
- **Gear ratios remembered per car** — saved with the learned model and reused for gears you
  haven't driven yet this session, but only once a gear you have driven confirms the gearing is
  unchanged (within 1%). Rarely used top gears no longer hold up learning of the gear below.
- **Learns from normal driving** — no full-range pulls needed. VISOR now finds the shift point
  by working down from the redline to the last RPM where the current gear still pulls harder, so
  a torque dip low in the rev range can't cause an early shift. It only needs to have seen the
  next gear from where an upshift lands, which corner exits provide. It also starts using data
  0.25 s after a shift instead of 0.5 s. If you never run a gear as low as the best shift would
  land you, that gear keeps the car's own light rather than guessing.
- **Quieter learning log** — the progress line drops from once a minute to once every 10 minutes
  after every gear has settled.
- **Shift-point learning progress in the log** — VISOR logs the car as soon as it's detected,
  then once a minute while driving: how many frames were used or skipped (and why: cornering,
  part throttle, wheelspin…) and what each gear is still waiting on (e.g. "6/10 RPM bands seen
  (missing 7375)").
- **Wet-track research logging (debug builds only)** — on a wet track, debug builds record
  60 Hz telemetry (where on track, conditions, inputs, accelerations and wheelspin signals, at
  every throttle level) to `Diagnostics\WetResearch`, as groundwork for a future grip-aware wet
  shift model. Release builds don't collect it.
- **Unit tests** (`Tests/VISOR.Tests`) for the shift-point learner and its storage, using a
  simulated car whose true optimal shift points are known.

### Changed

- **Version bumped to 1.2.1.0**; README, Config window and user guide updated to match.
- **Larger gear symbol** — the ⚙ grows from 54 to 68 pt, closer to the gear number, since it
  now doubles as the shift light.
- **New gear symbol** — the ⚙ is now drawn from a bundled copy of the Symbola font (v9.17, from
  before its 2018 license change, cut down to the single gear glyph). VISOR's text font has no
  gear, so Windows had been substituting Segoe UI Symbol's flower-like one.

## [1.2.0] - 2026-10-03

### Changed

- **Version bumped to 1.2.0.0**; README, Config window and user guide updated to match.
- **iRacing telemetry SDK upgraded to 2.5** (from 1.2.1) — the SDK now retries a frame that
  iRacing was still writing while it was being read, instead of passing on a half-updated
  sample, and reads session info as UTF-8 so accented driver names display correctly. VISOR's
  telemetry handling was moved to the SDK's new single monitoring call.
- **Telemetry keeps running if a window throws** — under the new SDK, an error escaping one of
  VISOR's telemetry handlers would stop telemetry until VISOR was restarted. Those handlers now
  catch and log such errors, and a disconnect still clears cached session data even if a window
  fails to handle it.
- **Dependency tidy-up** — dropped an unused `System.Diagnostics.PerformanceCounter` package
  reference (VISOR now uses the copy built into .NET, which is patched with the runtime) and
  updated `System.Management` to 10.0.12.

## [1.1.0] - 2026-10-03

### Security

- **Setup verifies the .NET runtime it downloads** — before running the runtime installer it
  fetched, Setup now checks that the file carries a valid Microsoft Authenticode signature, and
  refuses to run it otherwise. The download still comes from Microsoft's "latest patch" link, so
  new installs get the current patched runtime rather than a pinned version.

### Fixed

- **Setup can install the .NET runtime again** — Setup saved the runtime download under one file
  name and then looked for it under another, so on a PC without the runtime the install step was
  silently skipped and VISOR could not start until the runtime was installed by hand. Both now use the same name, and a missing
  download is reported instead of ignored.

### Added

- **Secondary session clock for lap-limited timed sessions** — standard open qualifying
  gives you a lap allowance *and* a deadline (e.g. 2 flying laps in 8 minutes), but the
  Row 1 readout could only show one of them. A smaller countdown now appears beneath the
  lap count, Final Lap, and FINISHED in sessions that are lap-limited and on a clock, so
  both are visible at once. It stays collapsed — costing no height — in every other session type, including lone
  qualifying and lap-limited races, which have no meaningful clock to show.

### Changed

- **Version bumped to 1.1.0.0**; README, Config window and user guide updated to match.
- **Moved to .NET 10** — VISOR now runs on the .NET 10 Desktop Runtime. .NET 8 reaches end of
  support on November 10, 2026, after which it no longer receives security fixes; .NET 10 is
  supported until November 2028. VISOR stays framework-dependent, so the installer is still a
  few megabytes and the runtime is patched by Microsoft rather than frozen inside VISOR. If
  .NET 10 isn't installed, Setup offers to download it as before.

- **Debug Mode now says what it actually does** — enabling it also appends your raw track
  position (0–1) to the track-location readout, a calibration aid for tuning section
  boundaries. The Config window only advertised verbose logging, so the overlay change came
  as a surprise. The hint text now mentions both.
- **Disconnected drivers are documented** — a car whose telemetry is missing for more than a few
  seconds is removed from VISOR's running order, so cars behind it move up a place, while iRacing's
  official results keep a disconnected driver classified on the laps they completed. Your overall
  position can therefore read better than the official result when a driver ahead of you leaves
  mid-race. This is existing behaviour, now described in the user guide; holding such cars at their
  last known position is a possible future change.
- **Finish-phase diagnostics** — the log now records every change in SessionState and in the
  green/white/checkered session flags, along with the leader's track position and laps
  completed at that instant, plus a line for the case where a car completes a lap under the
  checkered but isn't frozen. The timing between the flags changing and a car reaching the
  line is what the finishing-position logic depends on, and nothing in the log could show it.
  The same line now includes the player's own track position and lap (the white and checkered
  bits are raised per car, when that car passes a fixed point shortly before the line), the
  leader is reported correctly once frozen, and Final Lap / FINISHED latches are logged with the
  flags and lap that caused them, including the case where a flag lands on the very sample of a
  crossing. Each change of overall leader is also logged with the lap and track position that
  put the car there.

### Fixed

- **Finishing positions not held when cars leave at the checkered** — the lap-completed
  baseline used to detect a car crossing the line was seeded on the first checkered frame.
  iRacing flips the session state to Checkered *because* the leader crossed, so the
  leader's crossing landed in the same telemetry sample as the state change and was
  swallowed by that seeding. The leader never latched, the gate that starts freezing never
  opened, and nothing was frozen at all — so every car that logged out after finishing
  handed a free position to everyone behind it (P15 drifting up to P2 as the field left).
  The baseline is now tracked from the start of the session. As a second guarantee, a car
  that drops out of the session under the checkered now holds the slot it left on, which
  covers offline and AI races where cars disappear the instant they finish.
- **Multiclass finishing positions could start freezing too early** — the point at which
  cars start being frozen was triggered by the first car with a class position of 1 to
  cross under the checkered, rather than the overall leader. A slower class's leader
  crossing in the few seconds between the finish being signalled and the winner reaching
  the line could therefore freeze cars that were still racing. It now waits for the
  overall leader.
- **Single-frame full-lap position flicker at the line** — right at S/F, iRacing reports
  LapDistPct marginally outside 0–1 for a frame. The predictive fallback wrapped its
  estimate back to ~0 while the car's cached lap number was still the previous lap, so the
  car read a whole lap down and briefly dropped to the tail of the running order. The laps
  the prediction wraps through are now added back.
- **Pole-sitter shown at the back of the field on the grid** — qualifying results
  report the pole position as `0`, which the pre-green grid sort read as "this car has
  no grid slot" and dumped to the back of the block. Everyone else shifted up one spot
  as a result. Positions snapped back to correct at the green flag, so it only affected
  the grid, parade laps, and the countdown to the start.
- **Position flickering by a full lap at the start/finish line** — `CarIdxLap` and
  `CarIdxLapDistPct` do not always tick over in the same telemetry frame, so for a frame
  or two a car crossing S/F read as a whole lap down and dropped to the tail of the
  running order before snapping back. The two variables are now realigned while they
  disagree.
- **Pre-green ordering no longer mixes grid sources** — the per-class live position array
  and the field-wide qualifying order were being used interchangeably per car, which
  could interleave a 1..n class number with a 1..N field number.
- **Final Lap / FINISHED latching hardened** — a white or checkered flag now only counts
  toward the readout on a start/finish crossing that happens *after* the flag was seen, not
  one in the same telemetry sample, and starting or reconnecting VISOR mid-race under a
  flag no longer latches on the very first frame. Race logs show iRacing raises these flags
  per car, well before that car's own line, so a same-sample collision is not expected in
  practice; this is a guard rather than a fix for an observed fault.
- **Missing car-number background in single-class sessions** — online Test sessions and
  offline custom races report every driver as `CarClassID 0`, which both the relative
  display and the radar treated as "no class" and left the number swatch transparent
  (on the radar, an empty black-outlined box). Class 0 is now resolved like any other
  class, falling back to the existing light grey when iRacing reports no class colour.
- **Radar car numbers unreadable on light class colours** — radar numbers were always white with a
  drop shadow, which disappears on a white, yellow, or light-green class fill (iRacing gives
  single-class sessions a pure white class colour). The number is now black on light fills and
  white with the shadow on darker ones. The relative display is unchanged.
- **Very large relative gaps no longer crowd the gap column** — gaps beyond 99.9s (real
  measurements, but no longer proximity information) now read `99+` instead of a widening
  three-digit number.

## [1.0.0] - 2026-07-21

VISOR's first stable release, graduating the app out of beta. This release reworks
the Row 5 info area into two genuinely useful readouts, steadies the relative
display, and adds a substantial layer of app-stability and installer hardening.

### Added

- **Track-location readout (Row 5)** — names the corner or section you're currently
  in ("Eau Rouge," "Kemmel Straight"), driven by an editable catalog
  (`Data/TrackSections.json`) that ships beside the app. Covers 66 layouts out of the
  box, including the Nordschleife, Le Mans, and most iRacing road courses. Reads
  "Pit Lane" on pit road and hides on unknown tracks or off-world states. Section
  boundaries and many names were imported from
  [lovely-track-data](https://github.com/Lovely-Sim-Racing/lovely-track-data) by
  [Lovely Sim Racing](https://lsr.gg) (CC BY-NC-SA 4.0). The Nürburgring GP layout is
  fully calibrated to 15 measured, driver-confirmed apexes.
- **Track-temperature readout (Row 5)** — current surface temperature in °F or °C
  (user-selectable) with a red-up/blue-down heating/cooling trend arrow, smoothed so
  it reflects real condition changes rather than sensor jitter.
- **Class / Overall position toggle** for both the position row and the relative
  table, with the pace/safety car excluded from overall counts.
- **Per-element Row 5 toggles** — track location, incident counter, and track
  temperature can each be shown or hidden independently.
- **"Hide cars in the pits"** option for the relative display, with sensible
  exceptions (you always see your own row; pit-road cars reappear when you are on pit
  road).
- **In-app update check** — on startup VISOR quietly queries GitHub Releases and, if a
  newer version exists, surfaces a non-intrusive notice in the Config window. Fails
  silently when offline.
- **Single-instance enforcement** — launching VISOR again brings the existing window
  to the front instead of starting a second copy.
- **Global crash handling** and **corrupt-settings recovery** — unhandled exceptions
  are logged and, where recoverable, suppressed; a corrupt `user.config` is moved
  aside (timestamped) so the app starts fresh instead of crash-looping.
- Developer tooling: `tools/import_track_sections.py` and
  `tools/validate_track_catalog.py`.

### Changed

- **Relative gaps no longer flicker.** A hysteresis dead-band latches the ahead/behind
  side of dead-even cars, and a reject-and-hold latch kills lap-wrap flicker, so slots
  and gap signs stay steady during side-by-side battles.
- **Longer gaps on long tracks.** The position-history buffer grew from 30 seconds to
  4 minutes (10 Hz), so half-lap gaps on Le Mans and the Nordschleife resolve correctly
  instead of saturating — while staying lightweight (~2.4 MB across all 64 cars).
- Pit-road cars are shown on the relative display while you are on pit road.
- Config window modernized (layout and styling); the "Important" notice moved to the
  top with fixed text wrapping.
- Config window now centers deterministically on the primary screen at startup.
- Update availability is shown in the Config window instead of a modal dialog.
- Installer now closes a running VISOR before upgrading (Windows Restart Manager plus a
  matching app mutex) and wipes the previous version's files before installing, so
  orphaned DLLs and stale runtimes can't linger. User data under `%LOCALAPPDATA%\VISOR`
  is untouched.
- Incident-counter coloring is relative to the session's incident limit, so it means
  the same thing whether the cap is 4x or 25x.
- Version bumped to 1.0.0.0; README and user guide refreshed.

### Removed

- **Vehicle-health / pace / damage warnings.** iRacing exposes no reliable live
  "damage that matters" signal (repair time only reads once you're on pit road), so the
  inference produced nuisance warnings on inconsequential contact. The incident counter
  — direct, reliable telemetry — remains.

### Fixed

- RadarViewModel crash when parallel telemetry arrays had mismatched lengths.
- Lap-time fields now clear correctly on session transitions that keep the same
  `SessionNum`, and drop the stale latch on a new subsession.
- Parade-lap position scrambling, by gating green-flag position freezing on
  `SessionState`.
- Nullable-reference warnings (CS8602/CS8604) and an unused-variable warning; updated
  deprecated GitHub Actions.

[Unreleased]: https://github.com/phitz86/VISOR/compare/v1.4.0.0...HEAD
[1.4.0]: https://github.com/phitz86/VISOR/releases/tag/v1.4.0.0
[1.3.1]: https://github.com/phitz86/VISOR/releases/tag/v1.3.1
[1.3.0]: https://github.com/phitz86/VISOR/tree/74e0edc15eb6ac50a05742cbf2d9769d5b21f197
[1.2.1]: https://github.com/phitz86/VISOR/tree/0889ef74028734d8469171115e05fdae71c2b251
[1.2.0]: https://github.com/phitz86/VISOR/tree/2c35baf06908ad2d83d5fc98864e2152ec005448
[1.1.0]: https://github.com/phitz86/VISOR/tree/2b1d0db893e0b87f8ddd3e2dc8aa9adc01127a73
[1.0.0]: https://github.com/phitz86/VISOR/releases/tag/v1.0.0
