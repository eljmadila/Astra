# Astra — Project Master Build Plan

> **Companion Document:** Derived from [`docs/project.md`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/docs/project.md) (Master Specification), [`docs/weeklyGoal.md`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/docs/weeklyGoal.md) (Weekly Goals), and [`docs/ARCHITECTURE.md`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/docs/ARCHITECTURE.md) (Architecture Specification).

---

## 1. Project Overview & Delivery Strategy

**Astra** is an enterprise project and staffing allocation governance portal. The build execution follows a strict 7-phase milestone roadmap. No phase begins until the preceding phase's quality exit gate is verifiably satisfied with passing tests and audit compliance.

### Phase Mapping

| Phase | Milestone Name | Key Deliverables | Exit Gate Focus |
|:---:|---|---|---|
| **Week 1** | Foundation, Login & Users | Clean 4-layer architecture, Docker, SQL Server + Identity, Cookie Auth, Lockout, Role seeding, Admin User Management, Central Audit Interceptor, Base Layout | Docker runs; Seeded Admin logs in; User management CRUD & soft deactivation work; Audit entries recorded; CI green |
| **Week 2** | Clients & Projects | Client management, Project management, Status/Priority, Lead assignment, Server-side search/filter/pagination, Concurrency control | Zero lost updates (RowVersion); Duplicate prevention; Performance budget (<500ms on 1k projects) |
| **Week 3** | Team Allocation & Staff Directory | Project team assignment, Configurable project roles, Filtered unique index on active assignments, Employee profiles (current/past timeline) | No hard deletes of assignments; Point-in-time team roster queries pass |
| **Week 4** | Reassignment Workflow & Audit Center | Atomic reassignment wizard (Move, Add, Remove), Manager vs Admin authority enforcement, Task reallocation, Reassignment history, Outbox email notifications | Reassignment atomicity verified; Timeline reconstruction matches assignment history; Audit viewer operational |
| **Week 5** | Progress Tracking & Tasks | Milestones, Task tracking (ToDo/InProgress/Blocked/Done), Progress update log, Manual vs. Derived progress calculation engine | Derived progress unit tests cover edge cases (0 tasks, all cancelled); Timeline updates append-only |
| **Week 6** | Dashboard, Workload & Reporting | Role-aware dashboard, At-Risk & Overdue evaluation engine, Workload allocation view, 4 Reports with ClosedXML Excel & QuestPDF exports | Export numbers match on-screen figures; Memory streaming for large datasets; Audit logging of exports |
| **Week 7** | Hardening, Handover & Release | Full OWASP Top 10 audit, Accessibility pass (WCAG 2.1 AA / axe), Final seed dataset polish, End-to-end smoke tests, Handover documentation | 100% Definition of Done satisfied; v1.0.0 tagged; Handover report delivered |

---

## 2. Week 1 Detailed Task Breakdown

### Sub-Phase 1.1: Tooling & Solution Scaffolding
- [x] Git repository initialized, `.gitignore`, `.github/` workflows configured.
- [x] Root `.editorconfig` enforcing C# naming conventions, nullability, and analyzer warnings as errors.
- [x] Multi-project solution configuration (`Astra.sln` with `Portal.Domain`, `Portal.Application`, `Portal.Infrastructure`, `Portal.Web`).
- [x] Docker containerization: `Dockerfile` and `docker-compose.yml` (App + SQL Server).
- [x] Environment configuration template: `.env.example`.
- [x] Documentation foundation: `docs/PLAN.md`, `docs/DECISIONS.md`, `docs/SECURITY.md`.

### Sub-Phase 1.2: Database & Domain Layer
- [x] `Portal.Domain`: Core entity models (`ApplicationUser`, `AuditLog`, `Notification`, `EmailOutboxItem`).
- [x] `Portal.Infrastructure`: `ApplicationDbContext` with ASP.NET Core Identity integration.
- [x] EF Core code-first migration for baseline schema.
- [x] Seed four roles: `Admin`, `Manager`, `Employee`, `Viewer`.
- [x] Seed initial `Admin` account securely from environment variables.
- [x] Least-privilege database trigger/permissions for `audit_logs` (INSERT/SELECT only).

