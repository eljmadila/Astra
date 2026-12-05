# Changelog

All notable changes to **Astra Core — Project & Team Allocation Portal** are documented in this file.

## [1.0.0] - 2026-12-05

### Added
- **Week 1 — Foundation, Security & Audit**: ASP.NET Core Identity (`Admin`, `Manager`, `Employee`, `Viewer`), deny-by-default authorization fallback, account lockout (5 attempts / 15 min), immediate security stamp invalidation, immutable `audit_logs` table with SQL Server tamper-prevention trigger (`TR_AuditLogs_PreventModification`), and User Management (`/Users`).
- **Week 2 — Clients & Projects**: Client directory & archive protection, Project portfolio with server-side search/filter/pagination, sequential `PRJ-YYYY-NNN` project code generator, many-to-many client links, `RowVersion` optimistic concurrency, and employee project-scoping authorization.
- **Week 3 — Team Assignments & Employee Profiles**: Append-only `project_assignments` history with filtered unique active index, Project Roles lookup management (`/ProjectRoles`), Employee directory (`/Employees`), and historical point-in-time profile views.
- **Week 4 — Reassignment Workflow & Notifications**: 3-Step Atomic Reassignment Wizard (`/Reassignments/Wizard`), open-task impact analysis and handover options, immutable `reassignments` ledger, in-app Notification Center (`/Notifications`), transactional `email_outbox` with background retry worker (`EmailOutboxRetryWorker`), and SMTP dispatch via Mailpit/SMTP.
- **Week 5 — Progress Tracking, Milestones & Tasks**: Project Milestones, Tasks across 5 lifecycle states (`ToDo`, `InProgress`, `Blocked`, `Done`, `Cancelled`), `My Tasks` personal workspace (`/Tasks/MyTasks`), dual-mode progress calculation (`Manual` & `Derived`), append-only `progress_updates` feed, and side-by-side `RowVersion` conflict resolution UI.
- **Week 6 — Executive Dashboard, Workload & Reporting**: Role-adaptive Portfolio & Personal Dashboards (`/`), centralized Overdue & At-Risk health engine (`ProjectHealthService`), Team Workload Capacity View (`/Workload`), and 4 filterable reports with formula-injection-safe OpenXML Excel (`.xlsx`) and PDF 1.4 (`.pdf`) exports.
- **Week 7 — Hardening, Branding & Handover**:
  - Sovereign Prism & North Star vector mark with **`ASTRA CORE — GOVERNANCE PORTAL`** typography lockup and matching favicon.
  - Executive responsive HTML email templates (`EmailTemplateBuilder`) across reassignment, password reset, and onboarding emails.
  - Kenya & Africa localization on Account Settings with live database profile persistence (`AccountController.UpdateProfile`) and profile photo uploads (`user_avatars`).
  - Security hardening: fixed `System.Security.Cryptography.Pkcs` (`10.0.15`, 0 NuGet vulnerabilities), added `Content-Security-Policy`, `X-Correlation-ID` propagation, per-IP rate limiting (`AuthRateLimit`) on login/forgot-password endpoints, `/health` liveness endpoint, and environment-aware Production seed guard.
  - Removed all 8 unused Sneat starter template controllers and view folders.
  - Added Week 7 security, authorization matrix, production-seed-guard, and full E2E governance lifecycle tests (`59` total xUnit tests passing).
  - Delivered `docs/TECHNICAL_SETUP.md`, `docs/USER_GUIDE.md`, `docs/PHASE_REPORTS/PHASE_7_REPORT.md`, `db/schema.sql`, and complete Weeks 1–7 ACS 300 Attachment Logbook (`docs/logbook.md`).
