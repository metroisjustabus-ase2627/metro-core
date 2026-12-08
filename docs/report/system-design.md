# System Design — MetroIsJustABus

> **Scope of this section:** System architecture, component responsibilities, domain and relational data models, explicit synchronous and asynchronous interfaces, communication and consistency mechanisms, fault-isolation and observability design, and architectural decisions with comparative trade-offs.  
> **Traces to:** `CON-ARC-01..05`, `NFR-AV-01..02`, `NFR-REL-01..03`, `NFR-CON-01`, `NFR-SEC-01..02`, `NFR-OBS-01..02`, `NFR-DATA-01`, `FR-ACC-01..03`, `FR-OPS-01..04`, `FR-NET-01..04`, `FR-DIS-01..03`, `FR-TKT-01..06`, `FR-VAL-01..04`, `FR-OCC-01..04`, `FR-SUB-01..06`, `FR-HIS-01..03`, `ADR-001..005`.

---

## 1. Architectural Overview and Design Drivers

MetroIsJustABus is designed as a distributed, multi-component urban bus operations and passenger services system (`CON-ARC-01`, `CON-ARC-02`). The architecture directly addresses five primary technical drivers derived from the specification (`docs/spec/requirements.md`):

1. **Independent Application Boundaries & Fault Isolation (`CON-ARC-01`, `CON-ARC-02`, `NFR-AV-01`):** A single REST monolith exposing all functionality is prohibited. Temporary outages of the message broker (`RabbitMQ`) or the notification service (`metro-notifications`) must never degrade public timetable consultation, ticket acquisition, ticket validation, or operational staff writes.
2. **Dual Communication Styles with Explicit Versioned Contracts (`CON-ARC-03`, `CON-ARC-04`):** Client-facing operations require low-latency request/response interactions over HTTP/JSON (`OpenAPI v1`), while cross-component side effects (disruption alerts and schedule change notifications) require durable asynchronous messaging over AMQP with versioned JSON Schemas.
3. **Strong Local Consistency & Eventual Cross-Component Convergence (`NFR-CON-01`, `NFR-REL-02`, `NFR-REL-03`):** Domain mutations and outgoing integration events must commit atomically within PostgreSQL via the Transactional Outbox pattern (`ADR-002`), while idempotent command handling and idempotent event consumption guarantee zero duplicate tickets (`FR-TKT-04`), zero duplicate validations (`FR-VAL-04`), and at-most-once notifications per passenger per event (`FR-SUB-06`).
4. **Clean Separation of Write Integrity and Read Performance (`NFR-PERF-01`, `NFR-DATA-01`):** Core state mutations enforce domain invariants through Clean Architecture + CQRS writes (EF Core + `IUnityOfWork`), while high-frequency public consultation and reporting paths execute explicit parameterized SQL via Dapper.
5. **Server-Side Security & End-to-End Traceability (`NFR-SEC-01`, `NFR-SEC-02`, `NFR-OBS-01`, `NFR-OBS-02`):** Authentication relies on stateless HS256 JWT Bearer tokens with canonical `Passenger` / `Staff` roles (`ADR-003`), PBKDF2-SHA256 salted password hashes, PostgreSQL `CHECK` constraints, and `X-Correlation-Id` propagation across HTTP requests, outbox records, AMQP headers, and consumer logs.

### 1.1 Container Architecture

```mermaid
flowchart TB
    visitor["Visitor (Anonymous)"]
    passenger["Passenger (JWT: Passenger)"]
    staff["Operational Staff & Simulated Validator (JWT: Staff)"]

    subgraph system["MetroIsJustABus Distributed System"]
        direction TB
        web["metro-web<br/>Angular 22 SPA + Nginx Reverse Proxy<br/>(5 s upstream timeouts)"]
        core["metro-core (Metro.Api)<br/>ASP.NET Core .NET 10<br/>Clean Architecture + CQRS + Outbox Relay Worker"]
        notifications["metro-notifications (Metro.Notifications)<br/>ASP.NET Core .NET 10 (Separate Process & Container)<br/>Subscriptions/Notifications API + AMQP Consumer Worker"]
        broker[("RabbitMQ (AMQP)<br/>Exchange: metro.events (topic)<br/>Queue: notifications.events + notifications.dlq")]
        dbCore[("PostgreSQL 16 — Core Schema (public)<br/>Network, Disruptions, Tickets, Validations,<br/>Occupancy, Users, OutboxMessage")]
        dbNotif[("PostgreSQL 16 — Notifications Schema (notifications)<br/>Subscription, InAppNotification, ProcessedMessage")]
        smtp["SMTP Relay (Bounded <= 5 s timeout)"]
    end

    visitor -->|"HTTP/HTTPS"| web
    passenger -->|"HTTP/HTTPS"| web
    staff -->|"HTTP/HTTPS"| web

    web -->|"Sync HTTP/JSON (/api/v1/lines, /stops, /trips,<br/>/disruptions, /tickets, /validations, /staff/*, /users, /login)"| core
    web -->|"Sync HTTP/JSON (/api/v1/subscriptions,<br/>/api/v1/notifications, /api/v1/staff/history/notifications)"| notifications

    core -->|"EF Core + UoW (Writes) / Dapper (Reads)"| dbCore
    core -->|"Async AMQP Publish (OutboxRelayBackgroundService)"| broker
    broker -->|"Async AMQP At-Least-Once Delivery (Manual Ack/Nack)"| notifications
    notifications -->|"EF Core (Isolated Schema & Migrations)"| dbNotif
    notifications -->|"Async Best-Effort Email Dispatch"| smtp
```

### 1.2 Component Responsibilities

