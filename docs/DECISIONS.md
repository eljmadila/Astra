# Astra — Architectural & Technical Decisions Log

This document records all architectural, architectural-compromise, and requirement decisions made for **Astra**, along with rationale and implications.

---

### DECISION-001: Server-Rendered ASP.NET Core MVC with Progressive Enhancement
* **Date:** 2026-10-27
* **Status:** Accepted
* **Context:** The build brief required choosing between an SPA (React/Vue/Angular) or Server-Rendered views.
* **Decision:** Use server-rendered ASP.NET Core MVC with Razor views and minimal vanilla JS / htmx for micro-interactions.
* **Rationale:** Maximizes native security (built-in CSRF anti-forgery token validation, server-side RBAC and view trimming), minimizes frontend build complexity, eliminates client-side bundle bloat, and provides fast initial page loads.

---

### DECISION-002: Four-Layer Clean Architecture Layout
* **Date:** 2026-10-27
* **Status:** Accepted
* **Context:** Need a maintainable, testable solution structure that avoids over-engineering while enforcing clear separation of concerns.
* **Decision:** Organize code into four projects:
  * `Portal.Domain`: Core POCO entities, enums, pure domain logic (zero external dependencies).
  * `Portal.Application`: Services, use cases, DTOs, validation, authorization requirements/handlers.
  * `Portal.Infrastructure`: EF Core `ApplicationDbContext`, SQL Server migrations, interceptors, email outbox, export generators.
  * `Portal.Web`: MVC controllers, ViewModels, Razor layouts, auth & middleware pipeline.
* **Rationale:** Keeps domain business rules completely independent of frameworks, UI, and database implementations; makes testing frictionless.

---

### DECISION-003: Project Brand Identity — "Astra"
* **Date:** 2026-10-27
* **Status:** Accepted
* **Context:** The project needed a distinct, authoritative enterprise product identity.
* **Decision:** Named the portal **Astra** (*Latin for Stars*, from *Per aspera ad astra*), with the tagline *Project Management & Team Allocation*.
* **Rationale:** Evokes precision celestial navigation and constellation networks, mirroring the portal's core purpose of navigating complex networks of projects, clients, and talent mobility.

---

### DECISION-004: Sneat Bootstrap 5 Admin Theme for UI Scaffolding
* **Date:** 2026-10-27
* **Status:** Accepted
* **Context:** Need an accessible, mobile-responsive, enterprise-grade design system without building custom CSS from scratch.
* **Decision:** Integrate the Sneat Bootstrap 5 Admin template into `Portal.Web`, stripping third-party promotional marketing links, cleaning demo views, and adapting layouts to be role-aware.
* **Rationale:** Provides out-of-the-box responsive navigation, rich tables, status badges, timelines, and dashboard cards, accelerating delivery while achieving a professional visual appearance.

---

### DECISION-005: Dual Progress Evaluation Modes (Manual vs. Derived)
* **Date:** 2026-10-27
* **Status:** Accepted
* **Context:** The client brief left open whether project progress percentage should be manually entered by leads or computed automatically.
* **Decision:** Support both modes on a per-project basis via `ProgressMode (Manual | Derived)`.
  * In **Manual** mode: Lead supplies percentage accompanied by a mandatory update note.
  * In **Derived** mode: Progress is automatically computed based on completed tasks / total non-cancelled tasks (falling back to milestones if no tasks exist).
* **Rationale:** Gives project leads flexibility for projects managed via lightweight milestones vs. granular task lists.

---

### DECISION-006: Reassignment Authority & Scope Enforcement
* **Date:** 2026-10-27
* **Status:** Accepted
* **Context:** Determining who has authority to reassign staff between projects.
* **Decision:**
  * **Admins** have unrestricted reassignment authority across all projects.
  * **Managers** may reassign staff *only* if they lead both the source project (for removals/transfers) and destination project (for additions/transfers). Moving someone from a project led by another manager strictly requires Admin intervention.
* **Rationale:** Prevents project leads from poaching staff or modifying staffing on projects outside their administrative purview.

---

### DECISION-007: Append-Only Immutable Audit Log with Database Enforced Immutability
* **Date:** 2026-10-27
* **Status:** Accepted
* **Context:** Compliance and client trust require tamper-resistant audit logs.
* **Decision:** `audit_logs` is append-only. No update/delete endpoints exist in application code. Furthermore, database-level least-privilege permissions (INSERT/SELECT only) and a SQL Server trigger reject UPDATE or DELETE operations.
* **Rationale:** Guarantees that historical audit entries cannot be altered, even by compromised admin accounts or developer error.

---

