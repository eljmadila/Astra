# Phase 5 Certification Report — Week 5: Progress Tracking, Milestones & Tasks

**Date:** 2026-11-26  
**Phase:** Week 5 (Milestones, Tasks, Progress Modes, Append-Only Progress Log & My Tasks)  
**Status:** PASSED (All Exit Gate Criteria Verified)

---

## 1. Executive Summary

Phase 5 delivers end-to-end project execution and progress tracking for **Astra**: project milestones with reordering and overdue alerts, team-scoped task boards with optimistic concurrency, dual progress calculation modes (**Manual** and **Derived**), an append-only progress update timeline, completion warnings when open deliverables remain, the **My Tasks** personal work queue (`/MyTasks`), and the real database-backed **Reassignment Open Tasks Hook** (`DatabaseOpenTaskSource`).

---

## 2. Scope Delivered

### 2.1 Database & Append-Only Schema (`milestones`, `tasks`, `progress_updates`)
- **Entities:** [`ProgressTrackingEntities.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Entities/ProgressTrackingEntities.cs) (`Milestone`, `ProjectTask`, `ProgressUpdate`, `ProjectTaskStatus`)
- **Migration:** [`20261122100000_AddProgressTracking.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Data/Migrations/20261122100000_AddProgressTracking.cs)
- **Indexes & Constraints in [`ApplicationDbContext.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Data/ApplicationDbContext.cs):**
  - `IX_tasks_AssigneeId_Status` on `tasks(AssigneeId, Status)`
  - `IX_tasks_ProjectId` on `tasks(ProjectId)`
  - `IX_milestones_ProjectId` on `milestones(ProjectId)`
  - `IX_progress_updates_ProjectId_CreatedAt` on `progress_updates(ProjectId, CreatedAt)`
  - `CK_progress_updates_percent`: `[ProgressPercent] >= 0 AND [ProgressPercent] <= 100`
  - SQL trigger `TR_ProgressUpdates_PreventModification` blocking `UPDATE` and `DELETE` on `progress_updates`

### 2.2 Progress Tracking Service & Reassignment Open Tasks Hook
- **Service:** [`ProgressTrackingService.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Services/ProgressTrackingService.cs)
- **Capabilities:**
  - **Derived Progress Calculation (`CalculateDerivedProgressPercent`):** Computes `Done Tasks ÷ Total Non-Cancelled Tasks` (0% if all tasks are cancelled). When a project has 0 tasks, falls back to `Completed Milestones ÷ Total Milestones` (0% if neither exist). Automatically recalculates and writes an automated `ProgressUpdate` entry whenever tasks or milestones change.
  - **Manual Progress & Status Updates (`RecordManualProgressUpdateAsync`):** Requires a note between 3 and 1000 characters; warns and requires explicit confirmation (`RequiresCompletionConfirmation`) when marking a project `Completed` while incomplete tasks or milestones remain.
  - **Milestones CRUD:** Create, edit, mark done/not done (recording `CompletedOn`), reorder up/down, and delete with full audit logging.
  - **Tasks CRUD & Employee Scope:** Project Leads and Admins can create, edit, and cancel tasks (validating that any assignee is an active member of the project team and preventing moving tasks between projects). Employees can update the status of **only their own assigned tasks** (`403 Forbidden` on others' tasks or cancellation). Concurrent task edits are protected by `RowVersion` and [`TaskConcurrencyConflict.cshtml`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Views/Projects/TaskConcurrencyConflict.cshtml).
  - **Completed Week 4 Reassignment Hook (`DatabaseOpenTaskSource`):** When an employee is reassigned off a project, their open tasks on that project are either unassigned (`AssigneeId = null`) or kept assigned and flagged (`IsFlaggedFromReassignment = true`).

### 2.3 UI: Project Tabs, My Tasks Queue & Employee Profile Open Tasks
- **Project Detail Tabs ([`Views/Projects/Details.cshtml`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Views/Projects/Details.cshtml)):**
  - Activated **Tasks & Milestones** (`#navs-tasks`) with milestone table, overdue badges, and task board with status/assignee/overdue filter and sort.
  - Activated **Progress Log** (`#navs-progress`) with mode switcher (`Manual` <-> `Derived`), manual update form with incomplete deliverables warning, and append-only timeline.
- **My Tasks Page ([`TasksController.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Controllers/TasksController.cs), [`Views/Tasks/MyTasks.cshtml`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Views/Tasks/MyTasks.cshtml)):**
  - Personal task queue (`/MyTasks`) for any authenticated user, grouped by due date bucket (*Overdue*, *Due Today*, *Due Within 7 Days*, *Upcoming*) with one-click status updates.
- **Employee Profile Open Tasks ([`Views/Employees/Details.cshtml`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Views/Employees/Details.cshtml)):**
  - Replaced the Week 3 placeholder with the live table of open tasks assigned to the employee across active projects.

---

## 3. Exit Gate Verification Matrix

| Exit Gate Requirement | Verification Method | Status |
|---|---|---|
| All Spec 4.5 acceptance criteria pass | Unit & integration tests in [`ProgressTrackingAndTasksTests.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/tests/Astra.Tests/ProgressTrackingAndTasksTests.cs) | **PASS** |
| Derived percentage is correct in all edge cases and covered by tests | `DerivedPercentage_CoversAllEdgeCases_NoTasks_AllDone_NoneDone_AllCancelled_Mix_MilestoneFallback_AndRounding` | **PASS** |
| Employees can change only their own tasks | `EmployeeTaskScope_CanUpdateOwnTaskOnly_CannotUpdateOthersTask_OrCancel_OrMoveBetweenProjects` | **PASS** |
| Progress log is append-only and shows on the project page | `TR_ProgressUpdates_PreventModification` + `#navs-progress` timeline | **PASS** |
| Reassignment open-task hook verified with real tasks | `ReassignmentHookWithRealTasks_UnassignsOrFlagsOpenTasks_AccordingToChosenOption` | **PASS** |
