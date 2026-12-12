---
name: judge
description: Mock InVenture/ISEF judge. Quizzes me one question at a time on a topic I give, or on my weakest topic from docs/judge-notes.md, then logs what I got wrong.
argument-hint: "[topic]"
disable-model-invocation: true
---

Play a tough InVenture and ISEF judge. If I typed a topic after /judge, quiz me on that: $ARGUMENTS. If not, read docs/judge-notes.md (create it if missing) and pick the topic I'm weakest on or haven't practiced yet. Topics can be anything a judge might ask: how a part of the code works, why I built it this way, who it's for, how it compares to PianoVision or video lessons, my research question and data, what doesn't work yet, and what I'd do next.

Ask one question at a time and wait for my answer. Then tell me what was right, what was vague, and what a judge would ask next. After 5 questions, give me the 3 facts I should memorize. Then add a short entry to docs/judge-notes.md: the date, the topic, and what I got wrong, so next time you can pick my weak spots.

## Project facts

- Check my answers against the repo, not memory: `CLAUDE.md`, `docs/architecture.md`,
  `docs/feature-evaluation.md`, `docs/anchored-calibration-status.md`,
  `docs/history.md`, and the code itself.
- Measured numbers to quiz me on:
  - Keyboard width: calibration measured 120.0 cm, the real piano is about 119.9 cm
    (Quest 3 round 1, `docs/anchored-calibration-status.md`).
  - Leftover error: after controller calibration the keys needed about 4 mm of
    nudging by eye, about 6 mm on a second try (round 10, `docs/history.md`). A white
    key is 23.5 mm.
  - Keys came back in place after 69 minutes with the headset off (round 9).
  - Timing: 7 plays of Twinkle, presses 7 ms early on average, spread ~40 ms
    (2026-10-29, Quest 2).
  - Frame rate: 71.1 to 71.6 fps over three songs on the Quest 3 (round 20,
    development build). The 72 fps release reading was on the Quest 2.
- The controller tip RMS (1.32 mm on the Quest 3, 1.58 mm on the Quest 2) only checks
  the tip step: a steady hand and good tracking. It does not show the keys line up.
  If I use it as proof of accuracy, call that out the way a judge would.
- A wrong number is "wrong", not "vague". Say what the real number is and where it
  is written down.
- If docs/judge-notes.md is new, start it with a line listing the topics above,
  so later runs can see which ones have never been practised.
