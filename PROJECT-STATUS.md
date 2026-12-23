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
last_updated: 2026-12-23
current_phase: Phase 1 of 4 (Workbench) · Verify — 46 not measurable, 49 of 96 verified, 2 not applicable
last_verified_build: PASS
last_verified_date: 2026-12-23
---

# Chatur — Status

## Where I am

Phase 1 of 4 (Workbench). 49 of 96 rows are verified, 46 are built and one waits for a decision. The 17 conversation rows were run again with a real Anthropic model and all passed. A test copy of the app started without its test-data setting now refuses to start. The built rows wait mainly for a Windows run. The Mac app itself was not seen: the display is locked. Evidence: `tests/.artifacts/rest-2026-12-23/`.

## Next command to run

Claude Code:
```
(owner) 46 row(s) cannot be measured here — create the data, change the acceptance line, or mark the row N/A: REQ-FN-007, REQ-FN-009, REQ-FN-011, REQ-UI-017, REQ-UI-018, REQ-FN-012 …
```
OpenCode:
```
(owner) 46 row(s) cannot be measured here — create the data, change the acceptance line, or mark the row N/A: REQ-FN-007, REQ-FN-009, REQ-FN-011, REQ-UI-017, REQ-UI-018, REQ-FN-012 …
```
Why: these rows need a Windows run; answer `docs/Chatur-Decision-Request.md`.

## Open requirements

| Status | Count |
|---|---|
| Not Started | 0 |
| In Progress | 0 |
| Implemented | 46 |
| Needs re-verify | 0 |
| Blocked | 1 |

- [ ] REQ-FN-007 — What the selected project is (Implemented)
- [ ] REQ-FN-009 — Sign out (Implemented)
- [ ] REQ-FN-011 — Every tool, with the version found (Implemented)
- [ ] REQ-FN-012 — Homebrew tools are found on a Mac (Implemented)
- [ ] REQ-FN-013 — A newer build is offered (Implemented)
- [ ] REQ-FN-014 — Connect a source with a pasted key (Implemented)
- [ ] REQ-FN-015 — Connect a local model (Implemented)
- [ ] REQ-FN-016 — Sign in to a ChatGPT subscription (Implemented)
- [ ] REQ-FN-017 — Secrets go to the machine's own store (Implemented)
- [ ] REQ-FN-018 — A tier for each role (Implemented)
- (37 more open rows in docs/Chatur-Checklist.md)

## Known blockers

- The automatic check-in (REQ-FN-048) is not built: the owner must say which process may check in by itself.
- 46 built rows each have a check that runs only in the Windows app.
- REQ-UI-034, REQ-FN-040, REQ-FN-041 and REQ-FN-042 also wait for an answer from Anthropic claude-sonnet-5-5; REQ-FN-016 waits for the owner's ChatGPT account.
- The Mac app check needs an unlocked display (TF-064 is open).
- Unsaved text is lost without a question on a project change, a close or a sign-out.
- Two menu checks fail as before: narrow Zoom list (TR-025) and Copy in the web copy (REQ-UI-073, phase 3).

## Verification log

Last five passes; older passes live in `docs/metrics/gates.jsonl`.

| Date | Phase | Result | Status table |
|---|---|---|---|
| 2026-12-15 | *verify all Chatur --phase 3 | 92/94 Verified | docs/Chatur-P3-Checklist.md#requirements-status |
| 2026-12-15 | *verify all Chatur --phase 4 | 54/87 Verified | docs/Chatur-P4-Checklist.md#requirements-status |
| 2026-12-15 | *build-phase Chatur | 35/96 Verified, 2 N/A | docs/Chatur-Checklist.md#requirements-status |
| 2026-12-23 | *build-phase Chatur | 49/96 Verified, 2 N/A | docs/Chatur-Checklist.md#requirements-status |
| 2026-12-23 | *triage-and-fix Chatur | 49/96 Verified, 2 N/A | docs/Chatur-Checklist.md#requirements-status |

## Library feedback summary

- AppManager: 1 open · 1 closed — docs/Chatur-AppManager-Feedback.md
- TechieFlow: 6 open · 23 fixed upstream, not yet re-checked (TF-008, TF-010, TF-013 …) · 31 closed — docs/Chatur-TechieFlow-Feedback.md
- TechieRag: 2 open · 3 fixed upstream, not yet re-checked (TR-RAG-008, TR-RAG-009, TR-RAG-006) · 7 closed — docs/Chatur-TechieRag-Feedback.md
- TrBlazeUI: 8 open · 26 closed — docs/Chatur-TrBlazeUI-Feedback.md

## Standards compliance

- Last check 2026-12-23: 0 findings in the test settings and database safety checks. No full coding standards review.

## Deferred / future

- No BRD row: Settings ▸ Account content, merging or creating a branch, an interactive terminal.
- Worktrees: the "Give the next run its own copy" box is not built.
- Chat sessions carry no cost in `sessions.jsonl`.
- The run queue moves only while its tab is open.
- Mac zoom: the build warns the Mac head has no operating-system zoom rule.
- A build error opens its file, not its line (TR-031).