### Sub-Phase 1.3: Authentication & Security Engine
- [x] Cookie authentication with secure flags (`HttpOnly`, `SameSite=Lax/Strict`, sliding expiration).
- [x] Account lockout after 5 consecutive failed attempts (15-minute duration).
- [x] Secure password policy (minimum 12 characters, complex character rules).
- [x] Forced password change on initial login for seeded or newly created accounts.
- [x] Generic authentication error messages to prevent user enumeration.
- [ ] Rate limiting on `/Auth/Login` and `/Auth/ForgotPassword`.
- [x] Anti-forgery validation (`AutoValidateAntiforgeryToken`) on all mutating endpoints.
- [x] Security headers middleware (HSTS, CSP, X-Frame-Options, X-Content-Type-Options).

### Sub-Phase 1.4: Authorization Pipeline
- [x] Deny-by-default `FallbackPolicy` requiring authenticated identity for all non-public endpoints.
- [x] Role-based authorization policies (`RequireAdminRole`, `RequireManagerRole`, etc.).
- [x] Instant security stamp validation (rejects sessions immediately if a user is deactivated or role changed).

### Sub-Phase 1.5: User Management (Admin Only)
- [x] Paginated user list with real-time search and role/activity filtering.
- [x] Create user modal/page with role assignment and set-password email dispatch.
- [x] Edit user details and role mutation.
- [x] Deactivate and reactivate users (soft deactivation; block deactivating the last active Admin).
- [x] Deactivated user session termination.

### Sub-Phase 1.6: Centralized Audit Logging
- [x] EF Core `SaveChangesInterceptor` automatically recording entity creation, updates, and soft deletes into `audit_logs`.
- [x] Structured before/after state diffs (JSON with sensitive credentials redacted).
- [x] Dedicated audit logging for security events (login success, login failure, lockout, password reset).

### Sub-Phase 1.7: Testing & Exit Gate Verification
- [x] Unit tests for password validation, lockout rules, and model invariants.
- [x] Integration tests verifying login, lockout, user deactivation session rejection, and role-based route matrix.
- [x] Automated verification of CSRF protection on POST routes.
- [x] Clean compilation, analyzer validation, and Phase 1 Report generation.

---

## 3. Week 2 Detailed Task Breakdown (Clients and Projects)

### Sub-Phase 2.1: Database & Entities
- [x] Entity Framework Core migration `AddClientsAndProjects` for `clients`, `projects`, `project_clients`, and `project_roles`.
- [x] Project CHECK constraints: planned end >= start date, actual end >= start date, progress percent between 0 and 100.
- [x] Unique indexes: `projects.code` (unique), `clients.name` (case-insensitive unique), `project_roles.name` (unique).
- [x] `RowVersion` concurrency tokens (`rowversion`/timestamp) on clients and projects.
- [x] Multi-column and foreign key performance indexes: `projects(status, is_archived)`, `projects(lead_id)`, `projects(planned_end_date)`, `clients(is_active)`.
- [x] Restrictive delete behaviors (`DeleteBehavior.Restrict`) on all project and client foreign keys to prevent cascading deletions.

### Sub-Phase 2.2: Client Management
- [x] Client directory listing with real-time search (name, contact, email, phone), sorting, pagination, and active/inactive status filtering.
- [x] Create and edit client workflows with case-insensitive duplicate name detection and validation messages.
- [x] Deactivate-not-delete policy: clients linked to active or historical projects are deactivated rather than deleted to preserve audit trails.
- [x] Client details page presenting stakeholder cards, contact information, notes, and a portfolio of all linked projects.
- [x] Permissions: Admin and Manager have create/edit/toggle access; Viewer has read-only access; Employee has no client access.

