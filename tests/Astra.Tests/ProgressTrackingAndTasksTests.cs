using System.Reflection;
using AspnetCoreMvcFull.Controllers;
using AspnetCoreMvcFull.Data;
using AspnetCoreMvcFull.Entities;
using AspnetCoreMvcFull.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Astra.Tests;

public class ProgressTrackingAndTasksTests
{
    private sealed class TestEmailSender : IEmailSender
    {
        public Task SendEmailAsync(string toEmail, string subject, string htmlMessage, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private static (
        ApplicationDbContext Context,
        ProgressTrackingService ProgressService,
        ReassignmentService ReassignmentService,
        TeamAssignmentService TeamService) CreateTestEnvironment()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: $"AstraWeek5TestDb_{Guid.NewGuid()}")
            .Options;

        var context = new ApplicationDbContext(options);
        var httpContextAccessor = new HttpContextAccessor();
        var auditService = new AuditService(context, httpContextAccessor);
        var progressService = new ProgressTrackingService(context, auditService);
        var openTaskSource = new DatabaseOpenTaskSource(context);
        var emailSender = new TestEmailSender();
        var notificationService = new NotificationService(context, emailSender, NullLogger<NotificationService>.Instance);
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();

        var reassignmentService = new ReassignmentService(
            context,
            notificationService,
            openTaskSource,
            httpContextAccessor,
            config,
            NullLogger<ReassignmentService>.Instance);

        var teamService = new TeamAssignmentService(context, auditService);

        return (context, progressService, reassignmentService, teamService);
    }

    private static async Task SeedWeek5BaselineAsync(ApplicationDbContext context)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        context.Users.AddRange(
            new ApplicationUser { Id = 1, UserName = "admin@astra.test", Email = "admin@astra.test", Name = "Admin User", Department = "Governance", IsActive = true },
            new ApplicationUser { Id = 2, UserName = "lead@astra.test", Email = "lead@astra.test", Name = "Lead Manager", Department = "Delivery", IsActive = true },
            new ApplicationUser { Id = 3, UserName = "emp1@astra.test", Email = "emp1@astra.test", Name = "Alice Dev", Department = "Engineering", IsActive = true },
            new ApplicationUser { Id = 4, UserName = "emp2@astra.test", Email = "emp2@astra.test", Name = "Bob QA", Department = "Quality", IsActive = true },
            new ApplicationUser { Id = 5, UserName = "unassigned@astra.test", Email = "unassigned@astra.test", Name = "Outsider User", Department = "Other", IsActive = true }
        );

        context.ProjectRoles.AddRange(
            new ProjectRole { Id = 1, Name = "Lead", IsActive = true },
            new ProjectRole { Id = 2, Name = "Developer", IsActive = true },
            new ProjectRole { Id = 3, Name = "Tester", IsActive = true }
        );

        context.Projects.AddRange(
            new Project
            {
                Id = 100,
                Code = "PRJ-2026-100",
                Name = "Derived Mode Project",
                LeadId = 2,
                CreatedById = 2,
                Status = ProjectStatus.InProgress,
                Priority = ProjectPriority.High,
                ProgressMode = ProgressMode.Derived,
                ProgressPercent = 0,
                StartDate = today.AddDays(-30),
                PlannedEndDate = today.AddDays(60)
            },
            new Project
            {
                Id = 101,
                Code = "PRJ-2026-101",
                Name = "Manual Mode Project",
                LeadId = 2,
                CreatedById = 2,
                Status = ProjectStatus.InProgress,
                Priority = ProjectPriority.Medium,
                ProgressMode = ProgressMode.Manual,
                ProgressPercent = 25,
                StartDate = today.AddDays(-20),
                PlannedEndDate = today.AddDays(40)
            }
        );

