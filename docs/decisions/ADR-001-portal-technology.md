# ADR-001: Customer Web Portal Technology

- **Status:** Accepted
- **Date:** 2026-12-17

## Context
ServiceOps Lite serves `Customer` users who need limited, login-free access to view quotations, approve or reject quotations, and view job status, work reports, and before/after photos via shareable links (commonly sent over WhatsApp). The Customer Portal must load quickly on mobile browsers in Pakistan, UAE, and Saudi Arabia, support responsive layouts, and remain decoupled from the internal mobile app.

## Decision
Build the **Customer Portal** as a separate lightweight **Next.js with TypeScript** web application. Customers will access quotations and job reports exclusively through secure, high-entropy tokenized links (`PortalAccessToken`) consuming `/api/v1/portal/*` endpoints on the ASP.NET Core backend.

## Alternatives Considered
1. **Expo Web (shared with mobile app):** Rejected because bundling mobile-oriented navigation, offline SQLite, and technician dependencies adds unnecessary bundle weight and complexity for a simple public-facing portal.
2. **Server-rendered ASP.NET Core Razor Pages / Blazor:** Rejected to keep the backend focused on clean REST APIs (`/api/v1`) and allow independent frontend deployment on edge/CDN hosting.
3. **Static React + Vite SPA:** Viable, but Next.js provides built-in routing conventions, TypeScript ergonomics, and optional SSR/metadata support if needed later.

## Consequences
- **Positive:** Clean separation between the mobile app (`Owner`/`Manager`/`Technician`) and the Customer Portal (`Customer`), fast mobile-web load times, and independent deployment.
- **Negative:** Adds a second TypeScript frontend project to maintain and deploy alongside the Expo mobile app.
- **Mitigation:** Keep the Next.js portal minimal (only quotation view/decision and job report view) and share API contract types where helpful.