### Sub-Phase 2.3: Project Management & Governance
- [x] Project creation with code auto-suggestion (`PRJ-YYYY-###`), title, scope, multi-client picker, lead assignment, milestone dates, status, and priority.
- [x] Code security: auto-suggested code is read-only for Managers; editable only by System Administrators.
- [x] Lead eligibility validation: assigned lead must be an active user in the Manager or Admin role.
- [x] Ownership governance: creating Manager is default lead/owner; Managers may edit/archive only projects they lead; Admins may edit/archive all.
- [x] Milestone validation: planned end >= start date; actual end required for Completed/Cancelled statuses; Completed status auto-prompts 100% progress.
- [x] Soft archive & restore workflows with confirmation dialogs; archived projects hidden by default from directory and workload calculations.
- [x] Status reopening rule: reopening a Completed project clears the actual end date and logs the state transition in the audit trail.
- [x] Friendly optimistic concurrency conflict resolution page (`ConcurrencyConflict.cshtml`) displaying side-by-side comparison with zero data loss.

### Sub-Phase 2.4: Project Directory & Search
- [x] High-performance server-side search across code, title, and description.
- [x] Multi-faceted filtering: status, client, lead, priority, date range, and archive state.
- [x] Column sorting and server-side pagination with complete URL query persistence for bookmarking.
- [x] Derived Overdue badge calculation: dynamically computed in memory for non-completed projects past planned end date.
- [x] Resource-based query scoping (`IProjectScopingService`): Employees see only assigned projects (returning 404 for unassigned projects to prevent IDOR).

### Sub-Phase 2.5: Admin Project Roles Lookup
- [x] Admin screen (`/ProjectRoles`) to manage project roles: add, rename, and toggle active/deactivated.
- [x] Pre-seeded baseline roles: Lead, Developer, Analyst, Designer, Tester, Support, Other.

### Sub-Phase 2.6: Testing & Quality Exit Gate
- [x] xUnit automated test project `tests/Astra.Tests` integrated into solution with 20 passing unit/integration tests.
- [x] Unit tests for date rules, completion invariants, lead eligibility, and code sequence incrementation.
- [x] Authorization matrix tests (Admin, Lead Manager, Non-Lead Manager, Employee, Viewer).
- [x] IDOR prevention tests verifying 404 responses for unauthorized resource access.
- [x] Concurrency tests proving stale submission detection.
- [x] Performance validation proving list queries across 1,000+ seeded projects execute well under the 500ms budget.
- [x] Phase 2 certification report generated.

---

## 4. Week 3 Detailed Task Breakdown (Team Assignment and Employee Profiles)

### Sub-Phase 3.1: Database & Assignment Entity
- [x] EF Core migration `AddProjectAssignments` creating `project_assignments` (`Id`, `ProjectId`, `UserId`, `ProjectRoleId`, `StartDate`, `EndDate`, `RemovalReason`, `CreatedByUserId`, `CreatedAt`).
- [x] Filtered unique index `IX_project_assignments_ProjectId_UserId_Active` on `(ProjectId, UserId) WHERE [EndDate] IS NULL` preventing duplicate active assignments on a single project.
- [x] SQL CHECK constraint `CK_project_assignments_dates` enforcing `[EndDate] IS NULL OR [EndDate] >= [StartDate]`.
- [x] Composite index `IX_project_assignments_UserId_EndDate` on `(UserId, EndDate)` for employee roster lookups.
- [x] Foreign keys configured with `DeleteBehavior.Restrict`; no hard-delete paths exist anywhere in the codebase.

### Sub-Phase 3.2: Team Assignment Service & Point-in-Time Roster
- [x] Implemented `ITeamAssignmentService` and `TeamAssignmentService`.
- [x] Universal point-in-time roster evaluation (`GetTeamOnAsync` / `IsActiveOnDate`): `StartDate <= D && (EndDate == null || EndDate > D)`.
- [x] Batch employee assignment (`AssignMembersAsync`) validating active user status, active role status, duplicate active membership prevention, and Closed/Archived project override rules (Admin-only with reason).
- [x] Soft removal (`RemoveMemberAsync`) setting `EndDate` and optional `RemovalReason` while blocking removal of the current Project Lead.
- [x] Re-adding a previously removed team member inserts a fresh `ProjectAssignment` row, preserving past intervals intact.
- [x] Role-on-project change (`ChangeRoleOnProjectAsync`) with before/after audit logging while protecting the Project Lead's `Lead` role.

