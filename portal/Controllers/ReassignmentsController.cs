using System.Security.Claims;
using AspnetCoreMvcFull.Data;
using AspnetCoreMvcFull.Entities;
using AspnetCoreMvcFull.Services;
using AspnetCoreMvcFull.ViewModels.Reassignments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace AspnetCoreMvcFull.Controllers;

[Authorize]
public class ReassignmentsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IReassignmentService _reassignmentService;
    private readonly IOpenTaskSource _openTaskSource;

    public ReassignmentsController(
        ApplicationDbContext context,
        IReassignmentService reassignmentService,
        IOpenTaskSource openTaskSource)
    {
        _context = context;
        _reassignmentService = reassignmentService;
        _openTaskSource = openTaskSource;
    }

    // GET: /Reassignments (Admin, Manager, Viewer)
    [HttpGet]
    [Authorize(Policy = "RequireViewerRole")]
    public async Task<IActionResult> Index(
        string? search = null,
        int? employeeId = null,
        int? projectId = null,
        int? performedById = null,
        string? operationType = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        string sortBy = "date",
        string sortDir = "desc",
        int page = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 5, 100);

        var query = _context.Reassignments
            .Include(r => r.User)
            .Include(r => r.FromProject)
            .Include(r => r.ToProject)
            .Include(r => r.RoleOnNewProject)
            .Include(r => r.PerformedBy)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(r =>
                r.User.Name.Contains(term) ||
                r.Reason.Contains(term) ||
                (r.FromProject != null && (r.FromProject.Code.Contains(term) || r.FromProject.Name.Contains(term))) ||
                (r.ToProject != null && (r.ToProject.Code.Contains(term) || r.ToProject.Name.Contains(term))));
        }

        if (employeeId.HasValue)
        {
            query = query.Where(r => r.UserId == employeeId.Value);
        }

        if (projectId.HasValue)
        {
            query = query.Where(r => r.FromProjectId == projectId.Value || r.ToProjectId == projectId.Value);
        }

        if (performedById.HasValue)
        {
            query = query.Where(r => r.PerformedById == performedById.Value);
        }

        if (!string.IsNullOrWhiteSpace(operationType))
        {
            query = operationType.ToLowerInvariant() switch
            {
                "move" => query.Where(r => r.FromProjectId != null && r.ToProjectId != null),
                "add" => query.Where(r => r.FromProjectId == null && r.ToProjectId != null),
                "remove" => query.Where(r => r.FromProjectId != null && r.ToProjectId == null),
                _ => query
            };
        }

        if (fromDate.HasValue)
        {
            query = query.Where(r => r.EffectiveDate >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            query = query.Where(r => r.EffectiveDate <= toDate.Value);
        }

        bool isAsc = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);
        query = (sortBy?.ToLowerInvariant()) switch
        {
            "employee" => isAsc
                ? query.OrderBy(r => r.User.Name).ThenByDescending(r => r.EffectiveDate)
                : query.OrderByDescending(r => r.User.Name).ThenByDescending(r => r.EffectiveDate),
            "operator" => isAsc
                ? query.OrderBy(r => r.PerformedBy.Name).ThenByDescending(r => r.EffectiveDate)
                : query.OrderByDescending(r => r.PerformedBy.Name).ThenByDescending(r => r.EffectiveDate),
            "created" => isAsc
                ? query.OrderBy(r => r.CreatedAt).ThenBy(r => r.Id)
                : query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id),
            _ => isAsc
                ? query.OrderBy(r => r.EffectiveDate).ThenBy(r => r.CreatedAt).ThenBy(r => r.Id)
                : query.OrderByDescending(r => r.EffectiveDate).ThenByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
        };

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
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
                TasksHandling = r.TasksHandling,
                OpenTasksAffectedCount = r.OpenTasksAffectedCount,
                AdminOverrideReason = r.AdminOverrideReason,
                PerformedById = r.PerformedById,
                PerformedByName = r.PerformedBy.Name,
                CreatedAt = r.CreatedAt
            })
            .ToListAsync(cancellationToken);

        var employees = await _context.Users
            .AsNoTracking()
            .OrderBy(u => u.Name)
            .Select(u => new SelectListItem($"{u.Name} ({u.Department})", u.Id.ToString(), employeeId == u.Id))
            .ToListAsync(cancellationToken);

        var projects = await _context.Projects
            .AsNoTracking()
            .OrderBy(p => p.Code)
            .Select(p => new SelectListItem($"{p.Code} — {p.Name}", p.Id.ToString(), projectId == p.Id))
            .ToListAsync(cancellationToken);

        var operators = await _context.Users
            .AsNoTracking()
            .Where(u => _context.Reassignments.Any(r => r.PerformedById == u.Id))
            .OrderBy(u => u.Name)
            .Select(u => new SelectListItem(u.Name, u.Id.ToString(), performedById == u.Id))
            .ToListAsync(cancellationToken);

        var viewModel = new ReassignmentHistoryIndexViewModel
        {
            Items = items,
            Search = search,
            EmployeeId = employeeId,
            ProjectId = projectId,
            PerformedById = performedById,
            OperationType = operationType,
            FromDate = fromDate,
            ToDate = toDate,
            SortBy = sortBy ?? "date",
            SortDir = sortDir ?? "desc",
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            Employees = employees,
            Projects = projects,
            Operators = operators,
            CanReassign = User.IsInRole("Admin") || User.IsInRole("Manager")
        };

        return View(viewModel);
    }

    // GET: /Reassignments/Wizard (and /Reassignments/Create)
    [HttpGet]
    [Authorize(Policy = "RequireManagerRole")]
    public async Task<IActionResult> Wizard(
        int? userId = null,
        int? fromProjectId = null,
        int? toProjectId = null,
        string? operation = null,
        CancellationToken cancellationToken = default)
    {
        var op = operation;
        if (string.IsNullOrWhiteSpace(op))
        {
            if (fromProjectId.HasValue && toProjectId.HasValue) op = "Move";
            else if (!fromProjectId.HasValue && toProjectId.HasValue) op = "Add";
            else op = "Move";
        }

        var defaultRoleId = await _context.ProjectRoles
            .AsNoTracking()
            .Where(r => r.IsActive && r.Name == "Developer")
            .Select(r => (int?)r.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var model = new ReassignmentWizardViewModel
        {
            EmployeeId = userId,
            FromProjectId = fromProjectId,
            ToProjectId = toProjectId,
            RoleOnNewProjectId = defaultRoleId,
            OperationType = op,
            EffectiveDate = DateOnly.FromDateTime(DateTime.UtcNow),
            SendNotifications = true,
            TasksHandling = TasksHandlingMode.Unassigned
        };

        await PopulateWizardReferenceDataAsync(model, cancellationToken);
        return View("Wizard", model);
    }

    [HttpGet]
    [Authorize(Policy = "RequireManagerRole")]
    public Task<IActionResult> Create(
        int? userId = null,
        int? fromProjectId = null,
        int? toProjectId = null,
        string? operation = null,
        CancellationToken cancellationToken = default)
        => Wizard(userId, fromProjectId, toProjectId, operation, cancellationToken);

    // POST: /Reassignments/Wizard
    [HttpPost]
    [Authorize(Policy = "RequireManagerRole")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Wizard(
        [Bind("EmployeeId,OperationType,FromProjectId,ToProjectId,RoleOnNewProjectId,EffectiveDate,Reason,TasksHandling,SendNotifications,AdminOverrideReason")]
        ReassignmentWizardViewModel model,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = GetCurrentUserId();
        if (!currentUserId.HasValue)
        {
            return Forbid();
        }

        var isAdmin = User.IsInRole("Admin");
        var isManager = User.IsInRole("Manager") || isAdmin;

        // Normalize From/To based on selected OperationType
        var op = model.OperationType?.Trim() ?? "Move";
        int? fromProjectId = op.Equals("Add", StringComparison.OrdinalIgnoreCase) ? null : model.FromProjectId;
        int? toProjectId = op.Equals("Remove", StringComparison.OrdinalIgnoreCase) ? null : model.ToProjectId;

        if (!model.EmployeeId.HasValue)
        {
            ModelState.AddModelError(nameof(model.EmployeeId), "Please select an active employee.");
        }

        if (op.Equals("Move", StringComparison.OrdinalIgnoreCase) && (!fromProjectId.HasValue || !toProjectId.HasValue))
        {
            ModelState.AddModelError(string.Empty, "Moving an employee requires selecting both a Source Project ('From') and a Destination Project ('To').");
        }
        else if (op.Equals("Add", StringComparison.OrdinalIgnoreCase) && !toProjectId.HasValue)
        {
            ModelState.AddModelError(nameof(model.ToProjectId), "Please select a destination project to assign the employee to.");
        }
        else if (op.Equals("Remove", StringComparison.OrdinalIgnoreCase) && !fromProjectId.HasValue)
        {
            ModelState.AddModelError(nameof(model.FromProjectId), "Please select the source project to remove the employee from.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateWizardReferenceDataAsync(model, cancellationToken);
            return View("Wizard", model);
        }

        var command = new ReassignmentCommand
        {
            EmployeeId = model.EmployeeId!.Value,
            FromProjectId = fromProjectId,
            ToProjectId = toProjectId,
            RoleOnNewProjectId = toProjectId.HasValue ? model.RoleOnNewProjectId : null,
            EffectiveDate = model.EffectiveDate,
            Reason = model.Reason,
            TasksHandling = model.TasksHandling,
            SendNotifications = model.SendNotifications,
            AdminOverrideReason = model.AdminOverrideReason,
            PerformedByUserId = currentUserId.Value,
            IsAdmin = isAdmin,
            IsManager = isManager
        };

        var result = await _reassignmentService.ExecuteReassignmentAsync(command, cancellationToken);

        if (result.IsForbidden)
        {
            return Forbid();
        }

        if (result.IsNotFound)
        {
            return NotFound();
        }

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Reassignment could not be completed.");
            await PopulateWizardReferenceDataAsync(model, cancellationToken);
            return View("Wizard", model);
        }

        TempData["SuccessMessage"] = "Reassignment completed atomically and logged to the immutable audit trail.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateWizardReferenceDataAsync(ReassignmentWizardViewModel model, CancellationToken cancellationToken)
    {
        var currentUserId = GetCurrentUserId() ?? 0;
        var isAdmin = User.IsInRole("Admin");

        model.IsAdmin = isAdmin;
        model.ManagerMaxBackdateDays = _reassignmentService.GetManagerMaxBackdateDays();

        var activeEmployees = await _context.Users
            .AsNoTracking()
            .Where(u => u.IsActive)
            .OrderBy(u => u.Name)
            .ToListAsync(cancellationToken);

        model.ActiveEmployees = activeEmployees
            .Select(u => new SelectListItem($"{u.Name} ({u.Department}) — {u.Email}", u.Id.ToString(), model.EmployeeId == u.Id))
            .ToList();

        model.ActiveRoles = await _context.ProjectRoles
            .AsNoTracking()
            .Where(r => r.IsActive)
            .OrderBy(r => r.Name)
            .Select(r => new SelectListItem(r.Name, r.Id.ToString(), model.RoleOnNewProjectId == r.Id))
            .ToListAsync(cancellationToken);

        var projects = await _context.Projects
            .AsNoTracking()
            .Where(p => !p.IsArchived || isAdmin)
            .OrderBy(p => p.Code)
            .ToListAsync(cancellationToken);

        model.DestinationProjects = projects
            .Select(p => new DestinationProjectOptionViewModel
            {
                ProjectId = p.Id,
                ProjectCode = p.Code,
                ProjectName = p.Name,
                Status = p.Status,
                IsArchived = p.IsArchived,
                CallerCanAssignInto = isAdmin || p.LeadId == currentUserId
            })
            .ToList();

        var activeAssignments = await _context.ProjectAssignments
            .Include(pa => pa.Project)
            .Include(pa => pa.RoleOnProject)
            .AsNoTracking()
            .Where(pa => pa.EndDate == null)
            .OrderBy(pa => pa.Project.Code)
            .ToListAsync(cancellationToken);

        var map = new Dictionary<int, List<EmployeeCurrentAssignmentOptionViewModel>>();
        foreach (var emp in activeEmployees)
        {
            map[emp.Id] = new List<EmployeeCurrentAssignmentOptionViewModel>();
        }

        foreach (var pa in activeAssignments)
        {
            if (!map.TryGetValue(pa.UserId, out var list))
            {
                list = new List<EmployeeCurrentAssignmentOptionViewModel>();
                map[pa.UserId] = list;
            }

            var openTasks = await _openTaskSource.GetOpenTaskCountAsync(pa.ProjectId, pa.UserId, cancellationToken);
            list.Add(new EmployeeCurrentAssignmentOptionViewModel
            {
                AssignmentId = pa.Id,
                ProjectId = pa.ProjectId,
                ProjectCode = pa.Project.Code,
                ProjectName = pa.Project.Name,
                RoleName = pa.RoleOnProject.Name,
                StartDate = pa.StartDate,
                IsProjectLead = pa.Project.LeadId == pa.UserId,
                CallerCanMoveOut = isAdmin || pa.Project.LeadId == currentUserId,
                OpenTasksCount = openTasks
            });
        }

        model.EmployeeAssignmentsMap = map;
    }

    private int? GetCurrentUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var id) ? id : null;
    }
}

