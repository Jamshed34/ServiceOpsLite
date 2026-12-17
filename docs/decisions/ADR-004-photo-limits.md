# ADR-004: Job Photo Limits & Upload Constraints

- **Status:** Accepted
- **Date:** 2026-12-17

## Context
Technicians capture before/during/after photos (`JobPhoto`) on mobile devices and upload them to S3-compatible object storage. Unbounded photo counts or raw multi-megabyte smartphone images would inflate storage costs, slow down cellular uploads, and risk abuse.

## Decision
Enforce the following initial limits for `JobPhoto` uploads:
- **Maximum photos per job:** `10` photos.
- **Maximum compressed upload size:** `5 MB` per photo (`5,242,880` bytes).
- **Target client-side compression:** Resize to maximum **1600px width** (preserving aspect ratio) before upload.
- **Allowed MIME types:** `image/jpeg`, `image/png`, `image/webp`.
- **Server enforcement:** The API must enforce file type, file size, per-job photo count (`<= 10`), job ownership/assignment, and `TenantId` ownership before issuing presigned PUT URLs (and enforce size/type in the S3 presigned policy).

## Alternatives Considered
1. **Unlimited photos / 20 MB+ raw uploads:** Rejected due to S3 storage/egress costs and poor reliability over 3G/4G field connections.
2. **Strict 1 MB server limit:** Rejected as too aggressive for detailed inspection photos on high-resolution cameras; 5 MB hard cap with 1600px client compression balances quality and bandwidth.

## Consequences
- **Positive:** Predictable S3 storage costs per job, faster offline-to-online photo queue flushing, and strong defense against oversized or non-image uploads.
- **Negative:** Contractors needing >10 photos on unusually large jobs cannot upload more without a future plan/tier adjustment.
- **Mitigation:** Surface clear remaining-photo count (`X / 10`) in the mobile UI and allow future plan-based configurability if market feedback requires it.
