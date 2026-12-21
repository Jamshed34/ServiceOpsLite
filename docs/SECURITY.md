# Security Architecture — ServiceOps Lite

> **Status:** Draft (Phase 0)  
> **Scope:** Multi-tenant isolation, authentication, IDOR prevention, file upload security, audit logging, and abuse protection.

---

## 1. Multi-Tenant Isolation

1. **Zero Client Trust for `TenantId`:**
   - Clients never supply `TenantId` in create/update payloads or query parameters to scope data.
   - `ITenantContext.TenantId` is populated exclusively by `TenantResolutionMiddleware` from the signed JWT `tenant_id` claim after verifying an active `TenantMembership` for `(UserId, TenantId)`.
2. **Defense-in-Depth at Persistence:**
   - EF Core Global Query Filters automatically append `TenantId == _tenantContext.TenantId` on every query.
   - `TenantSaveChangesInterceptor` blocks any insert/update/delete where `TenantId` is missing or mismatched.
   - Composite Foreign Keys `(EntityId, TenantId)` in PostgreSQL prevent cross-tenant entity linking (e.g., linking Tenant A's Job to Tenant B's Customer).
3. **Cross-Tenant Testing Mandate:**
   - Automated integration tests must verify that requests from Tenant A targeting Tenant B's resource IDs always fail with `404 Not Found` (never `403` with existence leakage, and never `200`).

---

## 2. IDOR (Insecure Direct Object Reference) Prevention

