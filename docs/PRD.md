# Product Requirements Document (PRD) — ServiceOps Lite

> **Status:** Draft (Phase 0 — Product Requirements & Technical Architecture)  
> **Note on Validation:** No customer interviews or market validation have been conducted yet. All workflows, market assumptions, and feature priorities below are hypotheses to be validated with early design partners.

---

## 1. Product Overview

**ServiceOps Lite** is a multi-tenant field service management (FSM) SaaS built for small maintenance contractors. It replaces fragmented WhatsApp chats, paper job cards, and spreadsheets with a structured mobile-first workflow for managing customers, technicians, jobs, before/after photo proof, quotations, and recurring maintenance contracts.

### 1.1 Target Customers
Small maintenance contractors (typically 2–25 technicians) operating in:
- **AC / HVAC maintenance companies**
- **Solar maintenance companies**
- **Electrical and plumbing contractors**

### 1.2 Initial Target Markets
- **Pakistan** (`PKR`, `Asia/Karachi`)
- **United Arab Emirates** (`AED`, `Asia/Dubai`)
- **Saudi Arabia** (`SAR`, `Asia/Riyadh`)

---

## 2. User Personas & Roles

A single user account (`User`) may belong to **multiple businesses** (`Tenant`) with a distinct role in each business.

| Role | Primary Platform | Responsibilities & Access Scope |
| :--- | :--- | :--- |
| **Owner** | Mobile App (Owner/Manager mode) | Full business control: onboarding, business profile & tax settings, subscription/billing management, team/role management, customers, jobs, quotations, recurring contracts, and reports. |
| **Manager** | Mobile App (Owner/Manager mode) | Operational management: customers & sites, technician management, job creation/assignment, quotations, recurring contracts, and work reports. Cannot manage subscription/billing or delete the business. |
| **Technician** | Mobile App (Technician mode) | Field execution: views assigned jobs (including offline), updates job status, logs notes/work reports, captures before/after photos, and syncs updates when online. Cannot view unassigned jobs, other technicians' schedules, or business billing. |
| **Customer** | Customer Portal (Next.js web app) | External client access via secure tokenized link (`PortalAccessToken`): views quotation details, approves or rejects quotations, views `JobStatus`, work reports, and before/after photos. No mobile app login required. |

---

## 3. Market, Localization & Compliance Requirements

1. **Multi-Currency Support:**
   - Support `PKR`, `AED`, and `SAR` configured per business (`Tenant`).
   - All monetary values stored using exact decimal precision (`decimal` / `numeric(18,2)`).
2. **Time Zones:**
   - All timestamps stored in **UTC** in the database.
   - Business-level default IANA time zone (e.g., `Asia/Karachi`, `Asia/Dubai`, `Asia/Riyadh`) used for scheduling and display.
3. **Configurable Taxes:**
   - Businesses can configure a tax label (e.g., `VAT`, `GST`), tax registration number (optional display field), and default tax percentage on quotations.
   - **Compliance Disclaimer:** ServiceOps Lite does **not** claim tax, accounting, or e-invoicing compliance (such as ZATCA Phase 1/2 in Saudi Arabia, FTA VAT rules in UAE, or FBR/PRA rules in Pakistan) without verified legal/technical requirements.
4. **Language & Localization:**
   - **MVP Language:** English only.
   - **Architecture Readiness:** Mobile app and backend templates must externalize user-facing strings (i18n) and support RTL layout readiness (`Arabic` and `Urdu`) for post-MVP phases.
5. **WhatsApp Sharing:**
   - Contractors in PK, UAE, and KSA rely heavily on WhatsApp to communicate with customers.
   - MVP supports generating shareable, token-protected web links (for quotations and work reports) and invoking the native OS share sheet / WhatsApp deep link (`https://wa.me/...`) so Owners/Managers can send updates with one tap.
   - Automated WhatsApp Business API messaging is **excluded from MVP** (pending cost and provider approval).

---

## 4. Core Workflows (Functional Requirements)

### 4.1 Business Registration & Onboarding
- New user registers with name, email/phone, and password.
- User creates a business (`Tenant`), selecting country, currency (`PKR`/`AED`/`SAR`), time zone, and optional tax rate/label.
- Creating a business automatically assigns the creator the `Owner` role.
- Owner can invite Managers and Technicians to the business.

