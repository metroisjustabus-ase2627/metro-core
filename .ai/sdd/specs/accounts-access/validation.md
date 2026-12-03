# Validation — `accounts-access`

- **Feature folder:** `.ai/sdd/specs/accounts-access/`
- **Last updated:** 2026-11-29

## Scope and traceability

Selected complete scenario(s):
- `ACC-S1`: Minimal passenger registration (`email` + `password`) defaults to `Passenger` (`FR-ACC-01`, `FR-ACC-02`, `NFR-SEC-01`).
- `ACC-S2`: Duplicate e-mail returns `409 Conflict` with English message (`FR-ACC-01`).
- `ACC-S3`: Canonical roles (`Passenger`, `Staff`) accepted; legacy/invalid roles rejected (`FR-ACC-02`, `ADR-003`).
- `ACC-S4`: Self-registration enforces `Passenger` unless caller holds `Staff` (`FR-ACC-02`, `NFR-SEC-02`).
- Proposed / remaining scenarios: `ACC-S5` (case-insensitive duplicate e-mail), `ACC-S6` (uniform failed login), `ACC-S7` (refresh token rotation) — tracked under `ACC-T08..T10`; `ACC-T11` unblocked 2026-12-03 (`Q-ACC-01` accepted).

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-ACC-01` (`ACC-S1`) | `ACC-T03`, `ACC-T05` | `CreateUserCommand.cs`, `CreateUserCommandValidator.cs`, `CreateUserHandler.cs` | `CommandValidatorTests.CreateUserCommand_WithEmailAndPasswordOnly_DefaultsToPassengerAndIsValid` | **Pass** (unit, 2026-11-24) |
| `FR-ACC-01` (`ACC-S2`) | `ACC-T03`, `ACC-T05`, `ACC-T08` | `CreateUserHandler.cs` | `CreateUserHandlerTests.Handle_WhenEmailAlreadyExists_ReturnsConflict_AndDoesNotPersist` (unit); HTTP integration pending (`ACC-T08`) | **Pass** (unit) / **Not run** (HTTP integration) |
| `FR-ACC-01` (`ACC-S5`) | `ACC-T08`, `ACC-T09`, `ACC-T10` | Pending (`CreateUserHandler.cs`, `UserMap.cs` lower-case migration) | `ACC_S5_CaseVariantDuplicateEmail_Returns409` (planned) | **Not run** |
| `FR-ACC-02` (`ACC-S3`) | `ACC-T01`, `ACC-T05` | `UserRoles.cs`, `CreateUserCommandValidator.cs`, `UpdateUserCommandValidator.cs` | `UserRolesTests.IsValid_WhenCanonicalRole_ReturnsTrue`, `UserRolesTests.IsValid_WhenLegacyOrUnknownRole_ReturnsFalse`, `CommandValidatorTests.CreateUserCommand_WhenRoleInvalid_HasError` | **Pass** (unit, 2026-11-24) |
| `FR-ACC-02` (DB `CK_User_Role`) | `ACC-T02`, `ACC-T07` | `UserMap.cs`, `20261124120000_CanonicalUserRoles.cs`, `PostgreSQLInitializer.cs` | Compilation check passes; live PostgreSQL integration test tracked in `ACC-T07` | **Not run** (live DB test pending) |
| `FR-ACC-02` (`ACC-S6`, `ACC-S7`) | `ACC-T08` | `LoginHandler.cs`, `RefreshTokenHandler.cs` | `LoginHandlerTests.*`, `RefreshTokenHandlerTests.*` (unit); HTTP integration pending (`ACC-T08`) | **Pass** (unit) / **Not run** (HTTP integration) |
| `FR-ACC-02`, `FR-HIS-02` (`Q-ACC-01`) | `ACC-T11` | `UserController.cs`, `DeleteUserHandler.cs` | Not implemented yet | **Not run** |
| `FR-ACC-03` | `ACC-T04`, `ACC-T07` | `UserController.cs` (`GET /api/v1/users/me`) | HTTP self-profile & ownership integration test (`ACC-T07`) | **Not run** |
| `NFR-SEC-01` | `ACC-T01`, `ACC-T05` | `PasswordPolicy.cs`, `PasswordService.cs` | `PasswordPolicyTests.*` (12 cases) | **Pass** (unit, 2026-11-24) |
| `NFR-SEC-02` (`ACC-S4`) | `ACC-T04`, `ACC-T07` | `Program.cs`, `UserController.cs` | Unit coverage on `UserRoles` + validators; full HTTP `403`/`401` matrix pending in `ACC-T07` | **Not run** (HTTP integration pending) |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (`Metro.sln`, .NET 10 SDK `10.0.300`).

- **Initial pre-fix audit baseline (2026-11-24 — spec disagreement; see `review.md` F9 on unit-test order):**
  - Initial command: `Select-String -Pattern '"master"|"client"' src/`
  - Result: Found legacy roles `"master"` and `"client"` across `Program.cs`, `UserController.cs`, `PostgreSQLInitializer.cs`, `CreateUserCommand.cs`, `UpdateUserCommand.cs`, `CreateUserCommandValidator.cs`, `UpdateUserCommandValidator.cs`, and Portuguese validation messages — contradicting `docs/spec/requirements.md` (`FR-ACC-02`, §7). Note: No failing behavioral test baseline was recorded prior to fixing `ACC-T01..04` (`review.md` F9); from `ACC-T08` onward, failing integration baselines must be recorded first.
- **Recorded unit/quality validation (2026-11-24, commit `6f18240`):**
  - Final command(s):
    - `dotnet build Metro.sln -c Release -p:EnableNETAnalyzers=true -p:AnalysisLevel=latest` → `Build succeeded. 0 Warning(s), 0 Error(s)` (exit `0`).
    - `dotnet test Metro.sln --no-build -c Release --collect:"XPlat Code Coverage"` → `Metro.Domain.Tests.dll`: 22 passed, 0 failed, 0 skipped; `Metro.Application.Tests.dll`: 47 passed, 0 failed, 0 skipped (**69 / 69 passed**).
    - `dotnet format whitespace Metro.sln --no-restore --verify-no-changes` → exit `0`.
    - `dotnet list Metro.sln package --vulnerable --include-transitive` → 0 vulnerable packages (exit `0`).
    - `docker compose -f docker-compose.{yml,dev.yml,prod.yml} config -q` → exit `0`.
- **Branch `feature/sdd-specifications-and-fixes` verification (2026-11-29):**
  - Build command: `dotnet build Metro.sln -c Release --no-restore -m:1 /nr:false /p:UseSharedCompilation=false`
  - Result: `Build succeeded. 0 Warning(s), 0 Error(s)` (exit `0`).
  - Note: No C# source or test files were modified on this branch; unit tests were not re-executed in the restricted sandbox because `vstest` host IPC hung without loopback socket access. Re-run `dotnet test Metro.sln -c Release` locally or in GitHub Actions CI before merging.

## AI assistance and human decisions

- **Tool/model and representative instruction(s):**
  - 2026-11-24: Antigravity agent following `.ai/prompts/03-roles-vm-cicd-artifacts-alignment.md` (role canonicalization, migrations, unit tests).
  - 2026-11-24: Claude Opus 5.5 (`claude-ai`) independent spec-vs-code review producing F5–F9, `ACC-S5..S7`, and `ACC-T08..T11`.
  - 2026-11-29: Antigravity (`Gemini 2.5 Pro`) audit aligning `accounts-access` SDD artifacts and traceability with `CON-PRC-03` and `CON-PRC-04`.
- **Human review and significant decision(s):**
  - Caught and resolved the 3-way role conflict (`user`/`admin` vs `master`/`client` vs `Passenger`/`Staff`) with PostgreSQL data+schema migration `CK_User_Role` (`ADR-003`).
  - Switched CI secret scanning to open-source `ghcr.io/gitleaks/gitleaks:latest` CLI container because `gitleaks/gitleaks-action@v2` requires a paid license on GitHub Organization repos.
- **Artifact refinements, if any:** Added `.status` phase gate, User Stories/Context and Design Alternatives sections, and reconciled `ACC-T08..T11` / `ACC-S5..S7` in `review.md` and `validation.md` (`F10`).

## Limitations and reflection

- `ACC-T07` and `ACC-T08` (HTTP + live Testcontainers PostgreSQL integration tests exercising `CK_User_Role`, `403 Forbidden` staff matrix, `ACC-S5..S7`) remain **Not run**; unit tests alone rely on mocked repositories and do not prove live DB or HTTP middleware behavior. `ACC-T11` was blocked until the 2026-12-03 sign-off by `Q-ACC-01`.
- Having explicit SDD specification artifacts exposed three spec-vs-code defects (roles, required PII fields, Portuguese error text) that legacy unit tests missed because those tests asserted the outdated starter-template behavior.
