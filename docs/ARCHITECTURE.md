# Technical Architecture — ServiceOps Lite

> **Status:** Draft (Phase 0)  
> **Architecture Style:** Clean Architecture + Modular Monolith (Backend), Offline-Capable Mobile App (React Native / Expo), Lightweight Customer Web Portal.

---

## 1. High-Level System Overview

ServiceOps Lite consists of four primary components:
1. **Backend API & Background Worker (`ServiceOpsLite.Api`):** ASP.NET Core (.NET 10) modular monolith serving versioned REST APIs (`/api/v1`) and running Hangfire background jobs.
2. **PostgreSQL Database:** Primary relational data store for all tenant-isolated business data and Hangfire job state.
3. **S3-Compatible Object Storage:** Stores before/after job photos and generated/uploaded attachments via presigned URLs.
4. **Client Applications:**
   - **Mobile App (iOS & Android):** React Native + Expo + TypeScript for `Owner`, `Manager`, and `Technician` roles, with offline `expo-sqlite` storage and a custom mutation queue for technician workflows.
   - **Customer Portal:** Separate lightweight **Next.js with TypeScript** web application for the `Customer` role (quotation approval, `JobStatus`, work reports, and photos via secure tokenized links).

---

## 2. Backend Architecture (Clean Architecture + Modular Monolith)

### 2.1 Solution & Project Structure

```text
src/
├── ServiceOpsLite.Domain/              # Entities, Value Objects, Enums, Domain Events, Interfaces
│   ├── Common/                         # BaseEntity, TenantEntity, AuditableEntity, Result
│   ├── Identity/                       # User, RefreshToken, Tenant, TenantMembership
│   ├── Customers/                      # Customer, CustomerSite
│   ├── Technicians/                    # TechnicianProfile
│   ├── Jobs/                           # Job, JobPhoto, WorkReport
│   ├── Quotations/                     # Quotation, QuotationLineItem
│   ├── Contracts/                      # RecurringContract
│   ├── Notifications/                  # Notification, DeviceToken
│   └── Subscriptions/                  # Subscription, PlanLimit
├── ServiceOpsLite.Application/         # Use Cases (CQRS-lite / Services), DTOs, Validators, Ports
│   ├── Common/                         # ITenantContext, ICurrentUser, IUnitOfWork, IPagedResult
│   ├── Auth/
│   ├── Tenants/
│   ├── Customers/
│   ├── Technicians/
│   ├── Jobs/
│   ├── Quotations/
│   ├── Contracts/
│   ├── Notifications/
│   ├── Subscriptions/
│   └── Portal/
├── ServiceOpsLite.Infrastructure/      # EF Core, PostgreSQL, S3 Storage, Hangfire, Push/Email
│   ├── Persistence/                    # AppDbContext, Configurations, Migrations, Interceptors
│   ├── Identity/                       # JwtTokenService, PasswordHasher
│   ├── Storage/                        # S3ObjectStorageService (presigned URLs)
│   ├── BackgroundJobs/                 # Hangfire recurring & fire-and-forget jobs
│   └── Notifications/                  # ExpoPushSender, IEmailSender (Mailpit dev / prod impl)
└── ServiceOpsLite.Api/                 # Thin Controllers, Middleware, AuthZ Policies, Swagger/OpenAPI
    ├── Controllers/v1/
    ├── Middleware/                     # ExceptionHandling, TenantResolution, CorrelationId
    └── Filters/
tests/
├── ServiceOpsLite.UnitTests/           # Domain rules, validators, application handlers
└── ServiceOpsLite.IntegrationTests/    # WebApplicationFactory + Testcontainers (PostgreSQL)
```

### 2.2 Dependency Rules
- **Domain** has zero dependencies on Application, Infrastructure, or API.
- **Application** depends only on **Domain** (plus FluentValidation and MediatR/abstractions if used).
- **Infrastructure** implements interfaces defined in **Application** and **Domain**.
- **API** depends on **Application** and **Infrastructure** (for DI composition root only). Controllers remain thin and delegate to Application services/handlers.

### 2.3 Modular Monolith Boundaries
Logical modules (`Identity`, `Customers`, `Technicians`, `Jobs`, `Quotations`, `Contracts`, `Notifications`, `Subscriptions`, `Portal`, and the future optional `AI` module) live in separate namespaces/folders with explicit public service/application interfaces. Cross-module communication happens through Application interfaces or in-process domain events—no direct cross-module database table tampering or microservices overhead.

### 2.4 Optional AI Module (Post-MVP — See [ADR-005](decisions/ADR-005-ai-integration.md))
- Implemented as a dedicated backend module (`ServiceOpsLite.AI`) in a later phase after authentication, tenant isolation, and mobile foundations are complete.
- Exposes a provider-independent `IAIProvider` abstraction backed initially by the **OpenAI Responses API**.
- Enforces server-side API keys (never in Expo or Next.js), mandatory `TenantContext` authorization, per-tenant usage/cost tracking, server-side validation + user confirmation before mutating records, and graceful fallback when AI is unavailable.

