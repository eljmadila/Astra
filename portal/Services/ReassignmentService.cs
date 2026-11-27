using System.Collections.Concurrent;
using System.Text.Json;
using AspnetCoreMvcFull.Data;
using AspnetCoreMvcFull.Entities;
using Microsoft.EntityFrameworkCore;

namespace AspnetCoreMvcFull.Services;

public enum ReassignmentExecutionStep
{
    Validated = 1,
    OldAssignmentClosed = 2,
    NewAssignmentOpened = 3,
    ReassignmentRecordInserted = 4,
    AuditEntryWritten = 5,
    NotificationsStaged = 6
}

public interface IOpenTaskSource
{
    Task<int> GetOpenTaskCountAsync(int projectId, int userId, CancellationToken cancellationToken = default);

    Task HandleTasksOnReassignmentAsync(
        int projectId,
        int userId,
        TasksHandlingMode handlingMode,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Default Open Task Source hook (returns 0 open tasks until Week 5 adds the tasks table;
/// can be replaced in DI or unit tests to simulate open tasks on a source project).
/// </summary>
public class DefaultOpenTaskSource : IOpenTaskSource
{
    public Task<int> GetOpenTaskCountAsync(int projectId, int userId, CancellationToken cancellationToken = default)
        => Task.FromResult(0);

    public Task HandleTasksOnReassignmentAsync(
        int projectId,
        int userId,
        TasksHandlingMode handlingMode,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

public record ReassignmentCommand
{
    public int EmployeeId { get; init; }
    public int? FromProjectId { get; init; }
    public int? ToProjectId { get; init; }
    public int? RoleOnNewProjectId { get; init; }
    public DateOnly EffectiveDate { get; init; }
    public string Reason { get; init; } = string.Empty;
    public TasksHandlingMode TasksHandling { get; init; } = TasksHandlingMode.Unassigned;
    public bool SendNotifications { get; init; } = true;
    public string? AdminOverrideReason { get; init; }
    public int PerformedByUserId { get; init; }
    public bool IsAdmin { get; init; }
    public bool IsManager { get; init; }
    public Action<ReassignmentExecutionStep>? OnStepHook { get; init; }
}

public record ReassignmentResult(
    bool Succeeded,
    string? ErrorMessage = null,
    bool IsForbidden = false,
    bool IsNotFound = false,
    int? ReassignmentId = null,
    int? ClosedAssignmentId = null,
    int? OpenedAssignmentId = null)
{
    public static ReassignmentResult Failure(string message) => new(false, ErrorMessage: message);
    public static ReassignmentResult Forbidden(string message) => new(false, ErrorMessage: message, IsForbidden: true);
    public static ReassignmentResult NotFound(string message) => new(false, ErrorMessage: message, IsNotFound: true);
}

public record ReassignmentWarningPreview(
    bool IsBlocked,
    string? BlockReason,
    int OpenTasksOnSourceCount,
    bool RequiresBackdateWarning,
    bool ExceedsManagerBackdateLimit,
    int BackdateDays,
    bool RequiresClosedDestinationOverride,
    List<string> Warnings);

public record ReconstructedAssignmentInterval(
    int ProjectId,
    int UserId,
    int? RoleOnProjectId,
    DateOnly StartDate,
    DateOnly? EndDate,
    string Reason);

public interface IReassignmentService
{
    int GetManagerMaxBackdateDays();

    Task<ReassignmentWarningPreview> PreviewReassignmentAsync(
        ReassignmentCommand command,
        CancellationToken cancellationToken = default);

    Task<ReassignmentResult> ExecuteReassignmentAsync(
        ReassignmentCommand command,
        CancellationToken cancellationToken = default);

    Task<List<ReconstructedAssignmentInterval>> ReconstructEmployeeTimelineAsync(
        int userId,
        CancellationToken cancellationToken = default);
}

public class ReassignmentService : IReassignmentService
{
    private static readonly ConcurrentDictionary<int, SemaphoreSlim> EmployeeLocks = new();

    private readonly ApplicationDbContext _context;
    private readonly INotificationService _notificationService;
    private readonly IOpenTaskSource _openTaskSource;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ReassignmentService> _logger;

    public ReassignmentService(
        ApplicationDbContext context,
        INotificationService notificationService,
        IOpenTaskSource openTaskSource,
        IHttpContextAccessor httpContextAccessor,
        IConfiguration configuration,
        ILogger<ReassignmentService> logger)
    {
        _context = context;
        _notificationService = notificationService;
        _openTaskSource = openTaskSource;
        _httpContextAccessor = httpContextAccessor;
        _configuration = configuration;
        _logger = logger;
    }

    public int GetManagerMaxBackdateDays()
    {
        if (int.TryParse(_configuration["Astra:Reassignment:ManagerMaxBackdateDays"], out var configured) && configured >= 0)
        {
            return configured;
        }
        return 30;
    }

    public async Task<ReassignmentWarningPreview> PreviewReassignmentAsync(
        ReassignmentCommand command,
        CancellationToken cancellationToken = default)
    {
        var warnings = new List<string>();
        bool isBlocked = false;
        string? blockReason = null;
        int openTasksCount = 0;
        bool requiresClosedOverride = false;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        int backdateDays = command.EffectiveDate < today ? (today.DayNumber - command.EffectiveDate.DayNumber) : 0;
        int maxBackdate = GetManagerMaxBackdateDays();
        bool requiresBackdateWarning = backdateDays > 0;
        bool exceedsManagerBackdate = !command.IsAdmin && backdateDays > maxBackdate;

        if (exceedsManagerBackdate)
        {
            isBlocked = true;
            blockReason = $"Backdating by {backdateDays} days exceeds the {maxBackdate}-day limit for Managers. An Administrator is required.";
            warnings.Add(blockReason);
        }
        else if (requiresBackdateWarning)
        {
            warnings.Add($"This reassignment is backdated by {backdateDays} day(s) (Effective: {command.EffectiveDate:MMM dd, yyyy}).");
        }
        else if (command.EffectiveDate > today)
        {
            warnings.Add($"This is a future-dated reassignment scheduled for {command.EffectiveDate:MMM dd, yyyy}.");
        }

        if (command.FromProjectId.HasValue)
        {
            var fromProject = await _context.Projects
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == command.FromProjectId.Value, cancellationToken);

            if (fromProject is not null)
            {
                if (fromProject.LeadId == command.EmployeeId)
                {
                    isBlocked = true;
                    blockReason = $"Employee is the current Project Lead of '{fromProject.Code}'. Choose a new Project Lead on '{fromProject.Code}' before moving or removing them.";
                    warnings.Add(blockReason);
                }

                openTasksCount = await _openTaskSource.GetOpenTaskCountAsync(fromProject.Id, command.EmployeeId, cancellationToken);
                if (openTasksCount > 0)
                {
                    warnings.Add($"Employee has {openTasksCount} open task(s) on '{fromProject.Code}'. Please confirm whether to unassign them (default) or keep them assigned and flagged.");
                }
            }
        }

        if (command.ToProjectId.HasValue)
        {
            var toProject = await _context.Projects
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == command.ToProjectId.Value, cancellationToken);

            if (toProject is not null)
            {
                requiresClosedOverride = toProject.IsArchived ||
                                         toProject.Status == ProjectStatus.Completed ||
                                         toProject.Status == ProjectStatus.Cancelled;
                if (requiresClosedOverride)
                {
                    if (!command.IsAdmin)
                    {
                        isBlocked = true;
                        blockReason = $"Destination project '{toProject.Code}' is {(toProject.IsArchived ? "Archived" : toProject.Status.ToString())}. Only an Administrator may override this restriction.";
                        warnings.Add(blockReason);
                    }
                    else
                    {
                        warnings.Add($"Destination project '{toProject.Code}' is {(toProject.IsArchived ? "Archived" : toProject.Status.ToString())}. An Administrator override reason is required.");
                    }
                }
            }
        }

        return new ReassignmentWarningPreview(
            isBlocked,
            blockReason,
            openTasksCount,
            requiresBackdateWarning,
            exceedsManagerBackdate,
            backdateDays,
            requiresClosedOverride,
            warnings);
    }

    public async Task<ReassignmentResult> ExecuteReassignmentAsync(
        ReassignmentCommand command,
        CancellationToken cancellationToken = default)
    {
        // 1. Server-enforced Role Check
        if (!command.IsAdmin && !command.IsManager)
        {
            return ReassignmentResult.Forbidden("Unauthorized: Only Administrators and Managers can perform reassignments.");
        }

        if (command.PerformedByUserId <= 0)
        {
            return ReassignmentResult.Forbidden("Invalid operator session.");
        }

        // 2. Basic Structural Validation (From / To / Reason)
        if (!command.FromProjectId.HasValue && !command.ToProjectId.HasValue)
        {
            return ReassignmentResult.Failure("At least one of Source Project ('From') or Destination Project ('To') must be specified.");
        }

        if (command.FromProjectId.HasValue && command.ToProjectId.HasValue &&
            command.FromProjectId.Value == command.ToProjectId.Value)
        {
            return ReassignmentResult.Failure("Source project and destination project must differ.");
        }

        var trimmedReason = command.Reason?.Trim() ?? string.Empty;
        if (trimmedReason.Length < 10)
        {
            return ReassignmentResult.Failure("A reassignment reason of at least 10 characters is required.");
        }

        if (trimmedReason.Length > 1000)
        {
            return ReassignmentResult.Failure("Reassignment reason cannot exceed 1000 characters.");
        }

        // 3. Backdating Validation
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        int maxBackdateDays = GetManagerMaxBackdateDays();
        if (!command.IsAdmin && command.EffectiveDate < today.AddDays(-maxBackdateDays))
        {
            return ReassignmentResult.Failure(
                $"Backdating limit exceeded: Managers may only backdate reassignments up to {maxBackdateDays} days (earliest allowed date: {today.AddDays(-maxBackdateDays):MMM dd, yyyy}). Unlimited backdating requires an Administrator.");
        }

        // 4. Acquire per-employee concurrency gate so two simultaneous reassignments of the same employee cannot interleave
        var employeeLock = EmployeeLocks.GetOrAdd(command.EmployeeId, _ => new SemaphoreSlim(1, 1));
        if (!await employeeLock.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken))
        {
            return ReassignmentResult.Failure("Concurrent reassignment in progress for this employee. Please try again.");
        }

        try
        {
            var performedBy = await _context.Users
                .FirstOrDefaultAsync(u => u.Id == command.PerformedByUserId, cancellationToken);
            if (performedBy is null || !performedBy.IsActive)
            {
                return ReassignmentResult.Forbidden("Operator account is not active.");
            }

            var employee = await _context.Users
                .FirstOrDefaultAsync(u => u.Id == command.EmployeeId, cancellationToken);
            if (employee is null)
            {
                return ReassignmentResult.NotFound("Selected employee was not found.");
            }

            if (!employee.IsActive)
            {
                return ReassignmentResult.Failure($"Cannot reassign '{employee.Name}' because their user account is deactivated. Only active employees can be reassigned.");
            }

            Project? fromProject = null;
            ApplicationUser? fromLead = null;
            ProjectAssignment? sourceAssignment = null;
            string? oldRoleName = null;
            int openTasksCount = 0;

            // 5. Validate Source Project & Authority
            if (command.FromProjectId.HasValue)
            {
                fromProject = await _context.Projects
                    .Include(p => p.Lead)
                    .FirstOrDefaultAsync(p => p.Id == command.FromProjectId.Value, cancellationToken);

                if (fromProject is null)
                {
                    return ReassignmentResult.NotFound("Source project not found.");
                }

                fromLead = fromProject.Lead;

                // Spec 3.2: Moving someone out of a project the Manager does not lead requires Admin
                if (!command.IsAdmin && fromProject.LeadId != command.PerformedByUserId)
                {
                    return ReassignmentResult.Forbidden(
                        $"Authority Denied: Moving or removing an employee from project '{fromProject.Code}' requires Administrator authority because you are not the Project Lead of '{fromProject.Code}'.");
                }

                if (fromProject.IsArchived && !command.IsAdmin)
                {
                    return ReassignmentResult.Failure($"Source project '{fromProject.Code}' is archived.");
                }

                // Spec 4.6: If the employee is the source project's lead, block until a new lead is chosen
                if (fromProject.LeadId == employee.Id)
                {
                    return ReassignmentResult.Failure(
                        $"Cannot move or remove '{employee.Name}' from '{fromProject.Code}' because they are the designated Project Lead. Please choose a new Project Lead for '{fromProject.Code}' first.");
                }

                // Spec 4.6: Employee must have an active assignment on the source project at the effective date
                sourceAssignment = await _context.ProjectAssignments
                    .Include(pa => pa.RoleOnProject)
                    .FirstOrDefaultAsync(
                        pa => pa.ProjectId == fromProject.Id &&
                              pa.UserId == employee.Id &&
                              pa.EndDate == null,
                        cancellationToken);

                if (sourceAssignment is null)
                {
                    return ReassignmentResult.Failure(
                        $"'{employee.Name}' does not have an active assignment on source project '{fromProject.Code}'.");
                }

                // Spec 4.6: Effective date cannot be before the old assignment's start date
                if (command.EffectiveDate < sourceAssignment.StartDate)
                {
                    return ReassignmentResult.Failure(
                        $"Effective date ({command.EffectiveDate:MMM dd, yyyy}) cannot be before '{employee.Name}'s assignment start date on '{fromProject.Code}' ({sourceAssignment.StartDate:MMM dd, yyyy}).");
                }

                oldRoleName = sourceAssignment.RoleOnProject?.Name;
                openTasksCount = await _openTaskSource.GetOpenTaskCountAsync(fromProject.Id, employee.Id, cancellationToken);
            }

            Project? toProject = null;
            ApplicationUser? toLead = null;
            ProjectRole? newRole = null;
            bool requiresOverride = false;

            // 6. Validate Destination Project & Authority
            if (command.ToProjectId.HasValue)
            {
                toProject = await _context.Projects
                    .Include(p => p.Lead)
                    .FirstOrDefaultAsync(p => p.Id == command.ToProjectId.Value, cancellationToken);

                if (toProject is null)
                {
                    return ReassignmentResult.NotFound("Destination project not found.");
                }

                toLead = toProject.Lead;

                // Spec 3.2: Manager can only move/add into projects they lead
                if (!command.IsAdmin && toProject.LeadId != command.PerformedByUserId)
                {
                    return ReassignmentResult.Forbidden(
                        $"Authority Denied: Assigning or moving an employee into project '{toProject.Code}' requires Administrator authority because you are not the Project Lead of '{toProject.Code}'.");
                }

                requiresOverride = toProject.IsArchived ||
                                   toProject.Status == ProjectStatus.Completed ||
                                   toProject.Status == ProjectStatus.Cancelled;

                if (requiresOverride)
                {
                    if (!command.IsAdmin)
                    {
                        return ReassignmentResult.Failure(
                            $"Cannot reassign into project '{toProject.Code}' because it is {(toProject.IsArchived ? "Archived" : toProject.Status.ToString())}. Only an Administrator may override this restriction with a reason.");
                    }

                    if (string.IsNullOrWhiteSpace(command.AdminOverrideReason) || command.AdminOverrideReason.Trim().Length < 5)
                    {
                        return ReassignmentResult.Failure(
                            $"Destination project '{toProject.Code}' is {(toProject.IsArchived ? "Archived" : toProject.Status.ToString())}. An Administrator override reason (at least 5 characters) is required.");
                    }
                }

                // Spec 4.6: Employee must not already be actively assigned to the destination project
                bool alreadyActiveOnDestination = await _context.ProjectAssignments
                    .AnyAsync(
                        pa => pa.ProjectId == toProject.Id &&
                              pa.UserId == employee.Id &&
                              pa.EndDate == null,
                        cancellationToken);

                if (alreadyActiveOnDestination)
                {
                    return ReassignmentResult.Failure(
                        $"'{employee.Name}' is already actively assigned to destination project '{toProject.Code}'.");
                }

                if (!command.RoleOnNewProjectId.HasValue)
                {
                    return ReassignmentResult.Failure("Role on the destination project is required.");
                }

                newRole = await _context.ProjectRoles
                    .FirstOrDefaultAsync(r => r.Id == command.RoleOnNewProjectId.Value && r.IsActive, cancellationToken);

                if (newRole is null)
                {
                    return ReassignmentResult.Failure("Please select a valid, active project role for the destination project.");
                }
            }

            command.OnStepHook?.Invoke(ReassignmentExecutionStep.Validated);

            // 7. Execute Atomic Transaction:
            // Close old assignment -> Open new assignment -> Insert reassignment -> Write audit log -> Stage notifications
            var isRelational = _context.Database.IsRelational();
            await using var transaction = isRelational
                ? await _context.Database.BeginTransactionAsync(cancellationToken)
                : null;

            try
            {
                var now = DateTime.UtcNow;
                ProjectAssignment? newAssignment = null;

                // Step A: Close old assignment
                if (sourceAssignment is not null)
                {
                    sourceAssignment.EndDate = command.EffectiveDate;
                    sourceAssignment.RemovalReason = trimmedReason.Length > 500 ? trimmedReason[..500] : trimmedReason;
                    command.OnStepHook?.Invoke(ReassignmentExecutionStep.OldAssignmentClosed);
                }

                // Step B: Open new assignment
                if (toProject is not null && newRole is not null)
                {
                    newAssignment = new ProjectAssignment
                    {
                        ProjectId = toProject.Id,
                        UserId = employee.Id,
                        RoleOnProjectId = newRole.Id,
                        StartDate = command.EffectiveDate,
                        EndDate = null,
                        CreatedById = performedBy.Id,
                        CreatedAt = now
                    };
                    _context.ProjectAssignments.Add(newAssignment);
                    command.OnStepHook?.Invoke(ReassignmentExecutionStep.NewAssignmentOpened);
                }

                // Step C: Insert Reassignment Record & Handle Open Tasks
                var reassignment = new Reassignment
                {
                    UserId = employee.Id,
                    FromProjectId = fromProject?.Id,
                    ToProjectId = toProject?.Id,
                    RoleOnNewProjectId = newRole?.Id,
                    EffectiveDate = command.EffectiveDate,
                    Reason = trimmedReason,
                    PerformedById = performedBy.Id,
                    TasksHandling = command.TasksHandling,
                    OpenTasksAffectedCount = openTasksCount,
                    AdminOverrideReason = requiresOverride ? command.AdminOverrideReason?.Trim() : null,
                    CreatedAt = now
                };

                _context.Reassignments.Add(reassignment);

                if (fromProject is not null && openTasksCount > 0)
                {
                    await _openTaskSource.HandleTasksOnReassignmentAsync(
                        fromProject.Id,
                        employee.Id,
                        command.TasksHandling,
                        cancellationToken);
                }

                command.OnStepHook?.Invoke(ReassignmentExecutionStep.ReassignmentRecordInserted);

                // Step D: Write Explicit Audit Log Entry (in the same SaveChanges batch / transaction)
                var ipAddress = _httpContextAccessor.HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "127.0.0.1";
                var auditPayload = new
                {
                    Operation = reassignment.OperationType.ToString(),
                    EmployeeId = employee.Id,
                    EmployeeName = employee.Name,
                    Before = new
                    {
                        FromProjectId = fromProject?.Id,
                        FromProjectCode = fromProject?.Code,
                        OldAssignmentId = sourceAssignment?.Id,
                        OldRole = oldRoleName
                    },
                    After = new
                    {
                        ToProjectId = toProject?.Id,
                        ToProjectCode = toProject?.Code,
                        NewRole = newRole?.Name,
                        EffectiveDate = command.EffectiveDate.ToString("yyyy-MM-dd")
                    },
                    Reason = trimmedReason,
                    TasksHandling = command.TasksHandling.ToString(),
                    OpenTasksAffectedCount = openTasksCount,
                    AdminOverrideReason = reassignment.AdminOverrideReason,
                    PerformedById = performedBy.Id,
                    PerformedByName = performedBy.Name
                };

                var auditLog = new AuditLog
                {
                    UserId = performedBy.Id,
                    Action = $"Reassignment:{reassignment.OperationType}",
                    Entity = "Reassignment",
                    EntityId = employee.Id.ToString(),
                    Details = JsonSerializer.Serialize(auditPayload),
                    IpAddress = ipAddress,
                    CreatedAt = now
                };

                _context.AuditLogs.Add(auditLog);
                command.OnStepHook?.Invoke(ReassignmentExecutionStep.AuditEntryWritten);

                // Step E: Stage In-App Notifications & Email Outbox Items
                var stagedOutbox = new List<EmailOutboxItem>();
                if (command.SendNotifications)
                {
                    stagedOutbox = _notificationService.StageReassignmentNotifications(
                        reassignment,
                        employee,
                        fromProject,
                        fromLead,
                        toProject,
                        toLead,
                        newRole,
                        performedBy);
                }

                command.OnStepHook?.Invoke(ReassignmentExecutionStep.NotificationsStaged);

                // Persist all changes atomically
                await _context.SaveChangesAsync(cancellationToken);

                if (transaction is not null)
                {
                    await transaction.CommitAsync(cancellationToken);
                }

                // Step F: Dispatch Outbox Emails (outside transaction so SMTP failure never rolls back the reassignment)
                if (stagedOutbox.Count > 0)
                {
                    try
                    {
                        await _notificationService.ProcessEmailOutboxAsync(
                            stagedOutbox.Select(e => e.Id),
                            cancellationToken);
                    }
                    catch (Exception emailEx)
                    {
                        _logger.LogWarning(emailEx, "Post-commit outbox processing encountered an error; items remain queued for retry.");
                    }
                }

                return new ReassignmentResult(
                    Succeeded: true,
                    ReassignmentId: reassignment.Id,
                    ClosedAssignmentId: sourceAssignment?.Id,
                    OpenedAssignmentId: newAssignment?.Id);
            }
            catch (DbUpdateConcurrencyException)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                }
                _context.ChangeTracker.Clear();
                return ReassignmentResult.Failure(
                    "Concurrency conflict: This employee's assignment state was modified by another request. No changes were saved.");
            }
            catch (DbUpdateException)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                }
                _context.ChangeTracker.Clear();
                return ReassignmentResult.Failure(
                    "Database constraint conflict: Duplicate active assignment or invalid date range detected. No changes were saved.");
            }
            catch (Exception ex)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                }
                _context.ChangeTracker.Clear();
                _logger.LogError(ex, "Atomic reassignment failed and was rolled back cleanly.");
                return ReassignmentResult.Failure($"Reassignment aborted and rolled back: {ex.Message}");
            }
        }
        finally
        {
            employeeLock.Release();
        }
    }

    public async Task<List<ReconstructedAssignmentInterval>> ReconstructEmployeeTimelineAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        var logs = await _context.Reassignments
            .AsNoTracking()
            .Where(r => r.UserId == userId)
            .OrderBy(r => r.CreatedAt)
            .ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);

        var timeline = new List<ReconstructedAssignmentInterval>();

        foreach (var log in logs)
        {
            if (log.FromProjectId.HasValue)
            {
                // Find the currently open interval for FromProjectId
                var openIndex = timeline.FindLastIndex(t => t.ProjectId == log.FromProjectId.Value && t.EndDate == null);
                if (openIndex >= 0)
                {
                    var current = timeline[openIndex];
                    timeline[openIndex] = current with
                    {
                        EndDate = log.EffectiveDate,
                        Reason = log.Reason
                    };
                }
            }

            if (log.ToProjectId.HasValue)
            {
                timeline.Add(new ReconstructedAssignmentInterval(
                    ProjectId: log.ToProjectId.Value,
                    UserId: userId,
                    RoleOnProjectId: log.RoleOnNewProjectId,
                    StartDate: log.EffectiveDate,
                    EndDate: null,
                    Reason: log.Reason));
            }
        }

        return timeline
            .OrderBy(t => t.StartDate)
            .ThenBy(t => t.ProjectId)
            .ToList();
    }
}

