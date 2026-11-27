using System.Net;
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

public class ReassignmentAndAuditTests
{
    private sealed class ConfigurableEmailSender : IEmailSender
    {
        public bool ShouldThrow { get; set; }
        public int SentCount { get; private set; }
        public List<(string To, string Subject, string Html)> DispatchedEmails { get; } = new();

        public Task SendEmailAsync(string toEmail, string subject, string htmlMessage, CancellationToken cancellationToken = default)
        {
            if (ShouldThrow)
            {
                throw new InvalidOperationException("Simulated SMTP transport outage.");
            }

            SentCount++;
            DispatchedEmails.Add((toEmail, subject, htmlMessage));
            return Task.CompletedTask;
        }
    }

    private sealed class StubOpenTaskSource : IOpenTaskSource
    {
        public int OpenCountToReturn { get; set; }
        public List<(int ProjectId, int UserId, TasksHandlingMode Mode)> HandledCalls { get; } = new();

        public Task<int> GetOpenTaskCountAsync(int projectId, int userId, CancellationToken cancellationToken = default)
            => Task.FromResult(OpenCountToReturn);

        public Task HandleTasksOnReassignmentAsync(
            int projectId,
            int userId,
            TasksHandlingMode handlingMode,
            CancellationToken cancellationToken = default)
        {
            HandledCalls.Add((projectId, userId, handlingMode));
            return Task.CompletedTask;
        }
    }

