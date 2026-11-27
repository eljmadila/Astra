using System.Security.Claims;
using AspnetCoreMvcFull.Data;
using AspnetCoreMvcFull.Entities;
using AspnetCoreMvcFull.Services;
using AspnetCoreMvcFull.ViewModels.Projects;
using AspnetCoreMvcFull.ViewModels.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AspnetCoreMvcFull.Controllers;

[Authorize]
public class TasksController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IProgressTrackingService _progressService;
    private readonly IProjectScopingService _scopingService;

    public TasksController(
        ApplicationDbContext context,
        IProgressTrackingService progressService,
        IProjectScopingService scopingService)
    {
        _context = context;
        _progressService = progressService;
        _scopingService = scopingService;
    }

    // GET: /Tasks/MyTasks and /MyTasks
    [HttpGet("/Tasks/MyTasks")]
    [HttpGet("/MyTasks")]
    [HttpGet("/Tasks")]
    public async Task<IActionResult> MyTasks(
        string? statusFilter = null,
        bool includeCompleted = false,
        CancellationToken cancellationToken = default)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId.Value, cancellationToken);

        var query = _context.ProjectTasks
            .Include(t => t.Project)
            .AsNoTracking()
            .Where(t => t.AssigneeId == userId.Value && !t.Project.IsArchived);

        if (!includeCompleted)
        {
            query = query.Where(t => t.Status != ProjectTaskStatus.Done && t.Status != ProjectTaskStatus.Cancelled);
        }

        if (!string.IsNullOrWhiteSpace(statusFilter) &&
            Enum.TryParse<ProjectTaskStatus>(statusFilter, true, out var parsedStatus))
        {
            query = query.Where(t => t.Status == parsedStatus);
        }

        var rawTasks = await query
            .OrderBy(t => t.DueDate)
            .ThenBy(t => t.Project.Code)
            .ThenBy(t => t.Title)
            .ToListAsync(cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var endOfWeek = today.AddDays(7);

        var items = rawTasks.Select(t =>
        {
            var isOpen = t.Status != ProjectTaskStatus.Done && t.Status != ProjectTaskStatus.Cancelled;
            var isOverdue = isOpen && t.DueDate < today;
            var daysDiff = t.DueDate.DayNumber - today.DayNumber;

            string bucket = !isOpen
                ? "Completed / Cancelled"
                : (t.DueDate < today
                    ? "Overdue"
                    : (t.DueDate == today
                        ? "Due Today"
                        : (t.DueDate <= endOfWeek
                            ? "Due Within 7 Days"
                            : "Upcoming")));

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
                IsOverdue = isOverdue,
                DaysFromToday = daysDiff,
                IsFlaggedFromReassignment = t.IsFlaggedFromReassignment,
                DueBucket = bucket
            };
        }).ToList();

        var bucketOrder = new[]
        {
            "Overdue",
            "Due Today",
            "Due Within 7 Days",
            "Upcoming",
            "Completed / Cancelled"
        };

        var grouped = new Dictionary<string, List<MyTaskItemViewModel>>();
        foreach (var bucket in bucketOrder)
        {
            var bucketItems = items.Where(i => i.DueBucket == bucket).ToList();
            if (bucketItems.Count > 0)
            {
                grouped[bucket] = bucketItems;
            }
        }

        var openItems = items.Where(i => i.Status != ProjectTaskStatus.Done && i.Status != ProjectTaskStatus.Cancelled).ToList();

        var viewModel = new MyTasksIndexViewModel
        {
            UserName = user?.Name ?? User.Identity?.Name ?? "User",
            StatusFilter = statusFilter,
            IncludeCompleted = includeCompleted,
            TotalOpenCount = openItems.Count,
            OverdueCount = openItems.Count(i => i.IsOverdue),
            DueSoonCount = openItems.Count(i => !i.IsOverdue && i.DaysFromToday <= 7),
            BlockedCount = openItems.Count(i => i.Status == ProjectTaskStatus.Blocked),
            Tasks = items,
            GroupedByDueBucket = grouped
        };

        return View(viewModel);
    }

    // POST: /Tasks/UpdateMyTaskStatus
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateMyTaskStatus(
        [Bind("ProjectId,TaskId,NewStatus,ReturnUrl")] TaskStatusUpdateInputModel model,
        CancellationToken cancellationToken = default)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        if (User.IsInRole("Viewer") && !User.IsInRole("Admin") && !User.IsInRole("Manager") && !User.IsInRole("Employee"))
        {
            return Forbid();
        }

        var project = await _context.Projects
            .Include(p => p.ProjectAssignments)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == model.ProjectId, cancellationToken);

        if (project is null || !_scopingService.CanUserViewProject(project, User, userId))
        {
            return NotFound();
        }

        bool canManageProject = _scopingService.CanUserEditProject(project, User, userId);

        var result = await _progressService.UpdateTaskStatusAsync(
            model.ProjectId,
            model.TaskId,
            model.NewStatus,
            userId.Value,
            canManageProject,
            cancellationToken);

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
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Failed to update task status.";
        }
        else
        {
            TempData["SuccessMessage"] = $"Task status updated to {model.NewStatus}.";
        }

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return LocalRedirect(model.ReturnUrl);
        }

        return RedirectToAction(nameof(MyTasks));
    }

    private int? GetCurrentUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var id) ? id : null;
    }
}
