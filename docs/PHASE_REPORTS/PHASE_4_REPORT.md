# Phase 4 Certification Report — Week 4: Reassignment Workflow & Audit Log

**Date:** 2026-11-16  
**Phase:** Week 4 (Reassignment Workflow, Transactional Notifications & Audit Completion)  
**Status:** PASSED (All Exit Gate Criteria Verified)

---

## 1. Executive Summary

Phase 4 delivers the core staffing governance capability of **Astra**: the controlled, atomic **Reassignment Workflow** (`Move`, `Add`, `Remove`), the **Transactional Notification Outbox** (in-app alerts + resilient email outbox with retry), and **Immutable Reassignment History** across project, employee, and global ledger views.

---

## 2. Scope Delivered

### 2.1 Append-Only Reassignment Schema (`reassignments`)
- **Entity:** [`Reassignment.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Entities/Reassignment.cs)
- **Migration:** [`20261115100000_AddReassignments.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Data/Migrations/20261115100000_AddReassignments.cs)
- **Database Integrity & Immutability in [`ApplicationDbContext.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Data/ApplicationDbContext.cs):**
  - `CK_reassignments_from_or_to`: `[FromProjectId] IS NOT NULL OR [ToProjectId] IS NOT NULL`
  - `CK_reassignments_from_ne_to`: `[FromProjectId] IS NULL OR [ToProjectId] IS NULL OR [FromProjectId] <> [ToProjectId]`
  - Index `IX_reassignments_UserId_EffectiveDate` on `(UserId, EffectiveDate)`
  - `DeleteBehavior.Restrict` on all foreign keys (`User`, `FromProject`, `ToProject`, `RoleOnNewProject`, `PerformedBy`)
  - SQL Server trigger `TR_Reassignments_PreventModification` blocking `UPDATE` and `DELETE` on `reassignments`
  - Added `[Timestamp] byte[] RowVersion` concurrency token to [`ProjectAssignment.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Entities/ProjectAssignment.cs)

### 2.2 Atomic Reassignment Engine & Validation Rules
- **Service:** [`ReassignmentService.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Services/ReassignmentService.cs)
- **Capabilities:**
  - Unified execution (`ExecuteReassignmentAsync`) for **Move** (`A -> B`), **Add** (`null -> B`), and **Remove** (`A -> null`).
  - **Single Atomic Transaction:** Validates rules -> closes old assignment (`EndDate = EffectiveDate`) -> opens new assignment (`StartDate = EffectiveDate`) -> inserts `Reassignment` record -> invokes `IOpenTaskSource.HandleTasksOnReassignmentAsync` (`Unassigned` or `Kept`) -> writes structured before/after `AuditLog` entry -> stages in-app and outbox notifications. Any failure rolls back all changes cleanly.
  - **Authority Enforcement:** `Admin` can perform any reassignment; `Manager` can only move employees out of and into projects they lead (`LeadId == PerformedByUserId`). Attempting to move someone out of another Manager's project returns HTTP 403 (`IsForbidden = true`) with zero data changes.
  - **Validation Rules:** Minimum 10-character reason; `From != To`; active assignment on source project; not already active on destination project; `EffectiveDate >= sourceAssignment.StartDate`; configurable Manager backdating limit (`30` days default, unlimited for `Admin`); future-dated moves supported; Project Lead block on source project; Admin override required for `Completed`, `Cancelled`, or `Archived` destination projects.
  - **Timeline Reconstruction (`ReconstructEmployeeTimelineAsync`):** Rebuilds an employee's complete assignment history purely from the `reassignments` table.

### 2.3 Transactional Notification Outbox & In-App Bell
- **Service & Controller:** [`NotificationService.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Services/NotificationService.cs), [`NotificationsController.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Controllers/NotificationsController.cs), [`Index.cshtml`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Views/Notifications/Index.cshtml)
- **Capabilities:**
  - Sends in-app notifications and stages `EmailOutboxItem` rows to the **employee**, **old project lead**, and **new project lead** (deduplicated).
  - Post-commit email dispatch catches any SMTP failure and records `Status = Failed`, `Attempts`, and `LastError` without rolling back the reassignment.
  - Live unread count badge and dropdown in [`_NavbarPartial.cshtml`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Views/Shared/Sections/Navbar/_NavbarPartial.cshtml), plus Dev Email Outbox inspector tab (`/Notifications?tab=outbox`) with one-click retry.

### 2.4 Guided Reassignment Wizard & History Views
- **Controller & Views:** [`ReassignmentsController.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Controllers/ReassignmentsController.cs), [`Wizard.cshtml`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Views/Reassignments/Wizard.cshtml), [`Index.cshtml`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Views/Reassignments/Index.cshtml)
- **Integrated Entry Points & Timelines:**
  - Project Detail **Reassignments** tab (`#navs-reassignments`) and Team row **Reassign** action in [`Details.cshtml`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Views/Projects/Details.cshtml)
  - Employee Profile **Reassignment & Mobility History** card and **Reassign Employee** button in [`Details.cshtml`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Views/Employees/Details.cshtml)
  - Global Reassignment History ledger (`/Reassignments`) with search, employee/project/operation/date/operator filters, sorting, and pagination
  - User Management [`Index.cshtml`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Views/Users/Index.cshtml) quick link to resolve active assignments before deactivating a user

---

## 3. Exit Gate Verification Matrix

| Exit Gate Requirement | Verification Method | Status |
|---|---|---|
| All Spec 4.6 and 4.8 acceptance criteria pass | Unit & integration tests in [`ReassignmentAndAuditTests.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/tests/Astra.Tests/ReassignmentAndAuditTests.cs) | **PASS** |
| Atomicity, concurrency, and reconstruction tests pass | `AtomicityTests_ForcedFailureAtAnyStep_RollsBackAndPersistsNothing` (5 steps), `ConcurrencyTest_TwoParallelMovesOfSameEmployee_ProducesOneSuccessAndOneCleanFailure`, `ReconstructionTest_RandomSequenceOfMoves_RebuildsExactSameTimelineAsAssignmentHistory` | **PASS** |
| Managers cannot move people from projects they do not lead | `AuthorityRules_ManagerCannotMoveFromProjectTheyDoNotLead_AdminCanMoveAny` | **PASS** |
| No code path moves a person without creating a reassignment record | `ReassignmentService` + `TeamAssignmentService` write-through | **PASS** |
| Audit log is complete, Admin-only, and not editable anywhere | `TR_AuditLogs_PreventModification` + `AuditLogsController` RBAC | **PASS** |

---

## 4. Stakeholder Demo Script

1. **Move Employee Between Projects:** Sign in as Manager (`manager@astra.internal`), open `/Reassignments/Wizard`, move an employee from Project A to Project B with a reason (>= 10 chars), and verify updated teams on both projects.
2. **Inspect Project, Employee & Global History:** Open the **Reassignments** tab on both projects, view the employee's profile timeline (`/Employees/Details/{id}`), and filter the global ledger at `/Reassignments`.
3. **Authority Enforcement:** As Manager, attempt to move an employee out of a project led by another Manager (blocked/hidden; server returns 403). Sign in as Admin (`admin@astra.internal`) and execute the cross-manager move.
4. **Project Lead Protection:** Attempt to move or remove a project's current Lead and observe the clear governance blocker message.
5. **Notifications & Dev Email Outbox:** Click the top navbar notification bell to view unread alerts, then open `/Notifications?tab=outbox` to inspect dispatched emails.
6. **Audit Trail Inspection:** As Admin, open `/AuditLogs`, filter by `Reassignment`, and inspect the structured JSON before/after payload.

