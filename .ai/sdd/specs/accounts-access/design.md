# Feature Design — `accounts-access` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/accounts-access/`
- **Traces to:** `FR-ACC-01`, `FR-ACC-02`, `FR-ACC-03`, `NFR-SEC-01`, `NFR-SEC-02`, `ADR-003`

## 1. Architecture, Domain Entities, and Component Responsibilities

Follows Clean Architecture + CQRS (`.ai/steering/conventions.md`, `.ai/steering/principles.md`):

- **Domain (`Metro.Domain`):**
  - `Users/UserRoles.cs`: canonical role constants (`Passenger`, `Staff`), `IsValid(string?)`, and `ValidationMessage`.
  - `Users/Entities/User.cs`: aggregate root holding `Id`, `Email`, salted `Password`, `Role`, `IsActive`, and optional profile metadata (`Name`, `Document`, `Phone`).
  - `Auth/Entities/RefreshToken.cs`: persisted refresh token bound to `UserId` with expiry and revocation metadata.
  - `Auth/PasswordPolicy.cs`: password strength predicate + English `RequirementsMessage`.
- **Application (`Metro.Application`):**
  - `Users/Commands/{Create,Update,Delete}UserCommand.cs`: default `Role = UserRoles.Passenger`; optional `Name`/`Document`/`Phone` (default `string.Empty`) so minimal `FR-ACC-01` registration works.
  - `Auth/Commands/{Login,RefreshToken,Logout}Command.cs`: credential verification and refresh rotation.
  - `Users/Validators/*Validator.cs` & `Auth/Validators/*Validator.cs`: FluentValidation rules executed via MediatR `ValidationBehavior`, returning English messages.
  - `Users/Handlers/*Handler.cs` & `Auth/Handlers/*Handler.cs`: transactional writes via `IUnityOfWork` + `IUserRepository`; read lookups via Dapper `IUserQueryRepository`.
- **Infrastructure (`Metro.Infrastructure.PostgreSQL` & `Metro.Infrastructure.Auth`):**
  - `Mappings/User/UserMap.cs`: unique index on `Email` and PostgreSQL check constraint `CK_User_Role ("Role" IN ('Passenger', 'Staff'))`.
  - `Migrations/20261124120000_CanonicalUserRoles.cs`: idempotently updates legacy role values (`master/admin -> Staff`, `client/user -> Passenger`) and applies `CK_User_Role`.
  - `Initializers/PostgreSQLInitializer.cs`: `SeedStaffUser` creates optional initial `Staff` account from env vars (`SEED_STAFF_EMAIL`, `SEED_STAFF_PASSWORD`) with zero hardcoded passwords.
  - `Auth/Services/PasswordService.cs`: PBKDF2-SHA256 salted hashing (`NFR-SEC-01`).
  - `Auth/Services/TokenService.cs`: emits JWT with `ClaimTypes.Name = user.Id` and `ClaimTypes.Role = user.Role`.
- **Presentation (`Metro.Api`):**
  - `Program.cs`: registers authorization policies `Staff`, `Passenger`, and `Authenticated`, plus fixed-window rate limiters (`create-user`, `login`, `password-recovery`).
  - `Controllers/UserController.cs`: enforces `[Authorize("Authenticated")]` on `GET /api/v1/users/me`, `[Authorize("Staff")]` on management routes, and forces `command.Role = UserRoles.Passenger` whenever `!User.IsInRole(UserRoles.Staff)`.

## 2. Interfaces, Cross-Boundary Interactions, and Sequence

