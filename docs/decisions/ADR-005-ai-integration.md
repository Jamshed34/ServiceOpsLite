# ADR-005: Optional Modular AI Integration (OpenAI-First, Provider-Independent)

- **Status:** Accepted (Deferred to Post-MVP / Dedicated AI Phase)
- **Date:** 2026-12-21

## Context
ServiceOps Lite serves small HVAC, solar, electrical, and plumbing contractors who spend significant time converting WhatsApp-style customer complaints into jobs, drafting quotations, writing professional service reports from rough technician notes, and reviewing operational trends. Integrating AI capabilities can differentiate the SaaS product and serve as a premium subscription tier (usage quotas / AI credits), without forcing core workflows to depend on AI or incurring AI costs before authentication and multi-tenant isolation are established.

## Decision
Adopt an **OpenAI-first, provider-independent, optional AI architecture** implemented as a dedicated backend module in a future phase (after Phase 1B authentication/tenant isolation and Phase 1C mobile foundation):
1. **Provider & API:** Use **OpenAI** as the initial provider via the **OpenAI Responses API** (supporting text, structured outputs, function calling, and vision).
2. **Provider Abstraction:** Define an `IAIProvider` interface in the Application/AI module so business logic remains decoupled from OpenAI and additional providers can be added later without changing domain or application rules.
3. **Backend-Only Execution:** All AI calls run through an ASP.NET Core `.NET 10` AI module (`ServiceOpsLite.AI` / AI module). API keys are stored **exclusively on the backend**—never in Expo or Next.js clients.
4. **Mandatory Tenant Isolation & Cost Control:** Every AI request must be authorized against the authenticated `TenantContext`, subject to per-tenant usage limits, quota/credit checks, and cost tracking.
5. **Human-in-the-Loop & Server Validation:** AI may draft or suggest outputs, but must **never** directly create, update, or delete business records without server-side validation and explicit user confirmation.
6. **Optional & Graceful Fallback:** Core workflows must continue functioning normally if the AI provider is unavailable or disabled for a tenant.
7. **Data Minimization & Retention:** Avoid sending unnecessary customer PII to the model, and configure Responses API storage/retention deliberately rather than relying on defaults.

## Planned AI Features (Progressive Rollout)
- **AI Job Assistant:** Convert customer WhatsApp-style complaints into structured `Job` drafts.
- **AI Quotation Assistant:** Draft `Quotation` line items from job descriptions and material lists.
- **AI Report Generator:** Turn rough technician notes into professional `WorkReport` summaries.
- **AI Customer Support:** Answer common customer questions using business-approved information.
- **AI Technician Assistant:** Suggest troubleshooting steps based on equipment and symptoms.
- **AI Business Insights:** Summarize overdue jobs, recurring issues, and operational trends.

## Alternatives Considered
1. **Direct client-side AI calls from Expo/Next.js:** Rejected because it exposes API keys, bypasses tenant usage limits, and weakens authorization/audit controls.
2. **Hardcoding OpenAI SDK calls directly into Domain/Application handlers:** Rejected to avoid vendor lock-in and keep AI optional and swappable.
3. **Adding AI in Phase 1A/1B:** Rejected to avoid introducing external paid dependencies before core authentication and tenant isolation are verified.

## Consequences
- **Positive:** Zero AI code or API spend during foundational phases; clean monetization path via per-tenant AI quotas/credits; strong security and graceful degradation.
- **Negative:** Requires designing `IAIProvider`, usage metering, and prompt/PII redaction when the dedicated AI phase begins.
- **Mitigation:** Keep core MVP workflows 100% AI-free and introduce `ServiceOpsLite.AI` only after Phase 1B/1C are complete.
