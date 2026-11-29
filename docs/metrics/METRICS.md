# Chatur — Metrics

Refreshed 2026-11-29 by `*triage-and-fix Chatur` (Mac run). The figures are `bash .tfcore/telemetry/tf-metrics.sh --report .` as printed; nothing here is computed by hand.

```
==============================================================================
TechieFlow development telemetry
==============================================================================
  Chatur           app        gates 4556 (0 backfilled)  runs 243  sessions  47  commits   35  misses 976

------------------------------------------------------------------------------
LIVE records — written at the moment of the event
------------------------------------------------------------------------------
  [app]  4556 records, 297 REQs scored
     first-pass rate     : 40%
     escape rate         : 45%
     gate catch dist.    : (2182 failures)
         acceptance      157  7%
         render          910  42%
         visual           77  4%
         mockup-parity   909  42%  <- see coverage below (added 2026-08-31)
         escaped         129  6%  <- escaped: NO gate caught it
     perf gate          : not yet run on this data (gate added 2026-08-10)
     assets gate        : ran on 3026 records, caught 0 -> 0%
                          (share of the distribution above is NOT this rate)
     mockup-parity gate : ran on 3413 records, caught 909 -> 27%
                          (share of the distribution above is NOT this rate)
     test-users gate    : ran on 1461 records, caught 0 -> 0%
                          (share of the distribution above is NOT this rate)

  1 run record(s) VOIDED — named by a run-void record as wrong, so they are
  in no figure above. Both records stay on the stream; nothing was deleted:
    Chatur handoff-phase 2026-11-23T01:07:49Z — written twice by mistake; the record started 01:07:45Z stands

------------------------------------------------------------------------------
POOLABLE — comparable across project_type and provenance
------------------------------------------------------------------------------
  runs total          : 243   amend-docs=13 build-phase=27 day1-greenfield=7 facilitate-brainstorming-session=1 fix-issues=19 handoff-phase=5 log-miss=2 metrics-report=10 triage-and-fix=37 verify-phase=122
  rework ratio        : 259%   (fix-mode runs / build-phase runs)
  batch size (median) : 18 REQs per build-phase run
  REQ throughput      : 29.58 REQs/hour (median across runs)
  sessions / tokens   : 47 sessions, 19,330,185 total tokens
  tokens per Verified : 8142.5   (what you were BILLED is never estimated — SCHEMA.md §4)
  commit cadence      : 1.75 commits/active day (35 commits over 20 days)
                        (18 duplicate session_id(s) collapsed — normal for
                         OpenCode, which snapshots cumulatively; SCHEMA.md §4)

------------------------------------------------------------------------------
EFFORT PER PHASE — time, tokens, model, fan-out (SCHEMA.md §2 / §2.5 / §2.6)
------------------------------------------------------------------------------
  243 live run record(s). Token-window coverage: main=64  none=11  tree=168
  duration: 239 of 243 record(s) usable, 4 record no elapsed time
  A window is only as good as its scope: 'tree' saw the subagents, 'main'
  did not look, 'none'/absent measured nothing at all and is excluded from
  every token figure below rather than averaged in as a zero.

  phase             runs     time  tok-out    tok-in    %out   %time
  ------------------------------------------------------------------
  amend-docs          13    2h25m   521.4k      1.4k      2%      1%
  build-phase         27   47h49m     9.1M     32.4k     40%     22%
  day1-greenfield      7   27h10m     3.0M      4.6k     13%     13%
  facilitate-brain     1    1h02m    69.0k       210      0%      0%
  fix-issues          19    8h39m     1.0M      4.0k      4%      4%
  handoff-phase        5    1h46m   399.9k       498      2%      1%
  log-miss             2    0m46s     8.0k        34      0%      0%
  metrics-report      10   35m57s   108.0k       332      0%      0%
  triage-and-fix      37   25h51m     3.7M      9.7k     16%     12%
  verify-phase       122   98h01m     4.8M      2.7M     21%     46%

  [amend-docs]  13 run(s)
     wall clock       : total 2h25m · median 9m04s · max 22m24s   (n=13 timed)
     tokens           : out 521.4k · in 1.4k · cache-read 136.9M · cache-write 2.4M
                        measured on 13 of 13 run(s)
     tokens out / run : 40.1k   (median 32.9k)
     by model         :
         claude-opus-5-5                488.5k out over 12 run(s)  94%
         claude-sonnet-5-5               32.9k out over 1 run(s)  6%
     harness          : claude-code=13
     subagents        : 5 spawn(s) over 10 observed run(s) (median 0.5, max 1; 5 run(s) fanned out)
                        88.5k output tokens in subagents = 34% of this phase's observed output
     ⚠ fan-out NOT observed on 3 of 13 run(s), and they are outside
       every fan-out figure above — 0 there means NOT LOOKED, not none:
         3 — window was not 'tree' scope, so no subagent transcript
             was ever read (SCHEMA.md §2.5)
     routing          : on-tier 0 · drifted 13 · unknown 0 (observed, never enforced)
     paid for by      : subscription 13
     by mode          : (in the order they ran)
         docs                    2 run(s)    39m53s    107.2k out   45 file(s)
         build                   8 run(s)     1h08m    191.6k out   80 file(s)
         —                       2 run(s)    16m24s     66.6k out   31 file(s)
         amend                   1 run(s)    20m11s    156.0k out   14 file(s)
     work             : 81 REQ touch(es) · 170 file(s) written

  [build-phase]  27 run(s)
     wall clock       : total 47h49m · median 1h01m · max 11h52m   (n=27 timed)
     tokens           : out 9.1M · in 32.4k · cache-read 3328.3M · cache-write 92.8M
                        measured on 26 of 27 run(s); 1 unmeasured and EXCLUDED, never counted as zero
     tokens out / run : 351.4k   (median 195.6k)
     by model         :
         claude-sonnet-5-5                3.4M out over 23 run(s)  38%
         claude-opus-5-5                  2.9M out over 23 run(s)  31%
         claude-sonnet-5                  2.8M out over 1 run(s)  31%
         <synthetic>                         0 out over 1 run(s)  0%
     harness          : claude-code=27
     subagents        : 114 spawn(s) over 26 observed run(s) (median 3.0, max 21; 23 run(s) fanned out)
                        6.1M output tokens in subagents = 67% of this phase's observed output
     ⚠ fan-out NOT observed on 1 of 27 run(s), and they are outside
       every fan-out figure above — 0 there means NOT LOOKED, not none:
         1 — window was not 'tree' scope, so no subagent transcript
             was ever read (SCHEMA.md §2.5)
     declared by agent: trblazeui=24  tf-builder=13  tf-test-writer=3  builder=2  general-purpose=1  techierag=1
       (declared 44 vs measured 114 — `subagents` is typed by the agent,
        `subagent_runs` is counted from the harness store; SCHEMA §2.6.
        Where they disagree the MEASURED one is right.)
     routing          : on-tier 0 · drifted 26 · unknown 1 (observed, never enforced)
     paid for by      : subscription 26
     by mode          : (in the order they ran)
         build                  11 run(s)    28h12m      6.6M out  396 file(s)
         fix                    15 run(s)    15h47m      2.3M out  229 file(s)  [1 unmeasured]
         yolo                    1 run(s)     3h49m    269.7k out    0 file(s)
     work             : 574 REQ touch(es) · 625 file(s) written

  [day1-greenfield]  7 run(s)
     wall clock       : total 27h10m · median 37m31s · max 20h12m   (n=7 timed)
     tokens           : out 3.0M · in 4.6k · cache-read 564.3M · cache-write 16.9M
                        measured on 7 of 7 run(s)
     tokens out / run : 432.6k   (median 476.0k)
     by model         :
         claude-opus-5                    2.4M out over 6 run(s)  79%
         claude-fable-5-1               625.8k out over 2 run(s)  21%
     harness          : claude-code=7
     subagents        : 25 spawn(s) over 6 observed run(s) (median 4.5, max 6; 5 run(s) fanned out)
                        1.3M output tokens in subagents = 45% of this phase's observed output
     ⚠ fan-out NOT observed on 1 of 7 run(s), and they are outside
       every fan-out figure above — 0 there means NOT LOOKED, not none:
         1 — window was not 'tree' scope, so no subagent transcript
             was ever read (SCHEMA.md §2.5)
     declared by agent: settings-tabs=2  auth-repository=1  general-purpose=1  mockups-a=1  mockups-b=1  mockups-c=1  mockups-d=1  mockups-e=1  mockups-f=1  phase2-3-menus=1  phase2-tools=1  phase3-tools=1  phase4-tools=1  phase4-window=1  repository-and-folder=1  reshell-later-phases=1  screens-rebuild=1  settings-window=1  workbench-personas=1
       (declared 20 vs measured 25 — `subagents` is typed by the agent,
        `subagent_runs` is counted from the harness store; SCHEMA §2.6.
        Where they disagree the MEASURED one is right.)
     routing          : on-tier 0 · drifted 7 · unknown 0 (observed, never enforced)
     paid for by      : subscription 7
     by mode          : (in the order they ran)
         stage1                  6 run(s)    27h03m      3.0M out  185 file(s)
         stage2                  1 run(s)     6m28s     40.7k out   14 file(s)
     work             : 189 REQ touch(es) · 199 file(s) written

  [facilitate-brainstorming-session]  1 run(s)
     wall clock       : total 1h02m · median 1h02m · max 1h02m   (n=1 timed)
     tokens           : out 69.0k · in 210 · cache-read 7.5M · cache-write 459.0k
                        measured on 1 of 1 run(s)
     tokens out / run : insufficient data (n=1)
     by model         :
         claude-fable-5-1                54.7k out over 1 run(s)  79%
         claude-opus-5                   14.3k out over 1 run(s)  21%
     harness          : claude-code=1
     subagents        : 1 spawn(s) over 1 observed run(s) (median 1, max 1; 1 run(s) fanned out)
                        14.3k output tokens in subagents = 21% of this phase's observed output
     paid for by      : subscription 1
     work             : 0 REQ touch(es) · 4 file(s) written

  [fix-issues]  19 run(s)
     wall clock       : total 8h39m · median 6m14s · max 5h05m   (n=19 timed)
     tokens           : out 1.0M · in 4.0k · cache-read 325.0M · cache-write 5.9M
                        measured on 19 of 19 run(s)
     tokens out / run : 53.1k   (median 22.7k)
     by model         :
         claude-opus-5-5                789.2k out over 17 run(s)  78%
         claude-sonnet-5-5              166.1k out over 2 run(s)  16%
         claude-fable-5-1                54.1k out over 1 run(s)  5%
     harness          : claude-code=19
     subagents        : 2 spawn(s) over 13 observed run(s) (median 0, max 2; 1 run(s) fanned out)
                        139.7k output tokens in subagents = 18% of this phase's observed output
     ⚠ fan-out NOT observed on 6 of 19 run(s), and they are outside
       every fan-out figure above — 0 there means NOT LOOKED, not none:
         6 — window was not 'tree' scope, so no subagent transcript
             was ever read (SCHEMA.md §2.5)
     declared by agent: none=3  trblazeui=2
       (declared 5 vs measured 2 — `subagents` is typed by the agent,
        `subagent_runs` is counted from the harness store; SCHEMA §2.6.
        Where they disagree the MEASURED one is right.)
     routing          : on-tier 0 · drifted 19 · unknown 0 (observed, never enforced)
     paid for by      : subscription 19
     work             : 76 REQ touch(es) · 102 file(s) written

  [handoff-phase]  5 run(s)
     wall clock       : total 1h46m · median 21m29s · max 59m39s   (n=4 timed, 1 derived from the record's own timestamps)
     tokens           : out 399.9k · in 498 · cache-read 76.2M · cache-write 6.0M
                        measured on 4 of 5 run(s); 1 unmeasured and EXCLUDED, never counted as zero
     tokens out / run : 100.0k   (median 15.9k)
     by model         :
         claude-fable-5-2               361.6k out over 1 run(s)  90%
         claude-opus-5-5                 24.9k out over 2 run(s)  6%
         anthropic/claude-sonnet-5-5     13.4k out over 1 run(s)  3%
     harness          : claude-code=4  opencode=1
     subagents        : 3 spawn(s) over 3 observed run(s) (median 0, max 3; 1 run(s) fanned out)
                        295.1k output tokens in subagents = 75% of this phase's observed output
     ⚠ fan-out NOT observed on 2 of 5 run(s), and they are outside
       every fan-out figure above — 0 there means NOT LOOKED, not none:
         2 — window was not 'tree' scope, so no subagent transcript
             was ever read (SCHEMA.md §2.5)
     declared by agent: general-purpose=3
     routing          : on-tier 0 · drifted 4 · unknown 1 (observed, never enforced)
     cost (opencode)  : $10.734475 over 1 record(s) — MEASURED, never pooled across harness
     paid for by      : subscription 3 · unknown 1
     by mode          : (in the order they ran)
         —                       2 run(s)    42m58s    368.1k out   23 file(s)
         yolo                    1 run(s)     3m28s     18.4k out    6 file(s)
         handoff                 1 run(s)         —         0 out    6 file(s)  [1 unmeasured]
         build                   1 run(s)    59m39s     13.4k out    3 file(s)
     work             : 0 REQ touch(es) · 38 file(s) written

  [log-miss]  2 run(s)
     wall clock       : total 0m46s · median 0m23s · max 0m43s   (n=2 timed)
     tokens           : out 8.0k · in 34 · cache-read 1.3M · cache-write 96.7k
                        measured on 1 of 2 run(s); 1 unmeasured and EXCLUDED, never counted as zero
     tokens out / run : insufficient data (n=1)
     by model         :
         claude-opus-5-5                  8.0k out over 1 run(s)  100%
     harness          : claude-code=2
     ⚠ fan-out NOT observed on 2 of 2 run(s), and they are outside
       every fan-out figure above — 0 there means NOT LOOKED, not none:
         2 — window was not 'tree' scope, so no subagent transcript
             was ever read (SCHEMA.md §2.5)
     routing          : on-tier 0 · drifted 1 · unknown 1 (observed, never enforced)
     paid for by      : subscription 1
     work             : 2 REQ touch(es) · 2 file(s) written

  [metrics-report]  10 run(s)
     wall clock       : total 35m57s · median 1m06s · max 24m53s   (n=10 timed)
     tokens           : out 108.0k · in 332 · cache-read 84.2M · cache-write 229.3k
                        measured on 10 of 10 run(s)
     tokens out / run : 10.8k   (median 6.1k)
     by model         :
         claude-opus-5-5                103.4k out over 9 run(s)  96%
         claude-fable-5-1                 4.6k out over 1 run(s)  4%
     harness          : claude-code=10
     subagents        : 0 spawn(s) over 5 observed run(s) (median 0, max 0; 0 run(s) fanned out)
                        0 output tokens in subagents = 0% of this phase's observed output
     ⚠ fan-out NOT observed on 5 of 10 run(s), and they are outside
       every fan-out figure above — 0 there means NOT LOOKED, not none:
         5 — window was not 'tree' scope, so no subagent transcript
             was ever read (SCHEMA.md §2.5)
     routing          : on-tier 0 · drifted 10 · unknown 0 (observed, never enforced)
     paid for by      : subscription 10
     by mode          : (in the order they ran)
         report                  7 run(s)    30m42s     69.8k out   14 file(s)
         docs                    1 run(s)     2m02s      8.2k out    2 file(s)
         —                       2 run(s)     3m13s     30.0k out    4 file(s)
     work             : 0 REQ touch(es) · 20 file(s) written

  [triage-and-fix]  37 run(s)
     wall clock       : total 25h51m · median 1m35s · max 6h06m   (n=37 timed)
     tokens           : out 3.7M · in 9.7k · cache-read 1313.3M · cache-write 25.2M
                        measured on 36 of 37 run(s); 1 unmeasured and EXCLUDED, never counted as zero
     tokens out / run : 103.7k   (median 20.4k)
     by model         :
         claude-opus-5-5                  2.8M out over 26 run(s)  74%
         claude-sonnet-5-5              412.0k out over 4 run(s)  11%
         claude-fable-5-2               350.1k out over 7 run(s)  9%
         anthropic/claude-sonnet-5-5    199.1k out over 1 run(s)  5%
     harness          : claude-code=36  opencode=1
     subagents        : 10 spawn(s) over 18 observed run(s) (median 0.0, max 2; 7 run(s) fanned out)
                        647.2k output tokens in subagents = 30% of this phase's observed output
     ⚠ fan-out NOT observed on 19 of 37 run(s), and they are outside
       every fan-out figure above — 0 there means NOT LOOKED, not none:
         19 — window was not 'tree' scope, so no subagent transcript
             was ever read (SCHEMA.md §2.5)
     declared by agent: none=6  builder=2  general-purpose=2  tf-test-writer=2  explore=1  general-purpose:button-walk=1  general-purpose:padding-and-ellipsis=1  trblazeui=1
       (declared 16 vs measured 10 — `subagents` is typed by the agent,
        `subagent_runs` is counted from the harness store; SCHEMA §2.6.
        Where they disagree the MEASURED one is right.)
     routing          : on-tier 0 · drifted 36 · unknown 1 (observed, never enforced)
     cost (opencode)  : $58.165242 over 1 record(s) — MEASURED, never pooled across harness
     paid for by      : subscription 35 · unknown 1
     by mode          : (in the order they ran)
         fix                    36 run(s)    25h39m      3.7M out  322 file(s)  [1 unmeasured]
         docs                    1 run(s)    12m05s     44.6k out    4 file(s)
     work             : 322 REQ touch(es) · 326 file(s) written

  [verify-phase]  122 run(s)
     wall clock       : total 98h01m · median 28m52s · max 7h25m   (n=119 timed, 3 derived from the record's own timestamps)
     tokens           : out 4.8M · in 2.7M · cache-read 2146.6M · cache-write 21.2M
                        measured on 115 of 122 run(s); 7 unmeasured and EXCLUDED, never counted as zero
     tokens out / run : 41.8k   (median 15.8k)
     by model         :
         claude-opus-5-5                  3.1M out over 76 run(s)  65%
         claude-sonnet-5-5                1.0M out over 14 run(s)  21%
         claude-fable-5-1               469.7k out over 6 run(s)  10%
         claude-fable-5-2               122.7k out over 6 run(s)  3%
         opencode-go/kimi-k2.7-code      42.8k out over 19 run(s)  1%
         claude-haiku-5-5                31.9k out over 1 run(s)  1%
         <synthetic>                         0 out over 3 run(s)  0%
     harness          : claude-code=100  opencode=22
     subagents        : 54 spawn(s) over 86 observed run(s) (median 0.0, max 12; 29 run(s) fanned out)
                        1.0M output tokens in subagents = 28% of this phase's observed output
     ⚠ fan-out NOT observed on 36 of 122 run(s), and they are outside
       every fan-out figure above — 0 there means NOT LOOKED, not none:
         36 — window was not 'tree' scope, so no subagent transcript
             was ever read (SCHEMA.md §2.5)
     routing          : on-tier 0 · drifted 115 · unknown 7 (observed, never enforced)
     cost (opencode)  : $12.149745 over 19 record(s) — MEASURED, never pooled across harness
     paid for by      : plan 19 · subscription 96
     plan allowance   : $12.149745 used over 19 run(s) on a monthly plan. This is
                        the provider's own meter against a PER-MODEL
                        allowance, not an invoice — and it is what runs out
                        and sends a tier to its fallback.
         opencode-go/kimi-k2.7-code     $12.149745 of allowance
     by mode          : (in the order they ran)
         —                      115 run(s)    96h20m      4.7M out  244 file(s)  [4 unmeasured]
         verify                  7 run(s)     1h40m     58.1k out   32 file(s)  [3 unmeasured]
     work             : 4453 REQ touch(es) · 276 file(s) written


------------------------------------------------------------------------------
MISSES — what was missed, who missed it, what the fix cost (SCHEMA.md §5.5)
------------------------------------------------------------------------------
  misses logged       : 976   (146 open, 830 resolved, 0 wont-fix; 891 fix records)
  design-miss share   : 5%   (miss_class=unspecified-gap — the spec, not the build)
  found by a human    : 16%   (found_by owner/production — reported BESIDE the
                        gates.jsonl escape rate above, never merged with it)
  miss classes        :
      regression                445  46%
      partial-implementation    403  41%
      wrong-behaviour            66  7%
      unspecified-gap            44  5%
      other                       7  1%
      spec-contradiction          7  1%
      missed-requirement          4  0%
  found by            : gate=772  owner=157  agent-review=37  self-smoke=10
  why it was missed   : (149 of 976 misses assessed)
      insufficient-verify-method  105  70%
      missing-checklist-item       32  21%
      other                         5  3%
      ambiguous-acceptance          4  3%
      dependency-not-declared       2  1%
      instruction-ignored           1  1%
     ⚠ 20 escape(s) carry no why_missed — something got past every gate and
       nothing recorded why. That is the most valuable record in the stream.
       Complete it: tf-emit.sh --amend <miss_id> why_missed <value>  (§5.5.7)
  whose gap           : (174 of 976 misses sorted)
      weak-check    125  72%   the check was too weak
      spec           41  24%   the app's spec did not say it
      unsaid          7  4%    the framework never said it
      ignored         1  1%    said and ignored
  amendments folded   : 6 field(s) completed by miss-amend records (§5.5.7)
  owner reviews       : 6 review(s), 31 correction(s) given — day1-review=6
     tokens to produce the reviewed output : 531548.3 (n=6)
     tokens to apply the corrections       : 486687.7 (n=6)

  ATTRIBUTION — linked records only (507 of 976; 469 excluded as inferred/unknown)
     Excluded records named a phase no runs.jsonl record backs, so their model
     is unknown. A per-model rate computed from guesses is a routing decision
     made on invented evidence — SCHEMA.md §6, third separation.
     by origin phase : build-phase=301  fix-issues=206
     by origin agent : trblazeui=427  tf-builder=40  flow-master=29  none=7  builder=4
     by origin model : claude-opus-5-5=317  claude-sonnet-5-5=190

  DISCOVERY AND FIX COST PER MISS — tokens out; a share is labelled, never an even split of discovery
     discovery per miss : 26192.2 tokens out, 24.8 min   (n=20 measured, 236 not measured, 720 before 2026-11-05)
     MISS-Chatur-20261128-49    REQ-FN-111   found: not measured (one verify pass found 15 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-50    REQ-FN-112   found: not measured (one verify pass found 15 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-51    REQ-FN-114   found: not measured (one verify pass found 15 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-52    REQ-FN-116   found: not measured (one verify pass found 15 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-53    REQ-UI-092   found: not measured (one verify pass found 15 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-54    REQ-UI-096   found: not measured (one verify pass found 15 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-55    REQ-UI-097   found: not measured (one verify pass found 15 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-56    REQ-UI-105   found: not measured (one verify pass found 15 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-57    REQ-FN-305   found: not measured (one verify pass found 15 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-58    REQ-FN-076   found: not measured (one verify pass found 11 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-59    REQ-UI-067   found: not measured (one verify pass found 11 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-60    REQ-FN-077   found: not measured (one verify pass found 11 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-61    REQ-FN-078   found: not measured (one verify pass found 11 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-62    REQ-FN-079   found: not measured (one verify pass found 11 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-63    REQ-FN-080   found: not measured (one verify pass found 11 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-64    REQ-UI-107   found: not measured (one verify pass found 11 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-65    REQ-FN-306   found: not measured (one verify pass found 11 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-66    REQ-FN-307   found: not measured (one verify pass found 11 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-67    REQ-UI-121   found: not measured (one verify pass found 11 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261128-68    REQ-FN-324   found: not measured (one verify pass found 11 defects at once; its wi) fix: no fix yet
     … 236 earlier misses in the JSON (--json)

  REWORK COST — measured and apportioned are separate columns, never one number
     sole (measured)   : 3 fix records
        tokens out per miss : 222562.0   (n=3 priced)
        USD per miss        : no measured dollars (0 priced records)
           Claude Code carries cost_usd:null permanently and is NEVER
           priced from a rate card here (SCHEMA.md §4). Real dollars come from
           OpenCode runs; token counts are the honest figure everywhere else.
     shared (apportioned): 651 fix records — equal division, NOT a measurement
        tokens out per miss : 6327.7   (n=651 priced)
     unattributable    : 237 fix records with no usable token window
        A miss fixed inline, with no distinct run record, cannot be costed.
        It counts toward the miss count and contributes nothing to the money.
------------------------------------------------------------------------------
ESTIMATE AGAINST ACTUAL (SCHEMA.md §2.8) — an estimate never pools with a measurement
  no estimates yet: run *estimate-phase {App} before *build-phase (docs/metrics/estimates.jsonl)
==============================================================================
```