---

## 3. Request Flow & Tenant Isolation

```text
Client Request (HTTPS)
  │  Authorization: Bearer <JWT>
  ▼
ASP.NET Core Pipeline
  ├── 1. CorrelationId & Request Logging Middleware
  ├── 2. Rate Limiting Middleware
  ├── 3. Authentication Middleware (Validates JWT signature, expiry, issuer, audience)
  ├── 4. TenantResolutionMiddleware
  │      ├── Extracts `sub` (UserId) and `tenant_id` (if tenant-scoped) from JWT claims
  │      ├── Verifies active TenantMembership in DB/short-lived cache
  │      └── Populates scoped `ITenantContext` (TenantId, UserId, Role)
  ├── 5. Authorization (Role / Policy checks)
  ├── 6. Controller (v1) ──► FluentValidation ──► Application Use Case
  ├── 7. EF Core AppDbContext
  │      └── Global Query Filter: `WHERE TenantId = _tenantContext.TenantId`
  └── 8. Response / RFC 7807 ProblemDetails on error
```

**Critical Rule:** The API **never** reads `TenantId` from request bodies, route parameters, or query strings to determine record ownership. `TenantId` is always sourced from `ITenantContext`, which is populated strictly from authenticated membership.

---

## 4. Authentication, Tenant Switching & Authorization

The system separates **Authentication**, **Tenant Switching**, and **Refresh Token Rotation** into distinct, explicit responsibilities:

### 4.1 Authentication (`register`, `login`)
- **Password Hashing:** Uses ASP.NET Core Identity `IPasswordHasher<User>` (PBKDF2) for the initial implementation.
- **Access Token:** Short-lived JWT (15 minutes) containing `sub` (`UserId`), `tenant_id` (active `TenantId`, omitted if unscoped), `role` (role in that `Tenant`), and `jti`.
- **Login Behavior:** Validates credentials and returns the user's active `TenantMembership` list (`TenantId`, `BusinessName`, `Role`). If the user has exactly one active membership, the initial token pair is scoped to that `Tenant`; if zero or multiple, an unscoped token is issued until the client selects a `Tenant`.

### 4.2 Tenant Switching (`switch-tenant`)
- Requires a valid authenticated JWT.
- Client calls `POST /api/v1/auth/switch-tenant` with `targetTenantId`.
- Backend verifies an active `TenantMembership` for `(CurrentUserId, TargetTenantId)` (returning `403 Forbidden` if not an active member), and issues a new `tenant_id`-scoped JWT and a new `RefreshToken` family bound to the target `Tenant`.

### 4.3 Refresh Token Rotation (`refresh`, `logout`)
- **Refresh Token:** Opaque cryptographically random token (32 bytes), stored **hashed** (SHA-256) in PostgreSQL with `ExpiresAtUtc`, `FamilyId`, and `ReplacedByTokenId`.
- **Rotation & Reuse Detection:** Every `POST /api/v1/auth/refresh` validates the token hash, revokes the presented token, and issues a new access + refresh token pair in the same `FamilyId` preserving its `TenantId` scope. If a previously rotated/revoked refresh token is presented again, the entire `FamilyId` is immediately revoked and logged to `AuditLogs`.
- **Logout:** Revokes the current `FamilyId`.

