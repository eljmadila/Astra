using AspnetCoreMvcFull.Data;
using AspnetCoreMvcFull.Entities;
using Microsoft.EntityFrameworkCore;

namespace AspnetCoreMvcFull.Services;

/// <summary>
/// Real database-backed implementation of IOpenTaskSource for Week 4's reassignment hook (completed in Week 5).
/// When an employee is reassigned off a project, their open tasks on that project are either unassigned
/// or kept assigned and flagged (IsFlaggedFromReassignment = true).
/// </summary>
public class DatabaseOpenTaskSource : IOpenTaskSource
{
    private readonly ApplicationDbContext _context;

    public DatabaseOpenTaskSource(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<int> GetOpenTaskCountAsync(int projectId, int userId, CancellationToken cancellationToken = default)
    {
        return await _context.ProjectTasks
            .CountAsync(
                t => t.ProjectId == projectId &&
                     t.AssigneeId == userId &&
                     t.Status != ProjectTaskStatus.Done &&
                     t.Status != ProjectTaskStatus.Cancelled,
                cancellationToken);
    }

    public async Task HandleTasksOnReassignmentAsync(
        int projectId,
        int userId,
        TasksHandlingMode handlingMode,
        CancellationToken cancellationToken = default)
    {
        var openTasks = await _context.ProjectTasks
            .Where(t => t.ProjectId == projectId &&
                        t.AssigneeId == userId &&
                        t.Status != ProjectTaskStatus.Done &&
                        t.Status != ProjectTaskStatus.Cancelled)
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        foreach (var task in openTasks)
        {
            if (handlingMode == TasksHandlingMode.Unassigned)
            {
                task.AssigneeId = null;
                task.IsFlaggedFromReassignment = false;
            }
            else
            {
                // Kept assigned and flagged for lead review
                task.IsFlaggedFromReassignment = true;
            }
            task.UpdatedAt = now;
        }
    }
}

public record ProgressOperationResult(
    bool Succeeded,
    string? ErrorMessage = null,
    bool IsForbidden = false,
    bool IsNotFound = false,
    bool IsConcurrencyConflict = false,
    bool RequiresCompletionConfirmation = false,
    int IncompleteTasksCount = 0,
    int IncompleteMilestonesCount = 0,
    ProjectTask? CurrentDatabaseTask = null,
    int? AffectedEntityId = null)
{
    public static ProgressOperationResult Success(int? entityId = null) => new(true, AffectedEntityId: entityId);
    public static ProgressOperationResult Failure(string message) => new(false, ErrorMessage: message);
    public static ProgressOperationResult Forbidden(string message) => new(false, ErrorMessage: message, IsForbidden: true);
    public static ProgressOperationResult NotFound(string message) => new(false, ErrorMessage: message, IsNotFound: true);
}

public record MilestoneInputDto(
    int ProjectId,
    string Title,
    DateOnly DueDate,
    bool Completed = false,
    DateOnly? CompletedOn = null);

public record TaskInputDto(
    int ProjectId,
    string Title,
    string? Description,
    int? AssigneeId,
    DateOnly DueDate,
    ProjectTaskStatus Status = ProjectTaskStatus.ToDo,
    string? RowVersionBase64 = null);

public record ManualProgressUpdateDto(
    int ProjectId,
    ProjectStatus NewStatus,
    int? NewProgressPercent,
    string Note,
    DateOnly EffectiveDate,
    bool ConfirmCompleteWithIncompleteItems = false,
    bool SetProgressTo100OnComplete = true);

public interface IProgressTrackingService
{
    /// <summary>
    /// Pure deterministic calculation of Derived Progress %:
    /// - If tasks exist on the project: completed (Done) tasks / total non-cancelled tasks (0 if all tasks are cancelled).
    /// - If no tasks exist on the project: fall back to milestones (completed milestones / total milestones).
    /// - If neither exist: 0.
    /// </summary>
    int CalculateDerivedProgressPercent(
        IReadOnlyCollection<ProjectTask> tasks,
        IReadOnlyCollection<Milestone> milestones);

    Task<int> RecalculateAndLogDerivedProgressAsync(
        int projectId,
        int performedByUserId,
        string triggerDescription,
        CancellationToken cancellationToken = default);

    Task<ProgressOperationResult> SwitchProgressModeAsync(
        int projectId,
        ProgressMode newMode,
        int performedByUserId,
        CancellationToken cancellationToken = default);

