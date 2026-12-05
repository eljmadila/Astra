# Astra Core — Role-Based User Guide

> **Application:** Astra Core — Project & Team Allocation Governance Portal  
> **Version:** 1.0.0

---

## 1. Roles & Permissions Overview

| Capability | Admin | Manager | Employee | Viewer |
|---|:---:|:---:|:---:|:---:|
| Executive Dashboard & Risk Watchlist | Yes | Yes | Personal Workspace | Yes |
| Manage Clients & Projects (Create / Edit / Archive) | Yes | Yes | Assigned Projects (Read) | Read-Only |
| Assign & Remove Team Members | Yes | Yes | No | Read-Only |
| Execute Staff Reassignments (3-Step Wizard) | Yes | Yes | No | Read-Only |
| Manage Milestones & Tasks | Yes | Yes | Own Assigned Tasks | Read-Only |
| Workload View & 4 Reports (Excel / PDF Exports) | Yes | Yes | No | Yes |
| View & Retry Email Outbox | Yes | Yes | No | No |
| User Provisioning, Roles & Project Roles Lookup | Yes | No | No | No |
| Immutable Audit Log Viewer | Yes | No | No | No |

---

## 2. Signing In & Managing Your Profile

1. Navigate to `/Auth/Login` and enter your corporate email and password.
2. Click your avatar in the top-right navbar → **My Profile** (`/Pages/AccountSettings`) to:
   * Upload or remove your profile photo (JPG, PNG, or WebP up to 2 MB).
   * Update your Name, Department, Phone Number (with automatic country dial codes for Kenya, 7 additional African countries, and 4 international hubs), and localization preferences.
   * Click **Change Password** (`/Auth/ChangePassword`) to rotate your password at any time.

---

## 3. Manager & Admin Workflows

### A. Create a Client & Project
1. Go to **Clients → Add Client** (`/Clients/Create`), enter client details, and save.
2. Go to **Projects → New Project** (`/Projects/Create`).
   * A unique project code (`PRJ-YYYY-NNN`) is generated automatically.
   * Select a Project Lead, link one or more Clients, set Priority (`Low` to `Critical`), choose Progress Mode (`Manual` or `Derived`), and define Start & Planned End dates.

### B. Build a Project Team
1. Open any project (`/Projects/Details/{id}`) and select the **Team** tab.
2. Click **Add Member**, pick an active employee, select their project role (`Lead`, `Developer`, `Analyst`, `Designer`, `Tester`, `Support`, `Other`), and confirm the start date.
3. All past assignments are preserved permanently in the **Historical Roster** table—never hard-deleted.

### C. Reassign an Employee (3-Step Governance Wizard)
1. Go to **Reassignments → Reassign Employee** (`/Reassignments/Wizard`), or click **Reassign** from an employee's profile or the Workload View.
2. **Step 1 — Select Employee & Source Project**: Review the employee's active assignments and open task impact count.
3. **Step 2 — Destination & Task Handling**: Choose the target project, new role, effective date, and how open tasks on the outgoing project should be handled (`Unassign`, `Keep`, or `Handover` to another active team member).
4. **Step 3 — Governance Reason & Confirm**: Enter a mandatory reason and submit. Astra atomically closes the old assignment, opens the new one, updates tasks, writes an immutable `reassignments` row + Audit Log entry, creates in-app alerts, and dispatches branded HTML emails via the Email Outbox.

### D. Track Milestones, Tasks & Progress
1. On `/Projects/Details/{id}`, switch to **Milestones**, **Tasks**, or **Progress** tabs.
2. In **Derived** progress mode, completing tasks automatically recalculates `ProgressPercent = Done / (Total - Cancelled)` and appends an automated entry to the progress feed.
3. In **Manual** progress mode, Managers log explicit progress updates with an effective date and narrative note.

### E. Monitor Dashboard, Workload & Export Reports
1. **Dashboard** (`/`): Click any status tile to jump straight to filtered projects; inspect **Overdue** and **At-Risk** watchlist items.
2. **Workload View** (`/Workload`): Identify employees holding more than 4 active projects (`Over-Allocated`) and launch reassignments directly.
3. **Reports** (`/Reports`): Filter and export **Project Status**, **Team Allocation**, **Client Projects**, or **Reassignment History** as **Excel (`.xlsx`)** or **PDF (`.pdf`)**.

---

## 4. Employee Workflow

1. Sign in to land on your **Personal Delivery Workspace** (`/`), showing your Active Projects, Open Tasks, and Deliverables Due Soon.
2. Open **My Tasks** (`/Tasks/MyTasks`) to update task statuses (`ToDo` → `InProgress` → `Blocked` → `Done`).
3. Click the **Bell Icon** or open **Notifications** (`/Notifications`) to review staffing transfer alerts.

---

## 5. Administrator Governance

* **Users** (`/Users`): Provision accounts (automatically sends a branded Welcome & Set-Password email), update roles, or deactivate accounts (immediately invalidates active sessions via Security Stamp validation).
* **Project Roles** (`/ProjectRoles`): Manage the standardized project role catalog.
* **Audit Logs** (`/AuditLogs`): Filter tamper-resistant audit records by action, entity, actor, or date range.