| Boundary | Interaction Type | Protocol / Contract | Failure Case & Handling |
| --- | :---: | --- | --- |
| `metro-web` -> `Metro.Api` (`/api/v1/users`, `/api/v1/login`) | Synchronous | HTTP/JSON (`OpenAPI v1`) | Validation failure (`400`), bad credentials (`401`), unauthorized role (`403`), duplicate email (`409`), rate limit (`429`). |
| `Metro.Api` -> `PostgreSQL 16` | Synchronous | EF Core + Dapper over TCP | Transaction rolled back via `IUnityOfWork`; `CK_User_Role` blocks invalid roles; SQLSTATE `23505` mapped to `409` (`ACC-T10`). |
| `Metro.Api` -> `Metro.Notifications` (future `SUB-D1`) | Shared JWT contract (stateless) | HS256 JWT (`Issuer`, `Audience`, `Key`) | No synchronous runtime call between services; `Metro.Notifications` validates tokens locally. |

```mermaid
sequenceDiagram
    participant C as Client (metro-web)
    participant API as UserController (Metro.Api)
    participant MED as MediatR + ValidationBehavior
    participant H as CreateUserHandler
    participant DB as PostgreSQL ("User" + CK_User_Role)

    C->>API: POST /api/v1/users {email, password}
    API->>API: If !IsInRole("Staff"), force Role="Passenger"
    API->>MED: Send(CreateUserCommand)
    MED->>MED: FluentValidation (Email, PasswordPolicy, UserRoles.IsValid)
    MED->>H: Handle(command)
    H->>DB: Query GetByEmail (Dapper)
    alt Email exists
        H-->>C: 409 Conflict ("Email is already registered.")
    else Email unique
        H->>H: HashPassword (PBKDF2 salted)
        H->>DB: BEGIN + INSERT User + COMMIT
        H-->>C: 201 Created {id}
    end
```

## 3. Design Decisions, Alternatives Considered, Assumptions, and Unresolved Questions

| Decision Area | Chosen Design | Alternative Considered | Rationale | Status |
| --- | --- | --- | --- | --- |
| Role vocabulary | Canonical `Passenger` / `Staff` across domain, JWT, API, DB `CHECK` (`ADR-003`) | Keep legacy `master`/`client` in DB and map in API/UI | Prevents spec-vs-code drift and AI hallucination (SDD Rule #1) | Confirmed (`ADR-003`) |
| Password hashing | PBKDF2-SHA256 via `PasswordService` (`NFR-SEC-01`) | Plain SHA-256 or external IdP (OAuth/OIDC) | Adaptive salted hashing satisfies `NFR-SEC-01`; external IdP is out of scope (§7) | Confirmed |
| Case-insensitive e-mail (`F5`) | Normalize `Email` to lower-case in handlers + data migration | PostgreSQL `citext` extension | Zero extra DB extension dependency; leverages existing unique index on `User.Email` | Proposed — pending team review (`ACC-T09`) |
| Concurrent duplicate insert (`F6`) | Catch PostgreSQL `23505` in `CreateUserHandler` -> `409 Conflict` | Rely only on `GetByEmail` pre-check | Pre-check + insert has race window returning `500` under concurrent registration | Proposed — pending team review (`ACC-T10`) |
| Account deletion (`Q-ACC-01`) | Pending team decision (proposed: soft-deactivate `IsActive = false`) | Physical `DELETE` row | Hard delete breaks `FR-HIS-02` once tickets/validations reference users | Unresolved (blocks `ACC-T11`) |

## 4. Failure Handling, Security, and Consistency Considerations

- **Server-side authority:** Role enforcement happens in ASP.NET Core JWT middleware + `UserController`, never trusting client-supplied role claims (Principle #8).
- **Database defense-in-depth:** Even if a bug bypasses FluentValidation, PostgreSQL `CK_User_Role` prevents non-canonical role persistence.
- **Rate limiting:** Fixed-window rate limits protect `POST /api/v1/users`, `POST /api/v1/login`, and recovery endpoints (`429 Too Many Requests`).
- **Transaction safety:** `CreateUserHandler`, `UpdateUserHandler`, and `DeleteUserHandler` roll back `IUnityOfWork` on persistence exceptions.
- **Credential secrecy:** Passwords are never logged or returned in DTOs; failed login responses do not distinguish unknown e-mail vs wrong password vs inactive account (`ACC-S6`).