    Task<ProgressOperationResult> RecordManualProgressUpdateAsync(
        ManualProgressUpdateDto input,
        int performedByUserId,
        CancellationToken cancellationToken = default);

    // Milestones
    Task<ProgressOperationResult> CreateMilestoneAsync(
        MilestoneInputDto input,
        int performedByUserId,
        CancellationToken cancellationToken = default);

    Task<ProgressOperationResult> UpdateMilestoneAsync(
        int milestoneId,
        MilestoneInputDto input,
        int performedByUserId,
        CancellationToken cancellationToken = default);

    Task<ProgressOperationResult> ToggleMilestoneCompletionAsync(
        int projectId,
        int milestoneId,
        bool completed,
        DateOnly? completedOn,
        int performedByUserId,
        CancellationToken cancellationToken = default);

    Task<ProgressOperationResult> ReorderMilestoneAsync(
        int projectId,
        int milestoneId,
        string direction,
        int performedByUserId,
        CancellationToken cancellationToken = default);

    Task<ProgressOperationResult> DeleteMilestoneAsync(
        int projectId,
        int milestoneId,
        int performedByUserId,
        CancellationToken cancellationToken = default);

    // Tasks
    Task<ProgressOperationResult> CreateTaskAsync(
        TaskInputDto input,
        int performedByUserId,
        CancellationToken cancellationToken = default);

    Task<ProgressOperationResult> UpdateTaskAsync(
        int taskId,
        TaskInputDto input,
        int performedByUserId,
        bool forceOverwriteConcurrency = false,
        CancellationToken cancellationToken = default);

    Task<ProgressOperationResult> CancelTaskAsync(
        int projectId,
        int taskId,
        int performedByUserId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Spec Section 4.5 / Week 5 Task 3:
    /// Employees can update the status of ONLY their own assigned tasks;
    /// Project Leads and Admins can update the status of any task on projects they manage.
    /// </summary>
    Task<ProgressOperationResult> UpdateTaskStatusAsync(
        int projectId,
        int taskId,
        ProjectTaskStatus newStatus,
        int performedByUserId,
        bool callerCanManageProject,
        CancellationToken cancellationToken = default);

    Task<(int OpenTasksCount, int IncompleteMilestonesCount)> GetIncompleteDeliverablesCountAsync(
        int projectId,
        CancellationToken cancellationToken = default);
}

public class ProgressTrackingService : IProgressTrackingService
{
    private readonly ApplicationDbContext _context;
    private readonly IAuditService _auditService;

    public ProgressTrackingService(ApplicationDbContext context, IAuditService auditService)
    {
        _context = context;
        _auditService = auditService;
    }

    public int CalculateDerivedProgressPercent(
        IReadOnlyCollection<ProjectTask> tasks,
        IReadOnlyCollection<Milestone> milestones)
    {
        if (tasks is not null && tasks.Count > 0)
        {
            var nonCancelled = tasks.Where(t => t.Status != ProjectTaskStatus.Cancelled).ToList();
            if (nonCancelled.Count == 0)
            {
                return 0;
            }

            var doneCount = nonCancelled.Count(t => t.Status == ProjectTaskStatus.Done);
            return (int)Math.Round(doneCount * 100.0 / nonCancelled.Count, MidpointRounding.AwayFromZero);
        }

        if (milestones is not null && milestones.Count > 0)
        {
            var completedCount = milestones.Count(m => m.Completed);
            return (int)Math.Round(completedCount * 100.0 / milestones.Count, MidpointRounding.AwayFromZero);
        }

        return 0;
    }

