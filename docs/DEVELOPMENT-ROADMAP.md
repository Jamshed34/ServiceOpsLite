# Development Roadmap — ServiceOps Lite

> **Status:** Draft (Phase 0)  
> **Approach:** Incremental, independently testable phases. Each phase must pass unit and integration tests before moving to the next.

---

## Phase 1: Foundation, Auth & Multi-Tenancy
**Goal:** Establish Clean Architecture solution, PostgreSQL + Docker Compose local dev, authentication, and strict multi-tenant isolation.
- **Backend Deliverables:**
  - `.NET 10` solution (`Domain`, `Application`, `Infrastructure`, `Api`, `UnitTests`, `IntegrationTests`).
  - `User`, `Tenant`, `TenantMembership`, `RefreshToken`, `AuditLog` entities & initial EF Core migration.
  - ASP.NET Core Identity `IPasswordHasher<User>`, JWT + rotating refresh token service with reuse detection, and explicit `switch-tenant` flow.
  - `TenantResolutionMiddleware`, `ITenantContext`, EF Core global query filters, `TenantSaveChangesInterceptor`.
  - Auth & Tenant endpoints (`/auth/*`, `/tenants/*`).
- **Mobile Deliverables:**
  - Expo TypeScript app with Expo Router, TanStack Query, Zod, `expo-sqlite` initialization, `i18next` setup (English + RTL-ready layout wrappers).
  - Login, Register, Business Onboarding, and Business Switcher screens.
- **Verification & Tests:**
  - Unit tests: password hashing, token rotation & reuse detection, membership role validation.
  - Integration tests (Testcontainers PostgreSQL): cross-tenant isolation tests proving Tenant A cannot read/modify Tenant B's tenant profile or members.

---

## Phase 2: Customers, Sites & Technicians
**Goal:** Enable Owners and Managers to manage customers, multi-site locations, and technician rosters.
- **Backend Deliverables:**
  - `Customer`, `CustomerSite`, `TechnicianProfile` entities with composite FKs `(Id, TenantId)`.
  - Endpoints: `/customers/*`, `/technicians/*` with FluentValidation and RBAC (`Owner`/`Manager`).
- **Mobile Deliverables:**
  - Owner/Manager screens: Customer list, Customer detail + Sites, Add/Edit Customer & Site, Technician roster & invite/activate/deactivate.
- **Verification & Tests:**
  - Integration tests: composite FK enforcement, cross-tenant IDOR checks (`404`), Technician role blocked (`403`) from managing customers/technicians.

---

## Phase 3: Jobs, Assignment & Offline Execution
**Goal:** Core job lifecycle from creation/assignment to technician field execution with offline sync.
- **Backend Deliverables:**
  - `Job`, `JobNote`, `SyncIdempotencyRecord` entities.
  - Endpoints: `/jobs/*` including `/jobs/assigned?sinceUtc=` and `/jobs/{id}/sync`.
  - Resource-level authorization (Technicians see/update only assigned jobs).
- **Mobile Deliverables:**
  - Owner/Manager: Job creation, calendar/list view, technician assignment.
  - Technician: Today/Upcoming assigned jobs, `expo-sqlite` local cache, offline status transitions, offline notes queue, automatic sync on reconnect.
- **Verification & Tests:**
  - Unit tests: job state transition rules, conflict rejection when job is `Cancelled`.
  - Integration tests: idempotent `/sync` replay, partial batch handling (`Applied`/`Duplicate`/`Conflict`), same-tenant technician IDOR (`403 Forbidden`), and cross-tenant isolation (`404 Not Found`).

---

## Phase 4: Before/After Photos, Work Reports & WhatsApp Sharing
**Goal:** Visual proof of work via S3 presigned uploads, structured work reports, and one-tap WhatsApp sharing.
- **Backend Deliverables:**
  - `JobPhoto`, `WorkReport`, `PortalAccessToken` entities.
  - S3-compatible storage integration (MinIO locally) with presigned PUT/GET URLs.
  - Endpoints: `/jobs/{jobId}/photos/*`, `/jobs/{id}/work-report`, `/jobs/{id}/share-link`, `/portal/jobs/{token}`.
- **Mobile & Portal Deliverables:**
  - Mobile: Camera/gallery capture, client-side compression (max 1600px width), offline `expo-sqlite` photo upload queue, `Before`/`During`/`After` tagging (max 10 photos/job, 5 MB cap), `WorkReport` form, WhatsApp/OS share button.
  - Customer Portal (Next.js + TypeScript): Separate web app for read-only `JobStatus`, `WorkReport`, and before/after photo viewer.
- **Verification & Tests:**
  - Unit tests: MIME type & file size validation, server-side `ObjectKey` generation.
  - Integration tests: presigned URL generation, unconfirmed upload cleanup, portal token expiration/revocation.

