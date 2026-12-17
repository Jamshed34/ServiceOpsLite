# ADR-003: Notifications & Email Provider Strategy

- **Status:** Accepted
- **Date:** 2026-12-17

## Context
ServiceOps Lite requires push notifications for mobile users (job assignments, job completions, quotation decisions, recurring contract reminders) and transactional emails (invitations, password resets, optional notifications). Local development must work offline/without paid third-party accounts, and production email vendor selection should remain flexible.

## Decision
1. Use **Expo Push** for mobile push notifications via `DeviceTokens`.
2. Define an **email provider abstraction** (`IEmailSender`) in `ServiceOpsLite.Application` with concrete implementations in `ServiceOpsLite.Infrastructure`.
3. Use **Mailpit** (via Docker Compose) as the local development SMTP/email testing tool.
4. Defer selection of the production email provider (e.g., AWS SES, Resend, Postmark) until pre-launch/deployment configuration.

## Alternatives Considered
1. **Direct Firebase Cloud Messaging (FCM) / APNs integration:** Rejected for MVP because Expo Push abstracts both platforms cleanly within the Expo ecosystem.
2. **Hardcoding a specific paid email SaaS (e.g., SendGrid/Resend) in Application code:** Rejected to avoid vendor lock-in and premature paid service commitments.

## Consequences
- **Positive:** Zero-cost, deterministic local email testing with Mailpit; clean swap-in of any production SMTP or HTTP email provider without touching Application or Domain logic.
- **Negative:** Production email deliverability setup (SPF/DKIM/DMARC and provider credentials) remains an open pre-launch task.
- **Mitigation:** Hangfire dispatches all notifications asynchronously with retry policies, and `IEmailSender` is tested against Mailpit in integration/local environments.
