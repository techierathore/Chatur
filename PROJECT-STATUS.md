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
last_updated: 2026-12-12
current_phase: Phase 1 of 4 (Workbench) · Build — 1 not built, 76 of 96 verified, 2 not applicable
last_verified_build: PASS
last_verified_date: 2026-12-12
---

# Chatur — Status

## Where I am

Phase 1 of 4 (Workbench). All four phases verified on 12 Dec 2026 with the Mac start check: 254 of 300 rows read Verified, 195 proved again today. Only the first screen is checked inside the Mac app; other screens are graded on the web head. Today's build is in Applications and starts without errors.

## Next command to run

Claude Code:
```
/TechieFlow:agents:flow-master *build-phase Chatur
```
OpenCode:
```
/flow-master *build-phase Chatur
```
Why: 1 rows are not built yet: REQ-FN-002; working docs/Chatur-Checklist.md.

## Open requirements

| Status | Count |
|---|---|
| Not Started | 0 |
| In Progress | 0 |
| Implemented | 2 |
| Needs re-verify | 42 |
| Blocked | 0 |
| FAIL | 2 |

- [ ] REQ-UI-073 — The menu bar's menus do their jobs (FAIL, TR-025)
- [ ] REQ-FN-002 — The installation names its device (FAIL, hand check with a proxy)
- [ ] REQ-FN-001 — The password never leaves the machine as text (Implemented)
- [ ] REQ-UI-130 — needs a real OpenRouter or DeepSeek key (Implemented)
- [ ] REQ-UI-037, REQ-UI-038 — Appearance rows, wait on a Windows-only test (Needs re-verify)
- [ ] 40 more rows (phase 1: 16, phase 3: REQ-FN-106, phase 4: 23) — wait on Windows-only tests (Needs re-verify)
- (every row with its reason in the Remarks of the four checklists)

## Known blockers

- TR-025: at 390 px the View ▸ Zoom list sits too close to the window edge (REQ-UI-073).
- REQ-FN-002 needs a hand check with an HTTPS proxy.
- Windows-only desktop tests need a verify run on the Windows machine.
- REQ-UI-130 needs a real OpenRouter or DeepSeek key.
- TF-064: the Mac start check needs both heads on the same data (worked round by hand).

## Verification log

Last five passes; older passes live in `docs/metrics/gates.jsonl`.

| Date | Phase | Result | Status table |
|---|---|---|---|
| 2026-12-10 | *verify all Chatur --phase 4 | 63/87 Verified | docs/Chatur-P4-Checklist.md#requirements-status |
| 2026-12-12 | *verify all Chatur --phase 1 | 76/96 Verified, 2 N/A | docs/Chatur-Checklist.md#requirements-status |
| 2026-12-12 | *verify all Chatur --phase 2 | 23/23 Verified | docs/Chatur-P2-Checklist.md#requirements-status |
| 2026-12-12 | *verify all Chatur --phase 3 | 92/94 Verified | docs/Chatur-P3-Checklist.md#requirements-status |
| 2026-12-12 | *verify all Chatur --phase 4 | 63/87 Verified | docs/Chatur-P4-Checklist.md#requirements-status |

## Library feedback summary

- AppManager: 1 open · 1 closed — docs/Chatur-AppManager-Feedback.md
- TechieFlow: 5 open · 23 fixed upstream, not yet re-checked (TF-008, TF-010, TF-013 …) · 31 closed — docs/Chatur-TechieFlow-Feedback.md
- TechieRag: 1 open · 3 fixed upstream, not yet re-checked (TR-RAG-008, TR-RAG-009, TR-RAG-006) · 7 closed — docs/Chatur-TechieRag-Feedback.md
- TrBlazeUI: 4 open · 26 closed — docs/Chatur-TrBlazeUI-Feedback.md

## Standards compliance

- Last check 2026-12-12: 0 findings (the standards gate passed before every verify).

## Deferred / future

- No BRD row: Settings ▸ Account content, merging or creating a branch, an interactive terminal.
- Worktrees: the "Give the next run its own copy" box is not built.
- Chat sessions carry no cost in `sessions.jsonl`.
- The run queue moves only while its tab is open.
- Mac zoom: the build warns the Mac head has no operating-system zoom rule.