        // Active team assignments on Project 100: Lead (User 2), Alice (User 3), Bob (User 4)
        context.ProjectAssignments.AddRange(
            new ProjectAssignment { Id = 1, ProjectId = 100, UserId = 2, RoleOnProjectId = 1, StartDate = today.AddDays(-30), EndDate = null, CreatedById = 1 },
            new ProjectAssignment { Id = 2, ProjectId = 100, UserId = 3, RoleOnProjectId = 2, StartDate = today.AddDays(-25), EndDate = null, CreatedById = 2 },
            new ProjectAssignment { Id = 3, ProjectId = 100, UserId = 4, RoleOnProjectId = 3, StartDate = today.AddDays(-20), EndDate = null, CreatedById = 2 }
        );

        await context.SaveChangesAsync();
    }

    [Fact]
    public void DerivedPercentage_CoversAllEdgeCases_NoTasks_AllDone_NoneDone_AllCancelled_Mix_MilestoneFallback_AndRounding()
    {
        var (_, service, _, _) = CreateTestEnvironment();

        // 1. Neither tasks nor milestones -> 0%
        Assert.Equal(0, service.CalculateDerivedProgressPercent([], []));

        // 2. No tasks, fallback to milestones: 1 of 3 completed -> 33% (33.33 rounded)
        var milestones = new List<Milestone>
        {
            new() { Completed = true },
            new() { Completed = false },
            new() { Completed = false }
        };
        Assert.Equal(33, service.CalculateDerivedProgressPercent([], milestones));

        // 3. No tasks, 2 of 3 milestones completed -> 67% (66.67 rounded AwayFromZero)
        milestones[1].Completed = true;
        Assert.Equal(67, service.CalculateDerivedProgressPercent([], milestones));

        // 4. Tasks exist: none done -> 0%
        var tasksNoneDone = new List<ProjectTask>
        {
            new() { Status = ProjectTaskStatus.ToDo },
            new() { Status = ProjectTaskStatus.InProgress },
            new() { Status = ProjectTaskStatus.Blocked }
        };
        Assert.Equal(0, service.CalculateDerivedProgressPercent(tasksNoneDone, milestones));

        // 5. Tasks exist: all done -> 100%
        var tasksAllDone = new List<ProjectTask>
        {
            new() { Status = ProjectTaskStatus.Done },
            new() { Status = ProjectTaskStatus.Done }
        };
        Assert.Equal(100, service.CalculateDerivedProgressPercent(tasksAllDone, milestones));

        // 6. Tasks exist: all cancelled -> 0%
        var tasksAllCancelled = new List<ProjectTask>
        {
            new() { Status = ProjectTaskStatus.Cancelled },
            new() { Status = ProjectTaskStatus.Cancelled }
        };
        Assert.Equal(0, service.CalculateDerivedProgressPercent(tasksAllCancelled, milestones));

        // 7. Mix of Done, InProgress, Blocked, and Cancelled:
        // 2 Done, 1 InProgress, 2 Cancelled -> 2 Done / 3 non-cancelled = 66.67% -> 67%
        var mixedTasks = new List<ProjectTask>
        {
            new() { Status = ProjectTaskStatus.Done },
            new() { Status = ProjectTaskStatus.Done },
            new() { Status = ProjectTaskStatus.InProgress },
            new() { Status = ProjectTaskStatus.Cancelled },
            new() { Status = ProjectTaskStatus.Cancelled }
        };
        Assert.Equal(67, service.CalculateDerivedProgressPercent(mixedTasks, milestones));
    }

    [Fact]
    public async Task MilestoneAndTaskCrud_AutomaticallyRecalculatesDerivedProgress_AndEnforcesActiveTeamAssignee()
    {
        var (context, service, _, _) = CreateTestEnvironment();
        await SeedWeek5BaselineAsync(context);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // 1. Add 2 milestones to Project 100 (1 completed, 1 pending -> 50% derived fallback before tasks exist)
        var m1 = await service.CreateMilestoneAsync(new MilestoneInputDto(100, "M1 Architecture", today.AddDays(5), Completed: true), performedByUserId: 2);
        var m2 = await service.CreateMilestoneAsync(new MilestoneInputDto(100, "M2 Beta Release", today.AddDays(15), Completed: false), performedByUserId: 2);
        Assert.True(m1.Succeeded);
        Assert.True(m2.Succeeded);

        var projectAfterMilestones = await context.Projects.AsNoTracking().SingleAsync(p => p.Id == 100);
        Assert.Equal(50, projectAfterMilestones.ProgressPercent);

        // 2.Deleting pending milestone M2 recalculates derived progress to 100%
        var delM2 = await service.DeleteMilestoneAsync(100, m2.AffectedEntityId!.Value, performedByUserId: 2);
        Assert.True(delM2.Succeeded);
        Assert.Equal(100, (await context.Projects.AsNoTracking().SingleAsync(p => p.Id == 100)).ProgressPercent);

        // 3. Assigning a task to User 5 (not on Project 100's team) -> rejected
        var invalidAssigneeTask = await service.CreateTaskAsync(
            new TaskInputDto(100, "Unauthorized Assignee Task", "Desc", AssigneeId: 5, today.AddDays(7)),
            performedByUserId: 2);
        Assert.False(invalidAssigneeTask.Succeeded);
        Assert.Contains("not an active member", invalidAssigneeTask.ErrorMessage!, StringComparison.OrdinalIgnoreCase);

        // 4. Create 2 valid tasks for Alice (User 3) and Bob (User 4) -> tasks now take precedence over milestones (0 of 2 Done => 0%)
        var t1 = await service.CreateTaskAsync(
            new TaskInputDto(100, "Task 1 API", "Build endpoints", AssigneeId: 3, today.AddDays(5), ProjectTaskStatus.ToDo),
            performedByUserId: 2);
        var t2 = await service.CreateTaskAsync(
            new TaskInputDto(100, "Task 2 QA", "Write test cases", AssigneeId: 4, today.AddDays(10), ProjectTaskStatus.InProgress),
            performedByUserId: 2);
        Assert.True(t1.Succeeded);
        Assert.True(t2.Succeeded);
        Assert.Equal(0, (await context.Projects.AsNoTracking().SingleAsync(p => p.Id == 100)).ProgressPercent);

        // 5. Alice marks her own task (t1) Done -> derived progress becomes 50% and logs an automatic ProgressUpdate
        var aliceStatusUpdate = await service.UpdateTaskStatusAsync(
            projectId: 100,
            taskId: t1.AffectedEntityId!.Value,
            newStatus: ProjectTaskStatus.Done,
            performedByUserId: 3,
            callerCanManageProject: false);
        Assert.True(aliceStatusUpdate.Succeeded);
        Assert.Equal(50, (await context.Projects.AsNoTracking().SingleAsync(p => p.Id == 100)).ProgressPercent);

        // 6. Cancel Task 2 -> 1 Done of 1 non-cancelled task => 100%
        var cancelT2 = await service.CancelTaskAsync(100, t2.AffectedEntityId!.Value, performedByUserId: 2);
        Assert.True(cancelT2.Succeeded);
        Assert.Equal(100, (await context.Projects.AsNoTracking().SingleAsync(p => p.Id == 100)).ProgressPercent);

        // Verify progress updates log and audit logs were written
        Assert.True(await context.ProgressUpdates.CountAsync(pu => pu.ProjectId == 100) >= 4);
        Assert.True(await context.AuditLogs.CountAsync(a => a.Entity == "ProjectTask" || a.Entity == "Milestone") >= 6);
    }

    [Fact]
    public async Task EmployeeTaskScope_CanUpdateOwnTaskOnly_CannotUpdateOthersTask_OrCancel_OrMoveBetweenProjects()
    {
        var (context, service, _, _) = CreateTestEnvironment();
        await SeedWeek5BaselineAsync(context);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var aliceTask = await service.CreateTaskAsync(
            new TaskInputDto(100, "Alice Task", null, AssigneeId: 3, today.AddDays(3), ProjectTaskStatus.ToDo),
            performedByUserId: 2);
        var bobTask = await service.CreateTaskAsync(
            new TaskInputDto(100, "Bob Task", null, AssigneeId: 4, today.AddDays(3), ProjectTaskStatus.ToDo),
            performedByUserId: 2);

        // 1. Alice tries to update Bob's task status -> Forbidden (403)
        var aliceTouchesBobTask = await service.UpdateTaskStatusAsync(
            projectId: 100,
            taskId: bobTask.AffectedEntityId!.Value,
            newStatus: ProjectTaskStatus.Done,
            performedByUserId: 3,
            callerCanManageProject: false);
        Assert.False(aliceTouchesBobTask.Succeeded);
        Assert.True(aliceTouchesBobTask.IsForbidden);

        // 2. Alice tries to cancel her own task -> Forbidden (only Lead/Admin can cancel)
        var aliceCancelsOwnTask = await service.UpdateTaskStatusAsync(
            projectId: 100,
            taskId: aliceTask.AffectedEntityId!.Value,
            newStatus: ProjectTaskStatus.Cancelled,
            performedByUserId: 3,
            callerCanManageProject: false);
        Assert.False(aliceCancelsOwnTask.Succeeded);
        Assert.True(aliceCancelsOwnTask.IsForbidden);

        // 3. Lead attempting to move task to another project (Project 101) via UpdateTaskAsync -> rejected
        var moveBetweenProjects = await service.UpdateTaskAsync(
            taskId: aliceTask.AffectedEntityId.Value,
            input: new TaskInputDto(101, "Alice Task", null, AssigneeId: 3, today.AddDays(3), ProjectTaskStatus.InProgress),
            performedByUserId: 2);
        Assert.False(moveBetweenProjects.Succeeded);
        Assert.Contains("between projects is not allowed", moveBetweenProjects.ErrorMessage!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ManualProgressAndModeSwitch_RequiresNote_AndWarnsOnCompletingWithIncompleteTasks()
    {
        var (context, service, _, _) = CreateTestEnvironment();
        await SeedWeek5BaselineAsync(context);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Add an open task on Manual Project 101 (Lead User 2 is on it)
        context.ProjectAssignments.Add(new ProjectAssignment
        {
            ProjectId = 101,
            UserId = 2,
            RoleOnProjectId = 1,
            StartDate = today.AddDays(-20),
            EndDate = null,
            CreatedById = 1
        });
        await context.SaveChangesAsync();

        await service.CreateTaskAsync(
            new TaskInputDto(101, "Open Task on 101", null, AssigneeId: 2, today.AddDays(5), ProjectTaskStatus.InProgress),
            performedByUserId: 2);

        // 1. Manual update without a valid note (< 3 chars) -> rejected
        var shortNoteResult = await service.RecordManualProgressUpdateAsync(
            new ManualProgressUpdateDto(101, ProjectStatus.InProgress, 60, "Hi", today),
            performedByUserId: 2);
        Assert.False(shortNoteResult.Succeeded);

        // 2. Marking Completed with an open task and ConfirmCompleteWithIncompleteItems = false -> requires confirmation
        var unconfirmedComplete = await service.RecordManualProgressUpdateAsync(
            new ManualProgressUpdateDto(101, ProjectStatus.Completed, 100, "Attempting to close project early", today, ConfirmCompleteWithIncompleteItems: false),
            performedByUserId: 2);
        Assert.False(unconfirmedComplete.Succeeded);
        Assert.True(unconfirmedComplete.RequiresCompletionConfirmation);
        Assert.Equal(1, unconfirmedComplete.IncompleteTasksCount);

        // 3. Marking Completed with ConfirmCompleteWithIncompleteItems = true -> succeeds and sets ProgressPercent = 100
        var confirmedComplete = await service.RecordManualProgressUpdateAsync(
            new ManualProgressUpdateDto(101, ProjectStatus.Completed, 80, "Confirmed completion with client sign-off", today, ConfirmCompleteWithIncompleteItems: true, SetProgressTo100OnComplete: true),
            performedByUserId: 2);
        Assert.True(confirmedComplete.Succeeded);

        var updatedProject = await context.Projects.AsNoTracking().SingleAsync(p => p.Id == 101);
        Assert.Equal(ProjectStatus.Completed, updatedProject.Status);
        Assert.Equal(100, updatedProject.ProgressPercent);
        Assert.NotNull(updatedProject.ActualEndDate);
    }

    [Fact]
    public async Task ReassignmentHookWithRealTasks_UnassignsOrFlagsOpenTasks_AccordingToChosenOption()
    {
        var (context, progressService, reassignmentService, _) = CreateTestEnvironment();
        await SeedWeek5BaselineAsync(context);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Create 2 open tasks and 1 completed task for Alice (User 3) on Project 100
        var openTask1 = await progressService.CreateTaskAsync(
            new TaskInputDto(100, "Alice Open Task 1", null, AssigneeId: 3, today.AddDays(5), ProjectTaskStatus.InProgress),
            performedByUserId: 2);
        var doneTask = await progressService.CreateTaskAsync(
            new TaskInputDto(100, "Alice Completed Task", null, AssigneeId: 3, today.AddDays(-2), ProjectTaskStatus.Done),
            performedByUserId: 2);

        // Path A: Reassign Alice from Project 100 to Project 101 with TasksHandlingMode.Unassigned
        var moveUnassign = await reassignmentService.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 3,
            FromProjectId = 100,
            ToProjectId = 101,
            RoleOnNewProjectId = 2,
            EffectiveDate = today,
            Reason = "Moving Alice to Project 101 and unassigning open tasks",
            TasksHandling = TasksHandlingMode.Unassigned,
            SendNotifications = false,
            PerformedByUserId = 2,
            IsAdmin = false,
            IsManager = true
        });
        Assert.True(moveUnassign.Succeeded);

        // Verify openTask1 is now unassigned (AssigneeId == null), while doneTask still retains Alice as historical assignee
        var dbOpenTask1 = await context.ProjectTasks.AsNoTracking().SingleAsync(t => t.Id == openTask1.AffectedEntityId!.Value);
        var dbDoneTask = await context.ProjectTasks.AsNoTracking().SingleAsync(t => t.Id == doneTask.AffectedEntityId!.Value);
        Assert.Null(dbOpenTask1.AssigneeId);
        Assert.Equal(3, dbDoneTask.AssigneeId);

        // Path B: Create an open task for Bob (User 4) on Project 100 and move Bob to Project 101 with TasksHandlingMode.Kept
        var bobOpenTask = await progressService.CreateTaskAsync(
            new TaskInputDto(100, "Bob Open Task Kept", null, AssigneeId: 4, today.AddDays(6), ProjectTaskStatus.Blocked),
            performedByUserId: 2);

        var moveKeep = await reassignmentService.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = 100,
            ToProjectId = 101,
            RoleOnNewProjectId = 3,
            EffectiveDate = today,
            Reason = "Moving Bob to Project 101 while keeping open task assigned and flagged",
            TasksHandling = TasksHandlingMode.Kept,
            SendNotifications = false,
            PerformedByUserId = 2,
            IsAdmin = false,
            IsManager = true
        });
        Assert.True(moveKeep.Succeeded);

        var dbBobTask = await context.ProjectTasks.AsNoTracking().SingleAsync(t => t.Id == bobOpenTask.AffectedEntityId!.Value);
        Assert.Equal(4, dbBobTask.AssigneeId);
        Assert.True(dbBobTask.IsFlaggedFromReassignment);
    }

    [Fact]
    public void AuthorizationAndCsrfAttributes_VerifiedOnWeek5Endpoints()
    {
        var tasksControllerAuth = typeof(TasksController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(tasksControllerAuth);

        var postActions = typeof(TasksController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Concat(typeof(ProjectsController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => m.GetCustomAttribute<HttpPostAttribute>() != null &&
                        (m.Name.Contains("Milestone") || m.Name.Contains("Task") || m.Name.Contains("Progress")))
            .ToList();

        Assert.True(postActions.Count >= 9);
        foreach (var method in postActions)
        {
            Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        }
    }
}
