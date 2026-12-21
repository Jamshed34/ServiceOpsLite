# ServiceOps Lite

Multi-tenant field service management SaaS for small maintenance contractors (HVAC, solar, electrical, and plumbing) in Pakistan, UAE, and Saudi Arabia.

## Repository Structure

```text
├── backend/
│   ├── ServiceOpsLite.sln
│   ├── Directory.Build.props
│   ├── Directory.Packages.props
│   ├── src/
│   │   ├── ServiceOpsLite.Domain/
│   │   ├── ServiceOpsLite.Application/
│   │   ├── ServiceOpsLite.Infrastructure/
│   │   └── ServiceOpsLite.Api/
│   └── tests/
│       ├── ServiceOpsLite.UnitTests/
│       └── ServiceOpsLite.IntegrationTests/
├── docs/
│   ├── PRD.md
│   ├── ARCHITECTURE.md
│   ├── DATABASE.md
│   ├── API-SPECIFICATION.md
│   ├── SECURITY.md
│   ├── DEPLOYMENT.md
│   ├── DEVELOPMENT-ROADMAP.md
│   └── decisions/
├── docker-compose.yml
└── .env.example
```

## Local Development Setup

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/)
- Docker & Docker Compose

### 1. Configure Environment Variables
```bash
cp .env.example .env
```
In PowerShell:
```powershell
Copy-Item .env.example .env
```

### 2. Start Local Infrastructure
Starts PostgreSQL 16, MinIO (S3-compatible), and Mailpit (local SMTP/email UI) bound to `127.0.0.1`:
- Docker containers communicate with PostgreSQL on its **internal port `5432`**.
- The host backend application connects via the **mapped host port `POSTGRES_PORT`** (`5433` in `.env.example`, matching `ConnectionStrings__DefaultConnection`).

```bash
docker compose up -d
docker compose ps
```

### 3. Build & Test Backend
```bash
cd backend
dotnet restore
dotnet build
dotnet test
```

### 4. Run the API
Docker Compose automatically reads the root `.env` file, **but ASP.NET Core `dotnet run` does not automatically load `.env`**. Set `ConnectionStrings__DefaultConnection` in your shell first, using PostgreSQL host port `5433` (not the container's internal port `5432`).

From the `backend` directory:

**PowerShell (Windows):**
```powershell
$env:ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=5433;Database=serviceopslite;Username=serviceopslite;Password=local_dev_password_change_me"
dotnet run --project src/ServiceOpsLite.Api
```

**Bash (Linux/macOS):**
```bash
export ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=5433;Database=serviceopslite;Username=serviceopslite;Password=local_dev_password_change_me"
dotnet run --project src/ServiceOpsLite.Api
```

*(If running from the repository root instead of `backend`, use `dotnet run --project backend/src/ServiceOpsLite.Api`.)*

Endpoints available in Development:
- Swagger UI: `/swagger`
- Liveness: `GET /health/live`
- Readiness: `GET /health/ready`
- System Info: `GET /api/v1/system/info`
- MinIO Console: `http://127.0.0.1:9001`
- Mailpit UI: `http://127.0.0.1:8025`