| Component / Container | Deployment Unit | Owned Responsibilities | Owned Persistent State | Dependencies |
| --- | --- | --- | --- | --- |
| **`metro-web`** | Nginx + Angular 22 container (separate repository) | Role-based UI for visitors, passengers, staff, and simulated validator; reverse proxy routing `/api/*` with `5 s` upstream timeouts (`NFR-REL-01`). Holds zero domain business logic. | None (stateless; access token kept in memory only, `WEB-ACC-D1`) | `metro-core` (HTTP), `metro-notifications` (HTTP) |
| **`metro-core` (`Metro.Api`)** | .NET 10 container (`Dockerfile`, port `8080`) | Authoritative domain source of truth: Accounts & JWT auth, Network & Schedule maintenance, Public consultation with disruption overlays and passenger occupancy levels, Disruptions lifecycle, Ticket types & idempotent acquisition, Ticket validation & atomic occupancy tracking, Staff history reporting, and Transactional Outbox relay worker. | PostgreSQL `public` schema (16 tables, EF Core migrations) | PostgreSQL 16 (mandatory); RabbitMQ (optional/fault-isolated for async relay) |
| **`metro-notifications` (`Metro.Notifications`)** | .NET 10 container (`src/Notifications/Metro.Notifications/Dockerfile`, port `8081`) | Independent notification boundary (`CON-ARC-02`, `Q-02`): passenger subscriptions & channel preferences, AMQP event consumption (`DisruptionChangedEventV1`, `NetworkChangedEventV1`), `Q-03` notification suppression policy, dual-layer deduplication, in-app inbox, bounded-timeout email dispatch, and staff sent-notification history (`HIS-D2`). | PostgreSQL `notifications` schema (`Subscription`, `InAppNotification`, `ProcessedMessage`, isolated `__EFMigrationsHistory`) | PostgreSQL 16, RabbitMQ (AMQP), optional SMTP; **zero runtime calls to `metro-core`** (`SUB-D1`) |
| **`RabbitMQ`** | `rabbitmq:3-management-alpine` container (`5672` / `15672`) | Durable topic exchange (`metro.events`), durable consumer queue (`notifications.events`), dead-letter exchange (`notifications.dlx`) and dead-letter queue (`notifications.dlq`). Contains zero business logic. | Durable RabbitMQ volume (`metro_rmqdata`) | None |
| **`PostgreSQL 16`** | `postgres:16-alpine` container (`5432`) | ACID transactional storage with schema-level separation (`public` vs `notifications`), `CHECK` constraints, and unique indexes enforcing domain invariants and idempotency (`NFR-DATA-01`). | Named persistent volume (`metro_pgdata` / env-specific volumes) | None |

---

## 2. Internal Backend Architecture (`metro-core`)

`metro-core` implements **Clean Architecture** combined with **CQRS** (Command/Query Responsibility Segregation) across seven solution projects, strictly enforcing the **outside → inside** dependency rule:

- **`src/Shared/Metro.Messaging.Contracts`:** Immutable, dependency-free versioned integration event records (`DisruptionChangedEventV1`, `NetworkChangedEventV1`, `EventTypes`, `EventSchemaVersions`) shared exclusively as data contracts between `metro-core` and `metro-notifications`.
- **`src/Domain/Metro.Shared` & `Metro.Domain`:** Pure domain entities, aggregate roots, enums, pure domain services (`ServiceDayResolver`, `DisruptionOverlayService`, `OccupancyLevelCalculator`, `PasswordPolicy`, `UserRoles`), and repository/messaging abstractions (`IUnityOfWork`, `ICorrelationContext`, `IOutboxRepository`). Has **zero** dependency on ASP.NET Core, EF Core, Dapper, Npgsql, or RabbitMQ.
- **`src/Application/Metro.Application`:** Use-case commands, queries, MediatR handlers, `FluentValidation` validators executed automatically through `ValidationBehavior<TRequest, TResponse>`, explicit DTOs, Dapper read-repository interfaces, and `ApiResult<T>` status encapsulation (`Ok`, `Created`, `NoContent`, `BadRequest`, `Unauthorized`, `Forbidden`, `NotFound`, `Conflict`, `InternalError`).
- **`src/Infrastructure/*`:**
  - `Metro.Infrastructure.PostgreSQL`: EF Core `PostgreSQLContext`, `IEntityTypeConfiguration` mappings with database-level `CHECK` and `UNIQUE` constraints, `UnityOfWork` transaction coordinator, EF Core write repositories, and atomic PostgreSQL `INSERT ... ON CONFLICT DO UPDATE` occupancy upsert.
  - `Metro.Infrastructure.PostgreSQL.Dapper`: Explicit parameterized SQL query repositories (`UserQueryRepository`, `NetworkQueryRepository`, `DisruptionQueryRepository`, `TicketQueryRepository`, `HistoryQueryRepository`) with custom `DateOnly` and `TimeOnly` Dapper type handlers.
  - `Metro.Infrastructure.RabbitMQ`: `RabbitMqEventPublisher` (durable topic exchange, persistent messages, `5 s` socket/connect timeout) and `OutboxRelayBackgroundService` (2-second background polling loop with graceful degradation when RabbitMQ is absent or unreachable).
  - `Metro.Infrastructure.Auth`, `Metro.Infrastructure.Email`, `Metro.Infrastructure.File`: PBKDF2-SHA256 hashing, HS256 JWT token issuance, MailKit SMTP delivery, and file storage.
