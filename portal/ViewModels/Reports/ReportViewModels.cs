using AspnetCoreMvcFull.Entities;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace AspnetCoreMvcFull.ViewModels.Reports;

public record ReportMetadataHeader(
    string ReportKey,
    string ReportTitle,
    string GeneratedAtDisplay,
    string GeneratedBy,
    string AppliedFiltersSummary,
    int TotalRowsCount);

// 1. Project Status Report
public class ProjectStatusReportRow
{
    public int ProjectId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Clients { get; set; } = string.Empty;
    public string LeadName { get; set; } = string.Empty;
    public ProjectStatus Status { get; set; }
    public ProjectPriority Priority { get; set; }
    public int ProgressPercent { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly PlannedEndDate { get; set; }
    public DateOnly? ActualEndDate { get; set; }
    public bool IsOverdue { get; set; }
    public int DaysOverdue { get; set; }
    public bool IsAtRisk { get; set; }
    public string AtRiskDetails { get; set; } = string.Empty;
}

public class ProjectStatusReportFilter
{
    public ProjectStatus? Status { get; set; }
    public ProjectPriority? Priority { get; set; }
    public int? ClientId { get; set; }
    public int? LeadId { get; set; }
    public string? HealthFilter { get; set; } // All, Overdue, AtRisk, OnTrack
    public bool IncludeArchived { get; set; } = false;
}

public class ProjectStatusReportViewModel
{
    public ReportMetadataHeader Metadata { get; set; } = null!;
    public ProjectStatusReportFilter Filter { get; set; } = new();
    public List<ProjectStatusReportRow> Rows { get; set; } = new();
    public int OverdueCount { get; set; }
    public int AtRiskCount { get; set; }
    public int CompletedCount { get; set; }
    public List<SelectListItem> Clients { get; set; } = new();
    public List<SelectListItem> Leads { get; set; } = new();
}

// 2. Team Allocation Report
public class TeamAllocationReportRow
{
    public int ProjectId { get; set; }
    public string ProjectCode { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string RoleOnProject { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public bool IsActive => !EndDate.HasValue;
}

public class TeamAllocationReportFilter
{
    public int? ProjectId { get; set; }
    public int? EmployeeId { get; set; }
    public int? RoleId { get; set; }
    public bool ActiveOnly { get; set; } = false;
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
}

public class TeamAllocationReportViewModel
{
    public ReportMetadataHeader Metadata { get; set; } = null!;
    public TeamAllocationReportFilter Filter { get; set; } = new();
    public List<TeamAllocationReportRow> Rows { get; set; } = new();
    public int ActiveAllocationsCount { get; set; }
    public int HistoricalAllocationsCount { get; set; }
    public List<SelectListItem> Projects { get; set; } = new();
    public List<SelectListItem> Employees { get; set; } = new();
    public List<SelectListItem> Roles { get; set; } = new();
}

// 3. Client-Project Report
public class ClientProjectReportRow
{
    public int ClientId { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public string ContactPerson { get; set; } = string.Empty;
    public string ClientEmail { get; set; } = string.Empty;
    public bool IsClientActive { get; set; }
    public int? ProjectId { get; set; }
    public string ProjectCode { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public string ProjectStatusText { get; set; } = string.Empty;
    public string LeadName { get; set; } = string.Empty;
    public int ProgressPercent { get; set; }
    public DateOnly? PlannedEndDate { get; set; }
}

public class ClientProjectReportFilter
{
    public int? ClientId { get; set; }
    public ProjectStatus? ProjectStatus { get; set; }
    public bool ActiveClientsOnly { get; set; } = false;
}

public class ClientProjectReportViewModel
{
    public ReportMetadataHeader Metadata { get; set; } = null!;
    public ClientProjectReportFilter Filter { get; set; } = new();
    public List<ClientProjectReportRow> Rows { get; set; } = new();
    public int DistinctClientsCount { get; set; }
    public int LinkedProjectsCount { get; set; }
    public List<SelectListItem> Clients { get; set; } = new();
}

// 4. Reassignment History Report
public class ReassignmentHistoryReportRow
{
    public int ReassignmentId { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string Operation { get; set; } = string.Empty;
    public string FromProject { get; set; } = string.Empty;
    public string ToProject { get; set; } = string.Empty;
    public string NewRole { get; set; } = string.Empty;
    public DateOnly EffectiveDate { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string TasksHandling { get; set; } = string.Empty;
    public string PerformedByName { get; set; } = string.Empty;
    public string RecordedAtDisplay { get; set; } = string.Empty;
}

public class ReassignmentHistoryReportFilter
{
    public int? EmployeeId { get; set; }
    public int? ProjectId { get; set; }
    public int? PerformedById { get; set; }
    public string? OperationType { get; set; }
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
}

public class ReassignmentHistoryReportViewModel
{
    public ReportMetadataHeader Metadata { get; set; } = null!;
    public ReassignmentHistoryReportFilter Filter { get; set; } = new();
    public List<ReassignmentHistoryReportRow> Rows { get; set; } = new();
    public List<SelectListItem> Employees { get; set; } = new();
    public List<SelectListItem> Projects { get; set; } = new();
    public List<SelectListItem> Operators { get; set; } = new();
}
