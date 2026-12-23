# Chatur — Metrics

Refreshed 2026-12-23 by `*triage-and-fix Chatur` (Mac run, the leftovers of phase 1). The figures are `bash .tfcore/telemetry/tf-metrics.sh --report .` as printed; nothing here is computed by hand.

```
==============================================================================
TechieFlow development telemetry
==============================================================================
  Chatur           app        gates 6288 (0 backfilled)  runs 281  sessions  57  commits   42  misses 1231

------------------------------------------------------------------------------
LIVE records — written at the moment of the event
------------------------------------------------------------------------------
  [app]  6288 records, 301 REQs scored
     first-pass rate     : 41%
     escape rate         : 37%
     gate catch dist.    : (2751 failures)
         acceptance      208  8%
         render         1318  48%
         visual           78  3%
         mockup-parity  1018  37%  <- see coverage below (added 2026-08-31)
         escaped         129  5%  <- escaped: NO gate caught it
     perf gate          : not yet run on this data (gate added 2026-08-10)
     assets gate        : ran on 4421 records, caught 0 -> 0%
                          (share of the distribution above is NOT this rate)
     mockup-parity gate : ran on 5046 records, caught 1018 -> 20%
                          (share of the distribution above is NOT this rate)
     test-users gate    : ran on 3114 records, caught 0 -> 0%
                          (share of the distribution above is NOT this rate)

  1 run record(s) VOIDED — named by a run-void record as wrong, so they are
  in no figure above. Both records stay on the stream; nothing was deleted:
    Chatur handoff-phase 2026-11-23T01:07:49Z — written twice by mistake; the record started 01:07:45Z stands

------------------------------------------------------------------------------
POOLABLE — comparable across project_type and provenance
------------------------------------------------------------------------------
  runs total          : 281   amend-docs=13 build-phase=29 day1-greenfield=7 facilitate-brainstorming-session=1 fix-issues=19 handoff-phase=5 log-miss=2 metrics-report=11 triage-and-fix=43 verify-phase=151
  rework ratio        : 269%   (fix-mode runs / build-phase runs)
  batch size (median) : 18 REQs per build-phase run
  REQ throughput      : 34.29 REQs/hour (median across runs)
  sessions / tokens   : 57 sessions, 20,608,440 total tokens
  tokens per Verified : 5826.5   (what you were BILLED is never estimated — SCHEMA.md §4)
  commit cadence      : 1.68 commits/active day (42 commits over 25 days)
                        (18 duplicate session_id(s) collapsed — normal for
                         OpenCode, which snapshots cumulatively; SCHEMA.md §4)

------------------------------------------------------------------------------
EFFORT PER PHASE — time, tokens, model, fan-out (SCHEMA.md §2 / §2.5 / §2.6)
------------------------------------------------------------------------------
  281 live run record(s). Token-window coverage: absent=1  main=82  none=13  tree=185
  duration: 276 of 281 record(s) usable, 5 record no elapsed time
  A window is only as good as its scope: 'tree' saw the subagents, 'main'
  did not look, 'none'/absent measured nothing at all and is excluded from
  every token figure below rather than averaged in as a zero.

  phase             runs     time  tok-out    tok-in    %out   %time
  ------------------------------------------------------------------
  amend-docs          13    2h25m   521.4k      1.4k      2%      1%
  build-phase         29   48h41m     9.7M     33.3k     40%     21%
  day1-greenfield      7   27h10m     3.0M      4.6k     13%     11%
  facilitate-brain     1    1h02m    69.0k       210      0%      0%
  fix-issues          19    8h39m     1.0M      4.0k      4%      4%
  handoff-phase        5    1h46m   399.9k       498      2%      1%
  log-miss             2    0m46s     8.0k        34      0%      0%
  metrics-report      11   36m42s   109.3k       342      0%      0%
  triage-and-fix      43   27h37m     3.9M     10.0k     16%     12%
  verify-phase       151  118h59m     5.4M      2.9M     22%     50%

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

  [build-phase]  29 run(s)
     wall clock       : total 48h41m · median 1h00m · max 11h52m   (n=28 timed)
     tokens           : out 9.7M · in 33.3k · cache-read 3412.9M · cache-write 95.5M
                        measured on 27 of 29 run(s); 2 unmeasured and EXCLUDED, never counted as zero
     tokens out / run : 359.7k   (median 209.9k)
     by model         :
         claude-sonnet-5-5                3.4M out over 23 run(s)  35%
         claude-opus-5-5                  2.9M out over 23 run(s)  30%
         claude-sonnet-5                  2.8M out over 1 run(s)  29%
         claude-sonnet-5-6              521.4k out over 1 run(s)  5%
         claude-opus-5-6                 54.1k out over 1 run(s)  1%
         <synthetic>                         0 out over 1 run(s)  0%
     harness          : claude-code=29
     subagents        : 124 spawn(s) over 27 observed run(s) (median 3, max 21; 24 run(s) fanned out)
                        6.6M output tokens in subagents = 68% of this phase's observed output
     ⚠ fan-out NOT observed on 2 of 29 run(s), and they are outside
       every fan-out figure above — 0 there means NOT LOOKED, not none:
         2 — window was not 'tree' scope, so no subagent transcript
             was ever read (SCHEMA.md §2.5)
     declared by agent: trblazeui=26  tf-builder=15  tf-test-writer=3  builder=2  general-purpose=2  techierag=1
       (declared 49 vs measured 124 — `subagents` is typed by the agent,
        `subagent_runs` is counted from the harness store; SCHEMA §2.6.
        Where they disagree the MEASURED one is right.)
     routing          : on-tier 0 · drifted 27 · unknown 2 (observed, never enforced)
     paid for by      : subscription 27
     by mode          : (in the order they ran)
         fix                    17 run(s)    16h39m      2.9M out  319 file(s)  [2 unmeasured]
         build                  11 run(s)    28h12m      6.6M out  396 file(s)
         yolo                    1 run(s)     3h49m    269.7k out    0 file(s)
     work             : 643 REQ touch(es) · 715 file(s) written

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

  [metrics-report]  11 run(s)
     wall clock       : total 36m42s · median 0m57s · max 24m53s   (n=11 timed)
     tokens           : out 109.3k · in 342 · cache-read 86.3M · cache-write 232.2k
                        measured on 11 of 11 run(s)
     tokens out / run : 9.9k   (median 4.6k)
     by model         :
         claude-opus-5-5                104.7k out over 10 run(s)  96%
         claude-fable-5-1                 4.6k out over 1 run(s)  4%
     harness          : claude-code=11
     subagents        : 0 spawn(s) over 5 observed run(s) (median 0, max 0; 0 run(s) fanned out)
                        0 output tokens in subagents = 0% of this phase's observed output
     ⚠ fan-out NOT observed on 6 of 11 run(s), and they are outside
       every fan-out figure above — 0 there means NOT LOOKED, not none:
         6 — window was not 'tree' scope, so no subagent transcript
             was ever read (SCHEMA.md §2.5)
     routing          : on-tier 0 · drifted 11 · unknown 0 (observed, never enforced)
     paid for by      : subscription 11
     by mode          : (in the order they ran)
         report                  8 run(s)    31m27s     71.1k out   16 file(s)
         docs                    1 run(s)     2m02s      8.2k out    2 file(s)
         —                       2 run(s)     3m13s     30.0k out    4 file(s)
     work             : 0 REQ touch(es) · 22 file(s) written

  [triage-and-fix]  43 run(s)
     wall clock       : total 27h37m · median 5m41s · max 6h06m   (n=43 timed)
     tokens           : out 3.9M · in 10.0k · cache-read 1345.5M · cache-write 25.7M
                        measured on 40 of 43 run(s); 3 unmeasured and EXCLUDED, never counted as zero
     tokens out / run : 96.3k   (median 25.0k)
     by model         :
         claude-opus-5-5                  2.8M out over 28 run(s)  74%
         claude-sonnet-5-5              439.8k out over 5 run(s)  11%
         claude-fable-5-2               350.1k out over 7 run(s)  9%
         anthropic/claude-sonnet-5-5    199.1k out over 1 run(s)  5%
         claude-opus-5-6                 27.9k out over 1 run(s)  1%
     harness          : claude-code=42  opencode=1
     subagents        : 10 spawn(s) over 18 observed run(s) (median 0.0, max 2; 7 run(s) fanned out)
                        647.2k output tokens in subagents = 30% of this phase's observed output
     ⚠ fan-out NOT observed on 25 of 43 run(s), and they are outside
       every fan-out figure above — 0 there means NOT LOOKED, not none:
         25 — window was not 'tree' scope, so no subagent transcript
             was ever read (SCHEMA.md §2.5)
     declared by agent: none=7  builder=2  general-purpose=2  tf-test-writer=2  explore=1  general-purpose:button-walk=1  general-purpose:padding-and-ellipsis=1  trblazeui=1
       (declared 17 vs measured 10 — `subagents` is typed by the agent,
        `subagent_runs` is counted from the harness store; SCHEMA §2.6.
        Where they disagree the MEASURED one is right.)
     routing          : on-tier 0 · drifted 40 · unknown 3 (observed, never enforced)
     cost (opencode)  : $58.165242 over 1 record(s) — MEASURED, never pooled across harness
     paid for by      : subscription 39 · unknown 1
     by mode          : (in the order they ran)
         fix                    42 run(s)    27h25m      3.8M out  336 file(s)  [3 unmeasured]
         docs                    1 run(s)    12m05s     44.6k out    4 file(s)
     work             : 340 REQ touch(es) · 340 file(s) written

  [verify-phase]  151 run(s)
     wall clock       : total 118h59m · median 28m03s · max 7h25m   (n=148 timed, 3 derived from the record's own timestamps)
     tokens           : out 5.4M · in 2.9M · cache-read 2428.0M · cache-write 23.7M
                        measured on 144 of 151 run(s); 7 unmeasured and EXCLUDED, never counted as zero
     tokens out / run : 37.5k   (median 15.1k)
     by model         :
         claude-opus-5-5                  3.5M out over 89 run(s)  65%
         claude-sonnet-5-5                1.1M out over 24 run(s)  21%
         claude-fable-5-1               469.7k out over 6 run(s)  9%
         claude-fable-5-2               122.7k out over 6 run(s)  2%
         claude-opus-5-6                 50.9k out over 3 run(s)  1%
         opencode-go/kimi-k2.7-code      42.8k out over 19 run(s)  1%
         openai/gpt-6.3-astra            42.3k out over 5 run(s)  1%
         claude-haiku-5-5                31.9k out over 1 run(s)  1%
         <synthetic>                         0 out over 3 run(s)  0%
     harness          : claude-code=124  opencode=27
     subagents        : 69 spawn(s) over 102 observed run(s) (median 0.0, max 12; 37 run(s) fanned out)
                        1.2M output tokens in subagents = 31% of this phase's observed output
     ⚠ fan-out NOT observed on 49 of 151 run(s), and they are outside
       every fan-out figure above — 0 there means NOT LOOKED, not none:
         49 — window was not 'tree' scope, so no subagent transcript
             was ever read (SCHEMA.md §2.5)
     routing          : on-tier 0 · drifted 144 · unknown 7 (observed, never enforced)
     cost (opencode)  : $12.149745 over 24 record(s) — MEASURED, never pooled across harness
     paid for by      : plan 19 · subscription 120 · unknown 5
     plan allowance   : $12.149745 used over 19 run(s) on a monthly plan. This is
                        the provider's own meter against a PER-MODEL
                        allowance, not an invoice — and it is what runs out
                        and sends a tier to its fallback.
         opencode-go/kimi-k2.7-code     $12.149745 of allowance
     by mode          : (in the order they ran)
         —                      144 run(s)   117h19m      5.3M out  302 file(s)  [4 unmeasured]
         verify                  7 run(s)     1h40m     58.1k out   32 file(s)  [3 unmeasured]
     work             : 5959 REQ touch(es) · 334 file(s) written


------------------------------------------------------------------------------
MISSES — what was missed, who missed it, what the fix cost (SCHEMA.md §5.5)
------------------------------------------------------------------------------
  misses logged       : 1231   (333 open, 898 resolved, 0 wont-fix; 974 fix records)
  design-miss share   : 4%   (miss_class=unspecified-gap — the spec, not the build)
  found by a human    : 13%   (found_by owner/production — reported BESIDE the
                        gates.jsonl escape rate above, never merged with it)
  miss classes        :
      regression                606  49%
      partial-implementation    492  40%
      wrong-behaviour            71  6%
      unspecified-gap            44  4%
      other                       7  1%
      spec-contradiction          7  1%
      missed-requirement          4  0%
  found by            : gate=1022  owner=161  agent-review=37  self-smoke=11
  why it was missed   : (151 of 1231 misses assessed)
      insufficient-verify-method  107  71%
      missing-checklist-item       32  21%
      other                         5  3%
      ambiguous-acceptance          4  3%
      dependency-not-declared       2  1%
      instruction-ignored           1  1%
     ⚠ 24 escape(s) carry no why_missed — something got past every gate and
       nothing recorded why. That is the most valuable record in the stream.
       Complete it: tf-emit.sh --amend <miss_id> why_missed <value>  (§5.5.7)
  whose gap           : (181 of 1231 misses sorted)
      weak-check    132  73%   the check was too weak
      spec           41  23%   the app's spec did not say it
      unsaid          7  4%    the framework never said it
      ignored         1  1%    said and ignored
  amendments folded   : 7 field(s) completed by miss-amend records (§5.5.7)
  owner reviews       : 6 review(s), 31 correction(s) given — day1-review=6
     tokens to produce the reviewed output : 531548.3 (n=6)
     tokens to apply the corrections       : 486687.7 (n=6)
  withdrawn           : 1 miss(es) named by a miss-void, in no figure above:
     MISS-Chatur-20261223-01 — Wrong finder: it says the owner found this. The mockup check of the verify run of 2026-12-23T05:13:49Z found it; logged again as MISS-Chatur-20261223-02.

  ATTRIBUTION — linked records only (706 of 1231; 525 excluded as inferred/unknown)
     Excluded records named a phase no runs.jsonl record backs, so their model
     is unknown. A per-model rate computed from guesses is a routing decision
     made on invented evidence — SCHEMA.md §6, third separation.
     by origin phase : build-phase=437  fix-issues=269
     by origin agent : trblazeui=555  tf-builder=98  flow-master=40  none=7  builder=6
     by origin model : claude-opus-5-5=410  claude-sonnet-5-5=296

  DISCOVERY AND FIX COST PER MISS — tokens out; a share is labelled, never an even split of discovery
     discovery per miss : 25252.8 tokens out, 24.8 min   (n=21 measured, 490 not measured, 720 before 2026-11-05)
     MISS-Chatur-20261215-23    REQ-UI-034   found: not measured (one verify pass found 33 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261215-24    REQ-FN-037   found: not measured (one verify pass found 33 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261215-25    REQ-FN-038   found: not measured (one verify pass found 33 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261215-26    REQ-FN-039   found: not measured (one verify pass found 33 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261215-27    REQ-FN-040   found: not measured (one verify pass found 33 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261215-28    REQ-FN-042   found: not measured (one verify pass found 33 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261215-29    REQ-UI-036   found: not measured (one verify pass found 33 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261215-30    REQ-UI-037   found: not measured (one verify pass found 33 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261215-31    REQ-UI-038   found: not measured (one verify pass found 33 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261215-32    REQ-FN-044   found: not measured (one verify pass found 33 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261215-33    REQ-UI-041   found: not measured (one verify pass found 33 defects at once; its wi) fix: no fix yet
     MISS-Chatur-20261215-34    REQ-UI-115   found: not measured (one verify pass found 7 defects at once; its win) fix: no fix yet
     MISS-Chatur-20261215-35    REQ-FN-317   found: not measured (one verify pass found 7 defects at once; its win) fix: no fix yet
     MISS-Chatur-20261215-36    REQ-FN-322   found: not measured (one verify pass found 7 defects at once; its win) fix: no fix yet
     MISS-Chatur-20261215-37    REQ-FN-328   found: not measured (one verify pass found 7 defects at once; its win) fix: no fix yet
     MISS-Chatur-20261215-38    REQ-UI-132   found: not measured (one verify pass found 7 defects at once; its win) fix: no fix yet
     MISS-Chatur-20261215-39    REQ-FN-330   found: not measured (one verify pass found 7 defects at once; its win) fix: no fix yet
     MISS-Chatur-20261215-40    REQ-NFR-021  found: not measured (one verify pass found 7 defects at once; its win) fix: no fix yet
     MISS-Chatur-20261223-02    REQ-UI-016   found: not measured (logged again to correct who found it; its own fi) fix: 38.4k tokens (apportioned 1/15)
     MISS-Chatur-20261223-03    REQ-NFR-010  found: not measured (seen during this morning's run; logged after the) fix: 27.9k tokens
     … 491 earlier misses in the JSON (--json)

  REWORK COST — measured and apportioned are separate columns, never one number
     sole (measured)   : 4 fix records
        tokens out per miss : 173905.8   (n=4 priced)
        USD per miss        : no measured dollars (0 priced records)
           Claude Code carries cost_usd:null permanently and is NEVER
           priced from a rate card here (SCHEMA.md §4). Real dollars come from
           OpenCode runs; token counts are the honest figure everywhere else.
     shared (apportioned): 686 fix records — equal division, NOT a measurement
        tokens out per miss : 6337.0   (n=686 priced)
     unattributable    : 284 fix records with no usable token window
        A miss fixed inline, with no distinct run record, cannot be costed.
        It counts toward the miss count and contributes nothing to the money.
------------------------------------------------------------------------------
ESTIMATE AGAINST ACTUAL (SCHEMA.md §2.8) — an estimate never pools with a measurement
  no estimates yet: run *estimate-phase {App} before *build-phase (docs/metrics/estimates.jsonl)
==============================================================================
```