- **`src/Presentation/Metro.Api`:** Thin REST controllers inheriting `ApiController` (delegating `ApiResult<T>` → HTTP status codes via `FromResult`), `CorrelationIdMiddleware`, structured JSON console logging (`IncludeScopes = true`), Prometheus HTTP instrumentation (`prometheus-net.AspNetCore`, `/metrics`), `GlobalExceptionHandler` (RFC 9110 `ProblemDetails`), ASP.NET Core authorization policies (`Staff`, `Passenger`, `Authenticated`), fixed-window rate limiting on authentication/registration routes, OpenAPI/Swagger v1, and `/health` with PostgreSQL checks and `APP_VERSION`.

```mermaid
flowchart LR
    HTTP["HTTP Request + X-Correlation-Id"] --> CID["CorrelationIdMiddleware"]
    CID --> AUTH["JWT Auth + Policy Enforcement<br/>(AllowAnonymous / Authenticated / Passenger / Staff)"]
    AUTH --> CTRL["Thin API Controller<br/>(ApiController.FromResult)"]
    CTRL --> MED["MediatR Pipeline"]
    MED --> VAL["ValidationBehavior<br/>(FluentValidation)"]
    VAL -->|"Validation Failed"| BR["400 Bad Request (ApiResult)"]
    VAL -->|"Valid"| HANDLER["Command / Query Handler"]
    HANDLER -->|"Writes (Commands)"| EF["EF Core Repositories + IUnityOfWork<br/>(Domain Entities + OutboxMessage TX)"]
    HANDLER -->|"Reads (Queries)"| DAPPER["Dapper Query Repositories<br/>(Parameterized SQL)"]
    EF --> PG[("PostgreSQL 16")]
    DAPPER --> PG
    PG -.->|"OutboxRelayBackgroundService (2 s poll)"| RMQ[("RabbitMQ<br/>metro.events")]
```

---

## 3. Domain Model and Relational Data Model

### 3.1 Core Domain Aggregates and Business Invariants

1. **Accounts & Access (`accounts-access`):**
   - `User`: Canonical `Role` restricted to `Passenger` or `Staff` in domain (`UserRoles`), FluentValidation, JWT claims, and PostgreSQL `CK_User_Role` (`ADR-003`). E-mails are normalized to lowercase (`ACC-D1`, unique index). Accounts are soft-deactivated (`IsActive = false`) rather than physically deleted to preserve historical referential integrity (`Q-ACC-01`, `FR-HIS-02`).
   - `RefreshToken` & `PasswordRecoveryCode`: Persisted hashed tokens enabling single-use refresh rotation (`ACC-S7`) and bounded-attempt recovery.
2. **Network & Schedules (`network-maintenance`, `network-consultation`, `history-reporting`):**
   - `Stop` & `Line` + `LineStop`: Soft-deactivated (`IsActive = false`, `OPS-D1`). A `Line` enforces `>= 2` distinct active stops with 1-based contiguous `OrderIndex` (`OPS-D2`) and mandatory `DefaultCapacity > 0` (`OPS-A1`, `FR-OCC-04`).
   - `Schedule` + `ScheduledTripTemplate` + `TripStopTime`: Schedules are versioned with `[EffectiveFrom, EffectiveTo]` (`HIS-D1`, `FR-HIS-03`) per `(LineId, ServiceDayType)` where `ServiceDayType ∈ {Weekday, Saturday, Sunday}` (`NC-D2`). Concrete daily trips are computed on read from `(TripTemplateId, DateOnly)` (`NC-D1`), avoiding brittle daily batch generation while supporting trip-level `CapacityOverride` (`FR-OCC-04`) and strictly increasing stop times (`OPS-D2`, `FR-OPS-03`).
3. **Disruptions (`disruptions`):**
   - `Disruption` + `DisruptionAffectedStop`: Supports all four types (`Delay`, `Cancellation`, `Diversion`, `Other`) and all four scopes (`Line`, `Stop`, `Trip`, `PeriodOnLine`), with multi-stop affected/skipped stop associations (`DIS-D1`).
   - `DisruptionOverlayService`: Pure domain service projecting active disruptions onto scheduled trips using `Europe/Lisbon` time conversion (`A-04`), enforcing `DIS-D2` delay precedence (`Trip > Stop > Line > PeriodOnLine`; ties resolve to `max(DelayMinutes)`), marking cancelled trips and skipped stops (`FR-NET-04`), and adjusting expected arrival/departure times (`FR-DIS-03`).
   - Closing a disruption sets `Status = Closed` and `ClosedAtUtc` (idempotency guard returns `409 Conflict` on double-close); closed disruptions disappear from public consultation while remaining queryable in staff history (`FR-DIS-02`, `FR-HIS-02`).
4. **Tickets, Validation & Occupancy (`tickets`, `ticket-validation-occupancy`):**
   - `TicketType` & `Ticket`: Issuing a ticket copies `Name`, `Price`, `ConditionsOfUse`, `ValidityDurationMinutes` (`TKT-D4`), and `PermittedJourneys` onto `Ticket` (`TKT-D1`), ensuring later edits or withdrawal (`IsOnSale = false`) never alter previously sold tickets (`FR-TKT-01`).
   - Validity activation (`Q-01`): Journey-based tickets (`PermittedJourneys != null`) activate immediately at purchase (`ValidFromUtc = PurchasedAtUtc`, `ExpiresAtUtc = PurchasedAtUtc + Duration`); time-based passes (`PermittedJourneys == null`) activate upon first accepted validation. `Ticket.ResolveState(utcNow)` deterministically resolves `Active`, `Exhausted`, or `Expired` (`FR-TKT-06`).
   - `ValidationRecord`, `ValidationAttemptLog`, and `TripOccupancy`: Accepted validations are uniquely keyed by `(TicketId, TripTemplateId, TripDate)` (`FR-VAL-04`), while `ValidationAttemptLog` stores every accepted and rejected attempt with raw submitted IDs and **no foreign keys** (`VAL-D3`), allowing `unknown_ticket` / `unknown_trip` rejections to be reported in `FR-HIS-01`. `TripOccupancy` increments atomically inside the same PostgreSQL transaction as `ValidationRecord` and `Ticket.ConsumeJourney(...)`. Full buses remain validatable (`VAL-D1`) with `AvailableCapacity = max(0, Capacity - Occupancy)` for staff (`FR-OCC-02`) and discrete passenger levels `Low (<50%)`, `Medium (50–79%)`, `High (80–99%)`, `Full (>=100%)` (`FR-OCC-03`, `D-05`).
