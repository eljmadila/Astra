# Astra Core

> **Enterprise Project Management & Team Allocation Governance Portal**  
> Unified delivery tracking, client-project linkage, tamper-resistant staffing mobility, and executive reporting.

---

## 🌟 Overview

**Astra Core** provides single-pane-of-glass visibility and governance across an organization's projects, client engagements, and team capacity:

* **Who is working on what?** Full visibility into active assignments, standardized project roles, employee workload capacity, and immutable historical involvement.
* **Which clients own each project?** Multi-client association per project with contact details, archive guards, and client-grouped portfolio reporting.
* **How far along is each project?** Milestones, tasks across 5 lifecycle states, dual-mode progress tracking (**Manual** and **Derived**), `RowVersion` optimistic concurrency protection, and proactive **Overdue / At-Risk** alerts.
* **Atomic Staff Reassignment Mobility**: 3-step reassignment wizard with open-task handover/unassignment, immutable reassignment ledger, in-app notifications, and a transactional SMTP Email Outbox with branded HTML templates and automatic retries.
* **Tamper-Resistant Auditing**: Append-only `audit_logs` protected by SQL Server triggers (`TR_AuditLogs_PreventModification`) and least-privilege permissions.

---

## 🛠️ Technology Stack

| Layer | Technology |
|---|---|
| **Framework** | ASP.NET Core MVC on .NET 10 (C#) |
| **Database** | Microsoft SQL Server (SQL Server Express, LocalDB, or Docker) |
| **ORM** | Entity Framework Core 10 (Code-First Migrations, Filtered Unique Indexes, `RowVersion`) |
| **Authentication** | ASP.NET Core Identity (Secure Cookies, PBKDF2, Lockout, Rate Limiting, Security Stamp Invalidation) |
| **Authorization** | Deny-by-Default Fallback Policy + Role Policies (`Admin`, `Manager`, `Employee`, `Viewer`) + Project Scoping |
| **UI & Design System** | Bootstrap 5.3 + Custom **ASTRA CORE** Brand Identity + Progressive Vanilla JS |
| **Reporting & Export** | Zero-Dependency Streaming OpenXML Excel (`.xlsx`) & PDF 1.4 (`.pdf`) with Formula-Injection Sanitization |
| **Email Delivery** | `SmtpEmailSender` + Transactional `email_outbox` + Background Retry Worker + Branded HTML Templates (`EmailTemplateBuilder`) |
| **Logging & Health** | Serilog Structured Logging (`X-Correlation-ID`) + `/health` Liveness Endpoint |

---

## 🚀 Quick Start

### Prerequisites (Windows Native — No Docker Required)
* [.NET 10 SDK](https://dotnet.microsoft.com/download)
* [SQL Server Express](https://www.microsoft.com/en-us/sql-server/sql-server-downloads) (`localhost\SQLEXPRESS`)
* [Mailpit](https://github.com/axllent/mailpit) (`winget install axllent.mailpit`) for local email capture

### Option A: Run Locally on Windows
1. **Clone the repository:**
   ```powershell
   git clone https://github.com/eljmadila/Astra.git
   cd Astra
   ```
2. **Start Mailpit** *(optional, captures all staffing & password reset emails)*:
   ```powershell
   mailpit
   ```
   Open **`http://localhost:8025`** to view rendered HTML emails.
3. **Run the portal:**
   ```powershell
   cd portal
   dotnet watch
   ```
4. Open **`http://localhost:5055`** (health check: `http://localhost:5055/health`).

### Option B: Run via Docker Compose
```bash
cp .env.example .env
docker compose up --build
```
Portal: `http://localhost:8080` | Mailpit Inbox: `http://localhost:8025`.

### Running the Automated Test Suite
```powershell
dotnet test tests/Astra.Tests/Astra.Tests.csproj -c Release
```

---

## 📖 Documentation Index

* **[Technical Setup & Operations Guide](docs/TECHNICAL_SETUP.md)**: Configuration reference, Windows & Docker deployment, migrations/rollback, backups, and SQL least-privilege script.
* **[Role-Based User Guide](docs/USER_GUIDE.md)**: Step-by-step workflows for Admin, Manager, Employee, and Viewer roles.
* **[Architecture & Design Specification](docs/ARCHITECTURE.md)**: Solution boundaries, database ER model, reassignment sequence, and layout hierarchy.
* **[Security Architecture & Audit](docs/SECURITY.md)**: OWASP Top 10 controls, HTTP security headers, CSP, rate limiting, and vulnerability verification.
* **[Architectural Decisions Log](docs/DECISIONS.md)**: Recorded design decisions (`DECISION-001` – `DECISION-024`).
* **[Phase Reports (Weeks 1–7)](docs/PHASE_REPORTS/)**: Exit-gate verification reports for every milestone (`PHASE_1_REPORT.md` – `PHASE_7_REPORT.md`).
* **[Database DDL Schema](db/schema.sql)** & **[Changelog](CHANGELOG.md)**.

---

## 🔒 Security Baseline

* **Zero-Trust**: Deny-by-default fallback policy + explicit `[Authorize]` on all protected controllers.
* **Anti-Forgery & Rate Limiting**: Global `AutoValidateAntiforgeryTokenAttribute` on mutations and per-IP `AuthRateLimit` on authentication endpoints.
* **Security Headers**: `Content-Security-Policy`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy`, HSTS, and `X-Correlation-ID`.
* **Zero Known Vulnerabilities**: Verified clean via `dotnet list package --vulnerable --include-transitive`.
