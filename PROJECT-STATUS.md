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
last_updated: 2026-12-15
current_phase: Phase 1 of 4 (Workbench) · Build — 6 not built, 34 to fix, 35 of 96 verified, 2 not applicable
last_verified_build: PASS
last_verified_date: 2026-12-15
---

# Chatur — Status

## Where I am

Phase 1 of 4 (Workbench). The four checklists show 204 of 300 Verified. The focused check passed 29 of 55 rows; 26 lacked complete evidence. The Mac and web copies matched all 23 Workbench controls with the same starting project. The test app opened 11 of 12 Mac screens. Local model tests proved streaming, edits, refusals and session history without paid calls. The open counts are not a count of confirmed product defects. Evidence: `tests/.artifacts/build-dec15-1802/`.

## Next command to run

Claude Code:
```
/TechieFlow:agents:flow-master *build-phase Chatur
```
OpenCode:
```
/flow-master *build-phase Chatur
```
Why: 6 rows are not built yet: REQ-FN-016, REQ-FN-021, REQ-UI-034, REQ-FN-040, REQ-FN-041, REQ-FN-042; 34 rows carry a defect (⚠ in Remarks) that a fix must clear before a verify: REQ-FN-007, REQ-FN-008, REQ-UI-010, REQ-FN-009, REQ-UI-011, REQ-UI-012 …; working docs/Chatur-Checklist.md.

## Open requirements

| Status | Count |
|---|---|
| Not Started | 0 |
| In Progress | 0 |
| Implemented | 0 |
| Needs re-verify | 55 |
| Blocked | 0 |
| FAIL | 6 |

- [ ] REQ-FN-016 — Sign in to a ChatGPT subscription (FAIL)
- [ ] REQ-FN-021 — A limited model steps aside (FAIL)
- [ ] REQ-FN-040 — The five files (FAIL)
- [ ] REQ-FN-041 — Chatur signs its work (FAIL)
- [ ] REQ-FN-042 — What was not measured stays empty (FAIL)
- [ ] REQ-UI-034 — A correction is written down (FAIL)
- [ ] REQ-FN-001 — The password never leaves the machine as text (Needs re-verify)
- [ ] REQ-FN-002 — The installation names its device (Needs re-verify)
- [ ] REQ-FN-007 — What the selected project is (Needs re-verify)
- [ ] REQ-FN-008 — Straight into the work (Needs re-verify)
- (51 more open rows in docs/Chatur-Checklist.md)

## Known blockers

- Five earlier failures remain because Windows checks were skipped, despite local passes for fallback, corrections and measurements. Subscription sign-in (REQ-FN-016) still lacks a successful account check.
- TF-064: compare a fresh web view and its exact database copy before menu clicks. Older rows still describe mismatched projects.
- Repository setup creates commits. Live provider calls, installation, separate windows on Windows, nightly downloads and two sign-in checks were outside this run.
- The earlier account check found no licence. The web licence is simulated. Last run selected a different process example.
- Web Copy was empty and narrow Zoom missed its margin (TR-025). Neither was retested in phase 1.
- The Mac build reports four packaging warnings. The test copy shares the installed app identifier; macOS changed four settings/cache files.

## Verification log

Last five passes; older passes live in `docs/metrics/gates.jsonl`.

| Date | Phase | Result | Status table |
|---|---|---|---|
| 2026-12-15 | *verify all Chatur --phase 1 | 6/96 Verified, 2 N/A | docs/Chatur-Checklist.md#requirements-status |
| 2026-12-15 | *verify all Chatur --phase 2 | 23/23 Verified | docs/Chatur-P2-Checklist.md#requirements-status |
| 2026-12-15 | *verify all Chatur --phase 3 | 92/94 Verified | docs/Chatur-P3-Checklist.md#requirements-status |
| 2026-12-15 | *verify all Chatur --phase 4 | 54/87 Verified | docs/Chatur-P4-Checklist.md#requirements-status |
| 2026-12-15 | *build-phase Chatur | 35/96 Verified, 2 N/A | docs/Chatur-Checklist.md#requirements-status |

## Library feedback summary

- AppManager: 1 open · 1 closed — docs/Chatur-AppManager-Feedback.md
- TechieFlow: 5 open · 23 fixed upstream, not yet re-checked (TF-008, TF-010, TF-013 …) · 31 closed — docs/Chatur-TechieFlow-Feedback.md
- TechieRag: 1 open · 3 fixed upstream, not yet re-checked (TR-RAG-008, TR-RAG-009, TR-RAG-006) · 7 closed — docs/Chatur-TechieRag-Feedback.md
- TrBlazeUI: 4 open · 26 closed — docs/Chatur-TrBlazeUI-Feedback.md

## Standards compliance

- Last check 2026-12-15: 0 findings in the test settings and database safety checks. No full coding standards review.

## Deferred / future

- No BRD row: Settings ▸ Account content, merging or creating a branch, an interactive terminal.
- Worktrees: the "Give the next run its own copy" box is not built.
- Chat sessions carry no cost in `sessions.jsonl`.
- The run queue moves only while its tab is open.
- Mac zoom: the build warns the Mac head has no operating-system zoom rule.