5. **Transactional Outbox & Independent Notifications (`subscriptions-notifications`):**
   - `OutboxMessage` (in `public` schema): Persisted atomically in the same `IUnityOfWork` transaction as `Disruption` writes and `NetworkChanged` staff writes (`FR-OPS-04`, `ADR-002`).
   - `Subscription`, `InAppNotification`, and `ProcessedMessage` (in `notifications` schema): Fully isolated inside `Metro.Notifications` (`Q-02`), supporting line/stop/trip subscriptions, per-subscription channel and mute controls (`FR-SUB-01..03`), `DISTINCT OwnerUserId` recipient deduplication, and dual-layer idempotency (`ProcessedMessage.MessageId` PK + `UX_Notification_Message_User`).

### 3.2 Entity-Relationship Data Model

```mermaid
erDiagram
    User ||--o{ RefreshToken : owns
    User ||--o{ PasswordRecoveryCode : requests
    User ||--o{ Ticket : owns

    Stop ||--o{ LineStop : ordered_in
    Line ||--o{ LineStop : contains
    Line ||--o{ Schedule : defines
    Schedule ||--o{ ScheduledTripTemplate : contains
    ScheduledTripTemplate ||--o{ TripStopTime : schedules
    Stop ||--o{ TripStopTime : served_at

    Disruption ||--o{ DisruptionAffectedStop : affects
    Stop ||--o{ DisruptionAffectedStop : referenced_by

    TicketType ||--o{ Ticket : templates
    Ticket ||--o{ ValidationRecord : validated_in

    User {
        uuid Id PK
        string Email UK
        string Password
        string Role "CK: Passenger|Staff"
        bool IsActive
    }
    Stop {
        uuid Id PK
        string Code UK
        string Name
        bool IsActive
    }
    Line {
        uuid Id PK
        string Code UK
        string Name
        int DefaultCapacity "CK: > 0"
        bool IsActive
    }
    LineStop {
        uuid Id PK
        uuid LineId FK
        uuid StopId FK
        int OrderIndex "UK(LineId,OrderIndex)"
    }
    Schedule {
        uuid Id PK
        uuid LineId FK
        int ServiceDayType
        date EffectiveFrom
        date EffectiveTo
        bool IsActive
    }
    ScheduledTripTemplate {
        uuid Id PK
        uuid ScheduleId FK
        uuid LineId FK
        int CapacityOverride "CK: NULL or > 0"
    }
    TripStopTime {
        uuid Id PK
        uuid TripTemplateId FK
        uuid StopId FK
        int StopOrder "UK(TripTemplateId,StopOrder)"
        time ExpectedTime
    }
    Disruption {
        uuid Id PK
        int Type
        int Scope
        uuid TargetLineId
        uuid TargetTripTemplateId
        date TargetDate
        timestamp StartsAtUtc
        timestamp EndsAtUtc
        int DelayMinutes "CK: NULL or > 0"
        int Status
    }
    DisruptionAffectedStop {
        uuid Id PK
        uuid DisruptionId FK
        uuid StopId FK
    }
    TicketType {
        uuid Id PK
        string Name
        decimal Price "CK: > 0"
        int ValidityDurationMinutes "CK: > 0"
        int PermittedJourneys "CK: NULL or > 0"
        bool IsOnSale
    }
    Ticket {
        uuid Id PK
        uuid TicketTypeId FK
        uuid OwnerUserId FK
        string IdempotencyKey "UK(OwnerUserId,IdempotencyKey)"
        int RemainingJourneys
        timestamp PurchasedAtUtc
        timestamp ValidFromUtc
        timestamp ExpiresAtUtc
    }
    ValidationRecord {
        uuid Id PK
        uuid TicketId FK
        uuid TripTemplateId
        date TripDate "UK(TicketId,TripTemplateId,TripDate)"
        timestamp ValidatedAtUtc
    }
    ValidationAttemptLog {
        uuid Id PK
        uuid SubmittedTicketId "No FK (VAL-D3)"
        uuid SubmittedTripTemplateId "No FK (VAL-D3)"
        date TripDate
        timestamp AttemptedAtUtc
        bool Accepted
        string ReasonCode
    }
    TripOccupancy {
        uuid TripTemplateId PK
        date TripDate PK
        int OccupancyCount "CK: >= 0 (Atomic Upsert)"
    }
    OutboxMessage {
        uuid Id PK
        uuid MessageId UK
        string EventType
        string SchemaVersion
        string CorrelationId
        text PayloadJson
        timestamp OccurredAtUtc
        timestamp PublishedAtUtc
    }
    Subscription {
        uuid Id PK
        uuid OwnerUserId "notifications schema"
        int TargetType
        uuid TargetId "UK(Owner,Type,Target)"
        bool EmailEnabled
        bool InAppEnabled
        bool IsMuted
    }
    InAppNotification {
        uuid Id PK
        uuid OwnerUserId "notifications schema"
        uuid SourceMessageId "UK(SourceMessageId,Owner)"
        string EventType
        string Title
        text Body
        timestamp CreatedAtUtc
        timestamp ReadAtUtc
    }
    ProcessedMessage {
        uuid MessageId PK "notifications schema"
        string EventType
        string CorrelationId
        timestamp ProcessedAtUtc
    }
```

