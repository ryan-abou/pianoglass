# History

Batch plans, round results and the state of the project as CLAUDE.md said it, moved out word for word on 2026-11-07. Calibration rounds are in `docs/calibration-rounds.md`.

## Visual overhaul, round 20 (2026-12-07): 8 pass, 9:41 glass

Ryan ran all 8 checklist items on the Quest 3 (development build) and all passed: the
camera popup, no swim when turning fast, picture the right way up with matching colours,
Auto switching without flicker, Light and Dark kept after a relaunch, the glass digits,
smooth play and the no-camera fallback. Frame rate with the camera glass on: 71.6, 71.1
and 71.3 fps over three songs (worst frame 69 ms). Logs and the APK are in
`Milestones/2026-12-06-overhaul-round20/`; the tester visit's logs and attempts (round 19
build) are in `Milestones/2026-12-04-overhaul-round19/logs-pulled-2026-12-06/`.

Ryan wants the glass to look like Apple's "9:41" picture (`picked/02-liquid-glass-numbers.jpg`)
with text that still reads. Measured from the picture: the glass hardly darkens what is behind
it, blurs and bends it, and has a thin rim lit from above, with no shadow. On 2026-12-06 Ryan
allowed the room camera in the study build, so the camera can supply that blur (this reverses
"no camera until after P5" and "no room blur" from 2026-12-02; the consent form may need a
camera line, which is Ryan's to sort out).

- Camera glass: `RoomCamera` takes the left room camera's picture (30 fps), blurs it small and
  gives it to every glass surface with the camera's pose, so the blur should stay put when the
  head turns. Pictures stay on the GPU; only one averaged pixel is read back, for Auto.
- Light from above like the picture, no drop shadow, glass digits for the grade, accuracy and
  countdown.
- Round 8 previews offered two ways to keep text readable: A, a soft shade behind text, or
  B, light glass with dark text in bright rooms. Ryan picked B and asked for a light/dark
  toggle: Settings > Look > Menu glass is now Auto, Light or Dark. Auto uses the camera's
  brightness (with a 1.5 s hold), or the setup room answer without the camera.
- No camera (permission denied): the old dense and lit bodies with the new light, and light
  glass in a bright room.
- Previews: `Docs/Visual References/previews/round9-2026-12-06-light-dark/`.

## Visual overhaul, round 18 (2026-12-03): 5 pass, 3 fail

First headset round of the overhaul (`visual-overhaul`, development build). Passed:
the first-time setup, combo and best combo, the white wall and dark corner with both
glass choices, unplugging mid-song, and Run setup again. Failed, and what was done
(round 19 checks it):

- Hands could not press the setup: it came up 0.85 m in front of the head, out of
  reach, and a far pinch only aims at movable panels. The setup and the piano popup
  now come up centred over the keys and take a far pinch; the test info panel and the
  results card step aside for them.
- A pressed song row sprang back to where it was built (the list's centre), on top of
  another row. Fixed in `GlassButton`.
- The colour ring and the slider could not be dragged with a far pinch: it only
  tapped. A far pinch on a drag control now holds on until the fingers open, and the
  slider is one smooth drag area (its hovered steps showed as a fat shadow).
- A pinch that just missed a button moved the panel. Panels now move only by the grab
  bar under each one (picture 04's bar, now on every panel).
- Ryan's other notes, all done: the song list's best counts only full-speed runs
  outside wait mode; More info says wait mode doesn't score timing; no bar is ringed
  until tapped, and pills show their bar range in up to two rows; note colours fade
  over 220 ms; the resume count rolls the highway in, with the notes already played
  hidden.
- The glass doesn't look airy enough. A real blur of the room needs camera access,
  which stays off until after P5. An "airy" try (lighter, brighter edges) was rendered
  for Ryan to choose; it costs some contrast on a white wall.

## Batches I and J, rounds 11-17 (2026-11-21 to 2026-11-22): merged 2026-12-01

Release builds, one per round. The APKs and checklists are in
`Milestones/2026-11-21-batchI/` (round 11) and `Milestones/2026-11-21-batchJ/`
(rounds 12-17). Ryan didn't write the results down item by item. On 2026-12-01 he
said the rounds passed, and that anything found later gets fixed then. `main` was
checked to be the same as `batchJ-test` (round 17), file for file, before the
template cleanup went in.

- Round 11 (Batch I): anchored calibration in release builds, with a built-in
  controller tip and bias on a new install; every build signed with the PianoGlass
  key. Keys were found 150 degrees off once after a recenter and the log was already
  gone, which became #38.
- Round 12: the release log file and a "set up again" banner when the keys land
  somewhere a piano can't be (#38), the simpler status strip that stays put (#37),
  song first then hand (#39), the "Your song" tag (#40), and the A0 shortcuts gone (#41).
- Round 13: keys hidden until the launch recenter, the Meta button glow, and playing
  without a MIDI keyboard (#44), with the unplug popup and Resume.
- Rounds 14-17: the Meta button glow moved onto the real button in small steps (#42),
  the count-in circle with metronome clicks and the glide back to the beat, keys
  lighting in their hand's colour, the "Play in time" button, and wait mode counting
  notes played too early as wrong.

Merged on 2026-12-01 through PRs #48-#58, in this order: `batchI-release-calib`,
`batchI-signing`, `glossary-releases`, `batchJ-logs` (Closes #38),
`batchJ-status-strip` (#37), `batchJ-no-chords` (#41), `batchJ-your-songs` (#40),
`batchJ-hide-keys`, `batchJ-meta-button` (#42), `batchJ-song-hand` (#39),
`batchJ-no-piano` (#44). GitHub called `batchJ-song-hand` and `batchJ-no-piano`
conflicted because each had two merge bases; merging `main` into each first went
through with no hand edits. `drop-template-packages` (#59) also went in: it drops
the Unity template's tutorial files, Visual Scripting and Collab, and all 876
EditMode tests passed. `batchH-readme` needed nothing: its README text came in with
PR #36.

Still not done: a release build frame rate reading (round 11's logcat only kept the
last 20 seconds). It is measured in the study dry run instead.

## Round 10 (2026-11-21): 4 pass, 1 not run

Development build of `batchH-test2`. Logs: `Milestones/2026-11-21-batchH/round10/`
(`logs/20261121-214537Z.txt` and `logcat-full.txt`).

1. Controller calibration, tip on the middle of the front edge: **pass**. It started
   from the bias with no sideways part, (0, +14.3, +11.1) mm, and needed about 4 mm
   (it settled on (-1.0, +18.1, +12.0)); a second one later needed about 6 mm. The
   bias is now (0, +15.7, +10.2), the average of 3.
2. Snap glow, brighter and cyan: **pass**.
3. No stall when the results card comes up (#4): **pass**. From the attempt ending
   to the card showing now takes 30-50 ms (was 150-200 ms), and the worst run of
   stale frames after a card is 5-8, the same as normal play (was 17-20). The 126
   earlier attempts are read at launch in 217 ms on a worker thread.
4. Hand calibration, then the controller again: **pass** (level; 12.4 mm of tilt
   taken out).
5. Release build frame rate: not run. Moved to the next batch, whose release build
   (with anchored calibration) is the one testers will get, so it is measured there.

Merged after round 10: `batchH-controller-setup`, `batchH-snap-glow`,
`batchH-attempt-cache` (Closes #4). `batchH-readme` (#7) still waits for Ryan.

## Round 9 (2026-11-21): 4 pass, 2 fail, 1 not run

Development build of `batchH-test`. Logs: `Milestones/2026-11-21-batchH/round9/`
(`files/logs/20261121-190236Z.txt` and `logcat-full.txt`).

1. Controller calibration: **fail**. The 4 captures in a row landed within about 5 mm
   of each other, so the tip is fine. What was off is the calibration bias added on
   top: (+10.2, +14.3, +13.7) mm, learned in round 4. Ryan nudged it to
   (+0.9, +14.3, +11.1), about 9 mm, almost all sideways. Every controller bias saved
   so far: toward the player 11.8 to 14.4 mm (steady), sideways -4.7 to +10.2 mm
   (noise around zero). Keeping only the newest one carried round 4's +10 mm sideways
   noise into round 9. Fix on `batchH-controller-setup`: the sideways part is not
   learned, and the other two are averaged over the last 4 calibrations, like the
   hand bias. The prompt now says the middle of the front edge.
2. Hand calibration: **fail**. The levelling worked: the presses were 10.7 mm apart in
   height and came out level, and the controller and the levelled hand result agree to
   within 4 mm in height. After the hand bias, the keys still needed about 9 mm (5 up,
   7 in), which is what one hand press is good for. No change: the finger is the
   backup, and the README says to expect a small nudge.
3. Snap glow: **fail**, "I could barely see it". Made much brighter on
   `batchH-snap-glow`. Ryan wants a full visual overhaul for the Quest 3 later; the
   glow is only made visible now, not redesigned.
4. Both hands on the results card (#6): **pass**.
5. Headset off, then back on (#3): **pass**. Off for 69 minutes; the keys came back in
   place and Ryan confirmed them with no nudge and no Middle C fix. #3 is closed, and
   `return-settle`, `press-probe` and `calib-bias-total` stay unmerged.
6. Middle C fix asks for the controller: **pass**.
7. Release build: not run (the development build was still installed). Moved to the
   next round.

#4 Fix the stall after an attempt ends, from round 9's logcat: still there on the
Quest 3. Every results card gave one hitch of 17-20 stale frames in a row (about
0.25 s), and loop passes, which save a file but show no card, gave none. From the
attempt ending to the card showing took 150-200 ms each time: `ResultsCard.LoadPrevious`
read all 146 attempt files on the main thread. Round 8's "2 s later" was the 1 s
VrApi buckets lagging. Frame rate otherwise: 72 when idle, 66-71 while playing
(development build).

## Batch H on the Quest 3 (2026-11-21): round 9 above

All tested together on `batchH-test` (never merged itself). Milestones:
`Milestones/2026-11-21-batchH/`. Merge through PRs once round 9 passes, in this order:
`batchH-controller-setup`, `batchH-snap-glow`, `batchH-hand-misses` (Closes #6),
`batchH-readme` (Closes #7, only after Ryan has read it), `batchH-notes`.

- `batchH-controller-setup`: a hand calibration puts both ends at their average height
  (`HandSpan.KeepLevel`; round 8's touches would have come out level instead of 14 mm
  tilted). Settings says "Calibrate", and the prompts ask for the right controller's
  tip first, with a finger press as the backup. The Middle C fix is controller only.
- `batchH-snap-glow`: no more bars. A held panel's own glass edges glow where it
  snapped (`_EdgeGlow` in `LiquidGlass.shader`, `SnapGlow` for which edges and how
  bright): a flash, then a soft glow, fading out when the snap or the panel is let go.
  Only the outer Panel glass glows, and only its outside edges.
- `batchH-hand-misses` (#6): every judged note and wrong note in the attempt file says
  its hand. A both-hands attempt shows "left hand" and "right hand" accuracy in place of
  the best streak, and when one hand is under 75%, at least 15 points behind the other
  and has 3 or more mistakes, the suggestion is "Left hand: 10 of 11 mistakes" with a
  "Left hand alone" button, ahead of any weak bar. Preview pictures in the milestone
  folder.
- `batchH-readme` (#7): the README rewritten for judges: what it is and why, using
  Ryan's headset or installing on their own Quest 3 (developer mode needs a verified
  Meta developer account, 18 or older), calibrating, playing, and fixes.

#4 Fix the stall after an attempt ends, from round 8's logcat (a development build):
about 2 s after every one of the 4 results cards, one hitch of 11-14 stale frames in a
row (150-190 ms), the frame rate 58-62 for that second. Worse than #4's 4-6 frames.
Round 9's release build decides whether it is fixed. Not yet known why; the card reads
all 101 attempt files when it opens, but the hitch comes 2 s later.

## Round 8 and what comes next (2026-11-21)

Round 8 (Batch G's last round): 4 of 5 passed. The metronome at 85 ms felt on the beat
with eyes closed, and each click landed with its line at 100%. Letting go of a moving
panel kept it about where it was. The brighter snap bars are easy to see now, but Ryan
doesn't think they look good. Hand calibration failed: it needed about 12 mm of nudging
(4 mm sideways, 10 mm down, 6 mm away), and the depth swung from +10 to -7 mm while
Ryan tried to fix a tilt. The piano looked tilted, left end about 12 mm higher than the
right. Logs in `Milestones/2026-11-14-batchG/big-round8/`.

The tilt is a bug: the fingertip pressed A0 14 mm higher than C8, and `HandSpan` takes
the turn and width off a hand calibration but not the height difference, so the saved
piano was 7.3 mm up at one end and 7.3 mm down at the other. Over five hand calibrations
the two ends came out 7 to 20 mm apart in height, either way round; the controller's
came out level. Round 7 needed 7.7 mm up, round 8 about 10 mm down: not a steady offset,
so the learned average can't remove it.

Decisions (Ryan agreed 2026-11-21):
- The controller tip is the normal way to calibrate. Hand calibration stays as a
  backup, with both ends at the same height. The hand Middle C fix goes (it moved the
  keys 12-19 mm by itself), and the 8-touch idea is dropped.
- The snap bars become a glow on the glass's own edge.
- Batch G merged into `main` today, in the order below.
- No Quest 2 branch: `quest2` stays in the manifest, nothing is tested for it.
- Liquid Glass polish for the Quest 3 waits for the first testers and a release
  build frame rate reading.
- The twelve weeks were never a hard date; Ryan now has about 14 hours a week.
- #4 Fix the stall after an attempt ends: Ryan never noticed it. Round 9's log decides
  whether it is still there on the Quest 3; fix it only if so.

Batch H, one branch each, then round 9: `batchH-controller-setup`,
`batchH-snap-glow`, `batchH-hand-misses` (#6), `batchH-readme` (#7, Ryan reads it
before it is merged).

## Batch G big rounds on the Quest 3 (2026-11-14 to 2026-11-21): passed round 8, merged

All tested together on `batchG-test` (a merge of the branches below, never merged
itself). Milestones: `Milestones/2026-11-14-batchG/` (APKs, checklists, logs, videos,
one folder per round). Merge through PRs once round 8 passes, in this order:
`dev-checklist-panel`, `batchG-launch-position` (Closes #17), `both-hands` (Closes #11),
`hand-menus` (Closes #5), `overlay-fade`, `wait-chords`, `metronome-retune` (#16),
`batchG-notes` (these notes).

- `dev-checklist-panel`: the headset checklist panel and recording mode, and since
  2026-11-20 every dev build log also saved to `files/logs/` on the headset (an OS
  update restart shrank logcat and lost round 6's log).
- `batchG-launch-position`: ask the player to recenter at launch until the keys line
  up (#17). Its pass marks aren't in the saved logs: confirm it before merging.
- `both-hands`: Both in the song picker, each hand's notes in its own colour (#11).
  Wait chords with Both passed in round 5; confirm the rest before merging.
- `hand-menus` (#5): no controllers needed. Fingertip poke on Liquid Glass buttons,
  the song panel and Settings, hand calibration by pressing A0 and C8, pinching
  panels to move and tilt them. Round 7 (2026-11-21) passed: holding by the gap
  between thumb and index tips (the Quest's own pinch signal blinked off and dropped
  panels), following the wrist, putting the panel back where it was as the fingers
  opened, moving panels with the controller ray and trigger, Settings keeping its
  spot. After round 7: the let-go rewind went from 0.3 s to 0.15 s (it jumped back up
  to 166 mm), and the snap bars were made brighter. Snapping needs 2.5 degrees now.
- `overlay-fade`: keys fade in as their note comes, bigger note names. Passed in round 5.
- `wait-chords`: wait mode chords need every key down together. Passed in round 5.
- `metronome-retune`: see below.

Hand calibration: holding the key worked (the fingertip stays within 4-6 mm over the
quarter second it is read), but each calibration still needs about 8 mm of nudging,
mostly up and down (round 7: +7.7 mm up). Round 5 needed 6-17 mm. The learned offset is
now the average of the last 4. Not yet under the 5 mm goal; the open question for Ryan
is making the controller tip the normal way to set up, and trying an 8-touch version.

Metronome (#16): the right latency keeps moving. 240 ms (2026-11-14 videos), 190
(2026-11-15 video), then a 2026-11-20 video said the click was 89 ms late and it was set
to 280. That was wrong the other way: on 2026-11-21 Ryan played Twinkle at 50% five
times with his eyes closed, going only by the click, and pressed 197 ms before the beat
(134 presses, sd 39), so it is now 85. Use that eyes-closed test from now on, not phone
videos. Horizon OS v210 arrived in between (2026-11-19); its log shows a new spatial
audio step for apps.

## Metronome on the Quest 3 (#16, `batchG-metronome-q3`, 2026-11-14): passed

Two fixes. The schedule only looked 300 ms ahead, so once the latency was over 300
ms every click came into view too late and the metronome went silent; it now looks
ahead by the latency too (a test covers 310 ms). And the latency is now 240 ms,
measured the way the Quest 2's was: every beat, the moment its line reaches the key
line, from one pixel column of every frame (`Tools/metronome-video/`). Two videos
the same day said 238 and 248 ms. The first tries, by eye from contact sheets of
3 beats, said 310 and then 200: too coarse. The check at 240 ms, six beats while
the phone was still: -9, +1, +3, +7, 0 and -4 ms.

## Quest 3 round 1 (2026-11-13)

A development build of `main` right after the Quest 3 move. The black background
passed (no blue tint), every Touch Plus button worked, and the Minuet scored 82.5%
then 89.3%. During songs 91% of `VrApi FPS=` readings were 70-73, with two short
dips to about 60, on a development build. Calibration results are in
`docs/anchored-calibration-status.md`: the Middle C fix undoes the calibration
bias (#15), and the keys still start a piano width to the right at launch (#17).

**Metronome (#16):** with the same 140 ms setting the click is about 170 ms late on
the Quest 3 (5 beats by eye from a 60 fps phone video: 130 to 195 ms), where the
Quest 2 was 17 ms early. The Quest 3 needs about 310 ms. Evidence is in
`Milestones/2026-11-13-quest3-round1/`.

## Moved to Quest 3 (`move-to-quest-3`, 2026-11-13)

Ryan got a Meta Quest 3 and the usability study will use it, so Quest 3 is the
target now and Quest 2 isn't. The app keeps its name. `quest2` stays in the
manifest's supported devices. Calibration results so far were measured on the
Quest 2 and need a retest on the Quest 3. The performance budget stays the same
until it is measured on a Quest 3.

## MIDI songs (`midi-loading`, built 2026-11-08)

Built from `SPEC.md`. At the desk: 727 EditMode tests pass (578 before), and
`[SongCheck] PASS` covers all 7 steps in batchmode Play Mode. The song check
caught one real bug: the results card comes up while the last note is still
sounding, so the clock still counted as playing and the picker closed itself.
The Songs button now stops the clock.

To run the song check with the editor closed, use the batchmode test command in
`CLAUDE.md` with `-executeMethod PianoGlass.EditorTools.SongCheckRunner.RunHeadless`
in place of the test arguments. Leave off `-quit`: it exits by itself with 0 or 1.

Headset round, 2026-11-08, passed. Ryan checked the controller ray on the picker,
the picker's spot, the outline notes, the hand colours, Ode to Joy right hand,
Minuet left hand with wait mode, both study passages at 50%, `adb push` of an own
song, and all three files in MuseScore, including Minuet bars 25 and 26.
`Android/data` shows up over USB once file access is allowed in the headset.

72 fps was not measured on a release build. Ryan played it on the development
build and it felt smooth. That build logged about 68 fps on average with a low of
52 during the stretch the Minuet was picked, and development builds run slower.
Read `VrApi FPS=` on a release build at the next round.

Known problem, not from this work: at launch the keys start about a piano width
to the right and a little toward the player, until a recenter. Not fixed yet.
It gets its own branch.

## Current state and what is next

Working and proven on device: MIDI input end to end, 88-key overlay registered
on the real piano to under half a percent of correct, calibration persisted with
runtime fine-adjust, controller-tip calibration (1.58 mm RMS), and — in
development builds — anchored calibration that survives relaunch, recenter and
reboot (Phase 4, 2026-10-21), with a Verifying step and a Middle C one-point
fix (Phase 5, 2026-10-26). See `docs/anchored-calibration-status.md`.

Also working: the falling-note highway (8 mm gap so repeated notes read as
two), and — merged into main 2026-10-29 after a headset retest with the
filtered latency reading — scoring and display-latency compensation:

- **Scoring** (`Scripts/Scoring/`): `ScoringSession` (pure, tested) judges each
  press PERFECT/GREAT/GOOD/MISS at 40/80/150 real ms, names wrong pitches,
  keeps per-bar stats; `ScoreKeeper` feeds it MIDI presses timed from the
  bridge's own timestamps (`MidiInput.ToRealtime`), shows results on the
  panel and writes every attempt to
  `/sdcard/Android/data/com.ryanabourjeili.pianoglass/files/attempts/*.json`.
  Pull with `adb pull <that path>/. <dir>`; `[Score]` lines in logcat.
- **Display latency**: `SongClock.DisplaySongTime` = SongTime + display
  latency × tempo. Everything *drawn* uses it; *judging* uses `SongTime`.
  `OvrDisplayLatency` feeds it from OVRPlugin's private
  `GetPredictedDisplayTime()` (via reflection — it is not public in SDK 205),
  falling back to `XRDisplaySubsystem.TryGetMotionToPhoton`. Raw per-frame
  readings are noisy (15–44 ms, some 0, once −253 s), so they go through
  `DisplayLatencyFilter` (`Scripts/Song/`, pure, tested): readings outside
  (2 ms, 100 ms] are rejected and the last good value held; the rest are
  smoothed with a ~1 s time constant. `SongClock`'s clamp stays as a backstop.
- **Latency calibration is a system measurement, never the player's mean
  error** — a mean error would absorb the player's own rushing/dragging, which
  is feedback to show them. `ScoreKeeper.inputOffsetMs` stays 0 until measured
  on hardware (240 fps phone video: key down → virtual key lights).

First device data (7 attempts of Twinkle, 2026-10-29): 0 wrong pitches;
pooled mean error −7 ms (compensation looks right), spread ~40 ms, so ~⅔
PERFECT and ~90% accuracy is just that spread. Per-attempt mean drifts −28 to
+11 ms — no audible beat to lock onto. Rushing in bars 3 (−37 ms) and 7
(−18 ms).

**Highway grid (Phase 1, F16/F17): merged 2026-11-03** after four headset
rounds. The highway now leans back 60° (`NoteHighway.tiltDegrees = -60`,
set by `SceneSetup`) and starts 5 mm behind the keys (`depthOffset`; 20 mm
until the key depth was measured, then 15 mm, then 5 mm on 2026-11-03 once
FullOverlay photos showed no real key ends behind the virtual ones).
`HighwayGrid` draws, on exactly `NoteHighway.PlaneAxes()`: one thin lane line
per octave (each C's left edge, full keyboard width), faint beat lines, bar
lines brighter but not thicker, a dark bar-number tag left of the lowest key,
and a dark hit line on the runway side of the key line only.
`PianoGlass/Scene/Configure Highway Grid` destroys and re-adds the component
so code defaults are the source of truth, not stale serialized values.
**Headset photos:** Quest 2 captures never include passthrough, so the
grid is judged from phone photos taken through the lens.

**Key dimensions: merged 2026-11-03** (branch `black-key-geometry`, fronts,
lengths and sideways positions confirmed on the headset). Measured on Ryan's
piano: white key 147.64 mm, black key 94.45 mm long, black front 52.5 mm
behind the white front -- constants in `PianoKeyLayout`, absolute rather than
fractions of white depth. Black keys sit off-centre by the equal-slot model
(C-E top split in five, F-B in seven): C♯ −2.4 mm, D♯ +2.4, F♯ −3.4, G♯ 0,
A♯ +3.4. White key depth is a property of the piano, set in the scene by
`PianoGlass/Scene/Configure Key Dimensions`; neither calibration file
overrides it on load any more (`AnchoredCalibrationSession.ConfiguredWhiteKeyDepth`),
because every file saved before held the unmeasured 145 mm.

**Outcome colours (Phase 1, F19/F20): merged 2026-11-03** (branch
`phase1-outcome-colours`, three headset rounds). A hit slab fades to mint
`#3DDC97` over 120 ms; a missed one to slate `#5A636E`; a restart puts every
slab back to blue. A wrong or extra press turns its key bright coral
`#FF6B5B` at once, a dimmer steady coral while held -- **never green**, which
read as "that was fine" -- and on release fades out *as coral* over 300 ms
(blends to the idle colour only in FullOverlay/Translucent, where a key is
always drawn). All values in `OutcomeTint` (`Scripts/Song/`, pure, tested);
`ScoreKeeper` forwards `NoteJudged` / `WrongNotePlayed` / `AttemptReset`, and
`NoteHighway` and `PianoKeyHighlighter` only listen. Same branch: lit keys in
ActiveKeysOnly draw at 55% opacity on the translucent material so hands show
through. **Deliberately provisional:** colours, timings and alphas are to be
revisited after more people have tried them.

**Next, in order:**

Follow the four-phase build order in `docs/feature-evaluation.md` (Part 3):

1. **Highway looks finished**: ~~grid~~ (done); ~~hit/miss/wrong colours~~
   (done); ~~note names (F14)~~ (done, Batch A).
2. **Results, tempo, practice**: ~~tempo ±5%~~, ~~attempt schema v2~~ (both
   done, Batch A), ~~results card with bar heat strip~~, ~~metronome~~ (both
   done, Batch B), ~~loop worst bar~~, ~~auto-tempo~~, ~~wait mode~~, ~~memory fade~~ (all done,
   Batch C).
3. **Real songs**: MIDI file loading, song picker, hand colours, one-hand
   practice, a free public-domain starter library, per-song history.
4. **Hand-tracked UI**: hand-tracking spike, settings model, one panel
   combining the dock and in-song controls.

Personal bests / XP / achievements come after that. Multiplayer is much later,
if ever.

---

## Batches (decided 2026-11-03)

Features now ship in **batches**: several per headset round instead of one.
The last features each drew one or two pieces of feedback and no bugs, and
the bottleneck is the 11–13 min build and the single headset, not writing
code. When Ryan says "do Batch A" (or B, C), follow this section.

### How a batch runs

1. **One branch per feature**, each started from the previous feature's
   branch when they touch the same files (`SongClock`, `SongTransport`,
   `ScoreKeeper`, `NoteHighway`), otherwise from `main`. Name them
   `batchA-<feature>`. Same commit rules as always: real logical steps
   (pure maths + tests, component, SceneSetup wiring, docs), each compiles,
   push after each.
2. **Do not parallelise with subagents or worktrees.** Every test run,
   SceneSetup run and build needs exclusive use of `Library/`; extra
   worktrees each need a full reimport. Write the features back to back.
3. **Run the EditMode tests after each feature** (headless command in the
   memory file / `adb kill-server` first).
4. **One integration branch for the build**: `batchA-test`, made by merging
   every feature branch of the batch. It is **never merged into main**. One
   development build of it, one install, one headset session.
5. **One combined checklist** for Ryan, grouped by feature, saying exactly
   what to look at and what "pass" means.
6. **Merge each passing feature branch into main separately** (in dependency
   order), then record the results in this file and
   `docs/feature-evaluation.md`. A feature that needs changes stays on its
   branch and goes into the next batch's round; it does not block the rest.
7. Tuning feedback from a round (colours, sizes, timings) becomes a small
   branch in the next batch.

Build housekeeping: an interrupted or failed build can leave
`ProjectSettings.asset` with an extra `preloadedAssets` entry and
`Assets/StreamingAssets/`, `Assets/Resources/PerformanceTestRun*` behind.
They are build-time leftovers: revert/delete them (keep the tracked
`Assets/StreamingAssets.meta`). A `clang++ ... failed due to signal`
(0xC0000005) during IL2CPP is a toolchain crash, not our code: retry once.

### Batch A — independent, mostly different files

**Done: all five passed one headset round and were merged into main on
2026-11-03** (branches `batchA-fastbuild`, `-notenames`, `-calibux`,
`-schema2`, `-tempo`). Changes from the plan, all agreed with Ryan:
- The schema version stays in the existing `schema` field (now 2)
  instead of a new `schemaVersion`: v1 files store `"schema": 1`, so
  they can be told apart, and `AttemptRecord.Parse` gives them the v1
  defaults (continuous, no loop, both hands, no metronome).
- Changing tempo while paused part-way keeps the song where it is. The
  attempt records the **slowest** tempo it was played at
  (`ScoringSession.LowestTempo`).
- Pressing A while the song is already playing starts an attempt that
  scores only the notes still ahead (`scoreNotesFrom`). An attempt that
  is running when Verifying begins (a Middle C fix mid-song) is saved
  as abandoned.
- A nudge clears a refused Middle C warning rather than recomputing it.
- `build.ps1` now runs `adb kill-server` first and waits for Unity
  alone (`WaitForExit`), not its lingering adb child.

1. **Faster development builds** (tooling, do first). In
   `Assets/Editor/BuildScript.cs`, for **development builds only**:
   IL2CPP code generation "Faster (smaller) builds"
   (`PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android,
   Il2CppCodeGeneration.OptimizeSize)`) and C++ compiler configuration
   `Debug` (`PlayerSettings.SetIl2CppCompilerConfiguration`). Set them for
   the build and **restore the previous values afterwards** so release builds
   and `ProjectSettings.asset` are untouched. Time one build before (the
   baseline is 690–810 s) and after; record both here. Check on the headset
   that it still holds 72 Hz.
   **Measured 2026-11-03:** before 690–810 s (release IL2CPP settings);
   after, a development build of `batchA-test` took **166 s** wall clock
   (Unity's own report 149 s), and **92 s** for the rebuild after a small
   script change. Holds 72 Hz on the headset (passed 2026-11-03).
2. **Note names on slabs (F14).** Pure helper (pitch → "C", "F♯"; whether a
   slab is tall enough for its label) with tests. In `NoteHighway`, one 3D
   TextMeshPro label per slab near its bottom, on `PlaneAxes()`; font
   material assigned by `SceneSetup`, never `Shader.Find`. No finger numbers.
   One label per slab is fine for Twinkle; pool them when MIDI loading (F38)
   arrives. Check the font has the ♯ glyph; fall back to "#" if not.
   Headset: legible at playing distance.
3. **Two calibration UX fixes** (from the grid tests): every note scores
   MISS while the flow is still in Verifying (until A) — `ScoreKeeper` should
   not start or advance an attempt while `calibration.AwaitingConfirmation`
   (and the slabs then don't go slate); and a thumbstick nudge does not
   re-run the Middle C check, leaving a stale "Middle C is N mm off" warning
   — clear or recompute it when the nudge changes. Anchored-calibration
   behaviour goes in Core with a test first.
4. **Tempo ±5% (F26)**, **25–200%** (Ryan, 2026-11-03; was 50–100%). **Control: a piano chord** (Ryan's choice,
   2026-11-03): **hold A0 (MIDI 21) and press B0 (23) for −5%, C1 (24) for
   +5%**, modelled on the existing A0 + A♯0 restart chord in
   `SongTransport`. Only acts while the song is stopped or paused (each
   attempt records one tempo); ignored while playing. Pure stepping/clamping
   rule with tests; `SongTransport` applies it to `SongClock.TempoMultiplier`;
   the status panel **always** shows the tempo ("Tempo 85%"), not only
   after a change; the value persists in PlayerPrefs. Above 100% the notes
   give less warning (3 s of song time is 1.5 s real at 200%) and judging
   windows stay in real ms, so nothing else needs changing. A0 alone
   must not trigger anything, and A0 + A♯0 must still restart.
5. **Attempt schema v2.** Nothing visible. Add in one change:
   `schemaVersion: 2`, `mode` ("continuous" / "wait"), `loopFromBar` /
   `loopToBar` (−1 = no loop), `hand` ("both"), `metronome` (bool). Tests
   that the existing v1 attempt files still load with sensible defaults.

### Batch B — needs nothing from A except tempo (for the card)

1. **Liquid Glass shader + shared colour tokens.** Hand-written URP unlit
   transparent shader like `HighwayGrid.shader`: SDF rounded corners, tint,
   rim brightest along the top, Fresnel sheen from the view angle. A
   ScriptableObject token asset (glass tint/alpha/rim/radius, text
   `#E9EEF2` / `#8A96A3`, the outcome colours from `OutcomeTint`). Material
   created and assigned in `SceneSetup`. Try it first on the status panel.
   Headset: readable over a bright window and a dark wall; 72 Hz.
   **Typeface: Outfit** (Ryan, 2026-11-04) on every glass surface; note names on the slabs keep LiberationSans. `Assets/Editor/GlassFont.cs` builds static Regular and Bold atlases from the TTFs in `Assets/UI/Fonts`, fixed instances of the variable font (its default is Thin, all Unity would draw). Outfit has no ♯ ▲ ▼, so those come from LiberationSans through the fallback table.
2. **Results card (F30) + bar heat strip (F32)**, built in that glass. A pure
   tested summary from the attempt record: headline accuracy, verdict,
   change vs the last attempt **at the same tempo and mode** (read from the
   attempts folder), timing as "▼ 37 ms late" (▲/▼ + ms, never colour
   alone), wrong-note count, one cell per bar on the score ramp with the
   worst bar outlined. World-space canvas registered on the keyboard
   (`CanvasCalibrationFollower`), built by `SceneSetup`; shows when an
   attempt ends, hides on play.
3. **Metronome (F27).** First measure the headset's audio output latency
   (phone video/audio: click vs key light). Then schedule clicks on
   `AudioSettings.dspTime` with `AudioSource.PlayScheduled`, from the
   `BeatGrid` beat times minus that latency; accent the first beat of each
   bar. **It clicks during the 3 s lead-in too** (Ryan, 2026-11-03 — this is
   the count-in coming back, by request). On/off toggle, recorded as
   `metronome` in the attempt. **Toggle: hold A0, press C♯1 (MIDI 25)**
   (Ryan, 2026-11-03), only while stopped or paused, saved in PlayerPrefs.
   Output latency (`SceneSetup.MetronomeOutputLatencyMs`) is 140 ms, measured
   on video: clicks against bar lines reaching the key line.

### Batch B status: merged into main 2026-11-05

All of Batch B, the results redesign and the first-press freeze fix passed on
the headset and were merged, in order: `batchB-devbuild`, `batchB-installfix`,
`batchB-glass`, `batchB-results`, `batchB-metronome`, `batchB-outfit`,
`results-redesign`, `first-play-hitch`. `batchB-test` stays unmerged. 451
EditMode tests pass.

- **Results redesign:** card, details panel, ray buttons, card and status panel
  taking turns all passed.
- **First-press freeze:** the longest frame after the first press of play went
  from 390 ms to 28 ms with the `ScoreKeeper` fix. The highway warm-up is gone
  and stays gone: on two fresh launches the longest stall near that press was
  4-5 frames (55-70 ms), about what a development build does mid-song, and Ryan
  saw it as smooth.
- **Release frame rate: 72 fps during songs** (two plays of Twinkle at 90% with
  the metronome on, about 80 s: every second 72/72, where the development build
  runs about 69). GPU about 45%, CPU and GPU both at level 2, 38 °C. A release
  build has anchored calibration off, so measure again if that ever ships.
- **Liquid Glass and Outfit:** Ryan's yes.
- **Metronome:** the 140 ms output latency holds. A 60 fps video of 13 lines
  reaching the key line had the click 17 ms early on average (sd 9; accented
  bars 18 ms early). The phone's own audio/video offset is known only to within
  about 33 ms, so no change. Clicks and lines drift about 13 ms apart over 7 s in
  that video, whose audio and video tracks differ in length by 19 ms, so it may be
  the recording; check it again on a long song once MIDI loading (F38) exists.

Later, not urgent: one stall of 55-85 ms (4-6 stale frames) 1-2 s after each
attempt ends, while the results card is up.

Older commits keep their Co-Authored-By lines: Ryan decided on 2026-11-05 not to
rewrite history. New commits leave them out.

### Batch C status: merged into main 2026-11-05

Third headset round: fade passed in loops and on whole songs and was merged
(`batchC-fade`, `fade-song`). 68.0-68.7 fps during loops with hands tracked,
against 68.7-70.4 before, and Ryan felt no difference.

Second headset round: `loop-weak-bar` and `calib-recover` passed and were merged.

First headset round: loop, auto-tempo and wait mode passed and were merged into
main, in that order (`batchC-loop`, `batchC-autotempo`, `batchC-wait`). 36
attempts over ten minutes, mean 69.7 fps in the development build, no exceptions
from our code. `batchC-test` is the build and is never merged.

Decided while building, all confirmed by Ryan unless a branch changes it:

- **Starting and leaving a loop.** The results card's button starts it; left Y
  or the A0 + A♯0 chord leaves it, back to the full song. No results card
  between passes (it would cover the next one); the status panel shows the pass
  and how the last one went.
- **The card's range is the weak bar, plus a neighbour only if it was under 90%**
  (Ryan, 2026-11-05: why practise a bar already played well?). Bar 3 weak with
  good bars around it gives "Loop bar 3"; at most one bar either side. This
  replaces the plan's plain ±1. The count-in leads into the bar. Grouped pills on
  long songs keep the 4-bar phrase rule.
- **One bar of count-in** on every pass. A wrap keeps the frame's overshoot.
  Notes, due keys, grid lines and clicks all stop at the loop's end.
- **A pass nobody played in is not saved** and does not change the tempo.
- **Auto-tempo is always on in a loop and is not saved:** leaving the loop goes
  back to the tempo the player chose. It changes at the wrap, not at the last note.
- **Wait mode:** hold A0, press D1. Only the next note or chord is accepted,
  however early; a chord's keys may come in any order and need not be held
  together. Any other key is wrong and names what is awaited. Accuracy is right
  keys out of all keys. Schema 4 adds `correct`. The metronome pauses during a
  hold. Auto-tempo does nothing on a wait-mode pass.
- **Memory fade:** hold A0, press D♯1. Off by default and saved. On a whole song
  the ladder moves once per finished play-through and is saved per song, so a
  memorised song stays faint (Ryan asked for whole songs, the saving is Claude's
  call, 2026-11-05); an abandoned play-through does not move it. Every new loop
  has its own ladder, starting fully visible, and leaves the song's alone. The opacity is a ceiling on anything showing the note: slab, name and
  due key fade together, and the panel stops naming a note at a glimpse. The key's own
  coral on a wrong press is not faded, nor is a key the player holds.
- **The fade ladder (Ryan's steps and request, Claude's system, 2026-11-05):**
  100, 60, 30, 15, then a glimpse (15% for 0.6 s when a note appears, gone 0.5 s
  later), so notes always show at least briefly. It moves by keys right, not
  timing: 90%+ one step fainter, 70-89% stays, 40-69% one step back, under 40%
  two steps back. Three mistakes in a row, or 5 s held at a note in
  wait mode, shows notes one step clearer for the rest of the pass, and a pass
  that needed help cannot go fainter. Tempo and fade never change together: tempo
  rises only at a glimpse and falls only at 100%. Values are in `MemoryFade`.
- **Fade in wait mode (Ryan's problem and flash, Claude's measure, 2026-11-05):**
  right keys say nothing without a clock, since every key can be tried. So a stop
  counts only if it was right first time and never had to be shown (`WaitRecall`),
  and the same ladder reads that share ("3 of 4 from memory"). At a glimpse, a
  wrong key flashes just that note on the highway, and 2.5 s held brings it back at
  15% until it is played (Ryan, 2026-11-06); both fade in over 0.2 s, and the rest
  of the pass stays hidden. Other steps keep three mistakes or 5 s. Accuracy and
  rank on the card are unchanged.
- **A pass with no key pressed moves nothing** (Ryan, 2026-11-06): the player has
  most likely walked away.

### Batch D (2026-11-05): four merged, second round next

Merged after one headset round: `attempt-empty` (confirming the keys after a song
ended saved a 0% attempt), `fade-song` (whole-song fade, saved per song), `pick-bars`
(tap the results card's pills to choose a loop), `calib-bias` (see the status doc).
`batchD-test` and `batchE-test` were builds; neither is ever merged.

`fade-wait` passed and was merged. `batchF-test` was a build, not merged.

Merged 2026-11-07 after the `batchF-test` round: `fade-reveal` (at a glimpse, a note
brought back fades in and stays until played, and a pass with no key pressed moves
nothing; both Ryan's) and `middle-c-small` (a Middle C touch on keys already right
made them worse).

Next round, each on its own branch:
- `return-settle` (holds `anchor-trio`): no check after time away unless the anchor
  moves, and nudges before the headset comes off count as the calibration bias. The
  bias did not land the keys where they were left (status doc, fifth round), and a
  20+ minute return has not been run.
- `press-probe`: still measuring. Nothing visible changes.

The last two only measure. Ryan would rather not use a marked controller spot on
the piano (idea 4 in the status doc), so that is kept for if nothing else works.

### Batch C — all build on the loop

1. **Loop worst bar ± 1 (F33).** Pure tested range rule from the worst bar,
   clamped to the song. `SongClock` jumps back to just before the range when
   it passes the end. `ScoreKeeper` today treats any backwards jump as a
   restart (abandoned); a loop wrap must instead save that pass as its own
   attempt with `loopFromBar`/`loopToBar`, judging only notes in the range.
   Slabs already reset on `AttemptReset`.
2. **Auto-tempo in the loop (F35).** Pure tested rule, shown on screen: after
   a pass, accuracy ≥ 90% → +5% (up to 100%: the goal is full speed, so
   auto-tempo never goes past it even though manual tempo can), < 70% → −5%
   (down to 25%), else hold.
3. **Wait mode (F22).** Pure tested gate: the clock holds at the next note
   until every pitch of it (chords included) is pressed. Pitch-only judging,
   no PERFECT/GREAT; attempt `mode: "wait"`, never compared with continuous
   attempts.
4. **Memory fade (F36).** Pure tested opacity (a ladder, see the status above);
   needs a transparent slab material assigned in `SceneSetup`.
   **A faded note still turns mint/slate once judged, at the opacity it already
   had (Ryan, 2026-11-05):** the outcome changes its colour only, never its
   opacity. A half-faded note shows half-visible mint or slate; a note whose
   glimpse has ended stays hidden.

After Batch C, Phase 3 starts with MIDI file loading (F38).

The beat-lines branch was dropped on 2026-10-30 because of how the lines
looked, not because of the idea. The grid is back in phase 1, and it must
look **exactly like the reference video**, nothing like that branch. The
visual target is written down in `docs/feature-evaluation.md` ("Highway grid:
visual target"). Only its timing maths (`BeatGrid.cs` and its tests, tag
`beat-lines-archive`) may be reused, and only if it helps.

Open, not urgent: measure the leftover input offset (video test above); tune
the 40/80/150 ms windows from more attempts; maybe a faster highway (0.5 m over
2 s instead of 3 s) compared by spread; rewrite this file's scope into
Now / Next / Later tiers (waiting on whether the 12-week timeline is a hard
deadline); `DeviceChecklist` step 4 never advances on device (dev tool only);
measure the seated vertical overlay error (`docs/anchored-calibration-status.md`).
The two calibration UX issues from the grid tests (stale Middle C warning
after a nudge; MISS while in Verifying) are scheduled in Batch A.

The song clock must stay a `double` of seconds with a tempo multiplier, and
note positions must derive from `(noteTime − songTime)`, never from frame
counts. Scoring is the study instrument: every attempt is written to JSON.
