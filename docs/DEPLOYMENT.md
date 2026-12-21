# Deployment & Operations — ServiceOps Lite

> **Status:** Draft (Phase 0)  
> **Target Markets:** Pakistan, UAE, Saudi Arabia

---

## 1. Environments

| Environment | Purpose | Infrastructure |
| :--- | :--- | :--- |
| **Local Development** | Developer machine & integration tests | Docker Compose (`postgres:16-alpine` internal `5432` mapped to host `POSTGRES_PORT=5433`, `cgr.dev/chainguard/minio`, `axllent/mailpit` bound to `127.0.0.1`) + `.NET 10` API + Expo Dev Client |
| **Staging** | Pre-release QA, EAS preview builds, migration dry-runs | Managed container host + Managed PostgreSQL + S3-compatible bucket |
| **Production** | Live customer traffic | Auto-scaled container(s) + Managed PostgreSQL (automated backups) + S3-compatible storage |

---

## 2. Infrastructure Components

1. **Backend API & Hangfire Worker (`ServiceOpsLite.Api`):**
   - Packaged as a stateless Linux Docker container (`.NET 10` ASP.NET Core).
   - For MVP, Hangfire runs in-process inside the API container; when scaling horizontally, Hangfire server can be split into a dedicated worker container using the same image with an environment flag (`ENABLE_HANGFIRE_SERVER=true`, `ENABLE_HTTP=false`).
2. **PostgreSQL (16+):**
   - Managed PostgreSQL instance with automated daily snapshots and point-in-time recovery (PITR).
   - Application schema in `public`, Hangfire tables in `hangfire` schema.
3. **S3-Compatible Object Storage:**
   - AWS S3, Cloudflare R2, or DigitalOcean Spaces (local dev uses MinIO).
   - CORS configured strictly to allow `PUT` from mobile/portal origins only for presigned uploads; all public read access blocked.
4. **Mobile App (Expo / EAS):**
   - Built and distributed via **Expo Application Services (EAS Build)** for Google Play Store (Android) and Apple App Store (iOS).
   - Minor JS/TS bug fixes shipped via **EAS Update** (OTA) where compatible with native runtime version.
5. **Customer Portal (Next.js + TypeScript):**
   - Separate lightweight Next.js web application hosted on Vercel / CDN / Node container, calling the production API (`/api/v1/portal/*`) over HTTPS.

---

## 3. Regional & Latency Considerations

Target users are in **Pakistan**, **UAE**, and **Saudi Arabia**:
- **Primary Cloud Region:** Middle East (e.g., **AWS `me-central-1` (UAE)** or **AWS `me-south-1` (Bahrain)**, or European/Middle East edge-proxied hosting).
- Hosting in UAE/Bahrain provides low latency (< 40–80ms) across UAE, KSA, and Pakistan.
- S3 presigned URLs point directly to the same regional bucket so photo uploads/downloads do not hairpin through distant regions.

---

## 4. Configuration & Secrets

All runtime configuration is supplied via environment variables (following `.NET` `IConfiguration` conventions):
- `ConnectionStrings__DefaultConnection` (PostgreSQL)
- `Jwt__Issuer`, `Jwt__Audience`, `Jwt__SigningKey` (or asymmetric key path)
- `Storage__Endpoint`, `Storage__BucketName`, `Storage__AccessKey`, `Storage__SecretKey`, `Storage__Region`
- `Email__Provider` (`Mailpit` / `Smtp` locally; production provider TBD) and provider-specific SMTP/API credentials
- `Expo__AccessToken` (for Expo Push notifications)
- `Portal__BaseUrl` (e.g., `https://portal.serviceopslite.com`)

---

## 5. Database Migrations

- Managed via EF Core Migrations (`dotnet ef migrations`).
- Migrations are tested against Staging before Production.
- Production deployments run migrations as a controlled pre-deploy job/step (with a pre-migration database snapshot) rather than concurrent multi-instance startup auto-migration.

---

## 6. Observability, Monitoring & Backups

- **Structured Logging:** Serilog console/JSON logs with `CorrelationId`/trace context (`TenantId` and `UserId` added in Phase 1B).
- **OpenTelemetry:** ASP.NET Core and HttpClient tracing and metrics instrumentation configured in `ServiceOpsLite.Api`.
- **Health Checks:** `/health/live` (self-check) and `/health/ready` (PostgreSQL connectivity check).
- **Metrics & Alerts:** Alert on 5xx error spikes, p95 latency > 500ms, Hangfire dead-letter/failed jobs, and DB CPU/storage thresholds.
- **Backups:** Daily automated PostgreSQL backups retained for 30 days; S3 versioning/lifecycle rules for photo durability and cleanup of orphaned temp objects.