### 4.2 Customer & Customer-Site Management
- Owner/Manager can create, edit, archive, and search customers (individual or company, primary contact name, phone, email, notes).
- Each customer can have **one or more sites** (e.g., Villa 12, Office Branch B, Warehouse) with address, city, optional GPS coordinates, and site contact person.

### 4.3 Technician Management
- Owner/Manager can add/invite technicians, view technician profiles, set active/inactive status, and record trade specialties (e.g., HVAC, Solar, Electrical, Plumbing).
- Technicians who leave a business can be deactivated without deleting historical job records.

### 4.4 Job Creation & Assignment
- Owner/Manager creates a `Job` linked to a `Customer` and a `CustomerSite`.
- Job fields: title, description, category/trade, priority (`Low`, `Normal`, `High`, `Urgent`), scheduled start/end window, optional linked quotation or recurring contract, and assigned `TechnicianProfile`.
- `JobStatus` lifecycle: `Draft` / `Scheduled` → `EnRoute` → `InProgress` → `Completed` (or `Cancelled` / `OnHold`).

### 4.5 Technician Job Execution (with Offline Support)
- Technician sees their assigned jobs for today and upcoming days.
- Technician updates job status (`EnRoute`, `InProgress`, `Completed`, `OnHold`) and records field notes.
- **Offline Support:** Assigned jobs, customer/site details, status updates, and notes work offline on the mobile device and synchronize automatically when connectivity is restored.

### 4.6 Before/After Photos & Work Reports
- Technician captures or selects photos tagged as `Before`, `During`, or `After` (maximum **10 photos per job** initially).
- Mobile client compresses photos to a maximum **1600px width** before upload; maximum compressed upload size is **5 MB per photo**.
- Photos are queued locally in `expo-sqlite` if offline and uploaded to S3-compatible object storage when online.
- Technician submits a structured `WorkReport` (work performed, parts/materials noted, recommendations, completion timestamp).
- Owner/Manager can review the work report and share a read-only Customer Portal link via WhatsApp.

### 4.7 Quotations & Customer Approvals
- Owner/Manager creates a quotation for a Customer & Site with line items (description, quantity, unit price), optional discount, and configurable tax rate.
- Quotation statuses: `Draft` → `Sent` → `Approved` / `Rejected` / `Expired`.
- Owner/Manager shares a secure Customer Portal link (e.g., via WhatsApp).
- Customer opens the link in a browser, reviews line items and totals, and clicks **Approve** or **Reject** (with optional comment).
- Approved quotations can be converted into a scheduled Job in one action.

### 4.8 Recurring Maintenance Contracts
- Owner/Manager creates a recurring maintenance contract for a Customer & Site (e.g., quarterly AC servicing, monthly solar panel cleaning).
- Defines frequency (`Monthly`, `Quarterly`, `SemiAnnual`, `Annual`), start/end dates, default job template, and optional default technician.
- Background jobs (Hangfire) automatically generate upcoming `Scheduled` jobs ahead of due dates and notify the Owner/Manager.

### 4.9 Notifications
- **Mobile Push Notifications (Expo Push):**
  - Technician notified when assigned a new `Job` or when a `Job` is rescheduled.
  - Owner/Manager notified when a technician completes a `Job` or when a customer approves/rejects a quotation.
  - Owner/Manager reminded of upcoming recurring contract jobs.
- **Transactional Email:**
  - Uses an email provider abstraction (`IEmailSender`) for invitations and notifications; Mailpit is used for local development, and the production email provider will be selected prior to launch.
- Dispatched reliably via Hangfire background jobs.

### 4.10 Subscription Management
- Each `Tenant` has a `Subscription` record tracking plan tier (e.g., `Trial`, `Starter`, `Growth`), status (`Trialing`, `Active`, `PastDue`, `Cancelled`), billing cycle, and entitlement limits (e.g., max active technicians, storage quota).
- Owner can view current plan, usage, and status.
- **Note:** Automated payment gateway selection and implementation are deferred until the subscription phase; MVP supports plan/trial tracking and manual/admin entitlement management.

---

## 5. Non-Functional Requirements