    public async Task<int> RecalculateAndLogDerivedProgressAsync(
        int projectId,
        int performedByUserId,
        string triggerDescription,
        CancellationToken cancellationToken = default)
    {
        var project = await _context.Projects
            .Include(p => p.Tasks)
            .Include(p => p.Milestones)
            .FirstOrDefaultAsync(p => p.Id == projectId, cancellationToken);

        if (project is null)
        {
            return 0;
        }

        int derivedPercent = CalculateDerivedProgressPercent(project.Tasks.ToList(), project.Milestones.ToList());

        if (project.ProgressMode != ProgressMode.Derived)
        {
            return derivedPercent;
        }

        int oldPercent = project.ProgressPercent;
        if (oldPercent != derivedPercent)
        {
            project.ProgressPercent = derivedPercent;
            project.UpdatedAt = DateTime.UtcNow;

            var autoUpdate = new ProgressUpdate
            {
                ProjectId = project.Id,
                Note = $"[Derived Mode Auto-Calculation] {triggerDescription} ({oldPercent}% → {derivedPercent}%).",
                ProgressPercent = derivedPercent,
                StatusAtTime = project.Status,
                ProgressModeAtTime = ProgressMode.Derived,
                IsAutomated = true,
                EffectiveDate = DateOnly.FromDateTime(DateTime.UtcNow),
                CreatedById = performedByUserId,
                CreatedAt = DateTime.UtcNow
            };

            _context.ProgressUpdates.Add(autoUpdate);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return derivedPercent;
    }

    public async Task<ProgressOperationResult> SwitchProgressModeAsync(
        int projectId,
        ProgressMode newMode,
        int performedByUserId,
        CancellationToken cancellationToken = default)
    {
        var project = await _context.Projects
            .Include(p => p.Tasks)
            .Include(p => p.Milestones)
            .FirstOrDefaultAsync(p => p.Id == projectId, cancellationToken);

        if (project is null)
        {
            return ProgressOperationResult.NotFound("Project not found.");
        }

        var oldMode = project.ProgressMode;
        var oldPercent = project.ProgressPercent;
        project.ProgressMode = newMode;
        project.UpdatedAt = DateTime.UtcNow;

        if (newMode == ProgressMode.Derived)
        {
            project.ProgressPercent = CalculateDerivedProgressPercent(project.Tasks.ToList(), project.Milestones.ToList());
        }

        var updateLog = new ProgressUpdate
        {
            ProjectId = project.Id,
            Note = $"Progress calculation mode switched from {oldMode} to {newMode} ({oldPercent}% → {project.ProgressPercent}%).",
            ProgressPercent = project.ProgressPercent,
            StatusAtTime = project.Status,
            ProgressModeAtTime = newMode,
            IsAutomated = true,
            EffectiveDate = DateOnly.FromDateTime(DateTime.UtcNow),
            CreatedById = performedByUserId,
            CreatedAt = DateTime.UtcNow
        };

        _context.ProgressUpdates.Add(updateLog);
        await _context.SaveChangesAsync(cancellationToken);

        await _auditService.LogAsync(
            action: "ProgressModeChanged",
            entity: "Project",
            entityId: project.Id.ToString(),
            details: new
            {
                project.Code,
                OldMode = oldMode.ToString(),
                NewMode = newMode.ToString(),
                OldPercent = oldPercent,
                NewPercent = project.ProgressPercent
            },
            userId: performedByUserId,
            cancellationToken: cancellationToken);

        return ProgressOperationResult.Success(project.Id);
    }

    public async Task<(int OpenTasksCount, int IncompleteMilestonesCount)> GetIncompleteDeliverablesCountAsync(
        int projectId,
        CancellationToken cancellationToken = default)
    {
        var openTasks = await _context.ProjectTasks
            .CountAsync(
                t => t.ProjectId == projectId &&
                     t.Status != ProjectTaskStatus.Done &&
                     t.Status != ProjectTaskStatus.Cancelled,
                cancellationToken);

        var incompleteMilestones = await _context.Milestones
            .CountAsync(m => m.ProjectId == projectId && !m.Completed, cancellationToken);

        return (openTasks, incompleteMilestones);
    }

    public async Task<ProgressOperationResult> RecordManualProgressUpdateAsync(
        ManualProgressUpdateDto input,
        int performedByUserId,
        CancellationToken cancellationToken = default)
    {
        var project = await _context.Projects
            .Include(p => p.Tasks)
            .Include(p => p.Milestones)
            .FirstOrDefaultAsync(p => p.Id == input.ProjectId, cancellationToken);

        if (project is null)
        {
            return ProgressOperationResult.NotFound("Project not found.");
        }

        var trimmedNote = input.Note?.Trim() ?? string.Empty;
        if (trimmedNote.Length < 3 || trimmedNote.Length > 1000)
        {
            return ProgressOperationResult.Failure("A progress update note between 3 and 1000 characters is required.");
        }

        // Check incomplete tasks/milestones warning when marking project Completed
        if (input.NewStatus == ProjectStatus.Completed && project.Status != ProjectStatus.Completed)
        {
            var (openTasks, incompleteMilestones) = await GetIncompleteDeliverablesCountAsync(project.Id, cancellationToken);
            if ((openTasks > 0 || incompleteMilestones > 0) && !input.ConfirmCompleteWithIncompleteItems)
            {
                return new ProgressOperationResult(
                    Succeeded: false,
                    ErrorMessage: $"This project still has {openTasks} incomplete task(s) and {incompleteMilestones} incomplete milestone(s). Please confirm if you still wish to mark the project Completed.",
                    RequiresCompletionConfirmation: true,
                    IncompleteTasksCount: openTasks,
                    IncompleteMilestonesCount: incompleteMilestones);
            }
        }

        int oldPercent = project.ProgressPercent;
        var oldStatus = project.Status;
        int resultingPercent;

        if (project.ProgressMode == ProgressMode.Derived)
        {
            resultingPercent = CalculateDerivedProgressPercent(project.Tasks.ToList(), project.Milestones.ToList());
            if (input.NewStatus == ProjectStatus.Completed && input.SetProgressTo100OnComplete)
            {
                resultingPercent = 100;
            }
        }
        else
        {
            resultingPercent = input.NewProgressPercent ?? project.ProgressPercent;
            if (resultingPercent < 0 || resultingPercent > 100)
            {
                return ProgressOperationResult.Failure("Progress percentage must be between 0 and 100.");
            }
            if (input.NewStatus == ProjectStatus.Completed && input.SetProgressTo100OnComplete)
            {
                resultingPercent = 100;
            }
        }

        // Reopening rule from Week 2: reopening a Completed project clears ActualEndDate
        if ((oldStatus == ProjectStatus.Completed || oldStatus == ProjectStatus.Cancelled) &&
            input.NewStatus != ProjectStatus.Completed &&
            input.NewStatus != ProjectStatus.Cancelled)
        {
            project.ActualEndDate = null;
        }
        else if ((input.NewStatus == ProjectStatus.Completed || input.NewStatus == ProjectStatus.Cancelled) &&
                 !project.ActualEndDate.HasValue)
        {
            project.ActualEndDate = input.EffectiveDate >= project.StartDate
                ? input.EffectiveDate
                : DateOnly.FromDateTime(DateTime.UtcNow);
        }

        project.Status = input.NewStatus;
        project.ProgressPercent = resultingPercent;
        project.UpdatedAt = DateTime.UtcNow;

        var progressUpdate = new ProgressUpdate
        {
            ProjectId = project.Id,
            Note = trimmedNote,
            ProgressPercent = resultingPercent,
            StatusAtTime = project.Status,
            ProgressModeAtTime = project.ProgressMode,
            IsAutomated = false,
            EffectiveDate = input.EffectiveDate,
            CreatedById = performedByUserId,
            CreatedAt = DateTime.UtcNow
        };

        _context.ProgressUpdates.Add(progressUpdate);
        await _context.SaveChangesAsync(cancellationToken);

        await _auditService.LogAsync(
            action: "ProgressUpdated",
            entity: "Project",
            entityId: project.Id.ToString(),
            details: new
            {
                project.Code,
                ProgressUpdateId = progressUpdate.Id,
                Before = new { Status = oldStatus.ToString(), ProgressPercent = oldPercent },
                After = new { Status = project.Status.ToString(), ProgressPercent = project.ProgressPercent },
                Note = trimmedNote,
                EffectiveDate = input.EffectiveDate.ToString("yyyy-MM-dd")
            },
            userId: performedByUserId,
            cancellationToken: cancellationToken);

        return ProgressOperationResult.Success(progressUpdate.Id);
    }

    public async Task<ProgressOperationResult> CreateMilestoneAsync(
        MilestoneInputDto input,
        int performedByUserId,
        CancellationToken cancellationToken = default)
    {
        var project = await _context.Projects
            .FirstOrDefaultAsync(p => p.Id == input.ProjectId, cancellationToken);

        if (project is null)
        {
            return ProgressOperationResult.NotFound("Project not found.");
        }

        var trimmedTitle = input.Title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedTitle) || trimmedTitle.Length > 200)
        {
            return ProgressOperationResult.Failure("Milestone title is required (up to 200 characters).");
        }

