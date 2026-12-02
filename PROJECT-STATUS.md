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
last_updated: 2026-12-01
current_phase: Phase 3 of 4 (End to end and unattended) · Build — 1 not built, 74 to fix, 19 of 94 verified
last_verified_build: PASS
last_verified_date: 2026-12-01
---

# Chatur — Status

## Where I am

Phase 3 of 4 (End to end and unattended). Every phase was verified on Windows on 30 Nov night: 125 of 300 rows Verified (phase 1 54, phase 2 0, phase 3 19, phase 4 52). Unit tests pass. 168 open rows pass every test and fail only TF-055's misread of "Stop Ctrl+Shift+R" or the Mac-only Homebrew note. The installed Windows app is the current code; browser choice and Save as zip pass on it.

## Next command to run

Claude Code:
```
/TechieFlow:agents:flow-master *build-phase Chatur
```
OpenCode:
```
/flow-master *build-phase Chatur
```
Why: 1 rows are not built yet: REQ-UI-073; 74 rows carry a defect (⚠ in Remarks) that a fix must clear before a verify: REQ-FN-061, REQ-UI-055, REQ-FN-062, REQ-UI-056, REQ-FN-063, REQ-FN-064 …; working docs/Chatur-P3-Checklist.md.

## Open requirements

| Status | Count |
|---|---|
| Not Started | 0 |
| In Progress | 0 |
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

- TF-055: on Windows the menu check reads "Stop Ctrl+Shift+R" as a different item from the mockup's "Stop ⇧⌘R"; 163 rows fail render on it alone, their tests passing. The framework copy here is still the one from 28 Nov.
- Prerequisites' Mac-only Homebrew note (path-note) fails render on Windows for 5 rows; the check has no way to mark a control as one platform's.
- TR-025: at 390 px the View ▸ Zoom list sits 3.4 px from the window edge instead of 8 (REQ-UI-073).
- REQ-UI-130 needs a real OpenRouter or DeepSeek key.
- TR-030: TrBlazeUI 2.2.8 stalls a precompiled Mac app.

## Verification log

Last five passes; older passes live in `docs/metrics/gates.jsonl`.

| Date | Phase | Result | Status table |
|---|---|---|---|
| 2026-11-28 | build-phase | 88/96 Verified, 2 N/A | docs/Chatur-Checklist.md#requirements-status |
| 2026-11-29 | *verify all Chatur --phase all | 59/96 Verified, 2 N/A | docs/Chatur-Checklist.md#requirements-status |
| 2026-11-29 | *verify all Chatur --phase all | 19/94 Verified | docs/Chatur-P3-Checklist.md#requirements-status |
| 2026-11-30 | build-phase | 64/96 Verified, 2 N/A | docs/Chatur-Checklist.md#requirements-status |
| 2026-12-01 | triage-and-fix | 19/94 Verified | docs/Chatur-P3-Checklist.md#requirements-status |

## Library feedback summary

- AppManager: 1 open · 1 closed — docs/Chatur-AppManager-Feedback.md
- TechieFlow: 6 open · 19 fixed upstream, not yet re-checked (TF-008, TF-010, TF-013 …) · 28 closed — docs/Chatur-TechieFlow-Feedback.md
- TechieRag: 1 open · 3 fixed upstream, not yet re-checked (TR-RAG-008, TR-RAG-009, TR-RAG-006) · 7 closed — docs/Chatur-TechieRag-Feedback.md
- TrBlazeUI: 4 open · 26 closed — docs/Chatur-TrBlazeUI-Feedback.md

## Standards compliance

- Last check 2026-10-22: 68 findings, see the checklist Remarks.

## Deferred / future

- No BRD row: Settings ▸ Account content, hiding output, merging or creating a branch.
- Worktrees: the "Give the next run its own copy" box is not built.
- Chat sessions carry no cost in `sessions.jsonl`.
- The run queue moves only while its tab is open.
