<!-- tf-schema
  doc: project-status
  file: PROJECT-STATUS.md
  header: project, last_updated, current_phase, last_verified_build, last_verified_date
  section: Where I am | required | max 80
  section: Next command to run | required | max 60
  section: Open requirements | required | max 200
  section: Known blockers | required | max 150
  section: Verification log | required | max 250
  section: Library feedback summary | required | max 60
  section: Standards compliance | required | max 60
  section: Deferred / future | required | max 100
    max-lines: 120
    target-lines: 60
    rule: next-command-blocks
    rule: verification-log
    rule: open-requirements-max-10
    -->
<!-- Authoring notes (agent only; never visible text).
      A one-page snapshot of the CURRENT state, rewritten in place, never appended to. Exactly the
      eight sections above, in this order, with their word limits; guard-status.sh refuses any other
      heading and any write over 120 lines; tf-doc-check.sh refuses over-long sections. What a run did
      is not written here: a run adds ONE Verification-log row (at most five kept) and updates the
      checklist Remarks; the rest lives in the telemetry streams. -->

---
project: Chatur
<<<<<<< Updated upstream
last_updated: 2026-11-29
current_phase: Phase 3 of 4 (End to end and unattended) · Build — 1 not built, 74 to fix, 19 of 94 verified
=======
last_updated: 2026-11-30
current_phase: Phase 1 of 4 (Workbench) · Build — 3 not built, 11 to fix, 64 of 96 verified, 2 not applicable
>>>>>>> Stashed changes
last_verified_build: PASS
last_verified_date: 2026-11-30
---

# Chatur — Status

## Where I am

<<<<<<< Updated upstream
Phase 3 of 4 (End to end and unattended). On 29 Nov every phase was verified on Windows (WSL web harness and the Windows app on port 9243). Unit tests pass. Verified: phase 1 46 of 96, phase 2 0 of 23, phase 3 19 of 94, phase 4 48 of 83. Most rows that are not Verified pass every acceptance test and fail only the menu check's misreading of Ctrl+Shift+R (TF-055). Each row carries a "Windows 29 Nov:" note.
=======
Phase 1 of 4 (Workbench): every phase was verified on the Mac on 30 Nov. Unit tests 166 of 166. Phase 1: 64 of 96 Verified; phase 2: 23 of 23; phase 3: 82 of 94; phase 4: 77 of 87. No test failed. Most open rows are unmeasured: their Windows-only test skips here. The browser choice is built. The Mac app is installed; the owner's test passed 24 of 25 on real data, with Save as zip failing.
>>>>>>> Stashed changes

## Next command to run

Claude Code:
```
/TechieFlow:agents:flow-master *build-phase Chatur
```
OpenCode:
```
/flow-master *build-phase Chatur
```
<<<<<<< Updated upstream
Why: 1 rows are not built yet: REQ-UI-073; 74 rows carry a defect (⚠ in Remarks) that a fix must clear before a verify: REQ-FN-061, REQ-UI-055, REQ-FN-062, REQ-UI-056, REQ-FN-063, REQ-FN-064 …; after this build, 1 built rows of other phases wait for a verify — phase 1: 1 (REQ-FN-012); working docs/Chatur-P3-Checklist.md.
=======
Why: 3 rows are not built yet: REQ-FN-002, REQ-FN-007, REQ-UI-037; 11 rows carry a defect (⚠ in Remarks) that a fix must clear before a verify: REQ-FN-040, REQ-FN-041, REQ-FN-042, REQ-FN-043, REQ-UI-035, REQ-UI-036 …; after this build, 1 built rows of other phases wait for a verify — phase 4: 1 (REQ-NFR-012); working docs/Chatur-Checklist.md.
>>>>>>> Stashed changes

## Open requirements

| Status | Count |
|---|---|
| Not Started | 0 |
| In Progress | 0 |
<<<<<<< Updated upstream
| Implemented | 0 |
| Needs re-verify | 74 |
| Blocked | 0 |
| FAIL | 1 |

- [ ] REQ-UI-073 — The menu bar's menus do their jobs (FAIL)
- [ ] REQ-FN-061 — A brief in, the whole chain run (Needs re-verify)
- [ ] REQ-FN-062 — It stops at the acceptance test (Needs re-verify)
- [ ] REQ-FN-063 — Step by step is untouched (Needs re-verify)
- [ ] REQ-FN-064 — A limit is waited out (Needs re-verify)
- [ ] REQ-FN-065 — A stall or a crash is survived (Needs re-verify)
- [ ] REQ-FN-066 — Never complete while work is open (Needs re-verify)
- [ ] REQ-FN-067 — Queue a run (Needs re-verify)
- [ ] REQ-FN-068 — Pause and start again (Needs re-verify)
- [ ] REQ-FN-069 — Take one out (Needs re-verify)
- (65 more open rows in docs/Chatur-P3-Checklist.md)

## Known blockers

