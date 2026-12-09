# Validation — `accounts-access`

- **Feature folder:** `.ai/sdd/specs/accounts-access/`
- **Last updated:** 2026-12-09 (CI Run #46, commit `c3a219b`)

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
| `FR-ACC-01` (`ACC-S2`) | `ACC-T03`, `ACC-T05`, `ACC-T08` | `CreateUserHandler.cs` | `CreateUserHandlerTests.Handle_WhenEmailAlreadyExists_ReturnsConflict_AndDoesNotPersist` + `AccountsAccessScenariosTests.ACC_S2_DuplicateEmailRegistration_Returns409Conflict` | **Pass** (unit + CI Run #28) |
| `FR-ACC-01` (`ACC-S5`) | `ACC-T08`, `ACC-T09` | `CreateUserHandler.cs`, `UpdateUserHandler.cs`, `LoginHandler.cs`, recovery handlers | `AccountsAccessScenariosTests.ACC_S5_DuplicateEmailDifferentCase_Returns409Conflict` | **Pass** (CI Run #28 after `ACC-T09`) |
| `FR-ACC-02` (`ACC-S3`) | `ACC-T01`, `ACC-T05` | `UserRoles.cs`, `CreateUserCommandValidator.cs`, `UpdateUserCommandValidator.cs` | `UserRolesTests.IsValid_WhenCanonicalRole_ReturnsTrue`, `UserRolesTests.IsValid_WhenLegacyOrUnknownRole_ReturnsFalse`, `CommandValidatorTests.CreateUserCommand_WhenRoleInvalid_HasError` | **Pass** (unit, 2026-11-24) |
| `FR-ACC-02` (DB `CK_User_Role`) | `ACC-T02`, `ACC-T07` | `UserMap.cs`, `20261124120000_CanonicalUserRoles.cs`, `PostgreSQLInitializer.cs` | `AccountsAuthorizationTests.*`, `AccountsAccessScenariosTests.*` (Testcontainers PostgreSQL 16) | **Pass** (CI Run #28) |
| `FR-ACC-02` (`ACC-S6`, `ACC-S7`) | `ACC-T08` | `LoginHandler.cs`, `RefreshTokenHandler.cs` | `LoginHandlerTests.*`, `RefreshTokenHandlerTests.*`, `ACC_S6_FailedLogins_ReturnIndistinguishable401Responses`, `ACC_S7_RefreshTokenRotation_InvalidatesPreviousToken` | **Pass** (unit + CI Run #28) |
| `FR-ACC-01` (`ACC-T10` concurrency) | `ACC-T10` | `CreateUserHandler.cs` (`DatabaseExceptionInspector.IsUniqueViolation`) | `AccountsAccessScenariosTests.ACC_T10_ConcurrentDuplicateEmailRegistration_ReturnsCreatedAndConflictWithout500` | **Pass** (CI Run #46) |
| `FR-ACC-02`, `FR-HIS-02` (`Q-ACC-01`) | `ACC-T11` | `UserController.cs`, `DeleteUserHandler.cs` | `AccountsAccessScenariosTests.ACC_T11_DeleteUser_SoftDeactivatesAccount_AndBlocksLogin` | **Pass** (CI Run #46) |
| `FR-ACC-03` | `ACC-T04`, `ACC-T07` | `UserController.cs` (`GET /api/v1/users/me`) | `AccountsAuthorizationTests.SelfRegistration_WithStaffRolePayload_ForcesPassengerAndAllowsMe` | **Pass** (CI Run #28) |
| `NFR-SEC-01` | `ACC-T01`, `ACC-T05` | `PasswordPolicy.cs`, `PasswordService.cs` | `PasswordPolicyTests.*` (12 cases) | **Pass** (unit, 2026-11-24) |
| `NFR-SEC-02` (`ACC-S4`) | `ACC-T04`, `ACC-T07` | `Program.cs`, `UserController.cs` | `AccountsAuthorizationTests` (`401` anonymous, `403` Passenger matrix, `200/201` Staff) | **Pass** (CI Run #28) |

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
- **Branch `feature/accounts-access-integration-tests` (`ACC-T07`..`ACC-T09`, 2026-12-05):**
  - Initial CI Red baseline (Run #26, commit `bdc07f1`, `https://github.com/metroisjustabus-ase2627/metro-core/actions/runs/47565522447`):
    - `Build (Release)` succeeded; `Run unit tests with Cobertura coverage` failed (exit code `1`) and `Check vulnerable NuGet packages (SCA)` failed on `Testcontainers.PostgreSql` `4.3.0`.
  - Final CI Green run (Run #28, commit `f9444ef`, `https://github.com/metroisjustabus-ase2627/metro-core/actions/runs/47569980485`):
    - Upgraded `Testcontainers.PostgreSql` to `4.17.0`, added `ACC-T09` lowercase email normalization across handlers, and applied `builder.UseSetting(...)` in `MetroApiFactory.cs`.
    - `Build and Unit Tests` (`dotnet build Metro.sln --no-restore -c Release` + `dotnet test Metro.sln --no-build -c Release --collect:"XPlat Code Coverage"`): **completed — `success`** (exercises `Metro.Domain.Tests`, `Metro.Application.Tests`, and `Metro.Integration.Tests` against Testcontainers `postgres:16-alpine`).
    - `Static Analysis and Security Checks` (`dotnet format`, `.NET Analyzers`, NuGet SCA, Gitleaks): **completed — `success`**.

- **Full CI validation (2026-12-09, CI Run #46, commit `c3a219b`, `https://github.com/metroisjustabus-ase2627/metro-core/actions/runs/48263883839`):**
  - `Build and Unit Tests`: **success** — `Metro.Domain.Tests` (42/42), `Metro.Notifications.Tests` (4/4), `Metro.Application.Tests` (65/65), `Metro.Integration.Tests` (71/71, including `ACC_T10` and `ACC_T11`), **182 / 182 passed**, `0` failed, `0` skipped.
  - `Static Analysis and Security Checks`: **success** (`dotnet format`, `.NET Analyzers`, NuGet SCA, Gitleaks).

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

- `ACC-T01`..`ACC-T11` (including `ACC-T09` lowercase normalization, `ACC-T10` PostgreSQL `23505` concurrency race handling, and `ACC-T11` soft-deactivation per `Q-ACC-01`) are verified in CI Run #46 against live PostgreSQL 16 via Testcontainers. Remaining scope is Playwright UI E2E on `metro-web`.
- Having explicit SDD specification artifacts exposed three spec-vs-code defects (roles, required PII fields, Portuguese error text) that legacy unit tests missed because those tests asserted the outdated starter-template behavior.
