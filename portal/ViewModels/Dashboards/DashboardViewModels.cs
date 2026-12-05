using AspnetCoreMvcFull.Entities;
using AspnetCoreMvcFull.ViewModels.Reassignments;
using AspnetCoreMvcFull.ViewModels.Tasks;

namespace AspnetCoreMvcFull.ViewModels.Dashboards;

public class StatusCountTileViewModel
{
    public ProjectStatus Status { get; set; }
    public string Label { get; set; } = string.Empty;
    public int Count { get; set; }
    public int SharePercent { get; set; }
    public string BadgeClass { get; set; } = "bg-label-primary";
    public string BarClass { get; set; } = "bg-primary";
    public string IconClass { get; set; } = "bx-briefcase";
}

public class ProjectRiskSummaryItemViewModel
{
    public int ProjectId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string LeadName { get; set; } = string.Empty;
    public ProjectStatus Status { get; set; }
    public ProjectPriority Priority { get; set; }
    public int ProgressPercent { get; set; }
    public DateOnly PlannedEndDate { get; set; }
    public bool IsOverdue { get; set; }
    public int DaysOverdue { get; set; }
    public bool IsAtRisk { get; set; }
    public List<string> AtRiskReasons { get; set; } = new();
}

public class RecentProgressUpdateItemViewModel
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public string ProjectCode { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public int ProgressPercent { get; set; }
    public ProjectStatus StatusAtTime { get; set; }
    public bool IsAutomated { get; set; }
    public string Note { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public DateOnly EffectiveDate { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class EmployeeMyProjectItemViewModel
{
    public int ProjectId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string RoleOnProject { get; set; } = string.Empty;
    public string LeadName { get; set; } = string.Empty;
    public ProjectStatus Status { get; set; }
    public int ProgressPercent { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly PlannedEndDate { get; set; }
    public bool IsOverdue { get; set; }
}

public class DashboardIndexViewModel
{
    public bool IsPortfolioDashboard { get; set; }
    public string CurrentUserName { get; set; } = string.Empty;
    public string CurrentRoleName { get; set; } = string.Empty;
    public string DisplayTimeZone { get; set; } = "Africa/Nairobi";
    public string CurrentDisplayDate { get; set; } = string.Empty;
    public string AtRiskRuleTooltip { get; set; } = string.Empty;

    // Portfolio Dashboard (Admin, Manager, Viewer)
    public int TotalActiveProjects { get; set; }
    public int OverdueProjectsCount { get; set; }
    public int AtRiskProjectsCount { get; set; }
    public int OverAllocatedEmployeesCount { get; set; }
    public List<StatusCountTileViewModel> StatusBreakdown { get; set; } = new();
    public List<ProjectRiskSummaryItemViewModel> AtRiskAndOverdueProjects { get; set; } = new();
    public List<ReassignmentHistoryItemViewModel> RecentReassignments { get; set; } = new();
    public List<RecentProgressUpdateItemViewModel> RecentProgressUpdates { get; set; } = new();

    // Personal Dashboard (Employee)
    public List<EmployeeMyProjectItemViewModel> MyProjects { get; set; } = new();
    public List<MyTaskItemViewModel> MyOpenTasks { get; set; } = new();
    public List<MyTaskItemViewModel> MyDueSoonAndOverdueTasks { get; set; } = new();
}