        var maxOrder = await _context.Milestones
            .Where(m => m.ProjectId == input.ProjectId)
            .Select(m => (int?)m.DisplayOrder)
            .MaxAsync(cancellationToken) ?? 0;

        var now = DateTime.UtcNow;
        var milestone = new Milestone
        {
            ProjectId = input.ProjectId,
            Title = trimmedTitle,
            DueDate = input.DueDate,
            Completed = input.Completed,
            CompletedOn = input.Completed ? (input.CompletedOn ?? DateOnly.FromDateTime(now)) : null,
            DisplayOrder = maxOrder + 1,
            CreatedAt = now,
            UpdatedAt = now
        };

        _context.Milestones.Add(milestone);
        await _context.SaveChangesAsync(cancellationToken);

        await _auditService.LogAsync(
            action: "MilestoneCreated",
            entity: "Milestone",
            entityId: milestone.Id.ToString(),
            details: new
            {
                ProjectId = project.Id,
                ProjectCode = project.Code,
                milestone.Title,
                DueDate = milestone.DueDate.ToString("yyyy-MM-dd"),
                milestone.Completed,
                CompletedOn = milestone.CompletedOn?.ToString("yyyy-MM-dd")
            },
            userId: performedByUserId,
            cancellationToken: cancellationToken);

