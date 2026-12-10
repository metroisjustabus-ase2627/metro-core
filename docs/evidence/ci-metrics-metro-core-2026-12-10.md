# CI/CD pipeline metrics — metro-core (2026-12-10)

Source: GitHub Actions *Metrics export* run [48595586644](https://github.com/metroisjustabus-ase2627/metro-core/actions/runs/48595586644) on `main` @ `25ad86b`, generated 2026-12-10T16:41:43Z (job summary of `.github/workflows/metrics.yml`; the raw `runs.json`/`jobs.json` are in the run artifact `ci-metrics-metro-core`). Metrics M9 and M10 of `docs/metrics-plan.md`. Replaces the 2026-12-03 snapshot.

Period: 2026-11-10 to 2026-12-10 · 90 runs (89 completed).

## Runs per workflow
| Workflow | Runs | Success | Failure | Skipped / cancelled | Success rate | Median duration |
|---|---|---|---|---|---|---|
| .github/workflows/deploy.yml | 1 | 0 | 1 | 0 | 0 % | 0s |
| CD - Development (VM) | 20 | 15 | 1 | 4 | 94 % | 22s |
| CDE - Production (VM) | 5 | 3 | 2 | 0 | 60 % | 61m 45s |
| CI | 62 | 55 | 7 | 0 | 89 % | 1m 24s |
| Metrics export | 1 | 1 | 0 | 0 | 100 % | 1m 6s |

Success rate counts only runs that ended in success or failure. A skipped deployment means its guard condition was false (for example, no runner configured yet). The CDE median includes the time spent waiting for the approval.

## Runs per branch and trigger
| Branch | Event | Runs | Failures |
|---|---|---|---|
| feature/accounts-access-integration-tests | push | 5 | 2 |
| feature/backend-features-and-system-design | push | 1 | 0 |
| feature/ci-tests-quality | pull_request | 1 | 0 |
| feature/ci-tests-quality | push | 1 | 0 |
| feature/complete-tests-contracts-traceability | push | 9 | 4 |
| feature/deploy-notifications | pull_request | 1 | 0 |
| feature/deploy-notifications | push | 2 | 0 |
| feature/sdd-specifications-and-fixes | push | 13 | 0 |
| main | push | 28 | 2 |
| main | workflow_dispatch | 10 | 3 |
| main | workflow_run | 18 | 0 |

## Failed runs (which gate stopped the change)
| Date | Workflow | Branch | Commit | Failed job(s) |
|---|---|---|---|---|
| 2026-11-10 13:40 | .github/workflows/deploy.yml | main | 91f7097 | – |
| 2026-11-24 14:01 | CI | main | 2447b64 | Static Analysis and Security Checks |
| 2026-12-04 16:47 | CD - Development (VM) | main | df0c5d4 | Deploy Immutable Image to Dev VM |
| 2026-12-05 20:27 | CI | feature/accounts-access-integration-tests | bdc07f1 | Build and Unit Tests, Static Analysis and Security Checks |
| 2026-12-05 21:09 | CI | feature/accounts-access-integration-tests | 9955ca6 | Build and Unit Tests |
| 2026-12-09 08:40 | CI | feature/complete-tests-contracts-traceability | 93e7048 | Static Analysis and Security Checks, Build and Unit Tests |
| 2026-12-09 08:42 | CI | feature/complete-tests-contracts-traceability | a8b9809 | Build and Unit Tests |
| 2026-12-09 13:15 | CDE - Production (VM) | main | 4fdc161 | Promote Immutable Image to Production VM |
| 2026-12-10 10:14 | CI | feature/complete-tests-contracts-traceability | f00e6cb | Static Analysis and Security Checks |
| 2026-12-10 10:17 | CI | feature/complete-tests-contracts-traceability | 613e194 | Static Analysis and Security Checks, Build and Unit Tests |
| 2026-12-10 13:03 | CDE - Production (VM) | main | 6273cbf | Promote Immutable Image to Production VM |

## Job durations (successful jobs)
| Job | Executions | Failures | Median duration |
|---|---|---|---|
| Build (Release) | 13 | 0 | 32s |
| Build and Unit Tests | 49 | 5 | 1m 5s |
| Code quality | 6 | 0 | 45s |
| Deploy Immutable Image to Dev VM | 16 | 1 | 18s |
| Docker image (GHCR) | 6 | 0 | 44s |
| Export pipeline metrics | 2 | 0 | 1m 1s |
| Package Immutable Docker Image (GHCR) | 18 | 0 | 1m 24s |
| Promote Immutable Image to Production VM | 5 | 2 | 32s |
| Static Analysis and Security Checks | 49 | 5 | 59s |

## Recovery time on main
| Workflow | Failed at | Green again at | Time to recover |
|---|---|---|---|
| CI | 2026-11-24 14:01 | 2026-11-24 14:26 | 25m 30s |
| CD - Development (VM) | 2026-12-04 16:47 | 2026-12-04 16:49 | 2m 4s |
| CDE - Production (VM) | 2026-12-09 13:15 | 2026-12-10 16:06 | 1611m 31s |
| CDE - Production (VM) | 2026-12-10 13:03 | 2026-12-10 16:06 | 182m 40s |

