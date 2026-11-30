#!/usr/bin/env bash
# Seed for the Processes screen (docs/mockups/processes.html), run by tf-verify-screens.sh before it opens /processes,
# with TF_BASE set to the running app's address (TechieFlow TF-002).
#
# The mockup opens "verify-phase, step by step" (7 steps: step, step . check, check, step . check, check, owner stop,
# step) and draws verify-phase as "running now" with a Watch button. The app opens the process that is running now on
# the open project, else the FIRST in its list (day1-greenfield, whose steps carry other kinds), so the step-type
# icons differed row by row. This seed puts a verify-phase run in the running state on the open project, so the
# screen opens verify-phase and its rows are the mockup's. The run is a database row only: nothing drives it (only
# opening /processes/<id>/run would), and the screen check does not open it.
# Also runs the Process run seed first (run 9087, the owner-stop run), so one seed keeps both screens' data.
# Idempotent: run 9088 is replaced on every run. Only a database under tests/.artifacts/ is written.
set -euo pipefail
SEED_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
bash "$SEED_DIR/process-run.sh"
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
import sys
sys.path.insert(0, sys.argv[3])
import _seedlib as L
c = L.connect(sys.argv[1], sys.argv[2])
project, _path = L.open_project(c, sys.argv[2])
RUN = 9088
for t in ("ProcessRunStepWork", "ProcessRunStep"):
    c.execute(f"DELETE FROM {t} WHERE RunId = ?", (RUN,))
c.execute("DELETE FROM ProcessRun WHERE RunId = ?", (RUN,))
c.execute("INSERT INTO ProcessRun (RunId, ProjectId, ProcessCode, State, CurrentStep, StartedUtc, EndedUtc) VALUES (?,?, 'verify-phase', 'running', 4, ?, NULL)",
          (RUN, project, L.iso(L.now_utc() - L.mins(6))))
c.commit()
print(f"processes: verify-phase running now (run {RUN}) on project {project}, so Processes opens its steps")
PY
