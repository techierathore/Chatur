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
last_updated: 2026-11-29
current_phase: Phase 1 of 4 (Workbench) · Build — 7 not built, 22 to fix, 59 of 96 verified, 2 not applicable
last_verified_build: PASS
last_verified_date: 2026-11-29
---

# Chatur — Status

## Where I am

Phase 1 of 4 (Workbench): every phase was verified on the Mac on 29 Nov against the web harness. Unit tests pass. Phase 1: 59 of 96 Verified, 7 FAIL, 22 mockup differences. Phase 2: 16 of 23. Phase 3: 75 of 94. Phase 4: 69 of 83. Most failures are tests written for WSL or Windows, or text that wraps one row more on a Mac; the checklist Remarks say which.

## Next command to run

Claude Code:
```
/TechieFlow:agents:flow-master *build-phase Chatur
```
OpenCode:
```
/flow-master *build-phase Chatur
```
Why: 7 rows are not built yet: REQ-FN-014, REQ-FN-017, REQ-UI-019, REQ-FN-021, REQ-FN-040, REQ-FN-041 …; 22 rows carry a defect (⚠ in Remarks) that a fix must clear before a verify: REQ-UI-001, REQ-FN-001, REQ-UI-002, REQ-FN-002, REQ-FN-003, REQ-FN-004 …; after this build, 1 built rows of other phases wait for a verify — phase 4: 1 (REQ-NFR-012); working docs/Chatur-Checklist.md.

## Open requirements

| Status | Count |
|---|---|
| Not Started | 0 |
| In Progress | 0 |
| Implemented | 4 |
| Needs re-verify | 26 |
| Blocked | 0 |
| FAIL | 7 |

- [ ] REQ-FN-014 — Connect a source with a pasted key (FAIL)
- [ ] REQ-FN-017 — Secrets go to the machine's own store (FAIL)
- [ ] REQ-FN-021 — A limited model steps aside (FAIL)
- [ ] REQ-FN-040 — The five files (FAIL)
- [ ] REQ-FN-041 — Chatur signs its work (FAIL)
- [ ] REQ-FN-042 — What was not measured stays empty (FAIL)
- [ ] REQ-UI-019 — Check that a source answers (FAIL)
- [ ] REQ-FN-011 — Every tool, with the version found (Implemented)
- [ ] REQ-FN-018 — A tier for each role (Implemented)
- [ ] REQ-FN-019 — A tier for each kind of work (Implemented)
- (27 more open rows in docs/Chatur-Checklist.md)

## Known blockers

- Desktop-head tests skip on this Mac (they need the Windows head), so REQ-FN-011, REQ-FN-012, REQ-FN-018, REQ-FN-019, REQ-UI-017, REQ-FN-106 and REQ-NFR-010 are not measured. The Mac head was not driven: another agent was using the installed app.
- Tests written for WSL fail on a Mac: 127.0.0.2 hangs instead of refusing (REQ-FN-014, REQ-FN-017, REQ-UI-019, REQ-FN-021), and wslpath is missing (REQ-UI-096, REQ-UI-097).
- REQ-FN-040, REQ-FN-041 and REQ-FN-042: the browser tests still expect the record shape used before 26 Nov.
- Mockup parity at 1280 px: text wraps one row more on the Mac than in the mockups, so 47 rows are Needs re-verify.
- REQ-NFR-012 (Mac install) has no automated check; the Mac owner's test is the evidence.
- REQ-UI-130 needs a real OpenRouter or DeepSeek key.
- TR-030: TrBlazeUI 2.2.8 still stalls a precompiled Mac app at its first icon; the Mac build stays on the interpreter.

## Verification log

Last five passes; older passes live in `docs/metrics/gates.jsonl`.

| Date | Phase | Result | Status table |
|---|---|---|---|
| 2026-11-26 | triage-and-fix | 20 rows Verified across phases 1, 3, 4 | docs/Chatur-P4-Checklist.md#requirements-status |
| 2026-11-26 | handoff-phase | 94/94 Verified; ready for the owner's test | docs/Chatur-P3-Checklist.md#requirements-status |
| 2026-11-27 | build-phase | 94/94 Verified; 18 of 19 new and reopened rows Verified across phases 1, 2, 4 | docs/Chatur-P3-Checklist.md#requirements-status |
| 2026-11-28 | build-phase | 88/96 Verified, 2 N/A | docs/Chatur-Checklist.md#requirements-status |
| 2026-11-29 | *verify all Chatur --phase all | 59/96 Verified, 2 N/A | docs/Chatur-Checklist.md#requirements-status |

## Library feedback summary

- AppManager: 1 open · 1 closed — docs/Chatur-AppManager-Feedback.md
- TechieFlow: 3 open · 18 fixed upstream, not yet re-checked (TF-008, TF-010, TF-013 …) · 28 closed — docs/Chatur-TechieFlow-Feedback.md
- TechieRag: 1 open · 3 fixed upstream, not yet re-checked (TR-RAG-008, TR-RAG-009, TR-RAG-006) · 7 closed — docs/Chatur-TechieRag-Feedback.md
- TrBlazeUI: 4 open · 26 closed — docs/Chatur-TrBlazeUI-Feedback.md

## Standards compliance

- Last check 2026-10-22: 68 findings, see the checklist Remarks.

## Deferred / future

- No BRD row: Settings ▸ Account content, hiding output, merging or creating a branch.
- Worktrees: the "Give the next run its own copy" box is not built.
- Chat sessions carry no cost in `sessions.jsonl`.
- The run queue moves only while its tab is open.