        await RecalculateAndLogDerivedProgressAsync(
            project.Id,
            performedByUserId,
            $"Milestone '{milestone.Title}' added",
            cancellationToken);

        return ProgressOperationResult.Success(milestone.Id);
    }

    public async Task<ProgressOperationResult> UpdateMilestoneAsync(
        int milestoneId,
        MilestoneInputDto input,
        int performedByUserId,
        CancellationToken cancellationToken = default)
    {
        var milestone = await _context.Milestones
            .Include(m => m.Project)
            .FirstOrDefaultAsync(m => m.Id == milestoneId && m.ProjectId == input.ProjectId, cancellationToken);

        if (milestone is null)
        {
            return ProgressOperationResult.NotFound("Milestone not found on this project.");
        }

        var trimmedTitle = input.Title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedTitle) || trimmedTitle.Length > 200)
        {
            return ProgressOperationResult.Failure("Milestone title is required (up to 200 characters).");
        }

        var before = new
        {
            milestone.Title,
            DueDate = milestone.DueDate.ToString("yyyy-MM-dd"),
            milestone.Completed,
            CompletedOn = milestone.CompletedOn?.ToString("yyyy-MM-dd")
        };

        milestone.Title = trimmedTitle;
        milestone.DueDate = input.DueDate;
        milestone.Completed = input.Completed;
        milestone.CompletedOn = input.Completed
            ? (input.CompletedOn ?? milestone.CompletedOn ?? DateOnly.FromDateTime(DateTime.UtcNow))
            : null;
        milestone.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        await _auditService.LogAsync(
            action: "MilestoneUpdated",
            entity: "Milestone",
            entityId: milestone.Id.ToString(),
            details: new
            {
                ProjectId = milestone.ProjectId,
                ProjectCode = milestone.Project.Code,
                Before = before,
                After = new
                {
                    milestone.Title,
                    DueDate = milestone.DueDate.ToString("yyyy-MM-dd"),
                    milestone.Completed,
                    CompletedOn = milestone.CompletedOn?.ToString("yyyy-MM-dd")
                }
            },
            userId: performedByUserId,
            cancellationToken: cancellationToken);

        await RecalculateAndLogDerivedProgressAsync(
            milestone.ProjectId,
            performedByUserId,
            $"Milestone '{milestone.Title}' updated",
            cancellationToken);