### DECISION-008: Soft User Deactivation (No Hard Deletes)
* **Date:** 2026-10-27
* **Status:** Accepted
* **Context:** User account lifecycle handling.
* **Decision:** Users with historical audit entries, assignments, or task history cannot be deleted. Accounts are soft-deactivated (`IsActive = false`), hiding them from selection pickers while retaining historical integrity. Active sessions of deactivated users are terminated on the subsequent request via security stamp validation.
* **Rationale:** Maintains relational integrity and audit reconstruction guarantees.

---

### DECISION-009: Transactional Outbox Pattern for Notifications
* **Date:** 2026-10-27
* **Status:** Accepted
* **Context:** Notifications (email and in-app) triggered during reassignment and critical project actions.
* **Decision:** Enqueue notifications into database outbox tables (`notifications` and `email_outbox`) inside the same atomic database transaction as the business operation. A background worker dispatches emails asynchronously with retry backoff.
* **Rationale:** Prevents external SMTP latency or failure from delaying or rolling back core business operations.

---

### DECISION-010: Client Deactivate-Instead-of-Delete for Historical Projects
* **Date:** 2026-11-01
* **Status:** Accepted
* **Context:** Preventing relational data loss when clients are associated with historical or active project engagements.
* **Decision:** When a deletion request is made on a client linked to one or more projects, the operation automatically converts to a soft deactivation (`IsActive = false`). Hard delete is only permitted for clients with zero project linkages. Foreign keys between `project_clients` and `clients` specify `DeleteBehavior.Restrict`.
* **Rationale:** Preserves historical reporting, audit trails, and financial linkages across project lifecycles.

---

### DECISION-011: Optimistic Concurrency Control via RowVersion and Side-by-Side Conflict Resolution
* **Date:** 2026-11-01
* **Status:** Accepted
* **Context:** Multi-user concurrent edits on project and client metadata.
* **Decision:** Implement native SQL Server `rowversion` / EF Core `[Timestamp]` concurrency tokens on `clients` and `projects`. If a `DbUpdateConcurrencyException` occurs, the controller captures the in-flight form data and the latest database record, rendering a dedicated `ConcurrencyConflict.cshtml` view presenting a side-by-side comparison, offering users the choice to discard & reload or safely overwrite without losing data.
* **Rationale:** Prevents the "last write wins" anomaly while eliminating silent data corruption.

---

### DECISION-012: Sequential Project Code Generator Scheme (PRJ-YYYY-###)
* **Date:** 2026-11-01
* **Status:** Accepted
* **Context:** Standardizing unique project identifiers across portfolios.
* **Decision:** Project codes follow the pattern `PRJ-{YEAR}-{SEQUENCE:D3}` (e.g. `PRJ-2026-001`). Suffixes increment based on the maximum existing code within the calendar year. The code is auto-suggested and read-only for standard Managers; only System Administrators may manually customize project codes.
* **Rationale:** Guarantees human-readable, consistent, and unique project identifiers while preventing unauthorized modification.

---

### DECISION-013: Resource-Based Query Scoping and IDOR Defense
* **Date:** 2026-11-01
* **Status:** Accepted
* **Context:** Securing project portfolio data from unauthorized access or IDOR enumeration.
* **Decision:** Implemented `IProjectScopingService` to scope queries before execution. Administrators, Viewers, and Managers have portfolio visibility; Employees only view projects they lead or are assigned to. If a user attempts to access an unauthorized project by ID, the application returns HTTP 404 (Not Found) rather than 403 to avoid confirming the resource's existence. Actions on visible but forbidden resources (e.g. non-lead Manager attempting to edit another's project) return HTTP 403 (Forbidden).
* **Rationale:** Zero-trust architecture strictly preventing information disclosure and privilege escalation.

---

### DECISION-014: Filtered Unique Index on Active Project Assignments and Zero Hard Deletes
* **Date:** 2026-11-08
* **Status:** Accepted
* **Context:** An employee may be removed from a project and re-added at a later date, requiring multiple historical rows for the same `(ProjectId, UserId)` pair while strictly prohibiting simultaneous duplicate active memberships on the same project.
* **Decision:** Created a filtered unique index `IX_project_assignments_ProjectId_UserId_Active` on `(ProjectId, UserId) WHERE [EndDate] IS NULL` alongside a SQL CHECK constraint `CK_project_assignments_dates` (`[EndDate] IS NULL OR [EndDate] >= [StartDate]`). All foreign keys use `DeleteBehavior.Restrict`, and no code path calls `Remove` or `RemoveRange` on `ProjectAssignments`. Removing a member sets `EndDate` and records an audit entry; re-adding inserts a new `ProjectAssignment` row.
* **Rationale:** Enforces single active membership at the database engine level (even under concurrent requests) while preserving a complete, immutable timeline of past project memberships.

