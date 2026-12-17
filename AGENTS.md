
# ServiceOps Lite — Agent Instructions

## Project Overview
Build a multi-tenant field service management SaaS for small maintenance contractors, initially targeting AC/HVAC businesses in Pakistan, UAE and Saudi Arabia.

## Technology Stack
- Mobile: React Native, Expo, TypeScript
- Backend: ASP.NET Core .NET 10
- Database: PostgreSQL
- ORM: Entity Framework Core
- Architecture: Clean Architecture, modular monolith
- API: REST, versioned under /api/v1
- Mobile navigation: Expo Router
- Data fetching: TanStack Query
- Validation: FluentValidation (backend), Zod (mobile)
- Authentication: JWT access tokens and rotating refresh tokens
- Background jobs: Hangfire
- File storage: S3-compatible object storage

## Engineering Principles
- Use clean, maintainable, production-oriented code.
- Follow SOLID principles where appropriate.
- Use dependency injection.
- Keep controllers thin.
- Use async/await for I/O operations.
- Store timestamps in UTC.
- Use decimal for monetary values.
- Use UUIDs for entity identifiers.
- Never expose secrets in source code.
- Never trust TenantId supplied by the client.
- Enforce tenant isolation on every tenant-owned operation.
- Validate all inputs on the server.

## Architecture Rules
- Domain must not depend on Infrastructure or API.
- Application contains use cases and interfaces.
- Infrastructure implements persistence and external integrations.
- API handles HTTP, authentication and middleware.
- Avoid microservices for the initial product.
- Avoid unnecessary abstractions and dependencies.

## Testing
- Write unit tests for business rules.
- Write integration tests for API and database operations.
- Test cross-tenant access prevention.
- Test authorization and authentication.
- Never claim tests passed unless they were actually executed.

## Working Process
- Work phase by phase.
- Inspect existing files before changing them.
- Explain the implementation plan before significant changes.
- Do not silently change approved architecture.
- Do not implement future phases prematurely.
- Run relevant tests after each implementation phase.
- Summarize changed files, tests and outstanding issues after each phase.
- Ask before introducing paid third-party services.