    private static (
        ApplicationDbContext Context,
        ReassignmentService ReassignmentService,
        TeamAssignmentService TeamService,
        NotificationService NotificationService,
        ConfigurableEmailSender EmailSender,
        StubOpenTaskSource TaskSource) CreateTestEnvironment(int maxBackdateDays = 30)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: $"AstraWeek4TestDb_{Guid.NewGuid()}")
            .Options;

        var context = new ApplicationDbContext(options);
        var httpContextAccessor = new HttpContextAccessor();
        var auditService = new AuditService(context, httpContextAccessor);
        var emailSender = new ConfigurableEmailSender();
        var notificationService = new NotificationService(context, emailSender, NullLogger<NotificationService>.Instance);
        var taskSource = new StubOpenTaskSource();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Astra:Reassignment:ManagerMaxBackdateDays"] = maxBackdateDays.ToString()
            })
            .Build();

        var reassignmentService = new ReassignmentService(
            context,
            notificationService,
            taskSource,
            httpContextAccessor,
            config,
            NullLogger<ReassignmentService>.Instance);

        var teamService = new TeamAssignmentService(context, auditService);

        return (context, reassignmentService, teamService, notificationService, emailSender, taskSource);
    }

    private static async Task SeedBaselineScenarioAsync(ApplicationDbContext context)
    {
        context.Users.AddRange(
            new ApplicationUser { Id = 1, UserName = "admin@astra.test", Email = "admin@astra.test", Name = "System Admin", Department = "Governance", IsActive = true },
            new ApplicationUser { Id = 2, UserName = "mgr1@astra.test", Email = "mgr1@astra.test", Name = "Manager One", Department = "Delivery", IsActive = true },
            new ApplicationUser { Id = 3, UserName = "mgr2@astra.test", Email = "mgr2@astra.test", Name = "Manager Two", Department = "Operations", IsActive = true },
            new ApplicationUser { Id = 4, UserName = "emp1@astra.test", Email = "emp1@astra.test", Name = "Alice Engineer", Department = "Engineering", IsActive = true },
            new ApplicationUser { Id = 5, UserName = "emp2@astra.test", Email = "emp2@astra.test", Name = "Bob Analyst", Department = "Analytics", IsActive = true },
            new ApplicationUser { Id = 6, UserName = "inactive@astra.test", Email = "inactive@astra.test", Name = "Inactive Staff", Department = "Legacy", IsActive = false }
        );

        context.ProjectRoles.AddRange(
            new ProjectRole { Id = 1, Name = "Lead", IsActive = true },
            new ProjectRole { Id = 2, Name = "Developer", IsActive = true },
            new ProjectRole { Id = 3, Name = "Analyst", IsActive = true },
            new ProjectRole { Id = 4, Name = "Tester", IsActive = true }
        );

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Project 100 & 101 led by Manager 1 (Id = 2)
        // Project 102 led by Manager 2 (Id = 3)
        // Project 103 Completed, led by Manager 1 (Id = 2)
        context.Projects.AddRange(
            new Project
            {
                Id = 100,
                Code = "PRJ-2026-100",
                Name = "Alpha Gateway",
                LeadId = 2,
                CreatedById = 2,
                Status = ProjectStatus.InProgress,
                Priority = ProjectPriority.High,
                StartDate = today.AddDays(-60),
                PlannedEndDate = today.AddDays(60)
            },
            new Project
            {
                Id = 101,
                Code = "PRJ-2026-101",
                Name = "Beta Analytics",
                LeadId = 2,
                CreatedById = 2,
                Status = ProjectStatus.InProgress,
                Priority = ProjectPriority.Medium,
                StartDate = today.AddDays(-45),
                PlannedEndDate = today.AddDays(90)
            },
            new Project
            {
                Id = 102,
                Code = "PRJ-2026-102",
                Name = "Gamma Cloud",
                LeadId = 3,
                CreatedById = 3,
                Status = ProjectStatus.InProgress,
                Priority = ProjectPriority.Critical,
                StartDate = today.AddDays(-30),
                PlannedEndDate = today.AddDays(120)
            },
            new Project
            {
                Id = 103,
                Code = "PRJ-2026-103",
                Name = "Delta Completed",
                LeadId = 2,
                CreatedById = 2,
                Status = ProjectStatus.Completed,
                Priority = ProjectPriority.Low,
                ProgressPercent = 100,
                StartDate = today.AddDays(-90),
                PlannedEndDate = today.AddDays(-10),
                ActualEndDate = today.AddDays(-10)
            }
        );

        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task ValidationRules_EnforceReasonLength_SourceDestDifference_AndActiveStatus()
    {
        var (context, service, _, _, _, _) = CreateTestEnvironment();
        await SeedBaselineScenarioAsync(context);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // 1. Neither From nor To provided -> rejected
        var neitherResult = await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = null,
            ToProjectId = null,
            EffectiveDate = today,
            Reason = "Valid reason over ten characters",
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        });
        Assert.False(neitherResult.Succeeded);

        // 2. From == To -> rejected
        var sameProjectResult = await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = 100,
            ToProjectId = 100,
            RoleOnNewProjectId = 2,
            EffectiveDate = today,
            Reason = "Valid reason over ten characters",
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        });
        Assert.False(sameProjectResult.Succeeded);
        Assert.Contains("differ", sameProjectResult.ErrorMessage!, StringComparison.OrdinalIgnoreCase);

        // 3. Reason shorter than 10 chars -> rejected
        var shortReasonResult = await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = null,
            ToProjectId = 100,
            RoleOnNewProjectId = 2,
            EffectiveDate = today,
            Reason = "Too short",
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        });
        Assert.False(shortReasonResult.Succeeded);
        Assert.Contains("10 characters", shortReasonResult.ErrorMessage!, StringComparison.OrdinalIgnoreCase);

        // 4. Deactivated employee -> rejected
        var inactiveResult = await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 6,
            FromProjectId = null,
            ToProjectId = 100,
            RoleOnNewProjectId = 2,
            EffectiveDate = today,
            Reason = "Attempting to assign an inactive user",
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        });
        Assert.False(inactiveResult.Succeeded);
        Assert.Contains("deactivated", inactiveResult.ErrorMessage!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ValidationRules_BackdatingLimit_FutureDates_BeforeStartDate_AndProjectLeadBlock()
    {
        var (context, service, teamService, _, _, _) = CreateTestEnvironment(maxBackdateDays: 30);
        await SeedBaselineScenarioAsync(context);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Ensure Lead (User 2) is on Project 100 and assign Alice (User 4) starting 20 days ago
        await teamService.EnsureLeadOnTeamAsync(100, 2, today.AddDays(-60), performedByUserId: 1);
        await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = null,
            ToProjectId = 100,
            RoleOnNewProjectId = 2,
            EffectiveDate = today.AddDays(-20),
            Reason = "Initial assignment to Alpha Gateway project",
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        });

        // 1. Effective date before assignment start date -> rejected
        var beforeStartResult = await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = 100,
            ToProjectId = 101,
            RoleOnNewProjectId = 2,
            EffectiveDate = today.AddDays(-25), // 5 days before start date
            Reason = "Moving before assignment start date should fail",
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        });
        Assert.False(beforeStartResult.Succeeded);
        Assert.Contains("before", beforeStartResult.ErrorMessage!, StringComparison.OrdinalIgnoreCase);

        // 2. Manager backdating > 30 days -> rejected
        var managerBackdateBlocked = await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 5,
            FromProjectId = null,
            ToProjectId = 100,
            RoleOnNewProjectId = 3,
            EffectiveDate = today.AddDays(-35),
            Reason = "Manager attempting to backdate 35 days",
            PerformedByUserId = 2,
            IsAdmin = false,
            IsManager = true
        });
        Assert.False(managerBackdateBlocked.Succeeded);
        Assert.Contains("Backdating limit exceeded", managerBackdateBlocked.ErrorMessage!, StringComparison.OrdinalIgnoreCase);

        // 3. Admin backdating > 30 days -> allowed
        var adminBackdateAllowed = await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 5,
            FromProjectId = null,
            ToProjectId = 100,
            RoleOnNewProjectId = 3,
            EffectiveDate = today.AddDays(-45),
            Reason = "Admin backdating historical assignment 45 days",
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        });
        Assert.True(adminBackdateAllowed.Succeeded);

        // 4. Future-dated move -> allowed; point-in-time query treats current as start_date <= today
        var futureMove = await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = 100,
            ToProjectId = 101,
            RoleOnNewProjectId = 2,
            EffectiveDate = today.AddDays(7),
            Reason = "Scheduled future transition to Beta Analytics next week",
            PerformedByUserId = 2,
            IsAdmin = false,
            IsManager = true
        });
        Assert.True(futureMove.Succeeded);

        var teamOn100Today = await teamService.GetTeamOnAsync(100, today);
        var teamOn101Today = await teamService.GetTeamOnAsync(101, today);
        var teamOn101NextWeek = await teamService.GetTeamOnAsync(101, today.AddDays(7));

        Assert.Contains(teamOn100Today, a => a.UserId == 4); // Still active on 100 today because EndDate = today + 7 > today
        Assert.DoesNotContain(teamOn101Today, a => a.UserId == 4); // Not yet active on 101 today because StartDate = today + 7 > today
        Assert.Contains(teamOn101NextWeek, a => a.UserId == 4); // Active on 101 on effective date

        // 5. Moving Project Lead (User 2) out of Project 100 -> blocked with clear message
        var moveLeadBlocked = await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 2,
            FromProjectId = 100,
            ToProjectId = 101,
            RoleOnNewProjectId = 1,
            EffectiveDate = today,
            Reason = "Attempting to move the active Project Lead",
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        });
        Assert.False(moveLeadBlocked.Succeeded);
        Assert.Contains("Project Lead", moveLeadBlocked.ErrorMessage!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AuthorityRules_ManagerCannotMoveFromProjectTheyDoNotLead_AdminCanMoveAny()
    {
        var (context, service, _, _, _, _) = CreateTestEnvironment();
        await SeedBaselineScenarioAsync(context);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Assign Alice (User 4) to Project 102 (which is led by Manager Two, User 3)
        var initialAdd = await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = null,
            ToProjectId = 102,
            RoleOnNewProjectId = 2,
            EffectiveDate = today.AddDays(-10),
            Reason = "Assigned Alice to Gamma Cloud under Manager Two",
            PerformedByUserId = 3,
            IsAdmin = false,
            IsManager = true
        });
        Assert.True(initialAdd.Succeeded);

        // Manager One (User 2) tries to move Alice OUT of Project 102 (led by Manager Two) into Project 100 (led by Manager One)
        var unauthorizedMoveOut = await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = 102,
            ToProjectId = 100,
            RoleOnNewProjectId = 2,
            EffectiveDate = today,
            Reason = "Manager One trying to poach Alice from Manager Two's project",
            PerformedByUserId = 2,
            IsAdmin = false,
            IsManager = true
        });

        Assert.False(unauthorizedMoveOut.Succeeded);
        Assert.True(unauthorizedMoveOut.IsForbidden);

        // Verify zero data changed: Alice is still active on Project 102 and not on Project 100
        var activeOn102 = await context.ProjectAssignments.SingleOrDefaultAsync(pa => pa.ProjectId == 102 && pa.UserId == 4 && pa.EndDate == null);
        var activeOn100 = await context.ProjectAssignments.SingleOrDefaultAsync(pa => pa.ProjectId == 100 && pa.UserId == 4 && pa.EndDate == null);
        Assert.NotNull(activeOn102);
        Assert.Null(activeOn100);

        // Admin (User 1) performs the same cross-manager move -> allowed
        var adminCrossMove = await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = 102,
            ToProjectId = 100,
            RoleOnNewProjectId = 2,
            EffectiveDate = today,
            Reason = "Executive reallocation approved by System Administrator",
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        });

        Assert.True(adminCrossMove.Succeeded);
    }

    [Fact]
    public async Task ReconstructionTest_RandomSequenceOfMoves_RebuildsExactSameTimelineAsAssignmentHistory()
    {
        var (context, service, _, _, _, _) = CreateTestEnvironment();
        await SeedBaselineScenarioAsync(context);
        var d0 = new DateOnly(2026, 1, 5);

        // Sequence of moves for Alice (EmployeeId = 4):
        // 1. Add to Project 100 on Jan 5 as Developer (Role 2)
        Assert.True((await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = null,
            ToProjectId = 100,
            RoleOnNewProjectId = 2,
            EffectiveDate = d0,
            Reason = "Step 1: Joined Alpha Gateway as Developer",
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        })).Succeeded);

        // 2. Move from Project 100 to Project 101 on Jan 20 as Analyst (Role 3)
        Assert.True((await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = 100,
            ToProjectId = 101,
            RoleOnNewProjectId = 3,
            EffectiveDate = d0.AddDays(15),
            Reason = "Step 2: Transferred from Alpha Gateway to Beta Analytics",
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        })).Succeeded);

        // 3. Also Add to Project 102 on Jan 25 as Tester (Role 4) (multi-project allocation)
        Assert.True((await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = null,
            ToProjectId = 102,
            RoleOnNewProjectId = 4,
            EffectiveDate = d0.AddDays(20),
            Reason = "Step 3: Added part-time QA allocation on Gamma Cloud",
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        })).Succeeded);

        // 4. Remove from Project 101 on Feb 10
        Assert.True((await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = 101,
            ToProjectId = null,
            EffectiveDate = d0.AddDays(36),
            Reason = "Step 4: Completed Beta Analytics milestone",
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        })).Succeeded);

        // 5. Move from Project 102 back to Project 100 on Feb 20 as Developer (Role 2)
        Assert.True((await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = 102,
            ToProjectId = 100,
            RoleOnNewProjectId = 2,
            EffectiveDate = d0.AddDays(46),
            Reason = "Step 5: Returned to Alpha Gateway for phase 2 launch",
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        })).Succeeded);

        // Reconstruct timeline purely from the `reassignments` log
        var reconstructed = await service.ReconstructEmployeeTimelineAsync(4);

        // Fetch actual `project_assignments` table rows
        var actualAssignments = await context.ProjectAssignments
            .AsNoTracking()
            .Where(pa => pa.UserId == 4)
            .OrderBy(pa => pa.StartDate)
            .ThenBy(pa => pa.ProjectId)
            .ToListAsync();

        Assert.Equal(actualAssignments.Count, reconstructed.Count);
        Assert.Equal(4, actualAssignments.Count);

        for (int i = 0; i < actualAssignments.Count; i++)
        {
            Assert.Equal(actualAssignments[i].ProjectId, reconstructed[i].ProjectId);
            Assert.Equal(actualAssignments[i].UserId, reconstructed[i].UserId);
            Assert.Equal(actualAssignments[i].RoleOnProjectId, reconstructed[i].RoleOnProjectId);
            Assert.Equal(actualAssignments[i].StartDate, reconstructed[i].StartDate);
            Assert.Equal(actualAssignments[i].EndDate, reconstructed[i].EndDate);
        }
    }

    [Theory]
    [InlineData(ReassignmentExecutionStep.OldAssignmentClosed)]
    [InlineData(ReassignmentExecutionStep.NewAssignmentOpened)]
    [InlineData(ReassignmentExecutionStep.ReassignmentRecordInserted)]
    [InlineData(ReassignmentExecutionStep.AuditEntryWritten)]
    [InlineData(ReassignmentExecutionStep.NotificationsStaged)]
    public async Task AtomicityTests_ForcedFailureAtAnyStep_RollsBackAndPersistsNothing(ReassignmentExecutionStep failAtStep)
    {
        var (context, service, _, _, _, _) = CreateTestEnvironment();
        await SeedBaselineScenarioAsync(context);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Seed Alice onto Project 100 first
        var initial = await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = null,
            ToProjectId = 100,
            RoleOnNewProjectId = 2,
            EffectiveDate = today.AddDays(-10),
            Reason = "Baseline assignment prior to atomicity failure test",
            SendNotifications = false,
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        });
        Assert.True(initial.Succeeded);

        int assignmentsBefore = await context.ProjectAssignments.CountAsync();
        int reassignmentsBefore = await context.Reassignments.CountAsync();
        int auditsBefore = await context.AuditLogs.CountAsync();
        int notificationsBefore = await context.Notifications.CountAsync();

        // Attempt Move 100 -> 101 that throws at `failAtStep`
        var failedMove = await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = 100,
            ToProjectId = 101,
            RoleOnNewProjectId = 3,
            EffectiveDate = today,
            Reason = $"Simulated failure at step {failAtStep}",
            SendNotifications = true,
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true,
            OnStepHook = step =>
            {
                if (step == failAtStep)
                {
                    throw new InvalidOperationException($"Injected fault at {step}");
                }
            }
        });

        Assert.False(failedMove.Succeeded);

        // Verify NOTHING was persisted and old assignment on Project 100 is still open (EndDate == null)
        var sourceAssignment = await context.ProjectAssignments.AsNoTracking().SingleAsync(pa => pa.ProjectId == 100 && pa.UserId == 4);
        Assert.Null(sourceAssignment.EndDate);
        Assert.Equal(assignmentsBefore, await context.ProjectAssignments.CountAsync());
        Assert.Equal(reassignmentsBefore, await context.Reassignments.CountAsync());
        Assert.Equal(auditsBefore, await context.AuditLogs.CountAsync());
        Assert.Equal(notificationsBefore, await context.Notifications.CountAsync());
    }

    [Fact]
    public async Task ConcurrencyTest_TwoParallelMovesOfSameEmployee_ProducesOneSuccessAndOneCleanFailure()
    {
        var (context, service, _, _, _, _) = CreateTestEnvironment();
        await SeedBaselineScenarioAsync(context);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Assign Alice to Project 100
        await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = null,
            ToProjectId = 100,
            RoleOnNewProjectId = 2,
            EffectiveDate = today.AddDays(-15),
            Reason = "Initial assignment before parallel move test",
            SendNotifications = false,
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        });

        // Fire two simultaneous moves of Alice out of Project 100 (one to 101, one to 102)
        var moveTask1 = service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = 100,
            ToProjectId = 101,
            RoleOnNewProjectId = 2,
            EffectiveDate = today,
            Reason = "Concurrent Move 1 to Project 101",
            SendNotifications = false,
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        });

        var moveTask2 = service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = 100,
            ToProjectId = 102,
            RoleOnNewProjectId = 3,
            EffectiveDate = today,
            Reason = "Concurrent Move 2 to Project 102",
            SendNotifications = false,
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        });

        var results = await Task.WhenAll(moveTask1, moveTask2);

        // Exactly one succeeds and one fails cleanly
        Assert.Equal(1, results.Count(r => r.Succeeded));
        Assert.Equal(1, results.Count(r => !r.Succeeded));

        // Alice has exactly 1 active assignment (either on 101 or 102, never both)
        var activeAssignments = await context.ProjectAssignments
            .Where(pa => pa.UserId == 4 && pa.EndDate == null)
            .ToListAsync();
        Assert.Single(activeAssignments);
    }

    [Fact]
    public async Task NotificationOutbox_FailedEmailDoesNotRollBackReassignment_AndRetriesSuccessfully()
    {
        var (context, service, _, notificationService, emailSender, taskSource) = CreateTestEnvironment();
        await SeedBaselineScenarioAsync(context);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Configure stub open tasks and email failure
        taskSource.OpenCountToReturn = 3;
        emailSender.ShouldThrow = true;

        // First assign Alice to Project 100 (led by Manager 1, User 2)
        await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = null,
            ToProjectId = 100,
            RoleOnNewProjectId = 2,
            EffectiveDate = today.AddDays(-10),
            Reason = "Baseline assignment for notification outbox test",
            SendNotifications = false,
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        });

        // Now move Alice from Project 100 (Lead: User 2) to Project 102 (Lead: User 3) while SMTP is failing
        var moveResult = await service.ExecuteReassignmentAsync(new ReassignmentCommand
        {
            EmployeeId = 4,
            FromProjectId = 100,
            ToProjectId = 102,
            RoleOnNewProjectId = 3,
            EffectiveDate = today,
            Reason = "Critical XSS test <script>alert('xss')</script> & transfer",
            TasksHandling = TasksHandlingMode.Kept,
            SendNotifications = true,
            PerformedByUserId = 1,
            IsAdmin = true,
            IsManager = true
        });

        // 1. Reassignment still succeeded even though email sender threw!
        Assert.True(moveResult.Succeeded);

        // 2. Open tasks hook was invoked with TasksHandlingMode.Kept
        Assert.Single(taskSource.HandledCalls);
        Assert.Equal(TasksHandlingMode.Kept, taskSource.HandledCalls[0].Mode);

        // 3. In-app notifications were created for all 3 recipients (Employee 4, Old Lead 2, New Lead 3)
        Assert.Equal(1, await notificationService.GetUnreadCountAsync(4));
        Assert.Equal(1, await notificationService.GetUnreadCountAsync(2));
        Assert.Equal(1, await notificationService.GetUnreadCountAsync(3));

        // 4. EmailOutbox items were persisted with Status = Failed and Attempts = 1, and XSS payload is HTML-encoded in body
        var outboxItems = await notificationService.GetEmailOutboxItemsAsync();
        Assert.Equal(3, outboxItems.Count);
        Assert.All(outboxItems, item =>
        {
            Assert.Equal(OutboxStatus.Failed, item.Status);
            Assert.Equal(1, item.Attempts);
            Assert.NotNull(item.LastError);
            Assert.DoesNotContain("<script>", item.Body);
            Assert.Contains("&lt;script&gt;", item.Body);
        });

        // 5. Recover SMTP transport and retry failed outbox items
        emailSender.ShouldThrow = false;
        foreach (var item in outboxItems)
        {
            var retrySuccess = await notificationService.RetryOutboxItemAsync(item.Id);
            Assert.True(retrySuccess);
        }

        var updatedOutbox = await notificationService.GetEmailOutboxItemsAsync();
        Assert.All(updatedOutbox, item =>
        {
            Assert.Equal(OutboxStatus.Sent, item.Status);
            Assert.Equal(2, item.Attempts);
            Assert.NotNull(item.SentAt);
            Assert.Null(item.LastError);
        });
    }

    [Fact]
    public void AuthorizationMatrix_AndImmutability_VerifiedAcrossWeek4Controllers()
    {
        // 1. ReassignmentsController has no Edit or Delete actions (append-only)
        var reassignmentMethods = typeof(ReassignmentsController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

        Assert.DoesNotContain(reassignmentMethods, m =>
            m.Name.Contains("Edit", StringComparison.OrdinalIgnoreCase) ||
            m.Name.Contains("Update", StringComparison.OrdinalIgnoreCase) ||
            m.Name.Contains("Delete", StringComparison.OrdinalIgnoreCase));

        // 2. ReassignmentsController.Index requires RequireViewerRole (Admin, Manager, Viewer)
        var indexMethod = typeof(ReassignmentsController).GetMethod("Index")!;
        var indexAuth = indexMethod.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(indexAuth);
        Assert.Equal("RequireViewerRole", indexAuth.Policy);

        // 3. ReassignmentsController.Wizard (GET & POST) require RequireManagerRole (Admin, Manager)
        var wizardMethods = typeof(ReassignmentsController)
            .GetMethods()
            .Where(m => m.Name == "Wizard")
            .ToList();
        Assert.Equal(2, wizardMethods.Count);
        foreach (var wm in wizardMethods)
        {
            var auth = wm.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(auth);
            Assert.Equal("RequireManagerRole", auth.Policy);
        }

        // 4. Every POST action on ReassignmentsController and NotificationsController has [ValidateAntiForgeryToken]
        var postMethods = typeof(ReassignmentsController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Concat(typeof(NotificationsController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => m.GetCustomAttribute<HttpPostAttribute>() != null)
            .ToList();

        Assert.NotEmpty(postMethods);
        foreach (var pm in postMethods)
        {
            Assert.NotNull(pm.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        }
    }
}