### 4.4 Role-Based & Resource-Level Authorization
- **Policies:** `RequireOwner`, `RequireManagerOrOwner`, `RequireTechnicianOrAbove`.
- **Cross-Tenant vs. Same-Tenant Status Codes:**
  - **Cross-tenant resource access** (a `Tenant A` user requesting a `Tenant B` resource ID) is filtered by EF Core global query filters and **must return `404 Not Found`** so resource existence is never leaked.
  - **Same-tenant authorization failure** (e.g., a `Technician` requesting another technician's assigned `Job`, or attempting a `Manager`-only endpoint within the same `Tenant`) **must return `403 Forbidden`**.

### 4.5 Customer Portal Authentication
- Customers do **not** have user accounts in MVP.
- Access is granted via high-entropy opaque `PortalAccessToken` (stored hashed in PostgreSQL) scoped to a single `(TenantId, ResourceType, ResourceId)` with expiration and revocation support.

---

## 5. Mobile App Architecture (React Native + Expo + TypeScript)

### 5.1 Tech Stack
- **Framework:** Expo (managed workflow) + TypeScript
- **Navigation:** Expo Router (file-based routing with role-based route groups: `(owner)/`, `(tech)/`, `(auth)/`)
- **Server State:** TanStack Query (`@tanstack/react-query`)
- **Validation:** Zod schemas for forms and API responses
- **Localization:** `i18next` + `react-i18next`, RTL-ready styling (`flexDirection` / logical margins/paddings via `I18nManager` readiness)

### 5.2 Offline Synchronization Architecture (Technician Experience)
Field technicians frequently work in basements, rooftops, or remote sites with poor connectivity. Offline storage uses **`expo-sqlite`** with a custom offline mutation queue (WatermelonDB is explicitly not used; see [ADR-002](decisions/ADR-002-offline-storage.md)).

```text
┌────────────────────────────────────────────────────────┐
│ Mobile UI (Technician)                                 │
│  ├── Reads from local expo-sqlite cache (assigned jobs)│
│  └── Writes actions (status, notes, photo metadata)    │
└───────────────────────────┬────────────────────────────┘
                            ▼
┌────────────────────────────────────────────────────────┐
│ Local SQLite DB (expo-sqlite)                          │
│  ├── CachedAssignedJobs (last synced snapshot)         │
│  ├── PendingMutationsQueue (ordered FIFO + IdempotencyKey)
│  └── PendingPhotoUploads (local URI, JobId, Tag, State)│
└───────────────────────────┬────────────────────────────┘
                            ▼ (When NetInfo = connected)
┌────────────────────────────────────────────────────────┐
│ Sync Engine                                            │
│  1. Flush PendingMutationsQueue to API                 │
│     (POST /api/v1/jobs/{id}/sync with IdempotencyKey)  │
│  2. Upload PendingPhotoUploads:                        │
│     Request presigned PUT URL -> Upload -> Confirm     │
│  3. Pull delta updates: GET /api/v1/jobs/assigned?since│
└────────────────────────────────────────────────────────┘
```

**Idempotency & Partial Batch Sync Handling:**
- **Individual Mutation Idempotency:** Every offline mutation (`JobStatus` change or `JobNote`) carries a client-generated `IdempotencyKey` (UUID) and `ClientTimestampUtc`. The backend records `(TenantId, IdempotencyKey, Endpoint, ResponseStatusCode, ResponsePayloadJson)` in `SyncIdempotencyRecords`. Retrying the same mutation returns the stored outcome idempotently without re-applying state changes.
- **Partially Successful Batches:** `POST /api/v1/jobs/{id}/sync` processes mutations in FIFO order and returns a `200 OK` batch response with per-mutation statuses: `Applied`, `Duplicate`, `Conflict`, or `ValidationError`.
  - `Applied` and `Duplicate` items are dequeued from `PendingMutationsQueue`.
  - `Conflict` (e.g., Manager cancelled the `Job` on the server while Technician was offline) or `ValidationError` items are removed from the active retry queue, marked failed locally, and surfaced to the technician while the local job snapshot refreshes from the server—ensuring one failed mutation never blocks other valid mutations.

---

## 6. File Storage Flow (S3-Compatible)

1. Client compresses image locally to **maximum 1600px width** (JPEG ~80% quality).
2. Client calls `POST /api/v1/jobs/{jobId}/photos/upload-url` with `fileName`, `contentType`, `fileSizeBytes`, and `photoTag` (`Before`/`During`/`After`).
3. Backend enforces:
   - Tenant ownership (`TenantId`) and job ownership/assignment (`AssignedTechnicianId` or `Owner`/`Manager`).
   - Allowed MIME types (`image/jpeg`, `image/png`, `image/webp`).
   - Maximum compressed file size (**5 MB** / `5,242,880` bytes).
   - Maximum **10 photos per job** (`JobPhotos` count excluding failed uploads).
   - Creates a `Pending` `JobPhoto` record and returns a short-lived **S3 Presigned PUT URL** (5-minute TTL) with S3 size/type policy constraints.
4. Client uploads binary directly to S3-compatible storage (never streaming large binaries through the ASP.NET Core API).
5. Client calls `POST /api/v1/jobs/{jobId}/photos/{photoId}/confirm` to mark the photo `Uploaded`.
6. Viewing photos uses short-lived **S3 Presigned GET URLs** generated only after verifying tenant & role/portal authorization.

---

## 7. Background Jobs (Hangfire)

Hangfire runs inside the modular monolith (or dedicated worker instance sharing the same codebase) backed by PostgreSQL (`hangfire` schema):
- **Recurring Contract Generator:** Daily cron job checks `RecurringContract.NextRunDateUtc` and generates `Scheduled` jobs + notifies Owner/Manager.
- **Notification Dispatcher:** Async delivery of Expo Push notifications and emails with retry policies.
- **Token & Upload Cleanup:** Periodic cleanup of expired refresh tokens, expired portal tokens, and unconfirmed `Pending` photo records older than 24 hours.