### 3.3 Key Database Integrity Constraints and Indexes

| Table (Schema) | Constraint / Index | Purpose & Traced Requirement |
| --- | --- | --- |
| `User` (`public`) | `CK_User_Role`, unique index on `Email` | Enforces canonical `Passenger` / `Staff` roles (`ADR-003`, `FR-ACC-02`) and unique lowercase e-mail (`FR-ACC-01`, `ACC-D1`). |
| `Stop`, `Line`, `LineStop` (`public`) | `UX_Stop_Code`, `UX_Line_Code`, `CK_Line_DefaultCapacity`, `UX_LineStop_Line_Order`, `UX_LineStop_Line_Stop` | Prevents duplicate codes/stops and enforces `DefaultCapacity > 0` (`FR-OPS-01`, `OPS-D2`, `OPS-A1`). |
| `Schedule`, `ScheduledTripTemplate`, `TripStopTime` (`public`) | `IX_Schedule_Line_Day_Effective`, `CK_ScheduledTripTemplate_CapacityOverride`, `UX_TripStopTime_Trip_Order` | Fast effective-date schedule resolution (`FR-HIS-03`, `HIS-D1`) and positive capacity overrides (`FR-OCC-04`). |
| `TicketType`, `Ticket` (`public`) | `CK_TicketType_*`, `UX_Ticket_Owner_IdempotencyKey` | Enforces valid fare attributes (`FR-TKT-01`) and concurrent retry idempotency (`FR-TKT-04`, `ADR-002`). |
| `ValidationRecord`, `TripOccupancy`, `ValidationAttemptLog` (`public`) | `UX_Validation_Ticket_Trip_Date`, PK `(TripTemplateId, TripDate)`, `IX_ValidationAttemptLog_Report` | Prevents duplicate trip validations (`FR-VAL-04`), enables atomic occupancy upserts (`FR-OCC-01`), and accelerates `FR-HIS-01` aggregations. |
| `OutboxMessage` (`public`) | `UX_OutboxMessage_MessageId`, `IX_OutboxMessage_Unpublished` | Guarantees unique message IDs and fast background relay polling (`NFR-CON-01`, `NFR-REL-03`). |
| `ProcessedMessage`, `InAppNotification`, `Subscription` (`notifications`) | PK `MessageId`, `UX_Notification_Message_User`, `UX_Subscription_Owner_Target` | Enforces at-most-once event processing and per-passenger notification deduplication (`FR-SUB-06`, `NFR-REL-02`). |

---

## 4. Interfaces and Versioned Contracts (`CON-ARC-04`)

### 4.1 Synchronous HTTP/JSON Interfaces (OpenAPI v1)

All endpoints accept and echo the `X-Correlation-Id` header (`NFR-OBS-02`). Unauthenticated calls to protected endpoints return `401 Unauthorized`; role violations return `403 Forbidden` (`NFR-SEC-02`).

