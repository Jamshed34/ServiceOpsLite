# API Specification — ServiceOps Lite

> **Base URL:** `/api/v1`  
> **Format:** JSON (`application/json`)  
> **Error Format:** RFC 7807 Problem Details (`application/problem+json`)  
> **Timestamps:** ISO-8601 UTC (`2026-12-17T10:30:00Z`)

---

## 1. Conventions & Headers

### 1.1 Authentication
- Authenticated endpoints require: `Authorization: Bearer <access_token>`
- `TenantId` is **never** accepted in request bodies or query strings for ownership. It is resolved strictly from the JWT `tenant_id` claim and verified against `TenantMemberships`.

### 1.2 Pagination & Filtering
List endpoints support standard query parameters:
- `page` (default `1`), `pageSize` (default `20`, max `100`)
- `search` (optional text filter)
- Response envelope:
```json
{
  "items": [],
  "page": 1,
  "pageSize": 20,
  "totalCount": 42
}
```

### 1.3 Standard Error Handling (RFC 7807)
| Status | Meaning | Example |
| :--- | :--- | :--- |
| `400` | Validation error (FluentValidation) | Invalid phone format, missing required field |
| `401` | Unauthenticated / invalid or expired token | Missing/expired JWT |
| `403` | Forbidden | Same-tenant authorization failure (e.g., Technician accessing unassigned `Job`, or role lacks permission) |
| `404` | Not found | Resource does not exist or belongs to another `Tenant` (cross-tenant access must return `404`) |
| `409` | Conflict | Offline sync transition rejected because job was `Cancelled` |
| `429` | Rate limit exceeded | Too many login or portal requests |

Example `400` response:
```json
{
  "type": "https://serviceopslite.com/errors/validation",
  "title": "Validation Failed",
  "status": 400,
  "errors": {
    "scheduledStartUtc": ["Scheduled start time must be in the future."]
  },
  "traceId": "00-abc123..."
}
```

---

## 2. Endpoint Groups

### 2.1 Auth (`/api/v1/auth`)
| Method | Path | Auth | Description |
| :--- | :--- | :--- | :--- |
| `POST` | `/auth/register` | Public | Register a new user account |
| `POST` | `/auth/login` | Public | Authenticate and receive tokens + tenant memberships |
| `POST` | `/auth/refresh` | Public | Rotate refresh token and issue new access token |
| `POST` | `/auth/logout` | Authenticated | Revoke current refresh token family |
| `POST` | `/auth/switch-tenant` | Authenticated | Issue new tokens scoped to another active membership |

**Example: `POST /api/v1/auth/login`**
```json
// Request
{
  "email": "ahmed@coolair.pk",
  "password": "StrongPassword!123"
}

// Response (200 OK)
{
  "accessToken": "eyJhbGciOi...",
  "refreshToken": "rt_9f8a7b6c...",
  "expiresInSeconds": 900,
  "activeTenantId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "memberships": [
    {
      "tenantId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "businessName": "CoolAir HVAC Services",
      "role": "Owner",
      "currencyCode": "PKR",
      "timeZoneId": "Asia/Karachi"
    }
  ]
}
```

### 2.2 Tenants & Team (`/api/v1/tenants`)
| Method | Path | Role | Description |
| :--- | :--- | :--- | :--- |
| `POST` | `/tenants` | Authenticated | Create a new business (caller becomes `Owner`) |
| `GET` | `/tenants/current` | Any Member | Get current business profile & tax settings |
| `PUT` | `/tenants/current` | `Owner` | Update business profile, currency, timezone, tax settings |
| `GET` | `/tenants/current/members` | `Owner`, `Manager` | List team members and roles |
| `POST` | `/tenants/current/members/invite` | `Owner`, `Manager` | Invite/add a `Manager` or `Technician` |
| `PATCH` | `/tenants/current/members/{membershipId}` | `Owner` | Update role or active status |

### 2.3 Customers & Sites (`/api/v1/customers`)
| Method | Path | Role | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/customers` | `Owner`, `Manager` | List/search customers |
| `POST` | `/customers` | `Owner`, `Manager` | Create customer |
| `GET` | `/customers/{id}` | `Owner`, `Manager` | Get customer with sites |
| `PUT` | `/customers/{id}` | `Owner`, `Manager` | Update customer |
| `POST` | `/customers/{id}/sites` | `Owner`, `Manager` | Add a customer site |
| `PUT` | `/customers/{id}/sites/{siteId}` | `Owner`, `Manager` | Update a customer site |

### 2.4 Technicians (`/api/v1/technicians`)
| Method | Path | Role | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/technicians` | `Owner`, `Manager` | List technicians (filter by `isActive`) |
| `POST` | `/technicians` | `Owner`, `Manager` | Create/onboard technician profile |
| `PUT` | `/technicians/{id}` | `Owner`, `Manager` | Update technician specialties or active status |

