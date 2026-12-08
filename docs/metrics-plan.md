# Metrics plan — evidence for "Measurement & Critical Analysis"

Status: proposed 2026-12-03 (Filippo, drafted with Claude). Identical copy in `metro-core` and `metro-web`.

The statement gives 30 % of the grade to *"collection and analysis of development evidence and metrics, including AI/agent effectiveness, autonomy, human intervention, defects, rework, validation results, and pipeline behavior"*. This file says what we measure, where each number comes from, and which question it answers in the final report. It uses only data we already produce; nothing here needs new infrastructure.

## 1. What we measure

| # | Metric | Source | How to collect | Report question |
| --- | --- | --- | --- | --- |
| M1 | Prompts per member, tool and model | `.ai/logs/sessions/*/*.jsonl` | `node .ai/logs/tools/report.mjs` → `.ai/logs/summary.md` | Who used which agent, for what kind of task? |
| M2 | Iterations per task (prompts per session) | same | `summary.md` | How many attempts did an agent need before a usable result? |
| M3 | Human decision on AI output: accepted / modified / rejected / deferred | `review` events | `summary.md` | How autonomous were the agents? How often did a person have to step in? |
| M4 | Human review and fix time (minutes) | `review --minutes` | `summary.md` | What did supervision cost compared with the work produced? |
| M5 | Defects found in AI output | `review --defects`, review findings `F*` in each `review.md` | `summary.md` + count of `F*` rows identified by human vs AI | Which defects did agents introduce, and who caught them: a test, an AI review, or a person? |
| M6 | Rework: specs and code changed after acceptance | Git history of `.ai/sdd/specs/**` and `src/**` | `git log --follow --oneline <file>` per feature | Which artifacts had to be redone, and why? |
| M7 | Test baseline → final result per scenario | each feature's `validation.md` | Table "Final result" (Pass / Fail / Not run) | Did the tests fail first and pass after the change (TDD)? Which scenarios are still unproven? |
| M8 | Tests and coverage per run | CI artifacts (TRX, Cobertura) | download from the Actions run | How much of the code do the tests exercise? |
| M9 | Pipeline behaviour: runs, success rate, duration, failed gate, time to recover | GitHub Actions | *Actions → Metrics export → Run workflow* (`.github/workflows/metrics.yml`): the summary appears on the run page and the JSON + `ci-metrics.md` are attached as an artifact. Copy them to `docs/evidence/`. Locally: see §5. | How often did the gates stop a bad change? How long is the feedback loop? |
| M10 | Deployments and rollbacks | `cd-dev.yml`, `cd-prod.yml` runs; `/health` version | same export as M9 (rows *CD - Development* and *CDE - Production*); rollbacks from the job log | How many releases reached Dev/Prod, and did any rollback happen? |
| M11 | Commits linked to an AI session | `AI-Session:` commit trailer | `git log --grep "AI-Session:" --oneline \| wc -l` vs all commits | How much of the code base came from agent sessions? |

## 2. Rules so the numbers mean something

1. **Log every AI session.** Run `node .ai/logs/tools/setup.mjs` once per clone. Claude Code logs by itself; for other tools (Antigravity, claude.ai, Cursor) add the prompt and the review by hand, as in `.ai/logs/README.md`.
2. **Record a review for every AI output you keep or throw away**, with honest minutes and defects. `rejected` and `modified` are as valuable as `accepted`.
3. **Write the failing baseline in `validation.md` before coding.** Without it, M7 cannot show TDD.
4. **Do not edit `summary.md` by hand.** Regenerate it.

## 3. When

| Date | Action | Who |
| --- | --- | --- |
| Every working day | Log sessions and reviews | everyone |
| Dec 8 | Run *Metrics export* in both repos and copy the artifact to `docs/evidence/`; regenerate `summary.md`; count M5/M6/M11 | Person D |
| Dec 8–9 | Write the "Development evidence, metrics and critical analysis" section of the report from these numbers | Person D + one reviewer |

## 4. Known limits (to state in the report)

- Logging started on 2026-11-09; the Milestone 1 work with Cursor has no prompt logs.
- Some large sessions (for example the spec work of 2026-11-29) were logged as one prompt each, so M1–M2 under-count that work.
- Minutes in M4 are self-reported estimates.

## 5. Running the pipeline export locally

Needs the GitHub CLI (`gh auth login`), `jq` and Node.js. From the repository root (bash):

```bash
R=metroisjustabus-ase2627/metro-core   # or metro-web
mkdir -p docs/evidence
gh run list -R "$R" -L 300 --json databaseId,name,headBranch,headSha,event,status,conclusion,createdAt,updatedAt,workflowName > docs/evidence/runs.json
for id in $(jq -r '.[].databaseId' docs/evidence/runs.json); do
  gh run view "$id" -R "$R" --json jobs | jq --argjson id "$id" '{runId: $id, jobs: [.jobs[] | {name, conclusion, startedAt, completedAt}]}'
done | jq -s . > docs/evidence/jobs.json
node .ai/logs/tools/ci-metrics.mjs docs/evidence/runs.json docs/evidence/jobs.json > docs/evidence/ci-metrics.md
```

A first snapshot for `metro-core` (24 runs, 10–29 Nov 2026) is in `metro-core/docs/evidence/ci-metrics-metro-core-2026-12-03.md`. It already shows one gate at work: on 24 Nov the *Static Analysis and Security Checks* job (Gitleaks) stopped commit `2447b64` on `main`, and CI was green again 25 minutes later.