| Service | Method & Route | Authorization | Purpose & Key Contract Details | Requirements |
| --- | --- | --- | --- | --- |
| `metro-core` | `GET /health` | Anonymous | Health status, PostgreSQL check, `APP_VERSION` (commit SHA) | `NFR-OBS-01`, `CON-CI-02` |
| `metro-core` | `POST /api/v1/users`, `POST /api/v1/login`, `POST /api/v1/login/refresh`, `POST /api/v1/login/logout`, `GET /api/v1/users/me`, `GET/PUT/DELETE /api/v1/users/{id}` | Mixed (`POST /users` forces `Passenger` unless `Staff`; management is `Staff`) | Registration (409 on duplicate/case-insensitive e-mail), JWT auth + rotation, self profile, staff soft-deactivation (`Q-ACC-01`) | `FR-ACC-01..03`, `NFR-SEC-01..02` |
| `metro-core` | `GET /api/v1/stops`, `GET /api/v1/lines`, `GET /api/v1/lines/{lineId}/trips?date=YYYY-MM-DD`, `GET /api/v1/stops/{stopId}/trips?date=YYYY-MM-DD`, `GET /api/v1/trips/{tripTemplateId}/{date}` | Anonymous (`D-04`) | Public consultation of active lines, ordered stops, computed daily timetables with active disruption overlays (`FR-NET-04`) and discrete passenger `OccupancyLevel` (`FR-OCC-03`) | `FR-NET-01..04`, `FR-OCC-03`, `NFR-AV-01` |
| `metro-core` | `POST/PUT/DELETE /api/v1/stops`, `POST/PUT/DELETE /api/v1/lines`, `PUT /api/v1/lines/{lineId}/schedules`, `PUT /api/v1/trips/{tripTemplateId}/capacity` | `Staff` | Staff network/schedule CRUD, soft deactivation (`OPS-D1`), `FR-OPS-03` validation, schedule versioning (`HIS-D1`), trip capacity override (`FR-OCC-04`), atomic `NetworkChangedEventV1` outbox write (`FR-OPS-04`) | `FR-OPS-01..04`, `FR-OCC-04`, `FR-HIS-03` |
| `metro-core` | `GET /api/v1/disruptions/active` | Anonymous | Lists active disruptions with scope, delay, interval, and affected stops | `FR-NET-04`, `FR-DIS-01` |
| `metro-core` | `POST /api/v1/disruptions`, `PUT /api/v1/disruptions/{id}`, `POST /api/v1/disruptions/{id}/close` | `Staff` | Registers, updates (`Q-03` delta threshold), and closes disruptions (`409` on double-close); writes `DisruptionChangedEventV1` atomically to outbox | `FR-DIS-01..03`, `NFR-CON-01` |
| `metro-core` | `GET /api/v1/ticket-types`, `POST/PUT /api/v1/ticket-types`, `POST /api/v1/ticket-types/{id}/withdraw` | `Authenticated` (`GET`); `Staff` (writes) | Ticket catalog management and withdrawal (`IsOnSale = false`); passengers see only on-sale types | `FR-TKT-01..02` |
| `metro-core` | `POST /api/v1/tickets/acquire` (`Idempotency-Key` header), `GET /api/v1/tickets/mine`, `GET /api/v1/tickets/{id}` | `Passenger` (`acquire`, `mine`); `Authenticated` (`{id}`) | Simulated-payment acquisition (`201 Created` first time, `200 OK` same ticket on repeat/race), passenger wallet, `403` on cross-passenger access (`TKT-D3`) | `FR-TKT-03..06`, `FR-ACC-03` |
| `metro-core` | `POST /api/v1/validations` | `Staff` (`VAL-D2`) | Simulated validator: enforces 4 `FR-VAL-01` conditions, returns machine-readable rejection reason codes (`FR-VAL-03`), idempotent per `(TicketId, TripTemplateId, TripDate)` (`FR-VAL-04`), atomic journey + occupancy update (`FR-OCC-01`) | `FR-VAL-01..04`, `FR-OCC-01` |
| `metro-core` | `GET /api/v1/staff/trips/{tripTemplateId}/{date}/occupancy` | `Staff` | Exact `capacity`, `occupancy`, `availableCapacity` (clamped `>= 0`), and `level` | `FR-OCC-02` |
| `metro-core` | `GET /api/v1/staff/history/{validations,disruptions,tickets}?from=...&to=...` | `Staff` | Period-filtered validation counts + rejection breakdown (`FR-HIS-01`), paginated disruption and ticket history (`FR-HIS-02`, `HIS-D3`: `from <= to`, `<= 366` days, `pageSize <= 100`) | `FR-HIS-01..02`, `NFR-DATA-01` |
| `metro-notifications` | `GET /health` | Anonymous | Independent health status, PostgreSQL check, `APP_VERSION` | `NFR-OBS-01` |
| `metro-notifications` | `GET/POST/PUT/DELETE /api/v1/subscriptions` | `Passenger` | Manage line/stop/trip subscriptions and email/in-app/mute preferences with ownership check (`403`/`404`) | `FR-SUB-01..03`, `FR-ACC-03` |
| `metro-notifications` | `GET /api/v1/notifications`, `POST /api/v1/notifications/{id}/read` | `Passenger` | List in-app notifications newest first and mark as read (`403`/`404` ownership guard) | `FR-SUB-05`, `FR-ACC-03` |
| `metro-notifications` | `GET /api/v1/staff/history/notifications?from=...&to=...` | `Staff` | Staff sent-notification history isolated inside `metro-notifications` (`HIS-D2`) | `FR-HIS-02`, `NFR-AV-01` |

### 4.2 Asynchronous Event Contracts and AMQP Topology

Event payloads are formally specified as JSON Schema Draft 2020-12 files in `docs/schemas/events/` and implemented as C# records in `Metro.Messaging.Contracts`:

| Event Type / Routing Key | Schema File | Producer | Consumer | Key Payload Fields |
| --- | --- | --- | --- | --- |
| `disruption.changed.v1` | `docs/schemas/events/disruption-changed.v1.schema.json` | `metro-core` (`Create/Update/CloseDisruptionHandler` → Outbox) | `metro-notifications` (`EventConsumerBackgroundService`) | `messageId`, `schemaVersion ("1.0")`, `occurredAtUtc`, `correlationId`, `disruptionId`, `changeKind (Created\|Updated\|Closed)`, `disruptionType`, `scope`, `lineId`, `stopIds[]`, `tripTemplateIds[]`, `startsAtUtc`, `endsAtUtc`, `delayMinutes`, `delayDeltaMinutes`, `summary` |
| `network.changed.v1` | `docs/schemas/events/network-changed.v1.schema.json` | `metro-core` (`UpdateLine`, `DeactivateLine`, `DeactivateStop`, `UpsertSchedule` → Outbox) | `metro-notifications` (`EventConsumerBackgroundService`) | `messageId`, `schemaVersion ("1.0")`, `occurredAtUtc`, `correlationId`, `changeKind (LineUpdated\|LineDeactivated\|StopDeactivated\|ScheduleUpdated)`, `lineId`, `stopIds[]`, `tripTemplateIds[]`, `affectedHorizonDays (7)`, `summary` |

**AMQP Topology:**
- **Exchange:** `metro.events` (`type: topic`, `durable: true`, `autoDelete: false`).
- **Consumer Queue:** `notifications.events` (`durable: true`, bound with `#`, `x-dead-letter-exchange: notifications.dlx`, `prefetchCount: 10`, manual Ack/Nack).
- **Dead-Letter Queue:** `notifications.dlx` (`fanout`, durable) → `notifications.dlq` (`durable: true`) captures unparseable poison messages (`BasicNack(requeue: false)`) without blocking healthy message processing.
- **Delivery Semantics:** Persistent messages (`DeliveryMode = 2`) with at-least-once delivery (`NFR-REL-02`) and consumer-side idempotency.

---

## 5. Communication, Consistency, Resilience, and Observability

### 5.1 Idempotent Acquisition, Validation, and Atomic Occupancy