- **Tenant-Level IDOR:** Prevented by EF Core global query filters + composite FKs. Querying `Jobs.FirstOrDefaultAsync(j => j.Id == id)` automatically filters by `_tenantContext.TenantId` and returns `null` (`404`) if the record belongs to another tenant.
- **Role/Resource-Level IDOR (within the same `Tenant`):**
  - A `Technician` can only access `GET /api/v1/jobs/{id}`, `PATCH /status`, `POST /notes`, `POST /sync`, `POST /work-report`, and `POST /photos/*` if `job.AssignedTechnicianId == currentTechnicianProfile.Id`.
  - Same-tenant authorization failures (including a `Technician` attempting to access another technician's `Job` or a role-restricted endpoint) **must return `403 Forbidden`**.
- **Customer Portal IDOR:**
  - Portal tokens (`PortalAccessTokens`) are bound to a single `(TenantId, ResourceType, ResourceId)`. A token for Quotation X cannot be used to view Quotation Y or Job Z.

---

## 3. Token & Authentication Security

### 3.1 Password Hashing
- Passwords hashed using **ASP.NET Core Identity `IPasswordHasher<User>`** (PBKDF2) for the initial implementation.
- Minimum password policy enforced via FluentValidation (e.g., >= 8 characters, complexity check).

### 3.2 JWT Access Tokens
- Signed using asymmetric **RS256** or **ES256** (or strong HMAC-SHA256 key stored in secret manager, rotated periodically).
- Short-lived TTL: **15 minutes**.
- Strict validation: `ValidateIssuer`, `ValidateAudience`, `ValidateLifetime`, `ClockSkew <= 30s`.
- Stored on mobile in encrypted secure storage (`expo-secure-store`), never `AsyncStorage`.

### 3.3 Rotating Refresh Tokens & Reuse Detection
- Opaque 256-bit cryptographically random tokens (`RandomNumberGenerator.GetBytes(32)`).
- Stored in PostgreSQL **only as SHA-256 hashes** (`TokenHash`).
- **Rotation:** Each `/auth/refresh` call revokes the presented token and issues a new token in the same `FamilyId`.
- **Reuse Detection:** If a revoked refresh token is presented again, the backend assumes theft, revokes **all** active tokens in that `FamilyId`, logs `Auth.TokenReuseDetected` to `AuditLogs`, and returns `401 Unauthorized`.

### 3.4 Customer Portal Tokens
- 256-bit random opaque tokens (`Base64Url` encoded), stored hashed (`SHA-256`) in `PortalAccessTokens`.
- Default expiration (e.g., 14 days for quotations, 30 days for work reports), revocable by Owner/Manager.
- Sent over HTTPS; never logged in server access logs (or passed via `X-Portal-Token` / redacted route logging).

---

## 4. File Upload & Object Storage Security

1. **No Direct Binary Streaming Through API:** Clients upload directly to S3-compatible storage using short-lived **Presigned PUT URLs** (5-minute expiry).
2. **Strict Pre-Upload Validation (Server-Enforced):**
   - Allowed MIME types: `image/jpeg`, `image/png`, `image/webp` only.
   - Maximum compressed file size: **5 MB** (`5,242,880` bytes) enforced in API validation and S3 presigned policy (`content-length-range`).
   - Maximum photo count: **10 photos per `Job`** initially.
   - Ownership checks: verify `TenantId` and `Job` ownership/assignment before issuing presigned URLs.
   - Server generates the `ObjectKey` (`tenants/{TenantId}/jobs/{JobId}/{PhotoId}.{ext}`) — never trust client-supplied filenames or paths (prevents path traversal).
3. **Private Bucket Policy:**
   - S3 bucket has **all public access blocked**.
   - Viewing photos requires authenticated API authorization (or valid Portal Token for shared work reports), which generates a short-lived **Presigned GET URL** (e.g., 10-minute expiry).
4. **Future Hardening:** Optional async malware/content-type magic-byte verification via Hangfire worker on newly uploaded objects.

---

## 5. Rate Limiting & Abuse Protection

Configured via ASP.NET Core built-in `RateLimiter` middleware (backed by Redis or in-memory for single-instance MVP):
- **Auth Endpoints (`/auth/login`, `/auth/register`, `/auth/refresh`):** Strict sliding/fixed window per IP + email (e.g., 10 requests / minute) to prevent credential stuffing and brute force.
- **Customer Portal (`/portal/*`):** Per-IP rate limit (e.g., 30 requests / minute) to prevent token guessing.
- **Authenticated API:** Per-Tenant / Per-User rate limit (e.g., 120 requests / minute) to prevent noisy-neighbor resource exhaustion.

---

## 6. Audit Logging

Sensitive actions are recorded in `AuditLogs` with `TenantId`, `ActorUserId`, `Action`, `EntityType`, `EntityId`, `IpAddress`, and timestamp:
- Authentication events: login success/failure, password change, tenant switch, refresh token reuse detected.
- Membership & RBAC changes: member invited, role changed, member deactivated.
- Business actions: quotation sent, quotation approved/rejected by customer, job cancelled, subscription status changed.
- **PII / Secret Hygiene:** Never log passwords, JWTs, refresh tokens, or portal tokens in application logs or `AuditLogs.MetadataJson`.

---

## 7. Secret Management & Transport Security

- **TLS Everywhere:** HTTPS enforced (`HSTS` enabled in production); TLS 1.2+ only.
- **No Secrets in Source Control:** Connection strings, JWT signing keys, S3 credentials, and push/email API keys injected via environment variables or cloud secret manager (e.g., AWS Secrets Manager / Azure Key Vault / Doppler).
- **Hangfire Dashboard:** Disabled or strictly restricted behind internal VPN / admin-only authentication in production; never exposed publicly.

---

## 8. Future AI Integration Security Controls (Post-MVP — See [ADR-005](decisions/ADR-005-ai-integration.md))

- **Backend-Only API Keys:** OpenAI (and any future AI provider) API keys must reside exclusively on the backend—never in Expo or Next.js clients.
- **Tenant Authorization & Quotas:** Every AI request must be authorized against the authenticated `TenantContext`, metered per `TenantId`, and bounded by usage limits.
- **No Unvalidated Mutations:** AI outputs must never directly create, update, or delete business records without server-side validation and explicit user confirmation.
- **Data Minimization & Retention:** Avoid sending unnecessary customer PII to AI models, and configure OpenAI Responses API response storage/retention deliberately.
