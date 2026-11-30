#!/usr/bin/env bash
# Seed for the Process run screen (docs/mockups/process-run.html), run by tf-verify-screens.sh and
# tf-mockup-parity.sh before they open /processes/<id>/run, with TF_BASE set to the running app's address.
#
# The screen carries the same conversation panel as the Workbench, and its mockup draws earlier chats in the
# panel's history list. On a fresh harness database there are none, so the list held only the disabled
# "Nothing worked on yet" and the screen check read the history menu as opening nothing (build-phase,
# 20 Nov 2026). The Workbench's own seed puts that drawn state in place for the open project, so this one runs it.
set -euo pipefail
SEED_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
bash "$SEED_DIR/main.sh"

# ---- a run that keeps an estimate (REQ-UI-087: "So far, against the estimate", testid run-against-estimate) ----------
# No run in the test data kept an estimate, so the panel the mockup draws (docs/mockups/process-run.html: 9,800 output tokens
# and 6 m 12 s so far, against 7,000 . 11,000 . 16,000 tokens and 14 m . 21 m . 33 m, for verify-phase on 34 rows) could not
# appear. The app reads it in ProcessRun.razor.cs: EstimateActions.KeptAsync("process", RunId) = the RunEstimate row (its
# Snapshot is the PhaseEstimate as JSON, property names as the C# record), the total for the run's own line of work
# (verify-phase -> step "verify-phase"), and the tokens so far = the sum of Session.TokensOut over the sessions of the run's
# handed steps (ProcessRunStepWork.SessionId). This seed writes all three for ONE fixed run (RunId 9087), replaced on every
# run of the seed, WAITING for the owner at step 6 (the mockup's state), 6 m 12 s after it started, on the open project. Only a database under tests/.artifacts/ is written.
ROOT="$(cd "$SEED_DIR/../../.." && pwd)"
BASE="${TF_BASE:?TF_BASE is not set: run this from tf-verify-screens.sh or set it to the app address}"
PORT="$(sed -E 's#.*:([0-9]+)/?.*#\1#' <<<"$BASE")"
DB="$ROOT/tests/.artifacts/verify/run-$PORT/harness-data/chatur.db"
POINTER="$(dirname "$DB")/accounts/current.txt"
if [ -s "$POINTER" ]; then DB="$(dirname "$DB")/accounts/$(tr -d '\r\n' < "$POINTER")/chatur.db"; fi
[[ -f "$DB" ]] || { echo "no database for the app at $BASE (looked for $DB)"; exit 1; }
case "$DB" in
  "$ROOT/tests/.artifacts/"*) ;;
  *) echo "refusing to write to $DB: the seed only writes under tests/.artifacts/"; exit 1 ;;
esac
python3 - "$DB" "$ROOT" "$SEED_DIR" <<'PY'
import json, sys
sys.path.insert(0, sys.argv[3])
import _seedlib as L
c = L.connect(sys.argv[1], sys.argv[2])
project, _path = L.open_project(c, sys.argv[2])
RUN = 9087
now = L.now_utc()
# The mockup draws the run "waiting for you" at its owner stop (step 6 of verify-phase), started 6 min 12 s ago, steps 1-5 done,
# step 7 to come. A waiting run has no end, so its elapsed time counts from the start: 6 m 12 s now, as the estimate panel's "so far".
start = now - L.mins(6) - __import__('datetime').timedelta(seconds=12)
role = c.execute("SELECT RoleId FROM Role ORDER BY RoleId LIMIT 1").fetchone()[0]
for t in ("ProcessRunStepWork", "ProcessRunStep", "RunEstimate"):
    col = "RunId"
    where = f"{col} = ?" if t != "RunEstimate" else "RunKind = 'process' AND RunId = ?"
    c.execute(f"DELETE FROM {t} WHERE {where}", (RUN,))
c.execute("DELETE FROM SessionEvent WHERE SessionId IN (SELECT SessionId FROM Session WHERE StartedUtc = '1999-01-01T00:00:00.0000000Z')")
c.execute("DELETE FROM Session WHERE StartedUtc = '1999-01-01T00:00:00.0000000Z'")
c.execute("DELETE FROM ProcessRun WHERE RunId = ?", (RUN,))
c.execute("INSERT INTO ProcessRun (RunId, ProjectId, ProcessCode, State, CurrentStep, StartedUtc, EndedUtc) VALUES (?,?, 'verify-phase', 'Waiting', 6, ?, NULL)",
          (RUN, project, L.iso(start)))
# steps 1-5 done with the results the mockup draws (the app words each step itself; Result is what the step reported)
for pos, result in ((1, "34 requirements collected from docs/SeedOpenApp-P2-Checklist.md \u00b7 4 s"),
                    (2, "dotnet build SeedOpenApp.sln \u2014 succeeded in 5.1 s, 0 warnings"),
                    (3, "Check passed"),
                    (4, "302 tests ran \u00b7 0 failed \u00b7 4 screens checked"),
                    (5, "Check passed \u00b7 34 of 34 requirements carry a verdict")):
    c.execute("INSERT INTO ProcessRunStep (RunId, Position, State, Result, Answer, FinishedUtc) VALUES (?,?, 'done', ?, NULL, ?)",
              (RUN, pos, result, L.iso(start + L.mins(pos))))
# the session of the run's handed step: 9,800 output tokens so far (its StartedUtc marks it as the seed's, to replace it)
session = c.execute("INSERT INTO Session (ProjectId, RoleId, Mode, State, StartedUtc, TokensIn, TokensOut) VALUES (?,?, 'AskFirst', 'Ended', '1999-01-01T00:00:00.0000000Z', 41000, 9800)",
                    (project, role)).lastrowid
c.execute("INSERT INTO ProcessRunStepWork (RunId, Position, SessionId, AgentName, ModelName, Tier, State, Task, StartedUtc, FinishedUtc) VALUES (?,4,?, 'Verifier', 'Claude Sonnet 5', 2, 'Finished', 'verify-phase run 9087, step 4', ?, ?)",
          (RUN, session, L.iso(start), L.iso(now)))
rows = [f"REQ-SEED-{i:03d}" for i in range(1, 35)]
F = lambda lo, mid, hi: {"Low": lo, "Mid": mid, "High": hi}
snapshot = {"App": "SeedOpenApp", "Phase": 2, "Rows": rows,
            "RowFigures": [{"ReqId": r, "Step": "verify-phase", "TokensOut": F(200, 320, 470), "DurationS": F(25, 37, 58),
                            "Basis": "repo", "BasisRuns": 5, "FromAllModels": False, "SisterProjects": []} for r in rows],
            "Totals": [{"Step": "verify-phase", "Model": "Claude Sonnet 5", "Tier": 2, "TokensOut": F(7000, 11000, 16000),
                        "DurationS": F(840, 1260, 1980), "Basis": "repo", "BasisRuns": 5, "RowsN": 34, "RowsNoPrecedentN": 0,
                        "FromAllModels": False, "SisterProjects": []}],
            "Retro": False, "AutoRouting": False, "Skipped": {"Backfilled": 0, "Voided": 0, "NoReqs": 0, "ThisPhase": 0, "NoTokens": 0}}
c.execute("INSERT INTO RunEstimate (RunKind, RunId, ProjectId, BatchTs, Snapshot, KeptUtc) VALUES ('process', ?, ?, ?, ?, ?)",
          (RUN, project, L.iso(start - L.mins(1))[:19] + "Z", json.dumps(snapshot), L.iso(start)))
c.commit()
print(f"process-run: seeded run {RUN} (verify-phase, 34 rows) with its kept estimate: open /processes/{RUN}/run")
PY
