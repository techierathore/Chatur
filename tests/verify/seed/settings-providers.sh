#!/usr/bin/env bash
# Seed for the Model providers screen (docs/mockups/settings-providers.html), run by tf-verify-screens.sh before it
# opens /settings/providers, with TF_BASE set to the running app's address (TechieFlow TF-002).
#
# The mockup draws four providers (provider-anthropic, -openai, -local, -google). A verify copy has none of them, so
# this seed files the four rows, and their models, into the throw-away copy's own database under
# tests/.artifacts/verify/run-<port>/. They are sample data for the screen check only: no key or session is filed,
# nothing is called, and a Test of the keyed or signed-in ones would fail.
# Idempotent: a provider whose name is already listed is left exactly as it is.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
BASE="${TF_BASE:?TF_BASE is not set: run this from tf-verify-screens.sh or set it to the app address}"
PORT="$(sed -E 's#.*:([0-9]+)/?.*#\1#' <<<"$BASE")"

python3 -I - "$ROOT" "$PORT" <<'PY'
import os, sqlite3, sys
root, port = sys.argv[1], int(sys.argv[2])
data = os.path.join(root, "tests/.artifacts/verify/run-%d/harness-data" % port)
# Each account has its own database (BRD-210): seed the file of whoever signed in last.
pointer = os.path.join(data, "accounts/current.txt")
if os.path.isfile(pointer) and os.path.getsize(pointer):
    with open(pointer) as f:
        data = os.path.join(data, "accounts", f.read().strip())
path = os.path.join(data, "chatur.db")
if not os.path.isfile(path):
    raise SystemExit("no database for that app (looked for %s)" % path)
if not os.path.realpath(path).startswith(os.path.realpath(os.path.join(root, "tests/.artifacts")) + os.sep):
    raise SystemExit("refusing to write to %s: the seed only writes under tests/.artifacts/" % path)
c = sqlite3.connect(path, timeout=20)

# name, connector, sign-in, address, state, (model, tier)...
providers = [
    ("Anthropic", "Anthropic", "Key", "https://api.anthropic.com", "Connected",
     [("claude-opus-5-5", 1), ("claude-sonnet-5-5", 2), ("claude-haiku-5-5", 3)]),
    ("OpenAI", "ChatGptSubscription", "Subscription", "", "Connected", [("gpt-5", 1), ("gpt-5-mini", 2)]),
    ("Local", "Ollama", "None", "http://localhost:11434", "Connected", [("Qwen3-30B", 3)]),
    ("Google", "Google", "Key", "https://generativelanguage.googleapis.com", "NotTestedYet", []),
]
for name, connector, signin, address, state, models in providers:
    if c.execute("SELECT 1 FROM Provider WHERE Name = ?", (name,)).fetchone():
        print("%s is already listed, left alone" % name)
        continue
    provider = c.execute(
        "INSERT INTO Provider (Name, Connector, SignInMethod, BaseUrl, SecretName, State) VALUES (?, ?, ?, ?, NULL, ?)",
        (name, connector, signin, address, state)).lastrowid
    c.executemany("INSERT INTO Model (ProviderId, Tier, Identifier) VALUES (?, ?, ?)",
                  [(provider, tier, model) for model, tier in models])
    print("%s: filed with %d model(s)" % (name, len(models)))
c.commit()
PY