---

### DECISION-015: Half-Open Interval Rule for Point-in-Time Team Rosters
* **Date:** 2026-11-08
* **Status:** Accepted
* **Context:** Stakeholder reporting and historical roster inspection ("Who was on this project on date D?") require deterministic boundary semantics when a member joins or leaves on date `D`, or starts and ends on the same day.
* **Decision:** Standardized `GetTeamOnAsync(projectId, date)` and `ProjectAssignment.IsActiveOn(date)` across the application using the half-open interval rule: `StartDate <= D && (EndDate == null || EndDate > D)`.
* **Rationale:** Matches Section 5 of the specification (`start_date <= D AND (end_date IS NULL OR end_date > D)`), ensuring that on the effective removal date `D`, the member is already considered off the active roster, and same-day start/end corrections (`StartDate == D && EndDate == D`) do not count as active on `D`.

---

### DECISION-016: Pre-Deactivation Dependency Gate for Active Leads and Team Members
* **Date:** 2026-11-08
* **Status:** Accepted
* **Context:** Deactivating a user who actively leads non-completed projects or holds active `ProjectAssignment` rows would leave projects leaderless or staffed by inactive personnel.
* **Decision:** Updated `UsersController.ToggleStatus` to query `ITeamAssignmentService.GetDeactivationBlockersAsync(userId)` before deactivating any account. If the user leads active projects or holds active assignments (`EndDate == null`), deactivation is blocked and the administrator receives an explicit list of projects and assignments that must be reassigned or ended first.
* **Rationale:** Prevents orphaned project leadership and ghost staffing prior to Week 4's automated unassign/reassignment wizard.

---

### DECISION-017: Unified Reassignment Ledger and 1-to-1 Timeline Reconstruction
* **Date:** 2026-11-15
* **Status:** Accepted
* **Context:** Section 4.6 and the Week 4 Exit Gate require that no code path moves a person without creating a `reassignments` record and that reconstructing an employee's timeline from `reassignments` yields the exact same intervals as `project_assignments`.
* **Decision:** Stored `RoleOnNewProjectId` on `Reassignment` and ensured both the Guided Reassignment Service (`ReassignmentService.ExecuteReassignmentAsync`) and single-project team operations (`TeamAssignmentService`) append a `Reassignment` record whenever an assignment is opened (`ToProjectId != null`) or closed (`FromProjectId != null`). Added a SQL trigger `TR_Reassignments_PreventModification` to enforce append-only immutability on `reassignments`.
* **Rationale:** Guarantees 100% mathematical equivalence between event-sourced timeline reconstruction (`ReconstructEmployeeTimelineAsync`) and the relational `project_assignments` state.

---

### DECISION-018: Per-Employee Semaphore Gate Combined with RowVersion Optimistic Concurrency
* **Date:** 2026-11-15
* **Status:** Accepted
* **Context:** Two managers or administrators attempting to reassign the same employee simultaneously must never corrupt assignment history or open duplicate concurrent transfers.
* **Decision:** Combined a per-employee asynchronous `SemaphoreSlim` lock in `ReassignmentService` with a database transaction and `[Timestamp] byte[] RowVersion` concurrency token on `ProjectAssignment` (backed by the filtered unique index `WHERE [EndDate] IS NULL`).
* **Rationale:** Ensures deterministic serialization in single-node deployments and database-enforced optimistic concurrency across multi-node deployments so parallel moves of the same employee always produce exactly one success and one clean failure.

---

### DECISION-019: Task Cancellation Status and Derived Progress Precedence Rules
* **Date:** 2026-11-22
* **Status:** Accepted
* **Context:** Week 5 requires supporting task cancellation and defining exact boundary behavior for Derived Progress when a project has cancelled tasks, zero tasks, or milestones.
* **Decision:** Modeled `ProjectTaskStatus.Cancelled` alongside `ToDo`, `InProgress`, `Blocked`, and `Done`. In `Derived` mode, if a project has one or more tasks, progress is computed as `Done Tasks ÷ Total Non-Cancelled Tasks` (returning `0%` if all tasks are `Cancelled`), rounded via `MidpointRounding.AwayFromZero`. If a project has zero tasks, calculation falls back to `Completed Milestones ÷ Total Milestones` (or `0%` if no milestones exist).
* **Rationale:** Prevents cancelled deliverables from artificially inflating or dividing by zero in project completion metrics while honoring the milestone fallback rule for high-level projects without granular tasks.

---

