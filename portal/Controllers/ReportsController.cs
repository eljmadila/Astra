using System.Security.Claims;
using AspnetCoreMvcFull.Entities;
using AspnetCoreMvcFull.Services;
using AspnetCoreMvcFull.ViewModels.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AspnetCoreMvcFull.Controllers;

[Authorize(Policy = "RequireViewerRole")]
public class ReportsController : Controller
{
    private readonly IReportService _reportService;
    private readonly IReportExportService _exportService;
    private readonly IAuditService _auditService;

    public ReportsController(
        IReportService reportService,
        IReportExportService exportService,
        IAuditService auditService)
    {
        _reportService = reportService;
        _exportService = exportService;
        _auditService = auditService;
    }

    // GET: /Reports (Reports Hub)
    [HttpGet]
    public IActionResult Index() => View();

    // 1. Project Status Report
    [HttpGet]
    public async Task<IActionResult> ProjectStatus(
        ProjectStatus? status = null,
        ProjectPriority? priority = null,
        int? clientId = null,
        int? leadId = null,
        string? healthFilter = null,
        bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        var filter = new ProjectStatusReportFilter
        {
            Status = status,
            Priority = priority,
            ClientId = clientId,
            LeadId = leadId,
            HealthFilter = healthFilter,
            IncludeArchived = includeArchived
        };

        var vm = await _reportService.BuildProjectStatusReportAsync(filter, GetCurrentUserName(), cancellationToken);
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> ExportProjectStatus(
        string format = "excel",
        ProjectStatus? status = null,
        ProjectPriority? priority = null,
        int? clientId = null,
        int? leadId = null,
        string? healthFilter = null,
        bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        var filter = new ProjectStatusReportFilter
        {
            Status = status,
            Priority = priority,
            ClientId = clientId,
            LeadId = leadId,
            HealthFilter = healthFilter,
            IncludeArchived = includeArchived
        };

        var vm = await _reportService.BuildProjectStatusReportAsync(filter, GetCurrentUserName(), cancellationToken);

        var headers = new[]
        {
            "Project Code", "Project Name", "Client(s)", "Project Lead", "Status",
            "Priority", "Progress (%)", "Start Date", "Planned End Date", "Actual End Date",
            "Overdue Flag", "At Risk Flag & Reasons"
        };

        var rows = vm.Rows.Select(r => (IReadOnlyList<string>)new[]
        {
            r.Code,
            r.Name,
            r.Clients,
            r.LeadName,
            r.Status.ToString(),
            r.Priority.ToString(),
            $"{r.ProgressPercent}%",
            r.StartDate.ToString("yyyy-MM-dd"),
            r.PlannedEndDate.ToString("yyyy-MM-dd"),
            r.ActualEndDate?.ToString("yyyy-MM-dd") ?? "-",
            r.IsOverdue ? $"Overdue ({r.DaysOverdue}d)" : "No",
            r.IsAtRisk ? $"At Risk: {r.AtRiskDetails}" : "No"
        });

        return await ExportReportResultAsync("ProjectStatusReport", vm.Metadata, headers, rows, format, cancellationToken);
    }

    // 2. Team Allocation Report
    [HttpGet]
    public async Task<IActionResult> TeamAllocation(
        int? projectId = null,
        int? employeeId = null,
        int? roleId = null,
        bool activeOnly = false,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CancellationToken cancellationToken = default)
    {
        var filter = new TeamAllocationReportFilter
        {
            ProjectId = projectId,
            EmployeeId = employeeId,
            RoleId = roleId,
            ActiveOnly = activeOnly,
            FromDate = fromDate,
            ToDate = toDate
        };

        var vm = await _reportService.BuildTeamAllocationReportAsync(filter, GetCurrentUserName(), cancellationToken);
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> ExportTeamAllocation(
        string format = "excel",
        int? projectId = null,
        int? employeeId = null,
        int? roleId = null,
        bool activeOnly = false,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CancellationToken cancellationToken = default)
    {
        var filter = new TeamAllocationReportFilter
        {
            ProjectId = projectId,
            EmployeeId = employeeId,
            RoleId = roleId,
            ActiveOnly = activeOnly,
            FromDate = fromDate,
            ToDate = toDate
        };

        var vm = await _reportService.BuildTeamAllocationReportAsync(filter, GetCurrentUserName(), cancellationToken);

        var headers = new[]
        {
            "Project Code", "Project Name", "Employee Name", "Department",
            "Role on Project", "Start Date", "End Date", "Status"
        };

        var rows = vm.Rows.Select(r => (IReadOnlyList<string>)new[]
        {
            r.ProjectCode,
            r.ProjectName,
            r.EmployeeName,
            r.Department,
            r.RoleOnProject,
            r.StartDate.ToString("yyyy-MM-dd"),
            r.EndDate?.ToString("yyyy-MM-dd") ?? "Present (Active)",
            r.IsActive ? "Active" : "Past"
        });

        return await ExportReportResultAsync("TeamAllocationReport", vm.Metadata, headers, rows, format, cancellationToken);
    }

    // 3. Client-Project Report
    [HttpGet]
    public async Task<IActionResult> ClientProjects(
        int? clientId = null,
        ProjectStatus? projectStatus = null,
        bool activeClientsOnly = false,
        CancellationToken cancellationToken = default)
    {
        var filter = new ClientProjectReportFilter
        {
            ClientId = clientId,
            ProjectStatus = projectStatus,
            ActiveClientsOnly = activeClientsOnly
        };

        var vm = await _reportService.BuildClientProjectReportAsync(filter, GetCurrentUserName(), cancellationToken);
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> ExportClientProjects(
        string format = "excel",
        int? clientId = null,
        ProjectStatus? projectStatus = null,
        bool activeClientsOnly = false,
        CancellationToken cancellationToken = default)
    {
        var filter = new ClientProjectReportFilter
        {
            ClientId = clientId,
            ProjectStatus = projectStatus,
            ActiveClientsOnly = activeClientsOnly
        };

        var vm = await _reportService.BuildClientProjectReportAsync(filter, GetCurrentUserName(), cancellationToken);

        var headers = new[]
        {
            "Client Name", "Contact Person", "Client Email", "Client Status",
            "Project Code", "Project Name", "Project Status", "Project Lead", "Progress (%)", "Planned End Date"
        };

        var rows = vm.Rows.Select(r => (IReadOnlyList<string>)new[]
        {
            r.ClientName,
            r.ContactPerson,
            r.ClientEmail,
            r.IsClientActive ? "Active" : "Inactive",
            r.ProjectCode,
            r.ProjectName,
            r.ProjectStatusText,
            r.LeadName,
            r.ProjectId.HasValue ? $"{r.ProgressPercent}%" : "-",
            r.PlannedEndDate?.ToString("yyyy-MM-dd") ?? "-"
        });

        return await ExportReportResultAsync("ClientProjectReport", vm.Metadata, headers, rows, format, cancellationToken);
    }

    // 4. Reassignment History Report
    [HttpGet]
    public async Task<IActionResult> ReassignmentHistory(
        int? employeeId = null,
        int? projectId = null,
        int? performedById = null,
        string? operationType = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CancellationToken cancellationToken = default)
    {
        var filter = new ReassignmentHistoryReportFilter
        {
            EmployeeId = employeeId,
            ProjectId = projectId,
            PerformedById = performedById,
            OperationType = operationType,
            FromDate = fromDate,
            ToDate = toDate
        };

        var vm = await _reportService.BuildReassignmentHistoryReportAsync(filter, GetCurrentUserName(), cancellationToken);
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> ExportReassignmentHistory(
        string format = "excel",
        int? employeeId = null,
        int? projectId = null,
        int? performedById = null,
        string? operationType = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CancellationToken cancellationToken = default)
    {
        var filter = new ReassignmentHistoryReportFilter
        {
            EmployeeId = employeeId,
            ProjectId = projectId,
            PerformedById = performedById,
            OperationType = operationType,
            FromDate = fromDate,
            ToDate = toDate
        };

        var vm = await _reportService.BuildReassignmentHistoryReportAsync(filter, GetCurrentUserName(), cancellationToken);

        var headers = new[]
        {
            "Employee", "Department", "Operation", "From Project", "To Project",
            "New Role", "Effective Date", "Reason", "Tasks Handling", "Performed By", "Recorded Timestamp"
        };

        var rows = vm.Rows.Select(r => (IReadOnlyList<string>)new[]
        {
            r.EmployeeName,
            r.Department,
            r.Operation,
            r.FromProject,
            r.ToProject,
            r.NewRole,
            r.EffectiveDate.ToString("yyyy-MM-dd"),
            r.Reason,
            r.TasksHandling,
            r.PerformedByName,
            r.RecordedAtDisplay
        });

        return await ExportReportResultAsync("ReassignmentHistoryReport", vm.Metadata, headers, rows, format, cancellationToken);
    }

    private async Task<IActionResult> ExportReportResultAsync(
        string fileBaseName,
        ReportMetadataHeader metadata,
        IReadOnlyList<string> headers,
        IEnumerable<IReadOnlyList<string>> rows,
        string format,
        CancellationToken cancellationToken)
    {
        bool isPdf = string.Equals(format, "pdf", StringComparison.OrdinalIgnoreCase);
        string ext = isPdf ? ".pdf" : ".xlsx";
        string contentType = isPdf
            ? "application/pdf"
            : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        string safeFileName = _exportService.SanitizeFileName($"{fileBaseName}_{DateTime.UtcNow:yyyyMMdd_HHmm}", ext);

        var bytes = isPdf
            ? await _exportService.GeneratePdfBytesAsync(metadata, headers, rows, cancellationToken)
            : await _exportService.GenerateExcelBytesAsync(metadata, headers, rows, cancellationToken);

        // Spec Section 4.7 / Week 6 Task 6: Every export is written to the audit log
        await _auditService.LogAsync(
            action: "ReportExported",
            entity: "Report",
            entityId: metadata.ReportKey,
            details: new
            {
                metadata.ReportTitle,
                Format = isPdf ? "PDF" : "Excel",
                FileName = safeFileName,
                metadata.TotalRowsCount,
                metadata.AppliedFiltersSummary,
                metadata.GeneratedAtDisplay
            },
            userId: GetCurrentUserId(),
            cancellationToken: cancellationToken);

        return File(bytes, contentType, safeFileName);
    }

    private int? GetCurrentUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var id) ? id : null;
    }

    private string GetCurrentUserName()
        => User.Identity?.Name ?? "Authenticated User";
}
