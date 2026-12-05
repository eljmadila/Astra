# DAYSTAR UNIVERSITY — STUDENT'S ATTACHMENT LOG-BOOK (ACS 300)

**SCHOOL OF SCIENCE, ENGINEERING AND HEALTH**  
**DEPARTMENT OF COMPUTER SCIENCE**  
**COURSE:** BSc. Applied Computer Science (ACS 300)  
**DURATION:** 12 Weeks  

---

## STUDENT'S PERSONAL INFORMATION (Page 3–4)

* **Name of Student (Surname first):** Madila, Elyamine
* **Registration No. of the Student:** *[Enter Registration Number]*
* **Faculty:** School of Science, Engineering and Health
* **Course of Study:** BSc. Applied Computer Science (ACS 300)
* **Stage / Year of Study:** Year 3 / Year 4 (Industrial Attachment — ACS 300)
* **Name and Address of Company / Establishment Attached:**  
  Attain Enterprise Solutions (Software Engineering & Digital Transformation Division)  
  P.O. Box 44400-00100, Nairobi, Kenya
* **Name of Industry-Based Supervisor:** Paul *(Project Stakeholder & Lead Engineering Supervisor)*
* **Designation:** Senior Software Engineering Manager / Product Owner
* **Telephone Contact / Mobile:** *[Enter Phone Number]*
* **Duration:**
  * **From:** October 19, 2026
  * **To:** January 8, 2027

---

## STUDENT'S WEEKLY PROGRESS CHART (Page 4)

| Week | Period | Department / Section | Core Milestone / Module Covered | Status |
|:---:|---|---|---|:---:|
| **Week 1** | Oct 19 – Oct 23, 2026 | Software Engineering & Security | Foundation, Authentication, RBAC, User Management & Immutable Audit Log | ✅ Completed |
| **Week 2** | Oct 26 – Oct 30, 2026 | Enterprise Portfolio Engineering | Clients, Projects, Project Roles, Optimistic Concurrency & Query Scoping | ✅ Completed |
| **Week 3** | Nov 2 – Nov 6, 2026 | Resource & Staffing Systems | Project Team Assignments, Filtered Unique Index, Point-in-Time Roster & Employee Profiles | ✅ Completed |
| **Week 4** | Nov 9 – Nov 13, 2026 | Governance & Mobility Systems | Atomic Reassignment Workflow, Notification Outbox, Transfer History & Audit Completion | ✅ Completed |
| **Week 5** | Nov 16 – Nov 20, 2026 | Delivery & Execution Tracking | Milestones, Tasks, Manual vs. Derived Progress Engine, Append-Only Progress Log & My Tasks | ✅ Completed |
| **Week 6** | Nov 23 – Nov 27, 2026 | Executive Intelligence & Analytics | Role-Aware Dashboard, At-Risk Engine, Staff Workload View & 4 Reports with Excel/PDF Exports | ✅ Completed |

---

# WEEK ONE: Foundation, Login and Users (Pages 5–7)