---

## Phase 5: Quotations & Customer Approvals
**Goal:** Create decimal-accurate quotations with configurable tax and allow customers to approve/reject online.
- **Backend Deliverables:**
  - `Quotation`, `QuotationLineItem` entities.
  - Endpoints: `/quotations/*`, `/portal/quotations/{token}`, `/portal/quotations/{token}/decision`.
  - Convert approved quotation to scheduled job.
- **Mobile & Portal Deliverables:**
  - Mobile (Owner/Manager): Quotation builder with line items, configurable tax, WhatsApp share link, status tracking.
  - Customer Portal (Next.js + TypeScript): Quotation view + Approve/Reject actions with optional comment.
- **Verification & Tests:**
  - Unit tests: decimal subtotal, discount, tax, and total calculations across `PKR`, `AED`, `SAR`.
  - Integration tests: portal token scoped strictly to target quotation; conversion to job links `QuotationId` and respects tenant isolation.

---

## Phase 6: Recurring Contracts, Notifications & Subscriptions
**Goal:** Automate recurring maintenance job generation, push/email notifications, and subscription plan tracking.
- **Backend Deliverables:**
  - `RecurringContract`, `Notification`, `DeviceToken`, `Subscription` entities.
  - Hangfire recurring job for contract-to-job generation; Hangfire async dispatcher for Expo Push & `IEmailSender` (Mailpit locally).
  - Plan entitlement checks (e.g., `MaxTechnicians` enforcement on technician creation).
- **Mobile Deliverables:**
  - Recurring contracts management screens, in-app notification inbox, push notification registration, subscription/usage status screen.
- **Verification & Tests:**
  - Integration tests: Hangfire contract job generation idempotency (no duplicate jobs for same period), entitlement limit enforcement.

---

## Phase 7: Security Hardening, Localization Prep & Production Launch
**Goal:** Production readiness, security verification, and operational monitoring.
- **Deliverables:**
  - Rate limiting tuning, security headers, audit log review, Hangfire dashboard lockdown.
  - i18n string audit (zero hardcoded UI strings on mobile) and RTL layout smoke test.
  - Staging deployment, load/smoke testing, EAS production build submission.

---

## Cross-Document Summary: Exclusions, Risks & Unresolved Decisions

### Excluded from MVP (Later Phases)
- Automated subscription payment gateway integration (deferred until subscription billing phase).
- Full accounting / general ledger & invoicing payment collection.
- Official tax / e-invoicing compliance (ZATCA, FBR, FTA).
- Automated WhatsApp Business API / SMS gateways (uses free `wa.me` / OS share links in MVP).
- Inventory/warehouse management & live GPS fleet tracking.
- Arabic & Urdu UI translations (architecture is i18n/RTL-ready; English ships first).

### Key Risks & Assumptions
- **Assumption:** Contractors in PK/UAE/KSA use Android/iOS smartphones and WhatsApp for customer communication; customers prefer no-login web links for approvals.
- **Risk:** Offline sync conflicts when Managers cancel/reassign jobs while Technicians are offline (mitigated via `Version`, per-mutation `IdempotencyKey`, and partial batch outcomes).
- **Risk:** Uncompressed photo uploads increasing storage costs (mitigated via 1600px client-side compression, 5 MB server cap, and 10 photos/job limit).
- **Risk:** No market validation has been performed yet; early pilot feedback may reprioritize Phase 5/6 features.

### Confirmed Decisions (See `docs/decisions/`)
- [ADR-001](file:///z:/ServiceOpsLite/docs/decisions/ADR-001-portal-technology.md): Customer Portal built with Next.js + TypeScript as a separate lightweight web app.
- [ADR-002](file:///z:/ServiceOpsLite/docs/decisions/ADR-002-offline-storage.md): Mobile offline storage uses `expo-sqlite` with a custom mutation queue (no WatermelonDB).
- [ADR-003](file:///z:/ServiceOpsLite/docs/decisions/ADR-003-notifications.md): Expo Push + `IEmailSender` abstraction (Mailpit locally; production email provider TBD).
- [ADR-004](file:///z:/ServiceOpsLite/docs/decisions/ADR-004-photo-limits.md): Max 10 photos/job, 5 MB max compressed upload, 1600px max width client compression.

### Remaining Unresolved Decisions
1. **Production Email Provider:** Select transactional email provider (e.g., AWS SES, Resend, Postmark) prior to production launch.
2. **Subscription Payment Gateway & Pricing:** Select regional payment provider(s) for PK, UAE, and KSA when entering the subscription billing phase.
3. **Arabic & Urdu Rollout Timing:** Confirm target post-MVP release milestone for Arabic and Urdu translations.