- TF-055: on Windows the menu check reads "Stop Ctrl+Shift+R" as a different item from the mockup's "Stop ⇧⌘R", so every screen with the menu bar fails render although the acceptance tests pass. Prerequisites' Mac-only Homebrew note fails the same way.
- Tests written for one machine: screen-walk-fixes.spec.ts passes only on a stand-in App Manager harness; installed-owner-test.spec.ts needs port 9243 free; the installed Windows app is build 1819228, older than the code.
- REQ-FN-040, REQ-FN-041, REQ-FN-042: the browser tests still read the record format from before 26 Nov (fail on Windows too).
- REQ-UI-073: at 390 px the View ▸ Zoom list ends 6 px past its 8 px margin.
- Process run has no seed that keeps an estimate, so its "run against estimate" panel cannot be graded.
=======
| Implemented | 13 |
| Needs re-verify | 16 |
| Blocked | 0 |
| FAIL | 3 |

- [ ] REQ-FN-002 — The installation names its device (FAIL)
- [ ] REQ-FN-007 — What the selected project is (FAIL)
- [ ] REQ-UI-037 — Choose how Chatur looks (FAIL)
- [ ] REQ-FN-001 — The password never leaves the machine as text (Implemented)
- [ ] REQ-FN-011 — Every tool, with the version found (Implemented)
- [ ] REQ-FN-012 — Homebrew tools are found on a Mac (Implemented)
- [ ] REQ-FN-014 — Connect a source with a pasted key (Implemented)
- [ ] REQ-FN-015 — Connect a local model (Implemented)
- [ ] REQ-FN-016 — Sign in to a ChatGPT subscription (Implemented)
- [ ] REQ-FN-017 — Secrets go to the machine's own store (Implemented)
- (22 more open rows in docs/Chatur-Checklist.md)

## Known blockers

- Windows-only tests skip on this Mac, so their rows read "not measured" until tonight's Windows run.
- REQ-FN-314 Save as zip failed twice in the owner's test on real data, then worked after a restart; cause unknown. The dialog now names the error.
- Mockup parity on test data: Measurements "refused" draws neutral, not warning (TF-057); Repository and the estimate screen show one icon the mockup lacks.
- TR-025: the View ▸ Zoom list runs past the window at 390 px (TrBlazeUI).
- REQ-UI-113: one Routing list option wraps in its 256 px.
>>>>>>> Stashed changes
- REQ-UI-130 needs a real OpenRouter or DeepSeek key.
- TR-030: TrBlazeUI 2.2.8 stalls a precompiled Mac app.

## Verification log

Last five passes; older passes live in `docs/metrics/gates.jsonl`.

| Date | Phase | Result | Status table |
|---|---|---|---|
| 2026-11-26 | handoff-phase | 94/94 Verified; ready for the owner's test | docs/Chatur-P3-Checklist.md#requirements-status |
| 2026-11-27 | build-phase | 94/94 Verified; 18 of 19 new and reopened rows Verified across phases 1, 2, 4 | docs/Chatur-P3-Checklist.md#requirements-status |
| 2026-11-28 | build-phase | 88/96 Verified, 2 N/A | docs/Chatur-Checklist.md#requirements-status |
| 2026-11-29 | *verify all Chatur --phase all | 59/96 Verified, 2 N/A | docs/Chatur-Checklist.md#requirements-status |
<<<<<<< Updated upstream
| 2026-11-29 | *verify all Chatur --phase all | 19/94 Verified | docs/Chatur-P3-Checklist.md#requirements-status |
=======
| 2026-11-30 | build-phase | 64/96 Verified, 2 N/A | docs/Chatur-Checklist.md#requirements-status |
>>>>>>> Stashed changes

## Library feedback summary

- AppManager: 1 open · 1 closed — docs/Chatur-AppManager-Feedback.md
<<<<<<< Updated upstream
- TechieFlow: 3 open · 19 fixed upstream, not yet re-checked (TF-008, TF-010, TF-013 …) · 28 closed — docs/Chatur-TechieFlow-Feedback.md
=======
- TechieFlow: 6 open · 18 fixed upstream, not yet re-checked (TF-008, TF-010, TF-013 …) · 28 closed — docs/Chatur-TechieFlow-Feedback.md
>>>>>>> Stashed changes
- TechieRag: 1 open · 3 fixed upstream, not yet re-checked (TR-RAG-008, TR-RAG-009, TR-RAG-006) · 7 closed — docs/Chatur-TechieRag-Feedback.md
- TrBlazeUI: 4 open · 26 closed — docs/Chatur-TrBlazeUI-Feedback.md

## Standards compliance

- Last check 2026-10-22: 68 findings, see the checklist Remarks.

## Deferred / future

- No BRD row: Settings ▸ Account content, hiding output, merging or creating a branch.
- Worktrees: the "Give the next run its own copy" box is not built.
- Chat sessions carry no cost in `sessions.jsonl`.
- The run queue moves only while its tab is open.
