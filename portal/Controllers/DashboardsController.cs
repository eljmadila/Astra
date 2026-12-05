using System.Security.Claims;
using AspnetCoreMvcFull.Data;
using AspnetCoreMvcFull.Entities;
using AspnetCoreMvcFull.Services;
using AspnetCoreMvcFull.ViewModels.Dashboards;
using AspnetCoreMvcFull.ViewModels.Reassignments;
using AspnetCoreMvcFull.ViewModels.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AspnetCoreMvcFull.Controllers;

[Authorize]
public class DashboardsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IProjectHealthService _healthService;

    public DashboardsController(
        ApplicationDbContext context,
        IProjectHealthService healthService)
    {
        _context = context;
        _healthService = healthService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken = default)
    {
        var userId = GetCurrentUserId();
        bool isAdmin = User.IsInRole("Admin");
        bool isManager = User.IsInRole("Manager");
        bool isViewer = User.IsInRole("Viewer");
        bool isPortfolioDashboard = isAdmin || isManager || isViewer;

        string roleName = isAdmin ? "Admin" : isManager ? "Manager" : isViewer ? "Viewer" : "Employee";
        var displayNow = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(_healthService.Options.DisplayTimeZone) &&
            TimeZoneInfo.TryFindSystemTimeZoneById(_healthService.Options.DisplayTimeZone, out var displayTz))
        {
            displayNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, displayTz);
        }
        else
        {
            displayNow = DateTime.Now;
        }
        var today = DateOnly.FromDateTime(displayNow);

        var currentUser = userId.HasValue
            ? await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId.Value, cancellationToken)
            : null;

        var model = new DashboardIndexViewModel
        {
            IsPortfolioDashboard = isPortfolioDashboard,
            CurrentUserName = currentUser?.Name ?? User.Identity?.Name ?? "User",
            CurrentRoleName = roleName,
            DisplayTimeZone = _healthService.Options.DisplayTimeZone,
            CurrentDisplayDate = displayNow.ToString("dddd, dd MMMM yyyy"),
            AtRiskRuleTooltip = _healthService.GetAtRiskRuleExplanation()
        };

        if (isPortfolioDashboard)
        {
            // 1. Load all non-archived projects with Lead, Milestones, and Tasks in a single query (No N+1)
            var activeProjects = await _context.Projects
                .Include(p => p.Lead)
                .Include(p => p.Milestones)
                .Include(p => p.Tasks)
                .AsNoTracking()
                .Where(p => !p.IsArchived)
                .OrderBy(p => p.Code)
                .ToListAsync(cancellationToken);

            model.TotalActiveProjects = activeProjects.Count;

            var statusConfigs = new (ProjectStatus Status, string Label, string Badge, string Bar, string Icon)[]
            {
                (ProjectStatus.NotStarted, "Not Started", "bg-label-secondary", "bg-secondary", "bx-time"),
                (ProjectStatus.InProgress, "In Progress", "bg-label-primary", "bg-primary", "bx-trending-up"),
                (ProjectStatus.OnHold, "On Hold", "bg-label-warning", "bg-warning", "bx-pause-circle"),
                (ProjectStatus.Completed, "Completed", "bg-label-success", "bg-success", "bx-check-circle"),
                (ProjectStatus.Cancelled, "Cancelled", "bg-label-danger", "bg-danger", "bx-x-circle")
            };

            foreach (var cfg in statusConfigs)
            {
                int count = activeProjects.Count(p => p.Status == cfg.Status);
                int share = activeProjects.Count > 0
                    ? (int)Math.Round(count * 100.0 / activeProjects.Count, MidpointRounding.AwayFromZero)
                    : 0;

                model.StatusBreakdown.Add(new StatusCountTileViewModel
                {
                    Status = cfg.Status,
                    Label = cfg.Label,
                    Count = count,
                    SharePercent = share,
                    BadgeClass = cfg.Badge,
                    BarClass = cfg.Bar,
                    IconClass = cfg.Icon
                });
            }

            // 2. Evaluate Overdue & At-Risk Projects
            var riskItems = new List<ProjectRiskSummaryItemViewModel>();
            int overdueCount = 0;
            int atRiskCount = 0;

            foreach (var prj in activeProjects)
            {
                var health = _healthService.EvaluateProjectHealth(prj, today);
                if (health.IsOverdue) overdueCount++;
                if (health.IsAtRisk) atRiskCount++;

                if (health.IsOverdue || health.IsAtRisk)
                {
                    riskItems.Add(new ProjectRiskSummaryItemViewModel
                    {
                        ProjectId = prj.Id,
                        Code = prj.Code,
                        Name = prj.Name,
                        LeadName = prj.Lead?.Name ?? "Unassigned",
                        Status = prj.Status,
                        Priority = prj.Priority,
                        ProgressPercent = prj.ProgressPercent,
                        PlannedEndDate = prj.PlannedEndDate,
                        IsOverdue = health.IsOverdue,
                        DaysOverdue = health.DaysOverdue,
                        IsAtRisk = health.IsAtRisk,
                        AtRiskReasons = health.AtRiskReasons
                    });
                }
            }

            model.OverdueProjectsCount = overdueCount;
            model.AtRiskProjectsCount = atRiskCount;
            model.AtRiskAndOverdueProjects = riskItems
                .OrderByDescending(r => r.IsOverdue)
                .ThenByDescending(r => r.DaysOverdue)
                .ThenBy(r => r.PlannedEndDate)
                .ToList();

            // 3. Over-allocated employee count
            var activeProjectCountsByUser = await _context.ProjectAssignments
                .AsNoTracking()
                .Where(pa => pa.EndDate == null && !pa.Project.IsArchived && pa.User.IsActive)
                .GroupBy(pa => pa.UserId)
                .Select(g => new { UserId = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);

            model.OverAllocatedEmployeesCount = activeProjectCountsByUser
                .Count(x => _healthService.IsEmployeeOverAllocated(x.Count));

            // 4. Recent Reassignments (Last 10)
            model.RecentReassignments = await _context.Reassignments
                .Include(r => r.User)
                .Include(r => r.FromProject)
                .Include(r => r.ToProject)
                .Include(r => r.RoleOnNewProject)
                .Include(r => r.PerformedBy)
                .AsNoTracking()
                .OrderByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.Id)
                .Take(10)
                .Select(r => new ReassignmentHistoryItemViewModel
                {
                    Id = r.Id,
                    EmployeeId = r.UserId,
                    EmployeeName = r.User.Name,
                    EmployeeDepartment = r.User.Department,
                    IsEmployeeActive = r.User.IsActive,
                    OperationType = r.FromProjectId.HasValue && r.ToProjectId.HasValue
                        ? ReassignmentOperationType.Move
                        : (!r.FromProjectId.HasValue && r.ToProjectId.HasValue
                            ? ReassignmentOperationType.Add
                            : ReassignmentOperationType.Remove),
                    FromProjectId = r.FromProjectId,
                    FromProjectCode = r.FromProject != null ? r.FromProject.Code : null,
                    FromProjectName = r.FromProject != null ? r.FromProject.Name : null,
                    ToProjectId = r.ToProjectId,
                    ToProjectCode = r.ToProject != null ? r.ToProject.Code : null,
                    ToProjectName = r.ToProject != null ? r.ToProject.Name : null,
                    NewRoleName = r.RoleOnNewProject != null ? r.RoleOnNewProject.Name : null,
                    EffectiveDate = r.EffectiveDate,
                    Reason = r.Reason,
                    PerformedById = r.PerformedById,
                    PerformedByName = r.PerformedBy.Name,
                    CreatedAt = r.CreatedAt
                })
                .ToListAsync(cancellationToken);

            // 5. Recent Progress Updates (Last 10)
            model.RecentProgressUpdates = await _context.ProgressUpdates
                .Include(pu => pu.Project)
                .Include(pu => pu.CreatedBy)
                .AsNoTracking()
                .OrderByDescending(pu => pu.CreatedAt)
                .ThenByDescending(pu => pu.Id)
                .Take(10)
                .Select(pu => new RecentProgressUpdateItemViewModel
                {
                    Id = pu.Id,
                    ProjectId = pu.ProjectId,
                    ProjectCode = pu.Project.Code,
                    ProjectName = pu.Project.Name,
                    ProgressPercent = pu.ProgressPercent,
                    StatusAtTime = pu.StatusAtTime,
                    IsAutomated = pu.IsAutomated,
                    Note = pu.Note,
                    AuthorName = pu.CreatedBy.Name,
                    EffectiveDate = pu.EffectiveDate,
                    CreatedAt = pu.CreatedAt
                })
                .ToListAsync(cancellationToken);
        }
        else if (userId.HasValue)
        {
            // Personal Employee Dashboard: My Projects, My Open Tasks, Due Soon
            var uid = userId.Value;

            var myAssignments = await _context.ProjectAssignments
                .Include(pa => pa.Project)
                    .ThenInclude(p => p.Lead)
                .Include(pa => pa.RoleOnProject)
                .AsNoTracking()
                .Where(pa => pa.UserId == uid && pa.EndDate == null && !pa.Project.IsArchived)
                .OrderBy(pa => pa.Project.PlannedEndDate)
                .ToListAsync(cancellationToken);

            model.MyProjects = myAssignments.Select(pa => new EmployeeMyProjectItemViewModel
            {
                ProjectId = pa.ProjectId,
                Code = pa.Project.Code,
                Name = pa.Project.Name,
                RoleOnProject = pa.RoleOnProject.Name,
                LeadName = pa.Project.Lead?.Name ?? "Unassigned",
                Status = pa.Project.Status,
                ProgressPercent = pa.Project.ProgressPercent,
                StartDate = pa.StartDate,
                PlannedEndDate = pa.Project.PlannedEndDate,
                IsOverdue = pa.Project.Status != ProjectStatus.Completed &&
                            pa.Project.Status != ProjectStatus.Cancelled &&
                            pa.Project.PlannedEndDate < today
            }).ToList();

            var myOpenTasksRaw = await _context.ProjectTasks
                .Include(t => t.Project)
                .AsNoTracking()
                .Where(t => t.AssigneeId == uid &&
                            t.Status != ProjectTaskStatus.Done &&
                            t.Status != ProjectTaskStatus.Cancelled &&
                            !t.Project.IsArchived)
                .OrderBy(t => t.DueDate)
                .ToListAsync(cancellationToken);

            var taskItems = myOpenTasksRaw.Select(t =>
            {
                var daysDiff = t.DueDate.DayNumber - today.DayNumber;
                return new MyTaskItemViewModel
                {
                    TaskId = t.Id,
                    ProjectId = t.ProjectId,
                    ProjectCode = t.Project.Code,
                    ProjectName = t.Project.Name,
                    Title = t.Title,
                    Description = t.Description,
                    DueDate = t.DueDate,
                    Status = t.Status,
                    IsOverdue = t.DueDate < today,
                    DaysFromToday = daysDiff,
                    IsFlaggedFromReassignment = t.IsFlaggedFromReassignment,
                    DueBucket = t.DueDate < today ? "Overdue" : (daysDiff <= 7 ? "Due Soon" : "Upcoming")
                };
            }).ToList();

            model.MyOpenTasks = taskItems;
            model.MyDueSoonAndOverdueTasks = taskItems
                .Where(t => t.IsOverdue || t.DaysFromToday <= 7)
                .ToList();
        }

        return View(model);
    }

    private int? GetCurrentUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var id) ? id : null;
    }
}
