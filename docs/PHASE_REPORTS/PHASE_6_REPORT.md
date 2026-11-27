# Phase 6 Certification Report — Week 6: Dashboard, Workload & Reports

**Date:** 2026-11-27  
**Phase:** Week 6 (Role-Aware Dashboard, At-Risk Engine, Workload View & 4 Reports with Excel/PDF Exports)  
**Status:** PASSED (All Exit Gate Criteria Verified)

---

## 1. Executive Summary

Phase 6 delivers the executive analytics and reporting layer of **Astra**: configurable risk and capacity thresholds (`AstraThresholdOptions`), centralized **Overdue** and **At-Risk** evaluation (`ProjectHealthService`), the role-aware **Dashboard** (`/Dashboards`), the **Staff Workload & Capacity View** (`/Workload`), and the **Reports Hub** (`/Reports`) with 4 filterable reports exportable to both OpenXML Excel (`.xlsx`) and PDF (`.pdf`).

---

## 2. Scope Delivered

### 2.1 Configuration & Centralized Risk Logic
- **Service & Options:** [`ProjectHealthService.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Services/ProjectHealthService.cs) & [`appsettings.json`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/appsettings.json)
- **Thresholds Configured (`Astra:Thresholds`):**
  - `AtRiskWindowDays`: `14` days
  - `AtRiskMinProgressPercent`: `80%`
  - `AtRiskBlockedOrOverdueTaskSharePercent`: `30%`
  - `AtRiskOnHoldDays`: `14` days
  - `OverAllocationMaxActiveProjects`: `4` active projects
  - `DisplayTimeZone`: `Africa/Nairobi`
- **Reused Everywhere:** Evaluated via `IProjectHealthService.EvaluateProjectHealth` across the Dashboard, Project Directory ([`Views/Projects/Index.cshtml`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Views/Projects/Index.cshtml)), Project Detail Header ([`Views/Projects/Details.cshtml`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Views/Projects/Details.cshtml)), and Project Status Report.

### 2.2 Role-Aware Dashboard (`/Dashboards`)
- **Controller & View:** [`DashboardsController.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Controllers/DashboardsController.cs), [`Views/Dashboards/Index.cshtml`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Views/Dashboards/Index.cshtml)
- **Portfolio View (`Admin`, `Manager`, `Viewer`):**
  - Projects by Status tiles (clickable links to pre-filtered `/Projects?status=...`) and accessible distribution bar chart.
  - At-Risk & Overdue Projects watchlist with specific diagnostic reasons and rule tooltip.
  - Recent Reassignments (last 10) and Recent Progress Updates (last 10).
- **Personal View (`Employee`):**
  - *My Active Projects*, *My Open Tasks*, and *Due Soon & Overdue Tasks* with zero N+1 queries.

### 2.3 Staff Workload View (`/Workload`)
- **Controller & View:** [`WorkloadController.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Controllers/WorkloadController.cs), [`Views/Workload/Index.cshtml`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Views/Workload/Index.cshtml)
- **Capabilities:**
  - Protected by `RequireViewerRole` (`Admin`, `Manager`, `Viewer` only).
  - Displays each active employee's active project count, project code badges, open/overdue/blocked task counts, visual capacity bar, and **Over-Allocated** flag (`> 4` active projects), filterable by department and sortable on any column.

### 2.4 Reports Hub & Streaming Excel / PDF Exports (`/Reports`)
- **Services, Controller & Views:** [`ReportExportService.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Services/ReportExportService.cs), [`ReportsController.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Controllers/ReportsController.cs), [`Views/Reports/`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/portal/Views/Reports/Index.cshtml)
- **4 Reports Delivered (On-Screen + `.xlsx` + `.pdf`):**
  1. **Project Status Report** (`/Reports/ProjectStatus`)
  2. **Team Allocation Report** (`/Reports/TeamAllocation`)
  3. **Client–Project Report** (`/Reports/ClientProjects`)
  4. **Reassignment History Report** (`/Reports/ReassignmentHistory`)
- **Export Guarantees:**
  - Metadata block (title, generation timestamp in `Africa/Nairobi`, operator name, applied filters, total rows).
  - OpenXML `.xlsx` includes frozen header row (`ySplit="6"`), custom column widths, wrapped text (`wrapText="1"`), and formula-injection sanitization (`'=`, `'+`, `'-`, `'@`).
  - Streams 10,000+ rows cleanly and logs every export to `audit_logs` (`Action = "ReportExported"`).

---

## 3. Exit Gate Verification Matrix

| Exit Gate Requirement | Verification Method | Status |
|---|---|---|
| All Spec 4.7 acceptance criteria pass | Unit & integration tests in [`DashboardWorkloadAndReportsTests.cs`](file:///c:/Users/Elyamine%20Madila/OneDrive/Documents/attain002/tests/Astra.Tests/DashboardWorkloadAndReportsTests.cs) | **PASS** |
| At-Risk and Overdue threshold boundaries tested | `RiskLogic_EvaluatesEveryThresholdBoundary_Overdue_AndAtRisk` | **PASS** |
| Exported numbers equal on-screen numbers (`.xlsx` & `.pdf`) | `ExportEqualsScreen_AllFourReports_ExcelAndPdf_MatchScreenTotals_LogAudit_AndSanitizeFormulaInjection` | **PASS** |
| Empty dataset & 10,000+ row streaming export verified | `EmptyDataset_And10000RowStreamingExport_SucceedCleanlyWithinPerformanceBudget` | **PASS** |
| Role-based access enforced for Dashboard, Workload, and Reports | `DashboardAndWorkload_MatchDatabaseTruth_PerRole_AndHighlightOverAllocation` & `AuthorizationMatrix_VerifiedForDashboard_Workload_AndReports` | **PASS** |
