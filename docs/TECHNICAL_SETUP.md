# Astra Core — Technical Setup & Operations Guide

> **Version:** 1.0.0  
> **Target Runtime:** .NET 10.0 (`ASP.NET Core MVC`) + Microsoft SQL Server  
> **Audience:** Developers, DevOps engineers, and system administrators.

---

## 1. Prerequisites

| Component | Local Development (Windows) | Containerized (Optional) |
|---|---|---|
| **.NET SDK** | .NET 10.0 SDK (`dotnet --version`) | Included in `Dockerfile` |
| **Database** | SQL Server Express (`localhost\SQLEXPRESS`) or LocalDB | SQL Server 2022 (`docker-compose.yml`) |
| **Email Testing** | [Mailpit](https://github.com/axllent/mailpit) (`winget install axllent.mailpit`) | Mailpit container (`docker-compose.yml`) |
| **Git** | Git 2.40+ | Git 2.40+ |

---

## 2. Environment Configuration Reference

Configuration is loaded in standard ASP.NET Core precedence order: `appsettings.json` → `appsettings.{Environment}.json` → .NET User Secrets (Development) → Environment Variables.

| Key (JSON / Env Var) | Default (`Development`) | Description |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | `Server=localhost\SQLEXPRESS;Database=AstraDb;...` | Primary SQL Server connection string. |
| `Astra:Database:UseInMemory` | `false` | Optional `true` flag for ephemeral in-memory demos without SQL Server. |
| `Astra:SeedDemoData` | `true` in `Development`, `false` in `Production` | Controls whether sample users, clients, projects, and tasks are seeded. |
| `Astra:Admin:Email` | `admin@astra.internal` | Bootstrap administrator email provisioned on first startup. |
| `Astra:Admin:Password` | *(via User Secrets / Env)* | Initial password for bootstrap Admin (never hardcode production secrets). |
| `Astra:Reassignment:ManagerMaxBackdateDays` | `30` | Maximum days a Manager may backdate an effective reassignment date. |
| `Astra:Thresholds:AtRiskWindowDays` | `14` | Days before `PlannedEndDate` when `< 80%` progress flags a project `At Risk`. |
| `Astra:Thresholds:AtRiskMinProgressPercent` | `80` | Minimum progress threshold within the at-risk window. |
| `Astra:Thresholds:AtRiskBlockedOrOverdueTaskSharePercent` | `30` | Share of blocked/overdue open tasks that triggers `At Risk`. |
| `Astra:Thresholds:AtRiskOnHoldDays` | `14` | Days a project may stay `OnHold` before flagging `At Risk`. |
| `Astra:Thresholds:OverAllocationMaxActiveProjects` | `4` | Active project count above which an employee is marked `Over-Allocated`. |
| `Astra:Thresholds:DisplayTimeZone` | `Africa/Nairobi` | IANA / Windows time zone used for dashboard dates and health evaluation. |
| `EmailSettings:SmtpHost` | `localhost` | Outbound SMTP relay host (`localhost` for Mailpit, `smtp.*` for production). |
| `EmailSettings:SmtpPort` | `1025` | SMTP port (`1025` for Mailpit, `587` for STARTTLS production relays). |
| `EmailSettings:FromEmail` | `noreply@astra.internal` | Envelope & header sender address. |
| `EmailSettings:FromName` | `Astra Portal Notifications` | Display name for outgoing emails. |
| `EmailSettings:EnableSsl` | `false` (`true` in Prod) | Enables TLS/STARTTLS for SMTP transport. |
| `EmailSettings:UserName` / `Password` | *(empty in Dev)* | SMTP authentication credentials (must be provided together when used). |
| `EmailSettings:TimeoutSeconds` | `15` | Per-attempt SMTP timeout before recording failure in `email_outbox`. |

See [`.env.example`](../.env.example) for a complete environment variable template.

---

## 3. Running Locally (Windows — SQL Server Express + Mailpit)

1. **Start Mailpit** (optional for capturing staffing & reset emails):
   ```powershell
   mailpit
   ```
   Web inbox: `http://localhost:8025` | SMTP listener: `localhost:1025`.

2. **Run Astra Core**:
   ```powershell
   cd portal
   dotnet watch
   ```
   On startup, EF Core automatically applies all pending migrations to `AstraDb` on `localhost\SQLEXPRESS` and seeds initial Development records.

3. **Health Check**:
   Verify liveness at `http://localhost:5055/health` (returns `200 OK — Healthy`).

---

## 4. Running via Docker Compose

```bash
cp .env.example .env
docker compose up --build
```
* **Portal:** `http://localhost:8080`
* **Mailpit Inbox:** `http://localhost:8025`
* **SQL Server:** `localhost:1433`

---

## 5. Database Migrations, Schema & Rollback

### Apply Pending Migrations
Migrations run automatically on startup via `context.Database.MigrateAsync()`. To apply manually:
```powershell
dotnet ef database update --project portal/AspnetCoreMvcFull.csproj
```

### Idempotent SQL Script
A complete idempotent SQL schema is maintained at [`db/schema.sql`](../db/schema.sql) for DBA-managed deployments.

### Rollback to a Previous Migration
```powershell
dotnet ef database update <PreviousMigrationName> --project portal/AspnetCoreMvcFull.csproj
```

### Production Least-Privilege Database Login & Audit Immutability
In Production, create a dedicated SQL login (`AstraAppUser`) with `DENY UPDATE, DELETE` on `dbo.audit_logs` in addition to the database-level `TR_AuditLogs_PreventModification` trigger:

```sql
CREATE LOGIN AstraAppLogin WITH PASSWORD = '<StrongSecretPassword>';
USE AstraDb;
CREATE USER AstraAppUser FOR LOGIN AstraAppLogin;

GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::dbo TO AstraAppUser;
DENY UPDATE, DELETE ON dbo.audit_logs TO AstraAppUser;
```

---

## 6. Deployment & Backup Recommendations (IIS / Windows Server / Azure)

1. **Publish Release Build**:
   ```powershell
   dotnet publish portal/AspnetCoreMvcFull.csproj -c Release -o ./publish
   ```
2. **Environment**: Set `ASPNETCORE_ENVIRONMENT=Production` so:
   * Demo test users and sample clients/projects are **not** seeded.
   * Strict 12-character complex password policy is enforced.
   * HSTS (`max-age=31536000`) and friendly `/Home/Error` error pages (hiding stack traces) are active.
3. **Database Backups**: Schedule daily full SQL Server backups (`BACKUP DATABASE AstraDb`) plus 15-minute transaction log backups; verify restore drills quarterly.
4. **Monitoring**: Poll `GET /health` from your load balancer or uptime monitor, and ship Serilog structured logs (enriched with `X-Correlation-ID`) to your SIEM/log aggregator.