| DAY | DESCRIPTION OF WORK DONE | NEW SKILLS LEARNT |
|---|---|---|
| **Mon.** | Attended attachment induction and project briefing for the **Astra Project Management & Team Allocation Governance Portal**. Analyzed the master specification (`docs/project.md`), established the 7-week build plan (`docs/PLAN.md`), and initialized the Git repository with `.gitignore`, `.editorconfig` (strict C# nullable reference types and analyzer rules), `Dockerfile`, and `docker-compose.yml` (ASP.NET Core + SQL Server). | Learned how to translate business briefs into technical architecture specifications (`ARCHITECTURE.md`), decision logs (`DECISIONS.md`), and multi-container Docker Compose configurations. |
| **Tue.** | Configured Entity Framework Core with SQL Server (`ApplicationDbContext`) and customized ASP.NET Core Identity with integer primary keys (`ApplicationUser`, `ApplicationRole`). Created and applied the initial code-first migration (`InitialIdentityAndAudit`) provisioning `users`, `roles`, `audit_logs`, `notifications`, and `email_outbox`. Deployed a SQL Server trigger (`TR_AuditLogs_PreventModification`) to block `UPDATE` and `DELETE` on `audit_logs`. | Learned EF Core Fluent API modeling, Identity schema customization, and enforcing database-tier append-only immutability using SQL Server triggers. |
| **Wed.** | Implemented the authentication engine in `AuthController.cs`: email/password login with secure cookies (`HttpOnly`, `SameSite=Lax`, sliding expiry), account lockout after 5 failed attempts for 15 minutes, 12-character password policy, forced password change on first login (`MustChangePassword`), single-use password reset tokens via `IEmailSender`, and open-redirect protection on `returnUrl`. | Learned secure session management in ASP.NET Core Identity, brute-force lockout rules, preventing user enumeration, and mitigating Open Redirect vulnerabilities. |
| **Thur.** | Configured the zero-trust authorization pipeline in `Program.cs` with a deny-by-default `FallbackPolicy` and role policies (`Admin`, `Manager`, `Employee`, `Viewer`). Configured `SecurityStampValidatorOptions.ValidationInterval = TimeSpan.Zero` for instant session revocation upon role change or deactivation. Built Admin User Management (`UsersController.cs`) with search, filter, create, role edit, and soft deactivation (`IsActive = false`, blocking deactivation of the last active Admin). | Learned how ASP.NET Core's Security Stamp Validator revokes active sessions immediately on account deactivation and why soft deactivation is used instead of hard deletes to preserve audit history. |
| **Fri.** | Implemented `AuditSaveChangesInterceptor` and `AuditService` to capture before/after JSON diffs (with secrets redacted) for all user and authentication events. Built the Admin Audit Log viewer (`/AuditLogs`) with filters and CSV export, integrated the Sneat Bootstrap 5 role-aware layout (`_VerticalMenu.cshtml`), and certified Phase 1 (`PHASE_1_REPORT.md`). | Mastered EF Core `SaveChangesInterceptor` to record entity mutations atomically within the same database transaction and configured security headers (HSTS, CSP, `X-Frame-Options: DENY`). |

### TRAINEE'S WEEKLY REPORT — WEEK ONE (Page 6)
During Week 1 of my attachment, I built the architectural foundation, authentication engine, role-based access control, user management, and immutable audit logging for the **Astra** portal. I configured Docker Compose with SQL Server, created the initial EF Core migration (`InitialIdentityAndAudit`), and enforced database-level audit immutability via the `TR_AuditLogs_PreventModification` SQL trigger. I implemented cookie authentication with a 12-character password policy, 5-attempt lockout protection, forced first-login password rotation, and zero-interval security stamp validation so deactivating a user or changing their role takes effect on the very next request. Finally, I delivered the Admin User Management module and the `/AuditLogs` viewer with automatic before/after JSON diff capture.

* **DATE:** October 23, 2026  
* **SIGNATURE:** *Elyamine Madila*

### FOR THE USE BY THE INDUSTRIAL SUPERVISOR ONLY (Page 7)
* **General comments on the student's progress:**  
  *____________________*
* **NAME OF THE SUPERVISOR:** Paul
* **DEPARTMENT / UNIT:** Software Engineering & Project Delivery
* **DATE:** October 23, 2026  
* **SIGNATURE:** *____________________*

---

# WEEK TWO: Clients and Projects (Pages 8–10)

| DAY | DESCRIPTION OF WORK DONE | NEW SKILLS LEARNT |
|---|---|---|
| **Mon.** | Designed and applied EF Core migration `AddClientsAndProjects` creating `clients`, `projects`, `project_clients` (many-to-many join), and `project_roles` (lookup table seeded with *Lead, Developer, Analyst, Designer, Tester, Support, Other*). Added SQL `CHECK` constraints (`PlannedEndDate >= StartDate`, `ActualEndDate >= StartDate`, `ProgressPercent BETWEEN 0 AND 100`), unique indexes, `RowVersion` concurrency tokens, and `DeleteBehavior.Restrict`. | Learned how to enforce relational integrity at the database level using SQL `CHECK` constraints, unique indexes, `DeleteBehavior.Restrict`, and SQL Server `rowversion` concurrency tokens. |
| **Tue.** | Built the Client Management module (`ClientsController.cs`) and Admin Project Roles lookup (`ProjectRolesController.cs`). Implemented client search, active/inactive filtering, pagination, case-insensitive duplicate name protection, client detail portfolio pages, and the **Deactivate-Instead-of-Delete** policy when a client is linked to any project. | Learned how to prevent orphaned project records by automatically converting delete requests into soft deactivations (`IsActive = false`) when foreign-key associations exist. |
| **Wed.** | Built Project Management (`ProjectsController.cs`) and `ProjectCodeGenerator` (`PRJ-YYYY-###` auto-suggested sequential codes, editable only by Admin). Implemented multi-client linking, lead eligibility checks (active Manager or Admin), project ownership rules (Managers can edit/archive only projects they lead), completion rules (setting 100% progress and requiring `ActualEndDate`), and clearing `ActualEndDate` with audit logging when reopening a Completed project. | Learned how to implement resource-based ownership rules (`LeadId == CurrentUserId`) and state-transition validations acrossViewModels, services, and database constraints. |
| **Thur.** | Built optimistic concurrency conflict resolution (`ConcurrencyConflict.cshtml`) catching `DbUpdateConcurrencyException` and displaying a side-by-side comparison of current database values vs. submitted form values. Implemented `ProjectScopingService` for IDOR defense (returning HTTP 404 for unassigned projects to Employees and HTTP 403 for forbidden edits) and derived `IsOverdue` calculation. | Learned how EF Core `[Timestamp]` / `rowversion` prevents lost updates and why returning HTTP 404 instead of 403 for unauthorized resources prevents IDOR enumeration attacks. |
| **Fri.** | Created the `tests/Astra.Tests` xUnit test project with 20 automated unit, authorization, IDOR, concurrency, XSS, and performance tests. Verified that querying 1,000+ seeded projects with eager loading (`.Include`) executes in under 80ms (budget < 500ms) with zero N+1 queries. Produced `PHASE_2_REPORT.md`. | Learned how to write xUnit tests for authorization matrices, optimistic concurrency collisions, HTML encoding against XSS, and 1,000+ row query performance benchmarks. |

### TRAINEE'S WEEKLY REPORT — WEEK TWO (Page 10)
During Week 2, I delivered the Clients, Projects, and Project Roles management subsystems (Phase 2 Milestone). I created the `AddClientsAndProjects` migration with SQL `CHECK` constraints, unique indexes, `DeleteBehavior.Restrict`, and `RowVersion` concurrency tokens. For Client Management, I built search, filtering, case-insensitive duplicate detection, and the deactivate-instead-of-delete safeguard for linked clients. For Project Management, I implemented `PRJ-YYYY-###` sequential code generation, lead eligibility validation, derived Overdue badges, soft archiving, URL-persisted multi-filter search, and a side-by-side optimistic concurrency conflict page (`ConcurrencyConflict.cshtml`). All 20 automated xUnit tests—including IDOR 404 verification and a <80ms performance benchmark on 1,000+ projects—passed.

* **DATE:** October 30, 2026  
* **SIGNATURE:** *Elyamine Madila*

### FOR THE USE BY THE INDUSTRIAL SUPERVISOR ONLY (Page 10)
* **General comments on the student's progress:**  
  *____________________*
* **NAME OF THE SUPERVISOR:** Paul
* **DEPARTMENT / UNIT:** Software Engineering & Project Delivery
* **DATE:** October 30, 2026  
* **SIGNATURE:** *____________________*

---

# WEEK THREE: Team Assignment and Employee Profiles (Pages 11–14)

| DAY | DESCRIPTION OF WORK DONE | NEW SKILLS LEARNT |
|---|---|---|
| **Mon.** | Modeled the `ProjectAssignment` entity (`project_assignments` table) and created EF Core migration `AddProjectAssignments`. Configured a SQL Server filtered unique index on `(ProjectId, UserId) WHERE [EndDate] IS NULL` (`IX_project_assignments_ProjectId_UserId_Active`), a `CHECK` constraint (`[EndDate] IS NULL OR [EndDate] >= [StartDate]`), a covering index on `(UserId, EndDate)`, and `DeleteBehavior.Restrict` on all foreign keys so assignments can never be hard-deleted. | Learned how SQL Server filtered unique indexes (`WHERE [EndDate] IS NULL`) enforce at most one active assignment per employee per project while allowing multiple historical closed rows when an employee is removed and later re-added. |
| **Tue.** | Built `TeamAssignmentService` (`ITeamAssignmentService`) implementing point-in-time roster queries `GetTeamOnAsync(projectId, date)` using the rule `StartDate <= D && (EndDate == null || EndDate > D)`. Implemented batch assignment of one or more active employees with roles and start dates, soft removal (setting `EndDate` and optional `RemovalReason` with audit logging), and role-on-project updates. | Learned temporal database query design for point-in-time roster reconstruction and how to test boundary dates (start day, end day, and same-day start and end). |
| **Wed.** | Implemented project lead team synchronization and governance rules: automatically adding the Project Lead to the team with the `Lead` role upon project creation; logging lead changes (`LeadChanged`) with an explicit option (`KeepPreviousLeadOnTeam`) to retain or close the previous lead's membership; blocking removal of the current Project Lead from the team until a new lead is chosen; and blocking assignments to Completed, Cancelled, or Archived projects (unless overridden by an Admin with a documented reason). | Learned how to enforce cross-entity domain invariants between Project leadership and Team Assignments and how to implement auditable administrative overrides. |
| **Thur.** | Activated the "Team Staffing" tab on `Views/Projects/Details.cshtml` with the current team table, a toggle to view past members (`ShowPastMembers`), a point-in-time date selector ("Roster on Date"), a multi-employee assignment modal, and a removal confirmation modal. Built `EmployeesController` and `Views/Employees/` (`Index.cshtml` and `Details.cshtml`) for the Staff Directory and Employee Profiles (displaying current projects, past projects, inactive status badges, and an Open Tasks empty state). | Learned how to build multi-row dynamic assignment forms in Razor/Bootstrap 5 and enforce strict IDOR scoping (`CanUserViewEmployeeProfile`) so Employees can view only their own profile (returning HTTP 404 for others). |
| **Fri.** | Updated `UsersController.ToggleStatus` to block deactivating a user who leads active projects or holds active team assignments, displaying a clear list of projects that must be resolved first. Expanded `DbInitializer.cs` with current and historical team assignments and a deactivated employee with preserved history. Added comprehensive Week 3 xUnit tests (`TeamAssignmentAndProfileTests.cs`) covering point-in-time boundaries, duplicate rejection, soft removal/re-addition, IDOR rules, and deactivation blockers, and generated `PHASE_3_REPORT.md`. | Learned how to implement pre-deactivation dependency checks across modules and verify via automated tests that no hard-delete paths exist for historical assignment records. |

### TRAINEE'S WEEKLY REPORT — WEEK THREE (Page 13–14)
During Week 3, I implemented the Team Assignment and Employee Profiles module (Phase 3 Milestone). On the database layer, I created the `project_assignments` table with a filtered unique index (`WHERE [EndDate] IS NULL`) and a date `CHECK` constraint (`EndDate >= StartDate`), ensuring no employee can hold two active assignments on the same project while preserving historical memberships forever when an employee is removed and later re-added. I built `TeamAssignmentService` to support assigning one or more active employees at once, soft-removing members with an effective end date and audit entry, synchronizing the Project Lead as a team member with the `Lead` role, blocking removal of the current lead, and executing point-in-time roster queries (`GetTeamOnAsync`). On the UI, I activated the Project "Team Staffing" tab, built the Staff Directory and Employee Profile views (`/Employees`) with strict IDOR protection (Employees see only their own profile and assigned projects, receiving 404 for others), updated user deactivation to block deactivating users with active assignments or led projects, and verified all requirements with automated xUnit tests.

* **DATE:** November 6, 2026  
* **SIGNATURE:** *Elyamine Madila*

### FOR THE USE BY THE INDUSTRIAL SUPERVISOR ONLY (Page 14)
* **General comments on the student's progress:**  
  *____________________*
* **NAME OF THE SUPERVISOR:** Paul
* **DEPARTMENT / UNIT:** Software Engineering & Project Delivery
* **DATE:** November 6, 2026  
* **SIGNATURE:** *____________________*

---

# WEEK FOUR: Reassignment Workflow and Audit Log (Pages 15–17)

| DAY | DESCRIPTION OF WORK DONE | NEW SKILLS LEARNT |
|---|---|---|
| **Mon.** | Modeled the append-only `Reassignment` entity (`reassignments` table) and `TasksHandlingMode` (`Unassigned` / `Kept`), added a `RowVersion` concurrency token to `project_assignments`, and created EF Core migration `AddReassignments`. Configured SQL `CHECK` constraints (`CK_reassignments_from_or_to` and `CK_reassignments_from_ne_to`), composite index `IX_reassignments_UserId_EffectiveDate`, `DeleteBehavior.Restrict`, and a SQL Server trigger (`TR_Reassignments_PreventModification`) blocking `UPDATE` and `DELETE` on `reassignments`. | Learned how to enforce append-only ledger invariants using composite SQL `CHECK` constraints (`FromProjectId IS NOT NULL OR ToProjectId IS NOT NULL` and `FromProjectId <> ToProjectId`) and database triggers. |
| **Tue.** | Built `ReassignmentService` (`IReassignmentService`) as the single controlled engine handling all three staffing movements: **Move** (`A -> B`), **Add** (`null -> B`), and **Remove** (`A -> null`). Implemented atomic transaction execution (closing the old assignment, opening the new assignment, inserting the `Reassignment` record, writing the before/after `AuditLog` entry, and staging notifications) with per-employee concurrency locking and `IOpenTaskSource` task handling hooks. | Learned how to coordinate multi-entity ACID transactions in EF Core with fault-injection hooks (`OnStepHook`) and `SemaphoreSlim` per-entity concurrency gates to prevent race conditions during simultaneous moves. |
| **Wed.** | Implemented server-side reassignment validation and authority rules: requiring a minimum 10-character reason; enforcing that Managers can only move employees out of and into projects they lead (requiring Admin authority to move someone out of another Manager's project); blocking reassignment of a source project's Lead until a new Lead is chosen; enforcing configurable backdating limits (up to 30 days for Managers, unlimited for Admin) while allowing future-dated moves; and building `ReconstructEmployeeTimelineAsync` to rebuild assignment history from the reassignment ledger. | Learned how to implement resource-based cross-project authority enforcement (`fromProject.LeadId == callerId && toProject.LeadId == callerId`) and event-sourced timeline reconstruction from append-only movement logs. |
| **Thur.** | Built `NotificationService` (`INotificationService`) and `NotificationsController` (`/Notifications`) using the Transactional Outbox pattern (`notifications` and `email_outbox`). Configured in-app and email alerts for the reassigned employee, old project lead, and new project lead, ensuring SMTP failures are caught and recorded in `email_outbox` (`Status = Failed`, `Attempts`, `LastError`) with manual/automatic retry so email failures never roll back a reassignment. Wired the live unread notification badge and dropdown in `_NavbarPartial.cshtml`. | Learned the Transactional Outbox pattern for decoupling external email delivery from database transactions, ensuring high availability and retry resilience when an SMTP server is unreachable. |
| **Fri.** | Built `ReassignmentsController` and the Guided Reassignment Wizard (`/Reassignments/Wizard`) with live transaction summary, dynamic warnings (lead block, backdating limit, open tasks count, closed-project Admin override), and entry points from the Sidebar, Project Team tab, Employee Profile, and User Management deactivation flow. Activated the Project "Reassignments" tab (`#navs-reassignments`), the Employee Profile mobility timeline, and the Global Reassignment History ledger (`/Reassignments`). Wrote 10 new xUnit tests in `ReassignmentAndAuditTests.cs` (including Atomicity fault-injection tests, Concurrency parallel-move tests, and Timeline Reconstruction tests) and generated `PHASE_4_REPORT.md`. | Learned how to build guided multi-step workflow wizards in ASP.NET Core MVC and write automated atomicity, parallel concurrency, and event-log reconstruction tests in xUnit. |

### TRAINEE'S WEEKLY REPORT — WEEK FOUR (Page 16–17)
During Week 4, I implemented the core Reassignment Workflow, Transactional Notification Outbox, and Immutable Reassignment History (Phase 4 Milestone). I created the `AddReassignments` migration with SQL `CHECK` constraints ensuring at least one project (`From` or `To`) is present and `From <> To`, alongside the `TR_Reassignments_PreventModification` trigger so reassignment records can never be updated or deleted. I engineered `ReassignmentService` to execute all **Move**, **Add**, and **Remove** operations inside a single atomic transaction that validates authority (Managers may only move out of and into projects they lead; moving from another Manager's project requires Admin), blocks moving a Project Lead, enforces the 30-day Manager backdating limit, handles open tasks via `IOpenTaskSource`, closes/opens `project_assignments`, appends to `reassignments`, writes a structured before/after `AuditLog` entry, and stages notifications. I also implemented `NotificationService` with the dev Email Outbox inspector (`/Notifications?tab=outbox`), the Guided Reassignment Wizard (`/Reassignments/Wizard`), per-project and per-employee reassignment timelines, and the Global Transfer History ledger (`/Reassignments`). All 37 automated xUnit tests—including forced-failure atomicity tests at all 5 steps, parallel concurrency tests, and timeline reconstruction verification—passed with zero errors.

* **DATE:** November 13, 2026  
* **SIGNATURE:** *Elyamine Madila*

### FOR THE USE BY THE INDUSTRIAL SUPERVISOR ONLY (Page 17)
* **General comments on the student's progress:**  
  *____________________*
* **NAME OF THE SUPERVISOR:** Paul
* **DEPARTMENT / UNIT:** Software Engineering & Project Delivery
* **DATE:** November 13, 2026  
* **SIGNATURE:** *____________________*

---

# WEEK FIVE: Progress Tracking, Milestones and Tasks (Pages 18–20)

| DAY | DESCRIPTION OF WORK DONE | NEW SKILLS LEARNT |
|---|---|---|
| **Mon.** | Modeled the `Milestone`, `ProjectTask` (with `[Timestamp] byte[] RowVersion` and `IsFlaggedFromReassignment`), and append-only `ProgressUpdate` entities (`ProgressTrackingEntities.cs`). Created EF Core migration `AddProgressTracking` provisioning `milestones`, `tasks`, and `progress_updates` with composite index `IX_tasks_AssigneeId_Status`, `IX_tasks_ProjectId`, `IX_milestones_ProjectId`, `DeleteBehavior.Restrict`, and SQL trigger `TR_ProgressUpdates_PreventModification` denying `UPDATE` and `DELETE` on `progress_updates`. | Learned how to model hierarchical project execution deliverables (`milestones` and `tasks`) alongside append-only progress timelines and concurrency tokens in EF Core. |
| **Tue.** | Built `ProgressTrackingService` (`IProgressTrackingService`) implementing Milestone CRUD (create, edit, mark done/not done with `CompletedOn` date, up/down reordering, delete) and the **Derived vs. Manual Progress Calculation Engine** (`CalculateDerivedProgressPercent`: `Done Tasks ÷ Non-Cancelled Tasks`, falling back to `Completed Milestones ÷ Total Milestones` when no tasks exist, and `0%` when neither exist or all tasks are cancelled). | Learned deterministic percentage derivation algorithms with `MidpointRounding.AwayFromZero` and automatic event-driven progress recalculation whenever underlying deliverables change. |
| **Wed.** | Implemented Task management in `ProgressTrackingService`: creating, editing, and cancelling tasks (`ToDo`, `InProgress`, `Blocked`, `Done`, `Cancelled`), enforcing that task assignees must be active project team members, blocking cross-project task moves, detecting concurrent task edits via `RowVersion` (`TaskConcurrencyConflict.cshtml`), and enforcing strict Employee task scope (Employees can update the status of **only their own assigned tasks**). Completed Week 4's `IOpenTaskSource` hook via `DatabaseOpenTaskSource`. | Learned how to enforce fine-grained field-level authorization (allowing Employees to mutate only `Status` on tasks where `AssigneeId == CurrentUserId` while restricting full task CRUD to the Project Lead and Admin). |
| **Thur.** | Activated the **Tasks & Milestones** tab (`#navs-tasks`) and **Progress Log** tab (`#navs-progress`) on `Views/Projects/Details.cshtml` with overdue badges, task status/assignee/overdue filtering and sorting, mode switching (`Manual` <-> `Derived`) with explanatory tooltips, append-only progress timeline, and the incomplete tasks/milestones confirmation prompt when marking a project `Completed`. Built `TasksController` and `Views/Tasks/MyTasks.cshtml` (`/MyTasks`) grouping open tasks by due date bucket (*Overdue*, *Due Today*, *Due Within 7 Days*, *Upcoming*) and populated the **Open Project Tasks** section on Employee Profiles. | Learned how to design bucketed personal work queues (`MyTasks.cshtml`) and progressive-enhancement confirmation warnings for incomplete project deliverables. |
| **Fri.** | Expanded `DbInitializer.cs` to seed milestones, tasks across all statuses (including overdue and blocked items), and progress update logs across both Manual (`PRJ-2026-001`) and Derived (`PRJ-2026-002`) projects. Created `ProgressTrackingAndTasksTests.cs` testing all derived percentage edge cases, milestone/task CRUD, Employee own-task authorization boundaries, completion confirmation warnings, and real-task reassignment hooks (`Unassigned` vs `Kept` and flagged). Generated `PHASE_5_REPORT.md`. | Learned how to write integration tests verifying real database interaction between the Reassignment workflow and open task unassignment/flagging hooks. |

### TRAINEE'S WEEKLY REPORT — WEEK FIVE (Page 19–20)
During Week 5, I delivered the Progress Tracking, Milestones, and Tasks subsystem (Phase 5 Milestone). I created the `AddProgressTracking` migration provisioning `milestones`, `tasks` (with `RowVersion` concurrency tokens), and `progress_updates` (protected by the `TR_ProgressUpdates_PreventModification` append-only trigger). I built `ProgressTrackingService` to manage milestones (create, edit, complete, reorder, delete), tasks (create, edit, cancel, status updates with active-team-member assignee validation), and dual progress calculation modes (**Manual** with mandatory 3–1000 character notes, and **Derived** automatically computing `Done Tasks ÷ Non-Cancelled Tasks` with milestone fallback). I also completed the Week 4 `DatabaseOpenTaskSource` reassignment hook so open tasks are automatically unassigned or kept and flagged when an employee is reassigned off a project, activated the Project **Tasks & Milestones** and **Progress Log** tabs, populated the Employee Profile **Open Project Tasks** table, and built the **My Tasks** (`/MyTasks`) personal work queue grouped by due date. All 45 automated xUnit tests passed.

* **DATE:** November 20, 2026  
* **SIGNATURE:** *Elyamine Madila*

### FOR THE USE BY THE INDUSTRIAL SUPERVISOR ONLY (Page 20)
* **General comments on the student's progress:**  
  *____________________*
* **NAME OF THE SUPERVISOR:** Paul
* **DEPARTMENT / UNIT:** Software Engineering & Project Delivery
* **DATE:** November 20, 2026  
* **SIGNATURE:** *____________________*

---

# WEEK SIX: Dashboard, Workload and Reports (Pages 21–23)

| DAY | DESCRIPTION OF WORK DONE | NEW SKILLS LEARNT |
|---|---|---|
| **Mon.** | Configured `AstraThresholdOptions` in `appsettings.json` (`AtRiskWindowDays = 14`, `AtRiskMinProgressPercent = 80`, `AtRiskBlockedOrOverdueTaskSharePercent = 30`, `AtRiskOnHoldDays = 14`, `OverAllocationMaxActiveProjects = 4`, `DisplayTimeZone = "Africa/Nairobi"`). Built `ProjectHealthService` (`IProjectHealthService`) as the single centralized domain service evaluating **Overdue** and **At-Risk** project flags and display time zone conversions, and surfaced **At-Risk** badges with plain-language rule tooltips on the Project List and Project Details pages. | Learned how to bind strongly-typed configuration options (`IOptions<AstraThresholdOptions>`) in ASP.NET Core to eliminate magic numbers and centralize multi-factor risk evaluation logic. |
| **Tue.** | Built the role-aware `DashboardsController` and `Views/Dashboards/Index.cshtml`. For `Admin`, `Manager`, and `Viewer`, delivered the **Portfolio Health Dashboard** featuring clickable status breakdown tiles (each linking to `/Projects?status=...`), an accessible status distribution chart, the At-Risk & Overdue Projects watchlist, Recent Reassignments (last 10), and Recent Progress Updates (last 10). For `Employee`, delivered the **Personal Workspace Dashboard** showing *My Active Projects*, *My Open Tasks*, and *Due Soon & Overdue Tasks*. | Learned how to optimize dashboard aggregation queries using eager-loaded single-pass projections (avoiding N+1 database queries) and build accessible WCAG-compliant visual distribution bars. |
| **Wed.** | Built `WorkloadController` (`/Workload`, protected by `RequireViewerRole` for Admin, Manager, and Viewer) and `Views/Workload/Index.cshtml`. Implemented the Employee Allocation Matrix displaying each active employee's active project count, project code badges, open/overdue/blocked task counts, visual capacity progress bar, department and over-allocation filters, multi-column sorting, and over-allocation highlighting (`> 4` active projects) with click-through to Employee Profiles. | Learned how to design resource capacity and workload balancing views that aggregate multi-project staffing and task metrics in memory from batched queries. |
| **Thur.** | Built `ReportService` (`IReportService`), `ReportExportService` (`IReportExportService`), `ReportsController` (`/Reports`), and the 5 Razor views for the **Reports Hub** and 4 filterable reports: (1) **Project Status Report**, (2) **Team Allocation Report**, (3) **Client–Project Report**, and (4) **Reassignment History Report**. Implemented streaming OpenXML Excel (`.xlsx`) and PDF 1.4 (`.pdf`) generation with metadata headers (title, generation timestamp, operator, applied filters), frozen header panes, custom column widths, wrapped text, spreadsheet formula-injection sanitization (`'=`, `'+`, `'-`, `'@`), and `ReportExported` audit logging. | Learned OpenXML SpreadsheetML (`.xlsx`) zip packaging (`xl/worksheets/sheet1.xml`, `xl/styles.xml`, frozen panes), PDF 1.4 stream generation, and mitigating CSV/Excel formula injection attacks. |
| **Fri.** | Updated `DbInitializer.cs` to demonstrate an over-allocated employee (`Alex Rivera` on 5 active projects) and added LocalDB-to-InMemory automatic fallback in `Program.cs`. Created `DashboardWorkloadAndReportsTests.cs` verifying every At-Risk and Overdue threshold boundary, role-aware dashboard numbers, **Export-Equals-Screen** parity for `.xlsx` and `.pdf` across all 4 reports, 10,500-row streaming performance, formula-injection sanitization, and export audit logging. Generated `PHASE_6_REPORT.md`. | Learned how to parse and assert against generated `.xlsx` OpenXML archives (`XDocument`) and `.pdf` byte streams in xUnit tests to prove that exported numbers equal on-screen figures. |

### TRAINEE'S WEEKLY REPORT — WEEK SIX (Page 22–23)
During Week 6, I delivered the Executive Dashboard, Staff Workload View, and Reports & Exports Hub (Phase 6 Milestone). I externalized all health and capacity thresholds into `appsettings.json` (`AstraThresholdOptions`) and built `ProjectHealthService` to compute **Overdue** and **At-Risk** project diagnostics consistently across the Project List, Project Details, Dashboard, and Reports. I implemented a role-aware Dashboard (`/Dashboards`) presenting portfolio status tiles, accessible charts, the At-Risk/Overdue watchlist, and the last 10 reassignments and progress updates for management, while presenting a personal project and task workspace for Employees. I built the Workload View (`/Workload`) highlighting staff assigned to more than 4 active projects, and delivered the Reports Hub (`/Reports`) featuring four filterable reports (**Project Status**, **Team Allocation**, **Client–Project**, and **Reassignment History**) with streaming Excel (`.xlsx`) and PDF (`.pdf`) exports, spreadsheet formula-injection protection, and automatic audit logging (`ReportExported`). All 49 automated xUnit tests passed.

* **DATE:** November 27, 2026  
* **SIGNATURE:** *Elyamine Madila*

### FOR THE USE BY THE INDUSTRIAL SUPERVISOR ONLY (Page 23)
* **General comments on the student's progress:**  
  *____________________*
* **NAME OF THE SUPERVISOR:** Paul
* **DEPARTMENT / UNIT:** Software Engineering & Project Delivery
* **DATE:** November 27, 2026  
* **SIGNATURE:** *____________________*

---

# WEEK SEVEN: Testing, Hardening, Branding and Handover (Pages 24–26)

| DAY | DESCRIPTION OF WORK DONE | NEW SKILLS LEARNT |
|---|---|---|
| **Mon.** | Connected Astra Core to the live local **SQL Server Express** instance (`localhost\SQLEXPRESS`, database `AstraDb`), verified all EF Core migrations, SQL tamper-prevention triggers, and seed data, and resolved Windows file-lock issues during `dotnet watch` hot reload. Designed and integrated the custom **Sovereign Prism & North Star** vector brand mark, **`ASTRA CORE — GOVERNANCE PORTAL`** gradient typography lockup (`_Macros.cshtml`, `demo.css`), and matching SVG favicon. | Learned how to troubleshoot Windows MSBuild process locks (`MSB3027`), configure SQL Server Express connections, and build scalable inline SVG + CSS gradient brand lockups. |
| **Tue.** | Implemented real profile photo upload/removal backed by the `user_avatars` SQL table (`AccountController.Avatar`, `UploadAvatar`, `RemoveAvatar`), removed the unused `AccountSettingsConnections` page, localized Account Settings for **Kenya** (default `+254`, `KES`, `Africa/Nairobi`), 7 additional African countries, and 4 international hubs with auto-synced dial codes, and wired live database profile updates (`AccountController.UpdateProfile`) with `ProfileUpdated` audit logging. Replaced static time-zone text on the Executive Dashboard with the live formatted current date. | Learned magic-byte image signature validation (JPG/PNG/WebP), safe binary storage in SQL Server (`varbinary(max)`), and regional UI localization with progressive vanilla JS. |
| **Wed.** | Installed and configured **Mailpit** natively on Windows (`localhost:1025` SMTP, `http://localhost:8025` web inbox) without Docker to validate live SMTP delivery and `email_outbox` retries via `SmtpEmailSender` and `EmailOutboxRetryWorker`. Built `EmailTemplateBuilder` to render clean, responsive, HTML-encoded executive email cards across all three outbound flows (Staffing Reassignments, Password Resets, and Account Onboarding). | Learned how to run local SMTP capture servers natively on Windows, diagnose `SmtpClient` outbox retry failures, and author cross-client table-based HTML email templates with XSS encoding. |
| **Thur.** | Executed the Week 7 security hardening and dead-code cleanup pass: upgraded transitive `System.Security.Cryptography.Pkcs` to `10.0.15` (clearing `NU1902`/`NU1903` for **0 NuGet vulnerabilities**), added `Content-Security-Policy`, `X-Correlation-ID` propagation into Serilog `LogContext`, per-IP `AuthRateLimit` rate limiting on `POST /Auth/Login` and `POST /Auth/ForgotPassword`, `/health` liveness endpoint, environment-aware Production seed isolation (`seedDemoData: false`), and removed all 8 unused Sneat starter template controllers and view folders. | Learned ASP.NET Core `AddRateLimiter` fixed-window policies, `Content-Security-Policy` tuning, health check endpoints, and systematic attack-surface reduction. |
| **Fri.** | Authored `Week7HardeningAndE2ETests.cs` testing template removal, Role × Route authorization policies, CSRF/rate-limiting invariants, email template XSS encoding, Production seed isolation, and a full end-to-end governance lifecycle smoke test (Client → Project → Assign → Reassign → Milestones/Tasks → Derived Progress → Health → Excel/PDF Exports → Audit Logs), bringing the suite to **59/59 passing xUnit tests** with **0 build warnings**. Generated `db/schema.sql`, `CHANGELOG.md`, `docs/TECHNICAL_SETUP.md`, `docs/USER_GUIDE.md`, `docs/PHASE_REPORTS/PHASE_7_REPORT.md`, updated `README.md`, `docs/SECURITY.md`, and `docs/DECISIONS.md`, and tagged release **`v1.0.0`** on GitHub. | Learned end-to-end release engineering: reflection-based authorization matrix testing, idempotent SQL DDL script generation, handover documentation, and semantic release tagging (`v1.0.0`). |

### TRAINEE'S WEEKLY REPORT — WEEK SEVEN (Page 25–26)
During Week 7, I completed final testing, security hardening, visual branding, dead-code removal, and handover packaging for **Astra Core v1.0.0** (Phase 7 Milestone). I connected the portal to SQL Server Express (`AstraDb`) and native Windows Mailpit (`localhost:1025`), designed and integrated the **ASTRA CORE — GOVERNANCE PORTAL** vector logo lockup and executive HTML email templates (`EmailTemplateBuilder`), localized Account Settings for Kenya and Africa with real SQL Server profile and avatar persistence, and added the live date header to the Dashboard. For production readiness, I eliminated both NuGet security advisories (`System.Security.Cryptography.Pkcs` `10.0.15`), added `Content-Security-Policy`, `X-Correlation-ID` logging, per-IP login rate limiting, a `/health` endpoint, and Production demo-seed guards, and removed all 8 unused starter template modules. Finally, I expanded the automated test suite to **59/59 passing xUnit tests** with **0 warnings**, produced the complete handover documentation (`TECHNICAL_SETUP.md`, `USER_GUIDE.md`, `SECURITY.md`, `PHASE_7_REPORT.md`, `db/schema.sql`, `CHANGELOG.md`), and tagged **`v1.0.0`** on GitHub.

* **DATE:** December 5, 2026  
* **SIGNATURE:** *Elyamine Madila*

### FOR THE USE BY THE INDUSTRIAL SUPERVISOR ONLY (Page 26)
* **General comments on the student's progress:**  
  *____________________*
* **NAME OF THE SUPERVISOR:** Paul
* **DEPARTMENT / UNIT:** Software Engineering & Project Delivery
* **DATE:** December 5, 2026  
* **SIGNATURE:** *____________________*
