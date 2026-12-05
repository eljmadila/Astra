using System.Reflection;
using AspnetCoreMvcFull.Controllers;
using AspnetCoreMvcFull.Data;
using AspnetCoreMvcFull.Entities;
using AspnetCoreMvcFull.Services;
using AspnetCoreMvcFull.ViewModels.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Astra.Tests;

public class Week7HardeningAndE2ETests
{
    private static ApplicationDbContext CreateDbContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new ApplicationDbContext(options);
    }

    private sealed class CapturingEmailSender : IEmailSender
    {
        public List<(string To, string Subject, string Body)> Sent { get; } = new();

        public Task SendEmailAsync(string toEmail, string subject, string htmlMessage, CancellationToken cancellationToken = default)
        {
            Sent.Add((toEmail, subject, htmlMessage));
            return Task.CompletedTask;
        }
    }

    private sealed class StubAuditService : IAuditService
    {
        public List<(string Action, string Entity, string? EntityId)> Entries { get; } = new();

        public Task LogAsync(string action, string entity, string? entityId = null, object? details = null, int? userId = null, CancellationToken cancellationToken = default)
        {
            Entries.Add((action, entity, entityId));
            return Task.CompletedTask;
        }
    }

    [Fact]
    public void TemplateDemoControllers_AreCompletelyRemoved_FromProductionAssembly()
    {
        var assembly = typeof(DashboardsController).Assembly;
        var controllerNames = assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(Controller).IsAssignableFrom(t))
            .Select(t => t.Name)
            .ToHashSet(StringComparer.Ordinal);

        string[] forbiddenDemoControllers =
        [
            "CardsController",
            "ExtendedUiController",
            "FormLayoutsController",
            "FormsController",
            "IconsController",
            "LayoutExamplesController",
            "TablesController",
            "UiController"
        ];

        foreach (var demo in forbiddenDemoControllers)
        {
            Assert.DoesNotContain(demo, controllerNames);
        }
    }

    [Fact]
    public void RoleByRoute_AuthorizationPolicies_AreStrictlyEnforced()
    {
        // Admin-only governance controllers
        AssertControllerRequiresAdmin<UsersController>();
        AssertControllerRequiresAdmin<AuditLogsController>();
        AssertControllerRequiresAdmin<ProjectRolesController>();

        // Portfolio / Executive read controllers (Admin, Manager, Viewer only — Employee denied)
        AssertControllerHasPolicy<WorkloadController>("RequireViewerRole");
        AssertControllerHasPolicy<ReportsController>("RequireViewerRole");

        // All non-Auth controllers must explicitly declare [Authorize]
        var assembly = typeof(DashboardsController).Assembly;
        var nonAuthControllers = assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(Controller).IsAssignableFrom(t) && t != typeof(AuthController))
            .ToList();

        Assert.NotEmpty(nonAuthControllers);
        foreach (var controller in nonAuthControllers)
        {
            var hasAuthorize = controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true).Any();
            Assert.True(hasAuthorize, $"{controller.Name} must declare [Authorize] explicitly.");
        }
    }

    [Fact]
    public void AuthEndpoints_HaveRateLimiting_AndNoActionDisablesAntiforgery()
    {
        var loginPost = typeof(AuthController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Single(m => m.Name == nameof(AuthController.Login) && m.GetCustomAttribute<HttpPostAttribute>() != null);

        var forgotPost = typeof(AuthController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Single(m => m.Name == nameof(AuthController.ForgotPassword) && m.GetCustomAttribute<HttpPostAttribute>() != null);

        Assert.Equal("AuthRateLimit", loginPost.GetCustomAttribute<EnableRateLimitingAttribute>()?.PolicyName);
        Assert.Equal("AuthRateLimit", forgotPost.GetCustomAttribute<EnableRateLimitingAttribute>()?.PolicyName);
        Assert.NotNull(loginPost.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        Assert.NotNull(forgotPost.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());

        // Verify no controller or action disables CSRF protection
        var assembly = typeof(DashboardsController).Assembly;
        var controllers = assembly.GetTypes().Where(t => !t.IsAbstract && typeof(Controller).IsAssignableFrom(t));
        foreach (var ctrl in controllers)
        {
            Assert.Null(ctrl.GetCustomAttribute<IgnoreAntiforgeryTokenAttribute>());
            foreach (var method in ctrl.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                Assert.Null(method.GetCustomAttribute<IgnoreAntiforgeryTokenAttribute>());
            }
        }
    }

    [Fact]
    public void EmailTemplateBuilder_EncodesUntrustedInput_AndRendersBrandedMarkup()
    {
        var reassignmentHtml = EmailTemplateBuilder.BuildReassignmentEmail(
            recipientName: "Alex <script>alert(1)</script>",
            categoryLabel: "Project Transfer",
            title: "Project Transfer: PRJ-1 -> PRJ-2",
            introSentence: "You have been moved.",
            employeeName: "Alex Rivera",
            employeeDepartment: "Core Engineering",
            fromProjectLabel: "PRJ-1 — Alpha",
            toProjectLabel: "PRJ-2 — Beta",
            newRoleName: "Lead",
            effectiveDate: new DateOnly(2026, 12, 5),
            performedByName: "David Miller",
            reason: "Balancing <b>critical</b> delivery capacity.");

        Assert.Contains("ASTRA", reassignmentHtml);
        Assert.Contains("CORE", reassignmentHtml);
        Assert.Contains("Governance Portal", reassignmentHtml);
        Assert.DoesNotContain("<script>", reassignmentHtml);
        Assert.Contains("&lt;script&gt;", reassignmentHtml);
        Assert.Contains("Balancing &lt;b&gt;critical&lt;/b&gt; delivery capacity.", reassignmentHtml);

        var resetHtml = EmailTemplateBuilder.BuildPasswordResetEmail("Alex Rivera", "https://astra.local/Auth/ResetPassword?token=abc&email=a@b.com");
        Assert.Contains("Reset My Password", resetHtml);
        Assert.Contains("https://astra.local/Auth/ResetPassword?token=abc&amp;email=a@b.com", resetHtml);

        var welcomeHtml = EmailTemplateBuilder.BuildAccountWelcomeEmail("Alex Rivera", "alex@astra.internal", "Engineering", "Employee", "https://astra.local/setup");
        Assert.Contains("Welcome to Astra Core", welcomeHtml);
        Assert.Contains("Set My Password &amp; Sign In", welcomeHtml);
    }

    [Fact]
    public async Task DbInitializer_WhenSeedDemoDataIsFalse_DoesNotSeedDemoUsersOrSampleProjects()
    {
        var dbName = $"ProdSeedGuard_{Guid.NewGuid():N}";
        await using var context = CreateDbContext(dbName);

        var roleStore = new RoleStore<ApplicationRole, ApplicationDbContext, int>(context);
        var roleManager = new RoleManager<ApplicationRole>(
            roleStore,
            [new RoleValidator<ApplicationRole>()],
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            NullLogger<RoleManager<ApplicationRole>>.Instance);

        var userStore = new UserStore<ApplicationUser, ApplicationRole, ApplicationDbContext, int>(context);
        var userManager = new UserManager<ApplicationUser>(
            userStore,
            Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            [new UserValidator<ApplicationUser>()],
            [new PasswordValidator<ApplicationUser>()],
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            null!,
            NullLogger<UserManager<ApplicationUser>>.Instance);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Astra:Admin:Email"] = "admin@prod.astra.internal",
                ["Astra:Admin:Password"] = "Prod@StrongPass2026!"
            })
            .Build();

        var audit = new StubAuditService();

        await DbInitializer.InitializeAsync(
            context,
            userManager,
            roleManager,
            config,
            audit,
            NullLogger.Instance,
            seedDemoData: false);

        // Required baseline seeded
        Assert.Equal(4, await context.Roles.CountAsync());
        Assert.NotNull(await userManager.FindByEmailAsync("admin@prod.astra.internal"));
        Assert.Equal(DbInitializer.SeedProjectRoles.Length, await context.ProjectRoles.CountAsync());

        // Demo users & sample business data MUST NOT be seeded in Production
        Assert.Null(await userManager.FindByEmailAsync("manager@astra.internal"));
        Assert.Null(await userManager.FindByEmailAsync("employee@astra.internal"));
        Assert.Equal(0, await context.Clients.CountAsync());
        Assert.Equal(0, await context.Projects.CountAsync());
    }

    [Fact]
    public async Task EndToEndGovernanceWorkflow_ClientProjectAssignReassignProgressHealthAndExports_Succeeds()
    {
        var dbName = $"E2EWorkflow_{Guid.NewGuid():N}";
        await using var context = CreateDbContext(dbName);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var lead = new ApplicationUser { Id = 1, UserName = "lead@astra.internal", Email = "lead@astra.internal", Name = "Sarah Jenkins", Department = "Delivery", IsActive = true };
        var dev = new ApplicationUser { Id = 2, UserName = "dev@astra.internal", Email = "dev@astra.internal", Name = "Alex Rivera", Department = "Engineering", IsActive = true };
        var devRole = new ProjectRole { Id = 1, Name = "Developer", IsActive = true };
        var leadRole = new ProjectRole { Id = 2, Name = "Lead", IsActive = true };
        var client = new Client { Id = 1, Name = "Savannah Financial Group", ContactPerson = "Amina Otieno", Email = "amina@savannah.co.ke", IsActive = true };

        var projA = new Project
        {
            Id = 1,
            Code = "PRJ-2026-101",
            Name = "Core Banking Migration",
            LeadId = lead.Id,
            CreatedById = lead.Id,
            Status = ProjectStatus.InProgress,
            Priority = ProjectPriority.Critical,
            ProgressMode = ProgressMode.Derived,
            ProgressPercent = 0,
            StartDate = today.AddDays(-30),
            PlannedEndDate = today.AddDays(-2) // Intentionally overdue
        };

        var projB = new Project
        {
            Id = 2,
            Code = "PRJ-2026-102",
            Name = "Mobile Treasury Gateway",
            LeadId = lead.Id,
            CreatedById = lead.Id,
            Status = ProjectStatus.InProgress,
            Priority = ProjectPriority.High,
            ProgressMode = ProgressMode.Derived,
            ProgressPercent = 0,
            StartDate = today.AddDays(-10),
            PlannedEndDate = today.AddDays(40)
        };

        context.Users.AddRange(lead, dev);
        context.ProjectRoles.AddRange(devRole, leadRole);
        context.Clients.Add(client);
        context.Projects.AddRange(projA, projB);
        context.ProjectClients.AddRange(
            new ProjectClient { ProjectId = projA.Id, ClientId = client.Id },
            new ProjectClient { ProjectId = projB.Id, ClientId = client.Id });
        await context.SaveChangesAsync();

        var audit = new StubAuditService();
        var emailSender = new CapturingEmailSender();
        var notifications = new NotificationService(context, emailSender, NullLogger<NotificationService>.Instance);
        var openTasks = new DatabaseOpenTaskSource(context);
        var teamService = new TeamAssignmentService(context, audit);
        var reassignmentConfig = new ConfigurationBuilder().Build();
        var httpContextAccessor = new Microsoft.AspNetCore.Http.HttpContextAccessor();
        var reassignmentService = new ReassignmentService(
            context,
            notifications,
            openTasks,
            httpContextAccessor,
            reassignmentConfig,
            NullLogger<ReassignmentService>.Instance);
        var progressService = new ProgressTrackingService(context, audit);
        var healthService = new ProjectHealthService(Options.Create(new AstraThresholdOptions()));
        var reportService = new ReportService(context, healthService);
        var exportService = new ReportExportService();

        // 1. Assign employee to Project A
        var assignResult = await teamService.AssignMembersAsync(
            projA.Id,
            [new MemberAssignmentRequest(dev.Id, devRole.Id, today.AddDays(-20))],
            performedByUserId: lead.Id,
            isAdmin: true);
        Assert.True(assignResult.Succeeded);

        // 2. Reassign employee from Project A -> Project B (atomic transfer + branded HTML email)
        var reassignResult = await reassignmentService.ExecuteReassignmentAsync(
            new ReassignmentCommand
            {
                EmployeeId = dev.Id,
                FromProjectId = projA.Id,
                ToProjectId = projB.Id,
                RoleOnNewProjectId = devRole.Id,
                EffectiveDate = today,
                Reason = "Prioritizing Phase 2 mobile treasury rollout",
                TasksHandling = TasksHandlingMode.Unassigned,
                SendNotifications = true,
                PerformedByUserId = lead.Id,
                IsAdmin = true,
                IsManager = true
            });

        Assert.True(reassignResult.Succeeded);
        Assert.NotEmpty(emailSender.Sent);
        Assert.All(emailSender.Sent, e => Assert.Contains("ASTRA", e.Body));

        // 3. Create milestone & tasks on Project B and complete 1 of 2 tasks => 50% Derived progress
        var msRes = await progressService.CreateMilestoneAsync(
            new MilestoneInputDto(projB.Id, "M1: API Launch", today.AddDays(15)),
            lead.Id);
        Assert.True(msRes.Succeeded);

        var t1 = await progressService.CreateTaskAsync(
            new TaskInputDto(projB.Id, "Build OAuth Token Service", "Core auth", dev.Id, today.AddDays(5), ProjectTaskStatus.InProgress),
            lead.Id);
        var t2 = await progressService.CreateTaskAsync(
            new TaskInputDto(projB.Id, "Build Settlement Webhook", "Webhooks", dev.Id, today.AddDays(10), ProjectTaskStatus.ToDo),
            lead.Id);
        Assert.True(t1.Succeeded && t2.Succeeded);

        var statusRes = await progressService.UpdateTaskStatusAsync(
            projB.Id,
            t1.AffectedEntityId!.Value,
            ProjectTaskStatus.Done,
            dev.Id,
            callerCanManageProject: false);
        Assert.True(statusRes.Succeeded);

        var updatedProjB = await context.Projects.AsNoTracking().SingleAsync(p => p.Id == projB.Id);
        Assert.Equal(50, updatedProjB.ProgressPercent);

        // 4. Verify Project Health detects Project A as Overdue
        var healthA = healthService.EvaluateProjectHealth(projA, today);
        Assert.True(healthA.IsOverdue);

        // 5. Generate all 4 reports and export both Excel (.xlsx) and PDF (.pdf)
        var statusReport = await reportService.BuildProjectStatusReportAsync(new ProjectStatusReportFilter(), "Sarah Jenkins");
        var allocReport = await reportService.BuildTeamAllocationReportAsync(new TeamAllocationReportFilter(), "Sarah Jenkins");
        var clientReport = await reportService.BuildClientProjectReportAsync(new ClientProjectReportFilter(), "Sarah Jenkins");
        var reassignReport = await reportService.BuildReassignmentHistoryReportAsync(new ReassignmentHistoryReportFilter(), "Sarah Jenkins");

        Assert.Equal(2, statusReport.Rows.Count);
        Assert.NotEmpty(allocReport.Rows);
        Assert.Equal(2, clientReport.Rows.Count);
        Assert.Equal(2, reassignReport.Rows.Count); // Initial assignment (None -> A) + Transfer (A -> B)

        var exportMeta = new ReportMetadataHeader(
            ReportKey: "ProjectStatus",
            ReportTitle: "Project Status Report",
            GeneratedAtDisplay: DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'"),
            GeneratedBy: "Sarah Jenkins",
            AppliedFiltersSummary: "All Active Projects",
            TotalRowsCount: statusReport.Rows.Count);
        var exportHeaders = new[] { "Code", "Project", "Status", "Progress %" };
        var exportRows = statusReport.Rows.Select(r => (IReadOnlyList<string>)new[]
        {
            r.Code,
            r.Name,
            r.Status.ToString(),
            $"{r.ProgressPercent}%"
        });

        var xlsxBytes = await exportService.GenerateExcelBytesAsync(exportMeta, exportHeaders, exportRows);
        var pdfBytes = await exportService.GeneratePdfBytesAsync(exportMeta, exportHeaders, exportRows);

        Assert.True(xlsxBytes.Length > 200 && xlsxBytes[0] == (byte)'P' && xlsxBytes[1] == (byte)'K');
        Assert.True(pdfBytes.Length > 200 && System.Text.Encoding.ASCII.GetString(pdfBytes, 0, 5) == "%PDF-");

        // 6. Verify audit events recorded across lifecycle
        Assert.Contains(audit.Entries, e => e.Action.Contains("Team", StringComparison.OrdinalIgnoreCase) || e.Entity == "ProjectAssignment");
        Assert.True(await context.AuditLogs.AnyAsync(a => a.Action == "Reassignment:Move" && a.Entity == "Reassignment"));
        Assert.Contains(audit.Entries, e => e.Action.Contains("Task", StringComparison.OrdinalIgnoreCase));
    }

    private static void AssertControllerRequiresAdmin<TController>() where TController : Controller
    {
        var attrs = typeof(TController).GetCustomAttributes<AuthorizeAttribute>(inherit: true).ToList();
        Assert.Contains(attrs, a =>
            string.Equals(a.Policy, "RequireAdminRole", StringComparison.Ordinal) ||
            string.Equals(a.Roles, "Admin", StringComparison.Ordinal));
    }

    private static void AssertControllerHasPolicy<TController>(string expectedPolicy) where TController : Controller
    {
        var attrs = typeof(TController).GetCustomAttributes<AuthorizeAttribute>(inherit: true).ToList();
        Assert.Contains(attrs, a => string.Equals(a.Policy, expectedPolicy, StringComparison.Ordinal));
    }
}