```mermaid
sequenceDiagram
    participant V as Simulated Validator (Staff JWT)
    participant API as ValidationsController (Metro.Api)
    participant H as ValidateTicketHandler
    participant DB as PostgreSQL (Validation + Ticket + TripOccupancy)

    V->>API: POST /api/v1/validations {ticketId, tripTemplateId, tripDate, timestampUtc}
    API->>H: Send(ValidateTicketCommand)
    H->>DB: FindAccepted(ticketId, tripTemplateId, tripDate)
    alt Already validated (FR-VAL-04 sequential repeat)
        H-->>V: 200 OK {accepted: true, duplicate: true}
    else Not yet validated
        H->>DB: Load Ticket + Trip Context + Check Active Cancellation (FR-VAL-01)
        alt Any of 4 checks fails (FR-VAL-03)
            H->>DB: INSERT ValidationAttemptLog (raw IDs, no FK, reasonCode)
            H-->>V: 200 OK {accepted: false, reasonCode}
        else All 4 checks pass
            H->>DB: BEGIN TX
            H->>DB: INSERT ValidationRecord (UX_Validation_Ticket_Trip_Date)
            H->>DB: INSERT ValidationAttemptLog (accepted=true)
            H->>DB: UPDATE Ticket (ConsumeJourney / Q-01 activation)
            H->>DB: INSERT TripOccupancy ... ON CONFLICT DO UPDATE SET OccupancyCount = OccupancyCount + 1
            H->>DB: COMMIT TX
            alt Concurrent duplicate race (SQLSTATE 23505)
                DB-->>H: Unique constraint violation
                H->>DB: ROLLBACK TX (0 extra journey / 0 extra occupancy)
                H-->>V: 200 OK {accepted: true, duplicate: true}
            else Committed
                H-->>V: 200 OK {accepted: true, duplicate: false, remainingJourneys, occupancy}
            end
        end
    end
```

### 5.2 Transactional Outbox, Broker Outage Recovery, and Idempotent Consumer

```mermaid
sequenceDiagram
    participant S as Operational Staff
    participant API as DisruptionsController (Metro.Api)
    participant PG as PostgreSQL (Core TX + Outbox)
    participant RELAY as OutboxRelayBackgroundService
    participant RMQ as RabbitMQ (metro.events)
    participant NOTIF as Metro.Notifications
    participant PGN as PostgreSQL (notifications schema)

    S->>API: POST /api/v1/disruptions [X-Correlation-Id: c-123]
    API->>PG: BEGIN TX -> INSERT Disruption + AffectedStops + OutboxMessage(c-123) -> COMMIT
    API-->>S: 201 Created {id} (succeeds even if RabbitMQ / Notifications are down)
    loop Every 2 seconds
        RELAY->>PG: SELECT unpublished OutboxMessages
        RELAY->>RMQ: BasicPublish(metro.events, Persistent, MessageId, CorrelationId=c-123)
        alt Broker reachable
            RELAY->>PG: UPDATE PublishedAtUtc = utcNow
        else Broker unavailable (NFR-AV-01 / NFR-REL-03)
            RELAY->>PG: Increment RetryCount + LastError (retries next cycle)
        end
    end
    RMQ->>NOTIF: Deliver message (at-least-once)
    NOTIF->>PGN: INSERT ProcessedMessage(MessageId, c-123)
    alt MessageId already exists (FR-SUB-06)
        PGN-->>NOTIF: PK conflict (duplicate delivery)
        NOTIF-->>RMQ: BasicAck (0 new notifications)
    else First delivery
        NOTIF->>PGN: Query DISTINCT OwnerUserId for matching unmuted subscriptions
        NOTIF->>PGN: INSERT InAppNotifications (UX_Notification_Message_User)
        NOTIF->>NOTIF: Best-effort Email dispatch (<= 5 s timeout, non-blocking)
        NOTIF-->>RMQ: BasicAck
    end
```

### 5.3 Fault Isolation, Bounded Timeouts, and Distributed Tracing

- **Fault Isolation (`NFR-AV-01`):** `docker-compose.yml` declares `api` dependent only on `postgres`, never on `rabbitmq` or `notifications`. If RabbitMQ is stopped, `OutboxRelayBackgroundService` catches broker exceptions, logs warnings with `CorrelationId`, and keeps unpublished messages safely buffered in PostgreSQL until recovery (`NFR-REL-03`). Because `Metro.Notifications` owns subscriptions and sent-notification history behind its own schema and stateless JWT validation (`Q-02`, `SUB-D1`, `HIS-D2`), a notification outage affects only the notification endpoints while consultation, acquisition, validation, and core history stay 100% available.
- **Bounded Synchronous Calls (`NFR-REL-01`):** Nginx reverse-proxy upstream timeouts are bounded at `5 s` (`proxy_connect_timeout`, `proxy_send_timeout`, `proxy_read_timeout`), `RabbitMqEventPublisher` enforces `5 s` connection/socket timeouts, and `BoundedSmtpNotificationEmailSender` enforces a `5 s` per-attempt `CancellationTokenSource` timeout while isolating SMTP errors from persisted `InAppNotification` rows.
- **End-to-End Correlation Tracing & Metrics (`NFR-OBS-02`, `NFR-OBS-03`):** `CorrelationIdMiddleware` in both `Metro.Api` and `Metro.Notifications` validates or generates `X-Correlation-Id`, echoes the header on every response (including `500` error responses via `OnStarting`), attaches `CorrelationId` to structured JSON console log scopes (`AddJsonConsole`), persists it into `OutboxMessage.CorrelationId` via `HttpCorrelationContext`, publishes it in AMQP `BasicProperties.CorrelationId` + `x-correlation-id` headers, and logs/persists it in `ProcessedMessage` and `InAppNotification`. `Metro.Api` exposes `/metrics` (`prometheus-net.AspNetCore`) scraped by Prometheus and visualized in Grafana with automated alert rules (`infra/observability/`).

