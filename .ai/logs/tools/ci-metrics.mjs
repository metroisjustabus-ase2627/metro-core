#!/usr/bin/env node
// Pipeline-behaviour metrics for the report (docs/metrics-plan.md, M9 and M10).
//
// 1. Export the runs (and, optionally, their jobs) with the GitHub CLI:
//      gh run list -R metroisjustabus-ase2627/<repo> -L 200 \
//        --json databaseId,name,headBranch,headSha,event,status,conclusion,createdAt,updatedAt,workflowName \
//        > docs/evidence/runs-<repo>.json
//      # optional, one call per run (see the loop in docs/metrics-plan.md):
//      gh run view <id> -R metroisjustabus-ase2627/<repo> --json jobs
//    Jobs file format: [{ "runId": <id>, "jobs": [ { name, conclusion, startedAt, completedAt } ] }]
//
// 2. Summarise:
//      node .ai/logs/tools/ci-metrics.mjs docs/evidence/runs-<repo>.json [docs/evidence/jobs-<repo>.json] > docs/evidence/ci-metrics-<repo>.md
//
// No network access and no dependencies: it only reads the exported JSON.

import fs from 'node:fs';

const [runsFile, jobsFile] = process.argv.slice(2);
if (!runsFile) {
  console.error('Usage: ci-metrics.mjs <runs.json> [jobs.json]');
  process.exit(1);
}

const runs = JSON.parse(fs.readFileSync(runsFile, 'utf8'));
const jobsByRun = new Map();
if (jobsFile) {
  for (const r of JSON.parse(fs.readFileSync(jobsFile, 'utf8'))) jobsByRun.set(r.runId, r.jobs || []);
}

const secs = (a, b) => (new Date(b) - new Date(a)) / 1000;
const median = (xs) => {
  if (!xs.length) return null;
  const s = [...xs].sort((a, b) => a - b);
  const m = Math.floor(s.length / 2);
  return s.length % 2 ? s[m] : (s[m - 1] + s[m]) / 2;
};
const fmt = (s) => (s == null ? '–' : s >= 60 ? `${Math.floor(s / 60)}m ${Math.round(s % 60)}s` : `${Math.round(s)}s`);
const pct = (a, b) => (b ? `${Math.round((100 * a) / b)} %` : '–');

const completed = runs.filter((r) => r.status === 'completed');
const dates = runs.map((r) => r.createdAt).sort();

const out = [];
out.push('# Pipeline metrics');
out.push('');
out.push(`Generated ${new Date().toISOString()} from \`${runsFile}\`${jobsFile ? ` and \`${jobsFile}\`` : ''}. Do not edit by hand.`);
out.push('');
out.push(`Period: ${dates[0]?.slice(0, 10) ?? '–'} to ${dates.at(-1)?.slice(0, 10) ?? '–'} · ${runs.length} runs (${completed.length} completed).`);
out.push('');

// Per workflow
out.push('## Runs per workflow');
out.push('');
out.push('| Workflow | Runs | Success | Failure | Skipped / cancelled | Success rate | Median duration |');
out.push('| --- | ---: | ---: | ---: | ---: | ---: | ---: |');
const byWf = groupBy(completed, (r) => r.workflowName || r.name);
for (const [wf, rs] of [...byWf].sort()) {
  const ok = rs.filter((r) => r.conclusion === 'success').length;
  const ko = rs.filter((r) => r.conclusion === 'failure').length;
  const other = rs.length - ok - ko;
  const durations = rs.filter((r) => r.conclusion === 'success' || r.conclusion === 'failure').map((r) => secs(r.createdAt, r.updatedAt));
  out.push(`| ${wf} | ${rs.length} | ${ok} | ${ko} | ${other} | ${pct(ok, ok + ko)} | ${fmt(median(durations))} |`);
}
out.push('');
out.push('Success rate counts only runs that ended in success or failure. A *skipped* deployment means its guard condition was false (for example, no runner configured yet).');
out.push('');

// Per branch and event
out.push('## Runs per branch and trigger');
out.push('');
out.push('| Branch | Event | Runs | Failures |');
out.push('| --- | --- | ---: | ---: |');
const byBranch = groupBy(completed, (r) => `${r.headBranch}|${r.event}`);
for (const [key, rs] of [...byBranch].sort()) {
  const [branch, event] = key.split('|');
  out.push(`| \`${branch}\` | ${event} | ${rs.length} | ${rs.filter((r) => r.conclusion === 'failure').length} |`);
}
out.push('');

// Failures: which gate stopped the change
const failures = completed.filter((r) => r.conclusion === 'failure');
out.push('## Failed runs (which gate stopped the change)');
out.push('');
if (!failures.length) {
  out.push('No failed runs in this period.');
} else {
  out.push('| Date | Workflow | Branch | Commit | Failed job(s) |');
  out.push('| --- | --- | --- | --- | --- |');
  for (const r of failures.sort((a, b) => a.createdAt.localeCompare(b.createdAt))) {
    const jobs = jobsByRun.get(r.databaseId);
    const failed = jobs ? jobs.filter((j) => j.conclusion === 'failure').map((j) => j.name).join(', ') || '–' : '(jobs not exported)';
    out.push(`| ${r.createdAt.slice(0, 16).replace('T', ' ')} | ${r.workflowName || r.name} | \`${r.headBranch}\` | \`${r.headSha.slice(0, 7)}\` | ${failed} |`);
  }
}
out.push('');

// Job-level durations
if (jobsByRun.size) {
  out.push('## Job durations (successful jobs)');
  out.push('');
  out.push('| Job | Executions | Failures | Median duration |');
  out.push('| --- | ---: | ---: | ---: |');
  const allJobs = [...jobsByRun.values()].flat().filter((j) => j.startedAt && j.completedAt && j.conclusion !== 'skipped');
  for (const [name, js] of [...groupBy(allJobs, (j) => j.name)].sort()) {
    const okDur = js.filter((j) => j.conclusion === 'success').map((j) => secs(j.startedAt, j.completedAt));
    out.push(`| ${name} | ${js.length} | ${js.filter((j) => j.conclusion === 'failure').length} | ${fmt(median(okDur))} |`);
  }
  out.push('');
}

// Feedback loop on main: time from a failure to the next success of the same workflow
out.push('## Recovery time on `main`');
out.push('');
const mainRuns = completed.filter((r) => r.headBranch === 'main').sort((a, b) => a.createdAt.localeCompare(b.createdAt));
const recoveries = [];
for (const [i, r] of mainRuns.entries()) {
  if (r.conclusion !== 'failure') continue;
  const next = mainRuns.slice(i + 1).find((n) => (n.workflowName || n.name) === (r.workflowName || r.name) && n.conclusion === 'success');
  if (next) recoveries.push({ wf: r.workflowName || r.name, from: r.createdAt, to: next.updatedAt });
}
if (!recoveries.length) {
  out.push('No failure on `main` followed by a recovery in this period.');
} else {
  out.push('| Workflow | Failed at | Green again at | Time to recover |');
  out.push('| --- | --- | --- | ---: |');
  for (const x of recoveries) out.push(`| ${x.wf} | ${x.from.slice(0, 16).replace('T', ' ')} | ${x.to.slice(0, 16).replace('T', ' ')} | ${fmt(secs(x.from, x.to))} |`);
}
out.push('');

console.log(out.join('\n'));

function groupBy(xs, key) {
  const m = new Map();
  for (const x of xs) {
    const k = key(x);
    if (!m.has(k)) m.set(k, []);
    m.get(k).push(x);
  }
  return m;
}
