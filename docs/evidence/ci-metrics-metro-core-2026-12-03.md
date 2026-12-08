# Pipeline metrics

Generated 2026-12-03T18:39:52.487Z from `docs/evidence/runs-metro-core-2026-12-03.json` and `docs/evidence/jobs-metro-core-2026-12-03.json`. Do not edit by hand.

Period: 2026-11-10 to 2026-11-29 · 24 runs (24 completed).

## Runs per workflow

| Workflow | Runs | Success | Failure | Skipped / cancelled | Success rate | Median duration |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| .github/workflows/deploy.yml | 1 | 0 | 1 | 0 | 0 % | 0s |
| CD - Development (VM) | 4 | 0 | 0 | 4 | – | – |
| CI | 19 | 18 | 1 | 0 | 95 % | 1m 6s |

Success rate counts only runs that ended in success or failure. A *skipped* deployment means its guard condition was false (for example, no runner configured yet).

## Runs per branch and trigger

| Branch | Event | Runs | Failures |
| --- | --- | ---: | ---: |
| `feature/ci-tests-quality` | pull_request | 1 | 0 |
| `feature/ci-tests-quality` | push | 1 | 0 |
| `feature/sdd-specifications-and-fixes` | push | 2 | 0 |
| `main` | push | 14 | 2 |
| `main` | workflow_dispatch | 2 | 0 |
| `main` | workflow_run | 4 | 0 |

## Failed runs (which gate stopped the change)

| Date | Workflow | Branch | Commit | Failed job(s) |
| --- | --- | --- | --- | --- |
| 2026-11-10 13:40 | .github/workflows/deploy.yml | `main` | `91f7097` | – |
| 2026-11-24 14:01 | CI | `main` | `2447b64` | Static Analysis and Security Checks |

## Job durations (successful jobs)

| Job | Executions | Failures | Median duration |
| --- | ---: | ---: | ---: |
| Build (Release) | 13 | 0 | 32s |
| Build and Unit Tests | 6 | 0 | 36s |
| Code quality | 6 | 0 | 45s |
| Docker image (GHCR) | 6 | 0 | 44s |
| Package Immutable Docker Image (GHCR) | 3 | 0 | 55s |
| Static Analysis and Security Checks | 6 | 1 | 49s |

## Recovery time on `main`

| Workflow | Failed at | Green again at | Time to recover |
| --- | --- | --- | ---: |
| CI | 2026-11-24 14:01 | 2026-11-24 14:26 | 25m 30s |

