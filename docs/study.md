# Usability study and study mode

The study has IRB approval (2026-12-01). The paperwork (consent, packet,
surveys, session script, log sheet, flyer) is in `..\Docs\Study Packet\`,
outside the repo on purpose: the forms carry names. Data in the repo and on
the headset uses participant codes only: P1 to P8, and P9 for Ryan's dry run.

8 people, not 5 (decided 2026-12-11): with 8, each of the 4 orders below runs
exactly twice, and the two versions can be compared with a Wilcoxon
signed-rank test (with 5 it can never reach p < 0.05, even if everyone
improves more with one version).

Study mode (#47) was built on 2026-12-09 on the `study-mode` branch.

## The rules (decided 2026-12-01)

- **Two versions, each with its own song.** Full Feedback and Display-Only;
  Ode to Joy and the Minuet in G, bars 1-8, at **75% (90 BPM)**.
- **Order** (version and song alternate). Code `P(n)` uses row `(n-1) % 4`,
  so P5 to P8 repeat P1 to P4 and P9 (the dry run) is P1's order:

  | Code | Block 1 | Block 2 |
  |---|---|---|
  | P1, P5, P9 | Full Feedback, Ode to Joy | Display-Only, Minuet in G |
  | P2, P6 | Display-Only, Ode to Joy | Full Feedback, Minuet in G |
  | P3, P7 | Full Feedback, Minuet in G | Display-Only, Ode to Joy |
  | P4, P8 | Display-Only, Minuet in G | Full Feedback, Ode to Joy |

- **Hands:** Ryan decides for each person (guide: both hands for "more than 3
  years"). Right after block 1's baseline he may move someone to both hands:
  the baseline is played again with both, and the right-hand one is kept,
  marked "placement". Both-hands passages aren't matched (Ode 40 notes,
  Minuet 50), so compare percentages and ms, not counts.
- **Each block:** Middle C check (3 controller-tip touches), 1 baseline,
  10 minutes of practice (the run going at 10:00 finishes and counts), then
  2 final runs.
- **Full Feedback** is the whole real app for practice, except the tempo and
  the passage, which are locked.
- **Display-Only** is the same app with every reaction to the playing off.
  Its feedback controls are greyed out with "set for this study".
- **Baseline and final runs** look like Display-Only in both versions, and
  the player can't start, pause or restart them.
- **15-minute headset time** is a comfort guide, not a hard stop.
- **Code freeze** from P1 to P8: version 0.3.0, tag `v0.3.0`.

## How study mode runs a session

Ryan holds the left controller; participants play with their hands. Open the
study panel with **left grip + left stick click**, pick the code and hands,
press **Start session**. The panel closes so it never covers the notes.

| Step | What the player sees | Ryan |
|---|---|---|
| Middle C check | "Checking that the keys line up" | Touch Middle C's front edge with the right controller tip, pull the right trigger, 3 times (each buzzes). Measures only, moves nothing |
| Baseline | the passage, no feedback | grip + X starts it; "Run done" when it ends |
| Practice | Full: the real app, wait mode on. Display-Only: notes fall, nothing reacts | grip + X opens it, stopped at the top; the player starts it. The app times 10 minutes |
| Time up | "Time's up: finish this run", then "Practice time is up" | nothing; the app stops the song after that run |
| Final runs 1, 2 | the passage, no feedback | grip + X starts each |
| Block done | "This part is done" | grip + X goes to block 2's check |
| Done | "All done. Thank you!" | panel, End session |

- Set the left controller down between presses: the headset tracks hands or
  controllers, not both, and the participant needs hand tracking to press
  the song panel in practice. Picking it up switches to controllers first,
  so hold the combo until it buzzes (up to about 1.5 s).
- Left grip + X (held ½ s): next step. One buzz = done, two = not now (a run
  hasn't finished, or practice still has time).
- Left grip + Y (held ½ s): redo this step (the check's 3 touches, or a test
  run, counted as a new try).
- Left grip + X held 3 s in practice: end practice early (dry runs).
- Stop study on the panel, pressed twice: stops and puts everything back.

While a session runs, the left controller's own jobs (display mode, restart,
recalibrate, nudge, passthrough, tip calibration) are off, and so are the
development grip combos. To fix the keys, stop the session, calibrate, and
start again with the same code: the CSV files are added to, never wiped.
Stopped in block 2, the panel's "Start at" is already on Block 2, so block 1
is not played again; the events file says where each start began.

What the session sets, and puts back when it stops: the song, tempo 75%,
wait mode, memory fade off, metronome off, note colours (the first preset for
everyone), what shows while playing (accuracy and combo), and the menu glass.
Settings opens only during practice, with the Keys tab and "Keys light up"
locked, and what shows while playing locked in Display-Only. The song list,
tempo and fade are greyed for the whole session.

## The data

Every attempt is still saved as JSON in `files/attempts/` (schema 5 adds
participant, block, condition, runType, runNo). Study mode also writes
`files/study/`:

- `P3-runs.csv`: one row per run (baseline, placement, practice, final).
  `keys_right_percent` and `mean_abs_error_ms` are the main numbers.
- `P3-notes.csv`: one row per note and per wrong or extra key.
- `P3-calibration.csv`: each Middle C touch in mm (x right, y up, z toward
  the player), and whether it is within one key (23 mm) sideways (goal G2).
- `P3-events.csv`: steps, presses, refused presses, the piano popup, and
  buttons a participant tried that were locked.

After each session:

```powershell
adb pull /sdcard/Android/data/com.ryanabourjeili.pianoglass/files/study
adb pull /sdcard/Android/data/com.ryanabourjeili.pianoglass/files/attempts
adb shell rm -r /sdcard/Android/data/com.ryanabourjeili.pianoglass/files/study
```

The code is in `Assets/Scripts/Study/` (`Core/` is pure logic with EditMode
tests: `StudyPlan`, `StudyPassage`, `StudySequencer`, `StudyCsv`, `StudyMode`)
and `Assets/Scripts/UI/StudyPanel.cs` / `StudyView.cs`.