### Sub-Phase 3.3: Project Lead Synchronization & Lifecycle
- [x] Project creation automatically adds the Project Lead to `project_assignments` in the `Lead` role (`EnsureLeadOnTeamAsync`).
- [x] Project Lead change (`HandleLeadChangeAsync`) assigns the new Lead to the `Lead` role and either ends the previous Lead's assignment or transitions them to a standard role if `KeepPreviousLeadOnTeam` is checked.
- [x] Updated `UsersController.ToggleStatus` to call `GetDeactivationBlockersAsync`, blocking user deactivation when a user leads active projects or holds active team assignments and displaying a clear resolution list.

### Sub-Phase 3.4: Employee Directory & Profiles
- [x] Implemented `EmployeesController` (`Index` and `Details`) and responsive Razor views.
- [x] Staff Directory (`/Employees`) with search (name, email, department), department/role/status filters, sorting, and server-side pagination.
- [x] Employee Profile (`/Employees/Details/{id}`) displaying identity metadata, active/inactive badge, Current Projects table, Past Projects history table, and Open Tasks empty state placeholder.
- [x] Strict IDOR protection (`CanUserViewEmployeeProfile`): Employees can view only their own profile and receive HTTP 404 when requesting another employee's profile.

### Sub-Phase 3.5: Testing & Quality Exit Gate
- [x] Comprehensive unit and integration tests in `TeamAssignmentAndProfileTests.cs` and `ProjectScopingAndAuthorizationTests.cs` covering point-in-time boundary rules, multi-member assignment, removal, re-addition history preservation, Lead protection, closed-project overrides, deactivation blockers, schema verification, and Employee IDOR 404 boundaries.
- [x] Seeded active and historical project assignments plus an inactive historical employee in `DbInitializer.cs`.
- [x] Phase 3 certification report generated (`docs/PHASE_REPORTS/PHASE_3_REPORT.md`).

---

## 5. Week 4 Detailed Task Breakdown (Reassignment Workflow & Audit Log)

### Sub-Phase 4.1: Database & Immutability
- [x] EF Core migration `AddReassignments` creating append-only `reassignments` table (`Id`, `UserId`, `FromProjectId`, `ToProjectId`, `RoleOnNewProjectId`, `EffectiveDate`, `Reason`, `PerformedById`, `TasksHandling`, `OpenTasksAffectedCount`, `AdminOverrideReason`, `CreatedAt`) and adding `RowVersion` to `project_assignments`.
- [x] SQL CHECK constraints `CK_reassignments_from_or_to` (`[FromProjectId] IS NOT NULL OR [ToProjectId] IS NOT NULL`) and `CK_reassignments_from_ne_to` (`[FromProjectId] IS NULL OR [ToProjectId] IS NULL OR [FromProjectId] <> [ToProjectId]`).
- [x] Composite index `IX_reassignments_UserId_EffectiveDate` on `(UserId, EffectiveDate)` and `DeleteBehavior.Restrict` on all foreign keys.
- [x] Database trigger `TR_Reassignments_PreventModification` denying `UPDATE` and `DELETE` on `reassignments`; zero update/delete paths in application code.