---

## 6. Architectural Decisions and Comparative Trade-Offs (`CON-ARC-05`)

All major architectural and cross-feature decisions are formally recorded in `docs/adr/ADR-001..005.md` and `.ai/sdd/decision-log.md`. The table below summarizes the core choices and trade-offs:

| Decision Area | Chosen Approach | Alternatives Rejected | Rationale & Resulting Trade-Off |
| --- | --- | --- | --- |
| **System Decomposition (`ADR-001`, `Q-02`)** | Distributed containers: `metro-web`, `metro-core`, `metro-notifications` (own schema + API), `PostgreSQL`, `RabbitMQ` | Single REST monolith; or sync HTTP callbacks `core ↔ notifications` | Satisfies `CON-ARC-01..03` and `NFR-AV-01`. Trade-off: eventual consistency for notifications and extra container orchestration. |
| **Cross-Component Consistency (`ADR-002`)** | Transactional Outbox in `metro-core` + At-least-once RabbitMQ + `ProcessedMessage` / unique index deduplication | Dual write (DB commit then direct publish); distributed 2PC/XA | Guarantees atomic state + event persistence (`NFR-CON-01`) and survives broker downtime (`NFR-REL-03`) without 2PC blocking. Trade-off: up to 2 s polling latency (well within `NFR-PERF-02` 60 s target). |
| **Read/Write Separation (CQRS)** | EF Core + `IUnityOfWork` for commands; Dapper explicit SQL for queries | EF Core for all queries; or raw SQL for writes | Preserves domain encapsulation and migration safety on writes while delivering lean, predictable SQL for timetables and reports (`NFR-PERF-01`). Trade-off: two persistence abstractions to keep aligned with schema migrations. |
| **Scheduled Trip Representation (`NC-D1`, `HIS-D1`)** | Computed on read from `(ScheduledTripTemplate, DateOnly)` with `[EffectiveFrom, EffectiveTo]` schedule versioning | Daily cron job pre-generating concrete trip rows per calendar date | Eliminates batch-job failure modes, supports arbitrary past/future dates (`NC-Q2`, `FR-HIS-03`), and keeps table size compact. Trade-off: `(TripTemplateId, DateOnly)` composite key across disruptions, validations, and occupancy. |
| **Concurrent Idempotency & Occupancy (`ADR-002`, `FR-OCC-01`)** | PostgreSQL unique constraints (`UX_Ticket_Owner_IdempotencyKey`, `UX_Validation_Ticket_Trip_Date`) with SQLSTATE `23505` recovery + atomic `INSERT ... ON CONFLICT DO UPDATE` for `TripOccupancy` | In-memory idempotency cache; EF Core read-modify-write + `RowVersion` retries | Survives container restarts and prevents lost updates or double consumption under concurrent requests without retry loops. Trade-off: relies on PostgreSQL-specific upsert syntax isolated inside `ValidationRepository`. |
| **Canonical Authorization (`ADR-003`, `SUB-D1`, `VAL-D2`)** | Two canonical roles (`Passenger`, `Staff`) enforced by JWT claims, ASP.NET policies, and PostgreSQL `CK_User_Role`; stateless shared JWT verification in `Metro.Notifications` | Legacy `client`/`master` mapping; runtime token introspection call to `metro-core` | Eliminates role-vocabulary drift across specs/code/DB and prevents cascading auth failures between services. Trade-off: both services must share the same `Authentication:JWT` configuration managed via deployment secrets (`CON-DEP-05`). |
| **Ticket Validity & Snapshots (`Q-01`, `TKT-D1`, `TKT-D4`)** | Snapshot fare attributes onto `Ticket` at purchase; validity stored in minutes; journey tickets start at acquisition while unlimited passes activate at first validation | Live join to `TicketType`; always starting pass validity at purchase | Protects already-sold tickets when catalog types change or are withdrawn (`FR-TKT-01`) and handles both hourly/daily passes and multi-journey packs cleanly. |
| **Disruption Overlay & Notification Policy (`DIS-D1`, `DIS-D2`, `Q-03`, `Q-04`)** | `DisruptionAffectedStop` child table for multi-stop diversions; scope precedence `Trip > Stop > Line > PeriodOnLine` (`max` on ties); notify on create, close, or `>= 5 min` delay delta (`Q-03`) and 7-day schedule horizon (`Q-04`) | Single nullable `TargetStopId`; summing overlapping delays; notifying on every minor edit | Matches `FR-NET-04` plural skipped stops, prevents double-counted delays, and avoids passenger alert fatigue. |
| **Operational Data Lifecycle (`OPS-D1`, `Q-ACC-01`, `VAL-D3`)** | Soft deactivation (`IsActive = false`) for stops, lines, and users; `Closed` state for disruptions; FK-free `ValidationAttemptLog` | Physical SQL `DELETE`; storing rejected attempts in `ValidationRecord` | Preserves referential integrity for historical reports (`FR-HIS-01..02`, `NFR-DATA-01`) and allows logging `unknown_ticket` attempts cleanly. |
| **Deployment & Spec Governance (`ADR-004`, `ADR-005`)** | Blue-Green deployment on DEI Prod VM behind Nginx; separated CI / CD-Dev / CDE-Prod pipelines with immutable commit-SHA images; versioned SDD specs separate from prompt templates | In-place container recreate; GitHub Pages SPA hosting | Achieves zero-downtime release with instant rollback (`CON-DEP-04`, `CON-CI-04`) and strict specification-first traceability (`CON-PRC-03`, `CON-PRC-04`). |