- **Tenant Isolation:** Strict data isolation per `TenantId` enforced at the database query layer and API authorization layer. Zero cross-tenant data leakage.
- **Performance:** Standard API endpoints p95 < 300ms under normal load; photo uploads offloaded directly to S3-compatible storage via presigned URLs.
- **Reliability & Offline:** Mobile app remains usable for assigned technician workflows during intermittent cellular connectivity (common in basements, rooftops, and rural solar sites).
- **Security:** Short-lived JWT access tokens, rotating refresh tokens with reuse detection, encrypted transport (TLS), audit logging for sensitive actions, and rate limiting.
- **Maintainability:** Clean Architecture modular monolith in .NET 10; strongly typed TypeScript + Zod validation on mobile.

---

## 6. MVP Scope vs. Later-Phase Features

### 6.1 Included in MVP
- Multi-tenant business registration, `TenantMembership` switching, and RBAC (`Owner`, `Manager`, `Technician`).
- `Customer`, `CustomerSite`, and `TechnicianProfile` management.
- `Job` creation, assignment, `JobStatus` lifecycle, and offline `expo-sqlite` execution + sync.
- Before/during/after `JobPhoto` uploads (max 10/job, 5 MB cap) and `WorkReport` submission.
- `Quotation` builder with configurable tax and one-tap WhatsApp (`wa.me` / OS share) link sharing.
- Separate Next.js **Customer Portal** for tokenized quotation approval/rejection and job report viewing.
- `RecurringContract` auto-job generation, Expo Push + email abstraction notifications, and basic `Subscription` entitlement tracking.

### 6.2 Excluded from MVP (Later Phases)
To keep MVP focused and deliverable, the following are **excluded** from the initial release:
1. **Automated Subscription Payment Gateway** (credit card/wallet checkout — deferred until the subscription phase).
2. **Full Accounting & General Ledger** (chart of accounts, P&L, bank reconciliation).
3. **Official Tax / E-Invoicing Compliance** (ZATCA Phase 1/2 QR/XML integration, FBR POS, FTA compliance).
4. **Automated WhatsApp Business API / SMS Gateways** (paid messaging APIs; MVP uses free `wa.me` / OS share links).
5. **Inventory & Warehouse Management** (purchase orders, stock levels, barcode scanning).
6. **Live GPS Fleet Tracking** (continuous background location streaming).
7. **Arabic & Urdu UI Translations** (MVP ships in English; i18n/RTL architecture is built in from Day 1).
8. **Native Desktop / Tablet POS**.
9. **AI Assistant & Insights Features** (AI Job Assistant, Quotation Assistant, Report Generator, Customer Support, Technician Assistant, Business Insights — planned as an optional, modular post-MVP capability and premium subscription differentiator; see [ADR-005](decisions/ADR-005-ai-integration.md)).

---

## 7. Assumptions, Risks & Unresolved Decisions

### 7.1 Assumptions
- Small contractors in PK, UAE, and KSA primarily use Android smartphones (and some iOS) and rely on WhatsApp for customer communication.
- Customers prefer opening a lightweight web link to approve a quote rather than downloading an app or creating a password.
- Connectivity in field locations (rooftops, basements, remote sites) is unreliable, making offline job execution essential.

### 7.2 Risks
- **Offline Sync Conflicts:** Concurrent edits by a Manager (rescheduling/cancelling) and an offline Technician (completing) require deterministic conflict rules.
- **Photo Storage Costs:** Uncompressed smartphone photos can quickly inflate S3 storage and bandwidth; client-side compression before upload is required.
- **WhatsApp Link Spoofing / Enumeration:** Publicly shareable portal links must use high-entropy cryptographic tokens with expiration and rate limiting.
- **Unvalidated Market Fit:** Feature priorities may shift once real contractors test the product.

### 7.3 Unresolved Decisions
1. **Production Email Provider:** Select transactional email provider (e.g., AWS SES, Resend, Postmark) to back `IEmailSender` in production (Mailpit is confirmed for local development).
2. **Subscription Payment Provider & Pricing:** Select regional payment gateway(s) for PK, UAE, and KSA and finalize tier pricing when entering the subscription billing phase.
3. **Arabic & Urdu Rollout Timing:** Confirm target release milestone for Arabic and Urdu translations after English MVP launch.
