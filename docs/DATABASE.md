# Database Design — ServiceOps Lite

> **Database Engine:** PostgreSQL (16+)  
> **ORM:** Entity Framework Core (.NET 10)  
> **Conventions:**  
> - Primary Keys: `uuid` (UUID v4 / v7)  
> - Timestamps: `timestamptz` (always stored in **UTC**)  
> - Monetary Values: `numeric(18,2)` (`decimal` in C#)  
> - Soft Delete / Archiving: `IsArchived` / `DeletedAtUtc` where historical integrity is required (never hard-delete records referenced by historical jobs/quotations).

---

## 1. Tenant Isolation Strategy

1. **Shared Database, Shared Schema with Discriminator (`TenantId`):**
   - Every business-owned table includes a non-null `TenantId uuid NOT NULL` column with a foreign key to `Tenants(Id)`.
2. **EF Core Global Query Filters:**
   - All tenant-owned entities implement `ITenantEntity` (`Guid TenantId`).
   - `AppDbContext` applies a global query filter: `e => e.TenantId == _tenantContext.TenantId`.
3. **SaveChanges Interceptor Enforcement:**
   - `TenantSaveChangesInterceptor` automatically populates `TenantId` from `ITenantContext.TenantId` on `Added` entities and throws an exception if a `Modified`/`Deleted` entity's `TenantId` does not match `_tenantContext.TenantId` (or if `_tenantContext.TenantId` is empty on a tenant-scoped operation).
4. **Composite Foreign Keys (Defense-in-Depth):**
   - Where practical (e.g., `Jobs` → `Customers`, `Jobs` → `CustomerSites`), unique constraints on `(Id, TenantId)` and composite foreign keys `(CustomerId, TenantId)` prevent cross-tenant linking even at the database level.
5. **Hangfire Isolation:**
   - Hangfire tables live in a dedicated PostgreSQL schema (`hangfire`), separate from the application schema (`public`).

---

## 2. Entity Catalog & Schemas

### 2.1 Identity & Multi-Tenancy (Global / Cross-Tenant)

#### `Users`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `FullName` | `varchar(150)` | NOT NULL | |
| `Email` | `varchar(255)` | UNIQUE, NOT NULL | Normalized lowercase |
| `PhoneNumber` | `varchar(30)` | NULL | E.164 format |
| `PasswordHash` | `text` | NOT NULL | ASP.NET Core Identity `IPasswordHasher<User>` (PBKDF2) |
| `PreferredLanguage` | `varchar(10)` | NOT NULL, DEFAULT `'en'` | `'en'`, future `'ar'`, `'ur'` |
| `IsActive` | `boolean` | NOT NULL, DEFAULT `true` | |
| `CreatedAtUtc` | `timestamptz` | NOT NULL | |
| `UpdatedAtUtc` | `timestamptz` | NOT NULL | |

#### `Tenants` (Businesses)
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `Name` | `varchar(150)` | NOT NULL | Business name |
| `CountryCode` | `char(2)` | NOT NULL | `'PK'`, `'AE'`, `'SA'` |
| `CurrencyCode` | `char(3)` | NOT NULL | `'PKR'`, `'AED'`, `'SAR'` |
| `TimeZoneId` | `varchar(64)` | NOT NULL | e.g., `'Asia/Karachi'`, `'Asia/Dubai'`, `'Asia/Riyadh'` |
| `PhoneNumber` | `varchar(30)` | NULL | Business contact phone |
| `Address` | `varchar(500)` | NULL | |
| `TaxLabel` | `varchar(30)` | NULL | e.g., `'VAT'`, `'GST'` |
| `TaxRegistrationNumber` | `varchar(64)` | NULL | Optional display field |
| `DefaultTaxRatePercent` | `numeric(5,2)` | NOT NULL, DEFAULT `0.00` | e.g., `5.00`, `15.00`, `18.00` |
| `IsActive` | `boolean` | NOT NULL, DEFAULT `true` | |
| `CreatedAtUtc` | `timestamptz` | NOT NULL | |
| `UpdatedAtUtc` | `timestamptz` | NOT NULL | |

#### `TenantMemberships`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `TenantId` | `uuid` | FK → `Tenants.Id`, NOT NULL | |
| `UserId` | `uuid` | FK → `Users.Id`, NOT NULL | |
| `Role` | `varchar(20)` | NOT NULL | `'Owner'`, `'Manager'`, `'Technician'` |
| `IsActive` | `boolean` | NOT NULL, DEFAULT `true` | |
| `InvitedByUserId` | `uuid` | NULL | |
| `JoinedAtUtc` | `timestamptz` | NOT NULL | |

- **Unique Index:** `UQ_TenantMemberships_TenantId_UserId` on `(TenantId, UserId)`.
- **Index:** `IX_TenantMemberships_UserId` on `(UserId)`.

#### `RefreshTokens`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `UserId` | `uuid` | FK → `Users.Id`, NOT NULL | |
| `TenantId` | `uuid` | FK → `Tenants.Id`, NULL | Currently scoped tenant |
| `TokenHash` | `varchar(128)` | UNIQUE, NOT NULL | SHA-256 hash of opaque token |
| `FamilyId` | `uuid` | NOT NULL | Groups rotated tokens for reuse detection |
| `ExpiresAtUtc` | `timestamptz` | NOT NULL | |
| `RevokedAtUtc` | `timestamptz` | NULL | |
| `ReplacedByTokenId` | `uuid` | NULL | |
| `CreatedAtUtc` | `timestamptz` | NOT NULL | |

- **Index:** `IX_RefreshTokens_UserId_FamilyId` on `(UserId, FamilyId)`.

---

### 2.2 Customers, Sites & Technicians (Tenant-Owned)

#### `Customers`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `TenantId` | `uuid` | FK → `Tenants.Id`, NOT NULL | |
| `Name` | `varchar(150)` | NOT NULL | Person or company name |
| `CustomerType` | `varchar(20)` | NOT NULL | `'Individual'`, `'Commercial'` |
| `PhoneNumber` | `varchar(30)` | NOT NULL | Primary contact |
| `Email` | `varchar(255)` | NULL | |
| `Notes` | `text` | NULL | |
| `IsArchived` | `boolean` | NOT NULL, DEFAULT `false` | |
| `CreatedAtUtc` | `timestamptz` | NOT NULL | |
| `UpdatedAtUtc` | `timestamptz` | NOT NULL | |

- **Unique Constraint:** `UQ_Customers_Id_TenantId` on `(Id, TenantId)`.
- **Index:** `IX_Customers_TenantId_Name` on `(TenantId, Name)`.

#### `CustomerSites`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `TenantId` | `uuid` | FK → `Tenants.Id`, NOT NULL | |
| `CustomerId` | `uuid` | FK → `Customers(Id, TenantId)`, NOT NULL | Composite FK |
| `SiteName` | `varchar(150)` | NOT NULL | e.g., `'Main Villa'`, `'Branch 2'` |
| `AddressLine` | `varchar(500)` | NOT NULL | |
| `City` | `varchar(100)` | NOT NULL | |
| `Latitude` | `numeric(9,6)` | NULL | |
| `Longitude` | `numeric(9,6)` | NULL | |
| `ContactName` | `varchar(150)` | NULL | On-site contact |
| `ContactPhone` | `varchar(30)` | NULL | |
| `AccessNotes` | `text` | NULL | Gate code, rooftop key info |
| `IsArchived` | `boolean` | NOT NULL, DEFAULT `false` | |
| `CreatedAtUtc` | `timestamptz` | NOT NULL | |

- **Unique Constraint:** `UQ_CustomerSites_Id_TenantId` on `(Id, TenantId)`.
- **Index:** `IX_CustomerSites_TenantId_CustomerId` on `(TenantId, CustomerId)`.

#### `TechnicianProfiles`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `TenantId` | `uuid` | FK → `Tenants.Id`, NOT NULL | |
| `MembershipId` | `uuid` | FK → `TenantMemberships.Id`, NOT NULL | Links to user membership |
| `DisplayName` | `varchar(150)` | NOT NULL | |
| `PhoneNumber` | `varchar(30)` | NOT NULL | |
| `Specialties` | `varchar(200)` | NULL | Comma-separated or JSONB (`HVAC,Solar`) |
| `IsActive` | `boolean` | NOT NULL, DEFAULT `true` | |
| `CreatedAtUtc` | `timestamptz` | NOT NULL | |

- **Unique Constraint:** `UQ_TechnicianProfiles_TenantId_MembershipId` on `(TenantId, MembershipId)`.
- **Unique Constraint:** `UQ_TechnicianProfiles_Id_TenantId` on `(Id, TenantId)`.

---

### 2.3 Jobs, Photos & Work Reports (Tenant-Owned)

#### `Jobs`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `TenantId` | `uuid` | FK → `Tenants.Id`, NOT NULL | |
| `JobNumber` | `varchar(30)` | NOT NULL | Human-readable (e.g., `JOB-00042`) |
| `CustomerId` | `uuid` | FK → `Customers(Id, TenantId)`, NOT NULL | |
| `CustomerSiteId` | `uuid` | FK → `CustomerSites(Id, TenantId)`, NOT NULL | |
| `AssignedTechnicianId` | `uuid` | FK → `TechnicianProfiles(Id, TenantId)`, NULL | |
| `QuotationId` | `uuid` | FK → `Quotations(Id, TenantId)`, NULL | If created from quote |
| `RecurringContractId` | `uuid` | FK → `RecurringContracts(Id, TenantId)`, NULL | If auto-generated |
| `Title` | `varchar(200)` | NOT NULL | |
| `Description` | `text` | NULL | |
| `TradeCategory` | `varchar(50)` | NOT NULL | `'HVAC'`, `'Solar'`, `'Electrical'`, `'Plumbing'`, `'Other'` |
| `Priority` | `varchar(20)` | NOT NULL, DEFAULT `'Normal'` | `'Low'`, `'Normal'`, `'High'`, `'Urgent'` |
| `Status` | `varchar(20)` | NOT NULL, DEFAULT `'Scheduled'` | `'Draft'`, `'Scheduled'`, `'EnRoute'`, `'InProgress'`, `'OnHold'`, `'Completed'`, `'Cancelled'` |
| `ScheduledStartUtc` | `timestamptz` | NULL | |
| `ScheduledEndUtc` | `timestamptz` | NULL | |
| `StartedAtUtc` | `timestamptz` | NULL | |
| `CompletedAtUtc` | `timestamptz` | NULL | |
| `Version` | `integer` | NOT NULL, DEFAULT `1` | Optimistic concurrency |
| `CreatedAtUtc` | `timestamptz` | NOT NULL | |
| `UpdatedAtUtc` | `timestamptz` | NOT NULL | |

- **Unique Constraint:** `UQ_Jobs_TenantId_JobNumber` on `(TenantId, JobNumber)`.
- **Unique Constraint:** `UQ_Jobs_Id_TenantId` on `(Id, TenantId)`.
- **Indexes:**
  - `IX_Jobs_TenantId_Status_ScheduledStartUtc` on `(TenantId, Status, ScheduledStartUtc)`
  - `IX_Jobs_TenantId_AssignedTechnicianId_ScheduledStartUtc` on `(TenantId, AssignedTechnicianId, ScheduledStartUtc)`

#### `JobNotes`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `TenantId` | `uuid` | FK → `Tenants.Id`, NOT NULL | |
| `JobId` | `uuid` | FK → `Jobs(Id, TenantId)`, NOT NULL | |
| `AuthorUserId` | `uuid` | FK → `Users.Id`, NOT NULL | |
| `NoteText` | `text` | NOT NULL | |
| `ClientIdempotencyKey` | `uuid` | NULL | Prevents duplicate offline sync |
| `CreatedAtUtc` | `timestamptz` | NOT NULL | |

- **Unique Index (filtered):** `UQ_JobNotes_TenantId_IdempotencyKey` on `(TenantId, ClientIdempotencyKey)` `WHERE ClientIdempotencyKey IS NOT NULL`.

#### `JobPhotos`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `TenantId` | `uuid` | FK → `Tenants.Id`, NOT NULL | |
| `JobId` | `uuid` | FK → `Jobs(Id, TenantId)`, NOT NULL | |
| `UploadedByUserId` | `uuid` | FK → `Users.Id`, NOT NULL | |
| `PhotoTag` | `varchar(20)` | NOT NULL | `'Before'`, `'During'`, `'After'` |
| `ObjectKey` | `varchar(500)` | NOT NULL | S3 key: `tenants/{TenantId}/jobs/{JobId}/{PhotoId}.jpg` |
| `ContentType` | `varchar(50)` | NOT NULL | `'image/jpeg'`, `'image/png'`, `'image/webp'` |
| `FileSizeBytes` | `bigint` | NOT NULL | |
| `UploadStatus` | `varchar(20)` | NOT NULL | `'Pending'`, `'Uploaded'`, `'Failed'` |
| `Caption` | `varchar(300)` | NULL | |
| `CreatedAtUtc` | `timestamptz` | NOT NULL | |

- **Index:** `IX_JobPhotos_TenantId_JobId` on `(TenantId, JobId)`.

#### `WorkReports`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `TenantId` | `uuid` | FK → `Tenants.Id`, NOT NULL | |
| `JobId` | `uuid` | FK → `Jobs(Id, TenantId)`, UNIQUE, NOT NULL | 1:1 with Job |
| `Summary` | `text` | NOT NULL | Work performed |
| `PartsUsed` | `text` | NULL | Materials/parts noted |
| `Recommendations` | `text` | NULL | Follow-up advice |
| `SubmittedByUserId` | `uuid` | FK → `Users.Id`, NOT NULL | |
| `SubmittedAtUtc` | `timestamptz` | NOT NULL | |

---

### 2.4 Quotations & Recurring Contracts (Tenant-Owned)

#### `Quotations`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `TenantId` | `uuid` | FK → `Tenants.Id`, NOT NULL | |
| `QuoteNumber` | `varchar(30)` | NOT NULL | e.g., `QT-00018` |
| `CustomerId` | `uuid` | FK → `Customers(Id, TenantId)`, NOT NULL | |
| `CustomerSiteId` | `uuid` | FK → `CustomerSites(Id, TenantId)`, NOT NULL | |
| `Title` | `varchar(200)` | NOT NULL | |
| `CurrencyCode` | `char(3)` | NOT NULL | Snapshot of tenant currency |
| `Subtotal` | `numeric(18,2)` | NOT NULL | |
| `DiscountAmount` | `numeric(18,2)` | NOT NULL, DEFAULT `0.00` | |
| `TaxRatePercent` | `numeric(5,2)` | NOT NULL, DEFAULT `0.00` | |
| `TaxAmount` | `numeric(18,2)` | NOT NULL, DEFAULT `0.00` | |
| `TotalAmount` | `numeric(18,2)` | NOT NULL | |
| `Status` | `varchar(20)` | NOT NULL | `'Draft'`, `'Sent'`, `'Approved'`, `'Rejected'`, `'Expired'` |
| `ValidUntilUtc` | `timestamptz` | NULL | |
| `CustomerDecisionComment` | `text` | NULL | Optional customer note |
| `CustomerDecidedAtUtc` | `timestamptz` | NULL | |
| `CreatedAtUtc` | `timestamptz` | NOT NULL | |
| `UpdatedAtUtc` | `timestamptz` | NOT NULL | |

- **Unique Constraint:** `UQ_Quotations_TenantId_QuoteNumber` on `(TenantId, QuoteNumber)`.
- **Unique Constraint:** `UQ_Quotations_Id_TenantId` on `(Id, TenantId)`.

#### `QuotationLineItems`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `TenantId` | `uuid` | FK → `Tenants.Id`, NOT NULL | |
| `QuotationId` | `uuid` | FK → `Quotations(Id, TenantId)`, NOT NULL | |
| `Description` | `varchar(300)` | NOT NULL | |
| `Quantity` | `numeric(10,2)` | NOT NULL | |
| `UnitPrice` | `numeric(18,2)` | NOT NULL | |
| `LineTotal` | `numeric(18,2)` | NOT NULL | `Quantity * UnitPrice` |
| `SortOrder` | `integer` | NOT NULL | |

#### `RecurringContracts`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `TenantId` | `uuid` | FK → `Tenants.Id`, NOT NULL | |
| `CustomerId` | `uuid` | FK → `Customers(Id, TenantId)`, NOT NULL | |
| `CustomerSiteId` | `uuid` | FK → `CustomerSites(Id, TenantId)`, NOT NULL | |
| `DefaultTechnicianId` | `uuid` | FK → `TechnicianProfiles(Id, TenantId)`, NULL | |
| `Title` | `varchar(200)` | NOT NULL | e.g., `'Quarterly AC Service'` |
| `TradeCategory` | `varchar(50)` | NOT NULL | |
| `Frequency` | `varchar(20)` | NOT NULL | `'Monthly'`, `'Quarterly'`, `'SemiAnnual'`, `'Annual'` |
| `StartDate` | `date` | NOT NULL | |
| `EndDate` | `date` | NULL | |
| `NextRunDateUtc` | `timestamptz` | NOT NULL | Evaluated by Hangfire |
| `IsActive` | `boolean` | NOT NULL, DEFAULT `true` | |
| `CreatedAtUtc` | `timestamptz` | NOT NULL | |

- **Unique Constraint:** `UQ_RecurringContracts_Id_TenantId` on `(Id, TenantId)`.
- **Index:** `IX_RecurringContracts_IsActive_NextRunDateUtc` on `(IsActive, NextRunDateUtc)`.

---

### 2.5 Portal Tokens, Notifications, Subscriptions & Audit

#### `PortalAccessTokens`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `TenantId` | `uuid` | FK → `Tenants.Id`, NOT NULL | |
| `ResourceType` | `varchar(20)` | NOT NULL | `'Quotation'`, `'JobReport'` |
| `ResourceId` | `uuid` | NOT NULL | QuotationId or JobId |
| `TokenHash` | `varchar(128)` | UNIQUE, NOT NULL | SHA-256 hash of 256-bit token |
| `ExpiresAtUtc` | `timestamptz` | NOT NULL | |
| `RevokedAtUtc` | `timestamptz` | NULL | |
| `CreatedAtUtc` | `timestamptz` | NOT NULL | |

#### `Notifications` & `DeviceTokens`
- `DeviceTokens`: `(Id, UserId, ExpoPushToken, Platform, UpdatedAtUtc)` — stores push tokens per user device.
- `Notifications`: `(Id, TenantId, UserId, Title, Body, Type, ReferenceId, IsRead, CreatedAtUtc)` — in-app notification inbox.

#### `Subscriptions`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `TenantId` | `uuid` | FK → `Tenants.Id`, UNIQUE, NOT NULL | 1:1 with Tenant |
| `PlanCode` | `varchar(30)` | NOT NULL | `'Trial'`, `'Starter'`, `'Growth'` |
| `Status` | `varchar(20)` | NOT NULL | `'Trialing'`, `'Active'`, `'PastDue'`, `'Cancelled'` |
| `MaxTechnicians` | `integer` | NOT NULL | Entitlement limit |
| `MaxStorageMb` | `integer` | NOT NULL | Entitlement limit |
| `TrialEndsAtUtc` | `timestamptz` | NULL | |
| `CurrentPeriodEndUtc` | `timestamptz` | NULL | |
| `UpdatedAtUtc` | `timestamptz` | NOT NULL | |

#### `AuditLogs`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `TenantId` | `uuid` | NULL | Null for global auth events |
| `ActorUserId` | `uuid` | NULL | Null for Customer Portal actions |
| `Action` | `varchar(100)` | NOT NULL | e.g., `'Quotation.Approved'`, `'Auth.TokenReuseDetected'` |
| `EntityType` | `varchar(50)` | NULL | |
| `EntityId` | `uuid` | NULL | |
| `IpAddress` | `varchar(45)` | NULL | |
| `MetadataJson` | `jsonb` | NULL | Sanitized context |
| `CreatedAtUtc` | `timestamptz` | NOT NULL | |

- **Index:** `IX_AuditLogs_TenantId_CreatedAtUtc` on `(TenantId, CreatedAtUtc DESC)`.

#### `SyncIdempotencyRecords`
| Column | Type | Constraints | Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | PK | |
| `TenantId` | `uuid` | FK → `Tenants.Id`, NOT NULL | |
| `IdempotencyKey` | `uuid` | NOT NULL | Client-generated mutation UUID |
| `Endpoint` | `varchar(150)` | NOT NULL | e.g., `POST /api/v1/jobs/{id}/sync` |
| `ResponseStatusCode` | `integer` | NOT NULL | Stored HTTP/item status |
| `ResponsePayloadJson` | `jsonb` | NOT NULL | Exact replayable mutation result |
| `CreatedAtUtc` | `timestamptz` | NOT NULL | |

- **Unique Index:** `UQ_SyncIdempotencyRecords_TenantId_IdempotencyKey` on `(TenantId, IdempotencyKey)`.
