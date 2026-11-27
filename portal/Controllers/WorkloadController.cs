using AspnetCoreMvcFull.Data;
using AspnetCoreMvcFull.Entities;
using AspnetCoreMvcFull.Services;
using AspnetCoreMvcFull.ViewModels.Workload;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace AspnetCoreMvcFull.Controllers;

[Authorize(Policy = "RequireViewerRole")]
public class WorkloadController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IProjectHealthService _healthService;

    public WorkloadController(
        ApplicationDbContext context,
        IProjectHealthService healthService)
    {
        _context = context;
        _healthService = healthService;
    }

    // GET: /Workload (Admin, Manager, Viewer only)
    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        string? department = null,
        bool overAllocatedOnly = false,
        string sortBy = "projects",
        string sortDir = "desc",
        CancellationToken cancellationToken = default)
    {
        int threshold = _healthService.Options.OverAllocationMaxActiveProjects;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // 1. Load active users and their Identity roles in batch (no N+1)
        var activeUsers = await _context.Users
            .AsNoTracking()
            .Where(u => u.IsActive)
            .OrderBy(u => u.Name)
            .ToListAsync(cancellationToken);

        var userRolesRaw = await (
            from ur in _context.UserRoles.AsNoTracking()
            join r in _context.Roles.AsNoTracking() on ur.RoleId equals r.Id
            select new { ur.UserId, RoleName = r.Name ?? "Employee" }
        ).ToListAsync(cancellationToken);

        var roleMap = userRolesRaw
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => g.First().RoleName);

        // 2. Load active project assignments for active, non-archived projects
        var activeAssignments = await _context.ProjectAssignments
            .Include(pa => pa.Project)
            .AsNoTracking()
            .Where(pa => pa.EndDate == null && !pa.Project.IsArchived)
            .ToListAsync(cancellationToken);

        var assignmentsByUser = activeAssignments
            .GroupBy(pa => pa.UserId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(pa => pa.Project.Code).Distinct().OrderBy(c => c).ToList());

        // 3. Load open tasks across non-archived projects
        var openTasks = await _context.ProjectTasks
            .Include(t => t.Project)
            .AsNoTracking()
            .Where(t => t.AssigneeId != null &&
                        t.Status != ProjectTaskStatus.Done &&
                        t.Status != ProjectTaskStatus.Cancelled &&
                        !t.Project.IsArchived)
            .ToListAsync(cancellationToken);

        var tasksByUser = openTasks
            .GroupBy(t => t.AssigneeId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        var rows = activeUsers.Select(u =>
        {
            var projectCodes = assignmentsByUser.TryGetValue(u.Id, out var codes) ? codes : new List<string>();
            var userTasks = tasksByUser.TryGetValue(u.Id, out var tList) ? tList : new List<ProjectTask>();
            int activeCount = projectCodes.Count;
            bool isOver = _healthService.IsEmployeeOverAllocated(activeCount);
            int barPercent = threshold > 0
                ? Math.Min(100, (int)Math.Round(activeCount * 100.0 / (threshold + 1), MidpointRounding.AwayFromZero))
                : 0;

            return new EmployeeWorkloadRowViewModel
            {
                EmployeeId = u.Id,
                Name = u.Name,
                Email = u.Email ?? string.Empty,
                Department = u.Department,
                SystemRole = roleMap.TryGetValue(u.Id, out var r) ? r : "Employee",
                ActiveProjectsCount = activeCount,
                ActiveProjectCodes = projectCodes,
                OpenTasksCount = userTasks.Count,
                OverdueTasksCount = userTasks.Count(t => t.DueDate < today),
                BlockedTasksCount = userTasks.Count(t => t.Status == ProjectTaskStatus.Blocked),
                IsOverAllocated = isOver,
                AllocationBarPercent = barPercent
            };
        }).ToList();

        int totalStaff = rows.Count;
        int overAllocatedStaff = rows.Count(r => r.IsOverAllocated);
        int availableStaff = rows.Count(r => !r.IsOverAllocated);

        // Apply filters
        var filtered = rows.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = filtered.Where(r =>
                r.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                r.Email.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                r.Department.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(department))
        {
            filtered = filtered.Where(r => r.Department.Equals(department, StringComparison.OrdinalIgnoreCase));
        }

        if (overAllocatedOnly)
        {
            filtered = filtered.Where(r => r.IsOverAllocated);
        }

        bool isAsc = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);
        filtered = (sortBy?.ToLowerInvariant()) switch
        {
            "name" => isAsc ? filtered.OrderBy(r => r.Name) : filtered.OrderByDescending(r => r.Name),
            "department" => isAsc ? filtered.OrderBy(r => r.Department).ThenBy(r => r.Name) : filtered.OrderByDescending(r => r.Department).ThenBy(r => r.Name),
            "tasks" => isAsc ? filtered.OrderBy(r => r.OpenTasksCount).ThenBy(r => r.Name) : filtered.OrderByDescending(r => r.OpenTasksCount).ThenBy(r => r.Name),
            _ => isAsc
                ? filtered.OrderBy(r => r.ActiveProjectsCount).ThenBy(r => r.OpenTasksCount).ThenBy(r => r.Name)
                : filtered.OrderByDescending(r => r.ActiveProjectsCount).ThenByDescending(r => r.OpenTasksCount).ThenBy(r => r.Name)
        };

        var departments = activeUsers
            .Select(u => u.Department)
            .Distinct()
            .OrderBy(d => d)
            .Select(d => new SelectListItem(d, d, string.Equals(d, department, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        var viewModel = new WorkloadIndexViewModel
        {
            Employees = filtered.ToList(),
            OverAllocationThreshold = threshold,
            TotalActiveStaffCount = totalStaff,
            OverAllocatedStaffCount = overAllocatedStaff,
            AvailableStaffCount = availableStaff,
            Search = search,
            Department = department,
            OverAllocatedOnly = overAllocatedOnly,
            SortBy = sortBy ?? "projects",
            SortDir = sortDir ?? "desc",
            DepartmentOptions = departments
        };

        return View(viewModel);
    }
}