### 2.5 Jobs & Offline Sync (`/api/v1/jobs`)
| Method | Path | Role | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/jobs` | `Owner`, `Manager` | List all tenant jobs (filter by status, date, technician) |
| `GET` | `/jobs/assigned` | `Technician` (or above) | List jobs assigned to current user (`?sinceUtc=` for delta sync) |
| `POST` | `/jobs` | `Owner`, `Manager` | Create & optionally assign a job |
| `GET` | `/jobs/{id}` | `Owner`, `Manager`, Assigned `Tech` | Get full job details, notes, photos, work report |
| `PATCH` | `/jobs/{id}/assign` | `Owner`, `Manager` | Assign or reassign technician |
| `PATCH` | `/jobs/{id}/status` | `Owner`, `Manager`, Assigned `Tech` | Update `JobStatus` |
| `POST` | `/jobs/{id}/notes` | `Owner`, `Manager`, Assigned `Tech` | Add `JobNote` (supports `clientIdempotencyKey`) |
| `POST` | `/jobs/{id}/sync` | Assigned `Tech` | Batch offline sync for `JobStatus` + `JobNotes` (per-mutation `idempotencyKey`) |
| `POST` | `/jobs/{id}/work-report` | `Owner`, `Manager`, Assigned `Tech` | Submit or update structured `WorkReport` |
| `POST` | `/jobs/{id}/share-link` | `Owner`, `Manager` | Generate Customer Portal link (`PortalAccessToken`) for `WorkReport` |

**Example: `POST /api/v1/jobs`**
```json
// Request
{
  "customerId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "customerSiteId": "9a1b2c3d-1111-2222-3333-444455556666",
  "assignedTechnicianId": "550e8400-e29b-41d4-a716-446655440000",
  "title": "Split AC Compressor Check",
  "tradeCategory": "HVAC",
  "priority": "High",
  "scheduledStartUtc": "2026-12-18T05:00:00Z",
  "scheduledEndUtc": "2026-12-18T07:00:00Z"
}

// Response (201 Created)
{
  "id": "11112222-3333-4444-5555-666677778888",
  "jobNumber": "JOB-00042",
  "status": "Scheduled",
  "version": 1,
  "createdAtUtc": "2026-12-17T10:35:00Z"
}
```

**Example: `POST /api/v1/jobs/{id}/sync` (Partial Batch & Idempotency)**
```json
// Request
{
  "mutations": [
    {
      "idempotencyKey": "a1b2c3d4-0000-4000-8000-000000000001",
      "type": "StatusUpdate",
      "targetStatus": "InProgress",
      "clientTimestampUtc": "2026-12-18T05:10:00Z"
    },
    {
      "idempotencyKey": "a1b2c3d4-0000-4000-8000-000000000002",
      "type": "AddNote",
      "noteText": "Replaced capacitor and tested pressure.",
      "clientTimestampUtc": "2026-12-18T05:45:00Z"
    }
  ]
}

// Response (200 OK — per-mutation outcomes)
{
  "jobId": "11112222-3333-4444-5555-666677778888",
  "currentStatus": "Cancelled",
  "version": 3,
  "results": [
    {
      "idempotencyKey": "a1b2c3d4-0000-4000-8000-000000000001",
      "outcome": "Conflict",
      "message": "Cannot transition JobStatus from Cancelled."
    },
    {
      "idempotencyKey": "a1b2c3d4-0000-4000-8000-000000000002",
      "outcome": "Applied"
    }
  ]
}
```

### 2.6 Job Photos (`/api/v1/jobs/{jobId}/photos`)
| Method | Path | Role | Description |
| :--- | :--- | :--- | :--- |
| `POST` | `/jobs/{jobId}/photos/upload-url` | `Owner`, `Manager`, Assigned `Tech` | Request presigned S3 PUT URL (enforces max 10 photos/job, max 5 MB, allowed MIME types) |
| `POST` | `/jobs/{jobId}/photos/{photoId}/confirm` | `Owner`, `Manager`, Assigned `Tech` | Confirm upload completion |
| `GET` | `/jobs/{jobId}/photos` | `Owner`, `Manager`, Assigned `Tech` | List photos with short-lived presigned GET URLs |

### 2.7 Quotations (`/api/v1/quotations`)
| Method | Path | Role | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/quotations` | `Owner`, `Manager` | List quotations |
| `POST` | `/quotations` | `Owner`, `Manager` | Create draft quotation with line items |
| `GET` | `/quotations/{id}` | `Owner`, `Manager` | Get quotation details |
| `POST` | `/quotations/{id}/send` | `Owner`, `Manager` | Mark `Sent` and generate Customer Portal share URL |
| `POST` | `/quotations/{id}/convert-to-job` | `Owner`, `Manager` | Convert `Approved` quotation into a `Scheduled` job |

### 2.8 Recurring Contracts (`/api/v1/contracts`)
| Method | Path | Role | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/contracts` | `Owner`, `Manager` | List recurring maintenance contracts |
| `POST` | `/contracts` | `Owner`, `Manager` | Create recurring contract |
| `PUT` | `/contracts/{id}` | `Owner`, `Manager` | Update schedule, technician, or active flag |

### 2.9 Notifications & Subscriptions (`/api/v1/notifications`, `/api/v1/subscriptions`)
| Method | Path | Role | Description |
| :--- | :--- | :--- | :--- |
| `POST` | `/notifications/device-tokens` | Authenticated | Register/update Expo Push token |
| `GET` | `/notifications` | Authenticated | List in-app notifications for current tenant |
| `PATCH` | `/notifications/{id}/read` | Authenticated | Mark notification as read |
| `GET` | `/subscriptions/current` | `Owner`, `Manager` | View current plan, status, and usage limits |

### 2.10 Customer Web Portal (`/api/v1/portal`)
> Authenticated via high-entropy opaque `token` query/header parameter (`X-Portal-Token` or route param), never a user JWT.

| Method | Path | Auth | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/portal/quotations/{token}` | Portal Token | View quotation, business info, line items, and totals |
| `POST` | `/portal/quotations/{token}/decision` | Portal Token | Submit `Approve` or `Reject` with optional comment |
| `GET` | `/portal/jobs/{token}` | Portal Token | View job status, work report, and signed photo URLs |