### DECISION-020: Database-Backed Reassignment Task Flagging (`IsFlaggedFromReassignment`)
* **Date:** 2026-11-22
* **Status:** Accepted
* **Context:** Completing the Week 4 `IOpenTaskSource` hook when an employee is reassigned off a source project with open tasks.
* **Decision:** Implemented `DatabaseOpenTaskSource` backed by the `tasks` table. When `TasksHandlingMode.Unassigned` (the default) is chosen, all open tasks (`Status != Done && Status != Cancelled`) for that employee on the source project have `AssigneeId` set to `null`. When `TasksHandlingMode.Kept` is chosen, `AssigneeId` is retained and `IsFlaggedFromReassignment` is set to `true`, rendering a visible `Flagged (Reassigned)` warning badge on the Task Board, Employee Profile, and My Tasks views.
* **Rationale:** Gives Project Leads immediate visual accountability over tasks that remain assigned to staff who have rotated off the project.

---

### DECISION-021: Native Streaming OpenXML (.xlsx) and PDF 1.4 Export Engine
* **Date:** 2026-11-27
* **Status:** Accepted
* **Context:** Week 6 requires exporting all four reports to formatted Excel (`.xlsx`) and PDF (`.pdf`) with metadata headers, frozen panes, wrapped text, formula-injection defense, and streaming for 10,000+ rows, while checking third-party license fit.
* **Decision:** Built a self-contained, zero-dependency streaming OpenXML SpreadsheetML (`.xlsx` via `ZipArchive` and `XmlWriter`) and PDF 1.4 generator in `ReportExportService`. Cells starting with `=`, `+`, `-`, `@`, Tab, or CR are prefixed with a leading single quote `'` to prevent spreadsheet formula injection.
* **Rationale:** Eliminates commercial license restrictions (e.g., QuestPDF/EPPlus revenue tiers) and external transitive package vulnerabilities, streams 10,000+ rows in under 1 second with minimal memory allocation, and produces standards-compliant `.xlsx` and `.pdf` documents verifiable in automated unit tests.

---

### DECISION-022: Automatic In-Memory Database Fallback for Local Development Without SQL Server LocalDB
* **Date:** 2026-11-27
* **Status:** Accepted
* **Context:** Developer and reviewer workstations on Windows may not have the optional SQL Server Express LocalDB runtime (`SqlLocalDB.exe`) or Docker Desktop installed.
* **Decision:** Configured `Program.cs` to detect at startup whether `(localdb)` is specified in the connection string while `SqlLocalDB.exe` is absent on the host machine; when absent, it automatically falls back to `UseInMemoryDatabase("AstraDb")` and executes `DbInitializer.InitializeAsync` to seed the full demonstration dataset.
* **Rationale:** Ensures zero-friction local startup on any Windows machine while preserving full SQL Server relational execution whenever SQL Server or Docker is present.

---

### DECISION-023: Unified Branded HTML Email Builder (`EmailTemplateBuilder`) & Native Mailpit Support
* **Date:** 2026-12-05
* **Status:** Accepted
* **Context:** Reassignment notices, password resets, and onboarding emails originally used ad-hoc inline HTML strings, and Windows workstations without Docker needed a reliable local SMTP catcher.
* **Decision:** Centralized all outbound email composition in `EmailTemplateBuilder` using table-based responsive HTML matching the **ASTRA CORE — GOVERNANCE PORTAL** brand lockup with strict `WebUtility.HtmlEncode` escaping. Standardized local SMTP testing on native Windows Mailpit (`localhost:1025` / `http://localhost:8025`) matching Docker Compose's Mailpit port.
* **Rationale:** Guarantees consistent corporate presentation across Outlook, Gmail, Apple Mail, and Mailpit, prevents HTML injection in emails, and removes any hard dependency on Docker for local development.

---

### DECISION-024: Environment-Aware Production Hardening & Zero-Vulnerability Dependency Pinning
* **Date:** 2026-12-05
* **Status:** Accepted
* **Context:** Week 7 hardening requires eliminating transitive NuGet vulnerabilities (`NU1902`/`NU1903` in `System.Security.Cryptography.Pkcs`), preventing demo accounts/projects from ever seeding in Production, enforcing CSP + rate limiting, and stripping unused template demo routes.
* **Decision:** Pinned `System.Security.Cryptography.Pkcs` to `10.0.15`, gated demo user/project seeding behind `seedDemoData` (`IsDevelopment()` or explicit `Astra:SeedDemoData=true`), enforced strict 12-character password complexity outside Development, enabled ASP.NET Core per-IP `AuthRateLimit` + `Content-Security-Policy` + `/health`, and deleted all 8 unused Sneat demo controllers and view directories.
* **Rationale:** Minimizes attack surface and achieves a zero-warning, zero-vulnerability `v1.0.0` release candidate without disrupting developer ergonomics in local Development.