### Sub-Phase 4.2: Atomic Reassignment Service & Validation Engine
- [x] Implemented `IReassignmentService` and `ReassignmentService` supporting **Move** (`A -> B`), **Add** (`null -> B`), and **Remove** (`A -> null`).
- [x] Single atomic transaction executing: validation -> closing old assignment -> opening new assignment -> inserting `Reassignment` record -> handling open tasks via `IOpenTaskSource` -> writing structured before/after `AuditLog` entry -> staging notifications.
- [x] Server-enforced authority: Admin can perform any reassignment; Managers can only move employees out of and into projects they lead.
- [x] Validation rules: minimum 10-character reason, source != destination, active assignment on source, not already active on destination, effective date >= source start date, 30-day Manager backdating limit (unlimited for Admin), future-dated moves supported, Project Lead protection on source project, and Admin override for Completed/Cancelled/Archived destinations.
- [x] Updated single-project assignment/removal paths in `TeamAssignmentService` to also write corresponding `Reassignment` ledger records, ensuring `ReconstructEmployeeTimelineAsync` matches `project_assignments` 100%.

### Sub-Phase 4.3: Notifications & Transactional Outbox
- [x] Implemented `INotificationService` and `NotificationService` staging in-app `Notification` and `EmailOutboxItem` rows inside the business transaction for the employee, old project lead, and new project lead.
- [x] Resilient post-commit email dispatch catching transport failures (`Status = Failed`, `Attempts`, `LastError`) so email outages never fail or roll back reassignments.
- [x] Built `NotificationsController` (`/Notifications`) with unread feed, Mark as Read / Mark All as Read, Dev Email Outbox inspector tab, and live unread badge in `_NavbarPartial.cshtml`.

### Sub-Phase 4.4: Guided Reassignment Wizard & History Views
- [x] Built `ReassignmentsController` (`Index` and `Wizard`) and responsive views (`Views/Reassignments/Index.cshtml` and `Views/Reassignments/Wizard.cshtml`).
- [x] Guided Wizard displaying employee's current projects, operation selector, destination/role pickers, open tasks handling choice, pre-confirmation warnings, and live transaction summary.
- [x] Activated Project "Reassignments" tab (`#navs-reassignments`), Employee Profile Reassignment History card, Global Reassignment History ledger, and User Management deactivation resolution link.

### Sub-Phase 4.5: Testing & Quality Exit Gate
- [x] Added `ReassignmentAndAuditTests.cs` covering all validation rules, Manager vs Admin authority, forced-failure Atomicity tests across all 5 steps, parallel Concurrency tests, Timeline Reconstruction tests, Notification Outbox retry resilience, and XSS encoding.
- [x] Generated Phase 4 certification report (`docs/PHASE_REPORTS/PHASE_4_REPORT.md`).

---

## 6. Week 5 Detailed Task Breakdown (Progress Tracking, Milestones & Tasks)

### Sub-Phase 5.1: Database & Entities
- [x] EF Core migration `AddProgressTracking` creating `milestones`, `tasks` (with `[Timestamp] byte[] RowVersion`), and append-only `progress_updates` tables.
- [x] Indexes `IX_tasks_AssigneeId_Status`, `IX_tasks_ProjectId`, `IX_milestones_ProjectId`, `IX_progress_updates_ProjectId_CreatedAt`, `DeleteBehavior.Restrict`, and SQL trigger `TR_ProgressUpdates_PreventModification`.

### Sub-Phase 5.2: Progress Tracking Engine & Reassignment Task Hook
- [x] Implemented `IProgressTrackingService` and `ProgressTrackingService`.
- [x] Derived progress formula (`CalculateDerivedProgressPercent`): `Done Tasks ÷ Non-Cancelled Tasks` (falling back to `Completed Milestones ÷ Total Milestones` when no tasks exist, and `0%` when neither exist or all tasks are cancelled).
- [x] Automatic derived recalculation and `ProgressUpdate` logging (`IsAutomated = true`) whenever tasks or milestones change.
- [x] Completed Week 4's `IOpenTaskSource` hook via `DatabaseOpenTaskSource` (unassigning open tasks or keeping them assigned with `IsFlaggedFromReassignment = true`).