        return ProgressOperationResult.Success(milestone.Id);
    }

    public async Task<ProgressOperationResult> ToggleMilestoneCompletionAsync(
        int projectId,
        int milestoneId,
        bool completed,
        DateOnly? completedOn,
        int performedByUserId,
        CancellationToken cancellationToken = default)
    {
        var milestone = await _context.Milestones
            .Include(m => m.Project)
            .FirstOrDefaultAsync(m => m.Id == milestoneId && m.ProjectId == projectId, cancellationToken);

        if (milestone is null)
        {
            return ProgressOperationResult.NotFound("Milestone not found on this project.");
        }

        var oldCompleted = milestone.Completed;
        milestone.Completed = completed;
        milestone.CompletedOn = completed
            ? (completedOn ?? DateOnly.FromDateTime(DateTime.UtcNow))
            : null;
        milestone.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        await _auditService.LogAsync(
            action: completed ? "MilestoneCompleted" : "MilestoneReopened",
            entity: "Milestone",
            entityId: milestone.Id.ToString(),
            details: new
            {
                ProjectId = projectId,
                ProjectCode = milestone.Project.Code,
                milestone.Title,
                OldCompleted = oldCompleted,
                NewCompleted = completed,
                CompletedOn = milestone.CompletedOn?.ToString("yyyy-MM-dd")
            },
            userId: performedByUserId,
            cancellationToken: cancellationToken);

        await RecalculateAndLogDerivedProgressAsync(
            projectId,
            performedByUserId,
            $"Milestone '{milestone.Title}' marked {(completed ? "Completed" : "Incomplete")}",
            cancellationToken);

        return ProgressOperationResult.Success(milestone.Id);
    }

    public async Task<ProgressOperationResult> ReorderMilestoneAsync(
        int projectId,
        int milestoneId,
        string direction,
        int performedByUserId,
        CancellationToken cancellationToken = default)
    {
        var milestones = await _context.Milestones
            .Where(m => m.ProjectId == projectId)
            .OrderBy(m => m.DisplayOrder)
            .ThenBy(m => m.DueDate)
            .ThenBy(m => m.Id)
            .ToListAsync(cancellationToken);

        var idx = milestones.FindIndex(m => m.Id == milestoneId);
        if (idx < 0)
        {
            return ProgressOperationResult.NotFound("Milestone not found on this project.");
        }

        // Normalize sequential display order first
        for (int i = 0; i < milestones.Count; i++)
        {
            milestones[i].DisplayOrder = i + 1;
        }

        bool moveUp = string.Equals(direction, "up", StringComparison.OrdinalIgnoreCase);
        if (moveUp && idx > 0)
        {
            (milestones[idx].DisplayOrder, milestones[idx - 1].DisplayOrder) =
                (milestones[idx - 1].DisplayOrder, milestones[idx].DisplayOrder);
        }
        else if (!moveUp && idx < milestones.Count - 1)
        {
            (milestones[idx].DisplayOrder, milestones[idx + 1].DisplayOrder) =
                (milestones[idx + 1].DisplayOrder, milestones[idx].DisplayOrder);
        }

        await _context.SaveChangesAsync(cancellationToken);

        await _auditService.LogAsync(
            action: "MilestoneReordered",
            entity: "Milestone",
            entityId: milestoneId.ToString(),
            details: new
            {
                ProjectId = projectId,
                MilestoneTitle = milestones[idx].Title,
                Direction = direction,
                NewOrder = milestones[idx].DisplayOrder
            },
            userId: performedByUserId,
            cancellationToken: cancellationToken);

        return ProgressOperationResult.Success(milestoneId);
    }

    public async Task<ProgressOperationResult> DeleteMilestoneAsync(
        int projectId,
        int milestoneId,
        int performedByUserId,
        CancellationToken cancellationToken = default)
    {
        var milestone = await _context.Milestones
            .Include(m => m.Project)
            .FirstOrDefaultAsync(m => m.Id == milestoneId && m.ProjectId == projectId, cancellationToken);

        if (milestone is null)
        {
            return ProgressOperationResult.NotFound("Milestone not found on this project.");
        }

        var title = milestone.Title;
        var projectCode = milestone.Project.Code;

        _context.Milestones.Remove(milestone);
        await _context.SaveChangesAsync(cancellationToken);

        await _auditService.LogAsync(
            action: "MilestoneDeleted",
            entity: "Milestone",
            entityId: milestoneId.ToString(),
            details: new
            {
                ProjectId = projectId,
                ProjectCode = projectCode,
                DeletedMilestoneTitle = title
            },
            userId: performedByUserId,
            cancellationToken: cancellationToken);

        await RecalculateAndLogDerivedProgressAsync(
            projectId,
            performedByUserId,
            $"Milestone '{title}' deleted",
            cancellationToken);

        return ProgressOperationResult.Success(milestoneId);
    }

    public async Task<ProgressOperationResult> CreateTaskAsync(
        TaskInputDto input,
        int performedByUserId,
        CancellationToken cancellationToken = default)
    {
        var project = await _context.Projects
            .FirstOrDefaultAsync(p => p.Id == input.ProjectId, cancellationToken);

        if (project is null)
        {
            return ProgressOperationResult.NotFound("Project not found.");
        }

        var trimmedTitle = input.Title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedTitle) || trimmedTitle.Length > 200)
        {
            return ProgressOperationResult.Failure("Task title is required (up to 200 characters).");
        }

        // Spec 4.5 / Week 5 Task 3: The assignee must be an active member of the project
        if (input.AssigneeId.HasValue)
        {
            var isActiveMember = await _context.ProjectAssignments
                .AnyAsync(
                    pa => pa.ProjectId == input.ProjectId &&
                          pa.UserId == input.AssigneeId.Value &&
                          pa.EndDate == null,
                    cancellationToken);

            if (!isActiveMember)
            {
                return ProgressOperationResult.Failure(
                    "The selected assignee is not an active member of this project's team. Please assign them to the project team first.");
            }
        }

        var now = DateTime.UtcNow;
        var task = new ProjectTask
        {
            ProjectId = input.ProjectId,
            Title = trimmedTitle,
            Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim(),
            AssigneeId = input.AssigneeId,
            DueDate = input.DueDate,
            Status = input.Status,
            IsFlaggedFromReassignment = false,
            CreatedAt = now,
            UpdatedAt = now
        };

        _context.ProjectTasks.Add(task);
        await _context.SaveChangesAsync(cancellationToken);

        await _auditService.LogAsync(
            action: "TaskCreated",
            entity: "ProjectTask",
            entityId: task.Id.ToString(),
            details: new
            {
                ProjectId = project.Id,
                ProjectCode = project.Code,
                task.Title,
                task.AssigneeId,
                DueDate = task.DueDate.ToString("yyyy-MM-dd"),
                Status = task.Status.ToString()
            },
            userId: performedByUserId,
            cancellationToken: cancellationToken);

        await RecalculateAndLogDerivedProgressAsync(
            project.Id,
            performedByUserId,
            $"Task '{task.Title}' created ({task.Status})",
            cancellationToken);

        return ProgressOperationResult.Success(task.Id);
    }

    public async Task<ProgressOperationResult> UpdateTaskAsync(
        int taskId,
        TaskInputDto input,
        int performedByUserId,
        bool forceOverwriteConcurrency = false,
        CancellationToken cancellationToken = default)
    {
        var task = await _context.ProjectTasks
            .Include(t => t.Project)
            .Include(t => t.Assignee)
            .FirstOrDefaultAsync(t => t.Id == taskId, cancellationToken);

        if (task is null)
        {
            return ProgressOperationResult.NotFound("Task not found.");
        }

        // Spec Week 5 Task 6: Task reassigned between projects not allowed (create a new task instead)
        if (task.ProjectId != input.ProjectId)
        {
            return ProgressOperationResult.Failure(
                "Moving a task between projects is not allowed. Please cancel this task and create a new task on the target project.");
        }

        // Optimistic concurrency check via RowVersion
        if (!forceOverwriteConcurrency && !string.IsNullOrWhiteSpace(input.RowVersionBase64))
        {
            try
            {
                var submittedBytes = Convert.FromBase64String(input.RowVersionBase64);
                if (task.RowVersion is { Length: > 0 } && !task.RowVersion.SequenceEqual(submittedBytes))
                {
                    return new ProgressOperationResult(
                        Succeeded: false,
                        ErrorMessage: "This task was modified by another user while you were editing it.",
                        IsConcurrencyConflict: true,
                        CurrentDatabaseTask: task);
                }
            }
            catch (FormatException)
            {
                // Ignore malformed base64 in tests
            }
        }

        var trimmedTitle = input.Title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedTitle) || trimmedTitle.Length > 200)
        {
            return ProgressOperationResult.Failure("Task title is required (up to 200 characters).");
        }

        // Validate Assignee is an active member of the project (unless keeping an already flagged assignee unchanged)
        if (input.AssigneeId.HasValue)
        {
            bool isKeepingFlaggedAssignee = task.IsFlaggedFromReassignment && task.AssigneeId == input.AssigneeId.Value;
            if (!isKeepingFlaggedAssignee)
            {
                var isActiveMember = await _context.ProjectAssignments
                    .AnyAsync(
                        pa => pa.ProjectId == task.ProjectId &&
                              pa.UserId == input.AssigneeId.Value &&
                              pa.EndDate == null,
                        cancellationToken);

                if (!isActiveMember)
                {
                    return ProgressOperationResult.Failure(
                        "The selected assignee is not an active member of this project's team.");
                }
            }
        }

        var before = new
        {
            task.Title,
            task.Description,
            task.AssigneeId,
            DueDate = task.DueDate.ToString("yyyy-MM-dd"),
            Status = task.Status.ToString()
        };

        if (task.AssigneeId != input.AssigneeId)
        {
            task.IsFlaggedFromReassignment = false;
        }

        task.Title = trimmedTitle;
        task.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        task.AssigneeId = input.AssigneeId;
        task.DueDate = input.DueDate;
        task.Status = input.Status;
        task.UpdatedAt = DateTime.UtcNow;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            var freshTask = await _context.ProjectTasks
                .Include(t => t.Project)
                .Include(t => t.Assignee)
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == taskId, cancellationToken);

            return new ProgressOperationResult(
                Succeeded: false,
                ErrorMessage: "This task was modified by another user while you were editing it.",
                IsConcurrencyConflict: true,
                CurrentDatabaseTask: freshTask);
        }

        await _auditService.LogAsync(
            action: "TaskUpdated",
            entity: "ProjectTask",
            entityId: task.Id.ToString(),
            details: new
            {
                ProjectId = task.ProjectId,
                ProjectCode = task.Project.Code,
                Before = before,
                After = new
                {
                    task.Title,
                    task.Description,
                    task.AssigneeId,
                    DueDate = task.DueDate.ToString("yyyy-MM-dd"),
                    Status = task.Status.ToString()
                }
            },
            userId: performedByUserId,
            cancellationToken: cancellationToken);

        await RecalculateAndLogDerivedProgressAsync(
            task.ProjectId,
            performedByUserId,
            $"Task '{task.Title}' updated ({task.Status})",
            cancellationToken);

        return ProgressOperationResult.Success(task.Id);
    }

    public async Task<ProgressOperationResult> CancelTaskAsync(
        int projectId,
        int taskId,
        int performedByUserId,
        CancellationToken cancellationToken = default)
    {
        var task = await _context.ProjectTasks
            .Include(t => t.Project)
            .FirstOrDefaultAsync(t => t.Id == taskId && t.ProjectId == projectId, cancellationToken);

        if (task is null)
        {
            return ProgressOperationResult.NotFound("Task not found on this project.");
        }

        var oldStatus = task.Status;
        task.Status = ProjectTaskStatus.Cancelled;
        task.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        await _auditService.LogAsync(
            action: "TaskCancelled",
            entity: "ProjectTask",
            entityId: task.Id.ToString(),
            details: new
            {
                ProjectId = projectId,
                ProjectCode = task.Project.Code,
                task.Title,
                OldStatus = oldStatus.ToString(),
                NewStatus = ProjectTaskStatus.Cancelled.ToString()
            },
            userId: performedByUserId,
            cancellationToken: cancellationToken);

        await RecalculateAndLogDerivedProgressAsync(
            projectId,
            performedByUserId,
            $"Task '{task.Title}' cancelled",
            cancellationToken);

        return ProgressOperationResult.Success(task.Id);
    }

    public async Task<ProgressOperationResult> UpdateTaskStatusAsync(
        int projectId,
        int taskId,
        ProjectTaskStatus newStatus,
        int performedByUserId,
        bool callerCanManageProject,
        CancellationToken cancellationToken = default)
    {
        var task = await _context.ProjectTasks
            .Include(t => t.Project)
            .FirstOrDefaultAsync(t => t.Id == taskId && t.ProjectId == projectId, cancellationToken);

        if (task is null)
        {
            return ProgressOperationResult.NotFound("Task not found on this project.");
        }

        // Spec 4.5 / Week 5 Task 3: Employees can update the status of ONLY their own assigned tasks
        if (!callerCanManageProject)
        {
            if (task.AssigneeId != performedByUserId)
            {
                return ProgressOperationResult.Forbidden(
                    "Access Denied: Employees may only update the status of tasks assigned directly to them.");
            }

            if (newStatus == ProjectTaskStatus.Cancelled)
            {
                return ProgressOperationResult.Forbidden(
                    "Access Denied: Only the Project Lead or an Administrator may cancel a task.");
            }
        }

        var oldStatus = task.Status;
        if (oldStatus == newStatus)
        {
            return ProgressOperationResult.Success(task.Id);
        }

        task.Status = newStatus;
        task.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        await _auditService.LogAsync(
            action: "TaskStatusUpdated",
            entity: "ProjectTask",
            entityId: task.Id.ToString(),
            details: new
            {
                ProjectId = projectId,
                ProjectCode = task.Project.Code,
                task.Title,
                OldStatus = oldStatus.ToString(),
                NewStatus = newStatus.ToString()
            },
            userId: performedByUserId,
            cancellationToken: cancellationToken);

        await RecalculateAndLogDerivedProgressAsync(
            projectId,
            performedByUserId,
            $"Task '{task.Title}' status changed ({oldStatus} → {newStatus})",
            cancellationToken);

        return ProgressOperationResult.Success(task.Id);
    }
}