### Sub-Phase 5.3: Milestones, Tasks, My Tasks & Progress UI
- [x] Activated **Tasks & Milestones** tab (`#navs-tasks`) and **Progress Log** tab (`#navs-progress`) on `Views/Projects/Details.cshtml`.
- [x] Built `TasksController` (`/MyTasks` and `/Tasks/MyTasks`) grouping open tasks by due date (*Overdue*, *Due Today*, *Due Within 7 Days*, *Upcoming*) with instant status updates.
- [x] Populated the **Open Project Tasks** section on Employee Profiles (`Views/Employees/Details.cshtml`) and added task optimistic concurrency conflict page (`Views/Projects/TaskConcurrencyConflict.cshtml`).

### Sub-Phase 5.4: Testing & Quality Exit Gate
- [x] Added `ProgressTrackingAndTasksTests.cs` covering all derived percentage edge cases, milestone/task CRUD, employee own-task scope enforcement, incomplete deliverables completion warning, and real-task reassignment hooks.
- [x] Seeded milestones, tasks across all statuses, and progress updates in `DbInitializer.cs`.
- [x] Generated Phase 5 certification report (`docs/PHASE_REPORTS/PHASE_5_REPORT.md`).

---

## 7. Week 6 Detailed Task Breakdown (Dashboard, Workload & Reporting)

### Sub-Phase 6.1: Configuration & Centralized Risk Engine
- [x] Configured `AstraThresholdOptions` in `appsettings.json` (`AtRiskWindowDays = 14`, `AtRiskMinProgressPercent = 80`, `AtRiskBlockedOrOverdueTaskSharePercent = 30`, `AtRiskOnHoldDays = 14`, `OverAllocationMaxActiveProjects = 4`, `DisplayTimeZone = "Africa/Nairobi"`).
- [x] Implemented `IProjectHealthService` and `ProjectHealthService` evaluating **Overdue** and **At-Risk** rules consistently across the Dashboard, Project Directory, Project Details, and Reports.

### Sub-Phase 6.2: Role-Aware Dashboard & Workload View
- [x] Implemented `DashboardsController` and `Views/Dashboards/Index.cshtml`:
  - **Portfolio Dashboard (Admin, Manager, Viewer):** Clickable status tiles linking to pre-filtered `/Projects?status=...`, accessible status distribution chart, At-Risk & Overdue watchlist with rule tooltips, Recent Reassignments (last 10), and Recent Progress Updates (last 10).
  - **Personal Dashboard (Employee):** My Active Projects, My Open Tasks, and Due Soon / Overdue deliverables.
- [x] Implemented `WorkloadController` (`/Workload`, `RequireViewerRole`) and `Views/Workload/Index.cshtml` with active project counts, open task counts, capacity bar, department/over-allocated filters, sorting, and click-through to employee profiles.

### Sub-Phase 6.3: Reports Hub & Streaming Excel / PDF Exports
- [x] Implemented `IReportService`, `ReportService`, `IReportExportService`, `ReportExportService`, and `ReportsController` (`/Reports`, `RequireViewerRole`).
- [x] Delivered all 4 filterable reports with matching on-screen, Excel (`.xlsx`), and PDF (`.pdf`) exports:
  1. **Project Status Report** (`/Reports/ProjectStatus`)
  2. **Team Allocation Report** (`/Reports/TeamAllocation`)
  3. **Client–Project Report** (`/Reports/ClientProjects`)
  4. **Reassignment History Report** (`/Reports/ReassignmentHistory`)
- [x] Included report title, generation timestamp, operator name, applied filters, frozen header row, column widths, wrapped text, formula-injection sanitization (`'=`, `'+`, `'-`, `'@`), 10,000+ row streaming, and automatic `ReportExported` audit logging.

### Sub-Phase 6.4: Testing & Quality Exit Gate
- [x] Added `DashboardWorkloadAndReportsTests.cs` covering all At-Risk/Overdue boundary conditions, role-aware dashboard accuracy, Export-Equals-Screen verification for `.xlsx` and `.pdf`, 10,500-row streaming performance, formula-injection sanitization, and `ReportExported` audit entries.
- [x] Generated Phase 6 certification report (`docs/PHASE_REPORTS/PHASE_6_REPORT.md`).





