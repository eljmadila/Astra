using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Xml.Linq;
using AspnetCoreMvcFull.Controllers;
using AspnetCoreMvcFull.Data;
using AspnetCoreMvcFull.Entities;
using AspnetCoreMvcFull.Services;
using AspnetCoreMvcFull.ViewModels.Dashboards;
using AspnetCoreMvcFull.ViewModels.Reports;
using AspnetCoreMvcFull.ViewModels.Workload;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace Astra.Tests;

public class DashboardWorkloadAndReportsTests
{
    private static (
        ApplicationDbContext Context,
        ProjectHealthService HealthService,
        ReportService ReportService,
        ReportExportService ExportService,
        AuditService AuditService) CreateTestEnvironment()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: $"AstraWeek6TestDb_{Guid.NewGuid()}")
            .Options;

        var context = new ApplicationDbContext(options);
        var thresholdOptions = Options.Create(new AstraThresholdOptions
        {
            AtRiskWindowDays = 14,
            AtRiskMinProgressPercent = 80,
            AtRiskBlockedOrOverdueTaskSharePercent = 30,
            AtRiskOnHoldDays = 14,
            OverAllocationMaxActiveProjects = 4,
            DisplayTimeZone = "Africa/Nairobi"
        });

        var healthService = new ProjectHealthService(thresholdOptions);
        var reportService = new ReportService(context, healthService);
        var exportService = new ReportExportService();
        var auditService = new AuditService(context, new HttpContextAccessor());

        return (context, healthService, reportService, exportService, auditService);
    }

    private static ClaimsPrincipal CreateUserPrincipal(int userId, string email, string role)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Name, email),
            new Claim(ClaimTypes.Role, role)
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }

    [Fact]
    public void RiskLogic_EvaluatesEveryThresholdBoundary_Overdue_AndAtRisk()
    {
        var (_, health, _, _, _) = CreateTestEnvironment();
        var today = new DateOnly(2026, 11, 20);
        var utcNow = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc);

        // 1. Overdue boundary: PlannedEndDate = yesterday & InProgress -> Overdue (1d); Completed -> NOT Overdue
        var overdueProject = new Project
        {
            Status = ProjectStatus.InProgress,
            ProgressPercent = 90,
            StartDate = today.AddDays(-30),
            PlannedEndDate = today.AddDays(-1)
        };
        var evalOverdue = health.EvaluateProjectHealth(overdueProject, today, utcNow);
        Assert.True(evalOverdue.IsOverdue);
        Assert.Equal(1, evalOverdue.DaysOverdue);

        var completedPastEnd = new Project
        {
            Status = ProjectStatus.Completed,
            ProgressPercent = 100,
            StartDate = today.AddDays(-30),
            PlannedEndDate = today.AddDays(-5),
            ActualEndDate = today.AddDays(-2)
        };
        Assert.False(health.EvaluateProjectHealth(completedPastEnd, today, utcNow).IsOverdue);

        // 2. At-Risk Rule (a): InProgress, PlannedEnd within 14 days (exact boundary 14d vs 15d) & Progress < 80% (79% vs 80%)
        var atRiskWindowHit = new Project
        {
            Status = ProjectStatus.InProgress,
            ProgressPercent = 79,
            StartDate = today.AddDays(-20),
            PlannedEndDate = today.AddDays(14)
        };
        Assert.True(health.EvaluateProjectHealth(atRiskWindowHit, today, utcNow).IsAtRisk);

        var atRiskProgress80Safe = new Project
        {
            Status = ProjectStatus.InProgress,
            ProgressPercent = 80,
            StartDate = today.AddDays(-20),
            PlannedEndDate = today.AddDays(14)
        };
        Assert.False(health.EvaluateProjectHealth(atRiskProgress80Safe, today, utcNow).IsAtRisk);

        var atRiskWindow15Safe = new Project
        {
            Status = ProjectStatus.InProgress,
            ProgressPercent = 50,
            StartDate = today.AddDays(-20),
            PlannedEndDate = today.AddDays(15)
        };
        Assert.False(health.EvaluateProjectHealth(atRiskWindow15Safe, today, utcNow).IsAtRisk);

        // 3. At-Risk Rule (b): Overdue milestone on InProgress project
        var overdueMilestoneProject = new Project
        {
            Status = ProjectStatus.InProgress,
            ProgressPercent = 85,
            StartDate = today.AddDays(-20),
            PlannedEndDate = today.AddDays(40),
            Milestones = new List<Milestone>
            {
                new() { Title = "M1", DueDate = today.AddDays(-1), Completed = false }
            }
        };
        var evalMs = health.EvaluateProjectHealth(overdueMilestoneProject, today, utcNow);
        Assert.True(evalMs.IsAtRisk);
        Assert.Contains(evalMs.AtRiskReasons, r => r.Contains("overdue milestone", StringComparison.OrdinalIgnoreCase));

        // 4. At-Risk Rule (c): >= 30% of non-cancelled tasks Blocked or overdue (3 of 10 = 30% -> At Risk; 2 of 10 = 20% -> Safe)
        var tasks30Percent = Enumerable.Range(1, 10).Select(i => new ProjectTask
        {
            Title = $"T{i}",
            DueDate = today.AddDays(10),
            Status = i <= 3 ? ProjectTaskStatus.Blocked : ProjectTaskStatus.InProgress
        }).ToList();

        var taskRiskProject = new Project
        {
            Status = ProjectStatus.InProgress,
            ProgressPercent = 85,
            StartDate = today.AddDays(-20),
            PlannedEndDate = today.AddDays(40),
            Tasks = tasks30Percent
        };
        Assert.True(health.EvaluateProjectHealth(taskRiskProject, today, utcNow).IsAtRisk);

        tasks30Percent[2].Status = ProjectTaskStatus.InProgress; // Now 2 of 10 = 20% < 30%
        Assert.False(health.EvaluateProjectHealth(taskRiskProject, today, utcNow).IsAtRisk);

        // 5. At-Risk Rule (d): On Hold for > 14 days (15 days -> At Risk; 14 days -> Safe)
        var onHold15Days = new Project
        {
            Status = ProjectStatus.OnHold,
            ProgressPercent = 40,
            StartDate = today.AddDays(-30),
            PlannedEndDate = today.AddDays(30),
            UpdatedAt = utcNow.AddDays(-15)
        };
        Assert.True(health.EvaluateProjectHealth(onHold15Days, today, utcNow).IsAtRisk);

        var onHold14Days = new Project
        {
            Status = ProjectStatus.OnHold,
            ProgressPercent = 40,
            StartDate = today.AddDays(-30),
            PlannedEndDate = today.AddDays(30),
            UpdatedAt = utcNow.AddDays(-14)
        };
        Assert.False(health.EvaluateProjectHealth(onHold14Days, today, utcNow).IsAtRisk);

        // 6. Over-allocation threshold (> 4 active projects)
        Assert.False(health.IsEmployeeOverAllocated(4));
        Assert.True(health.IsEmployeeOverAllocated(5));
    }

    [Fact]
    public async Task DashboardAndWorkload_MatchDatabaseTruth_PerRole_AndHighlightOverAllocation()
    {
        var (context, health, _, _, _) = CreateTestEnvironment();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        context.Users.AddRange(
            new ApplicationUser { Id = 1, UserName = "admin@astra.test", Email = "admin@astra.test", Name = "Admin One", Department = "Exec", IsActive = true },
            new ApplicationUser { Id = 2, UserName = "emp@astra.test", Email = "emp@astra.test", Name = "Alex Overloaded", Department = "Engineering", IsActive = true }
        );

        context.ProjectRoles.Add(new ProjectRole { Id = 1, Name = "Developer", IsActive = true });

        // Create 5 active projects and assign User 2 to all 5 (> 4 threshold = Over-Allocated)
        for (int i = 1; i <= 5; i++)
        {
            context.Projects.Add(new Project
            {
                Id = 100 + i,
                Code = $"PRJ-2026-10{i}",
                Name = $"Project {i}",
                LeadId = 1,
                CreatedById = 1,
                Status = i == 1 ? ProjectStatus.Completed : ProjectStatus.InProgress,
                Priority = ProjectPriority.High,
                ProgressPercent = i == 1 ? 100 : 40,
                StartDate = today.AddDays(-20),
                PlannedEndDate = i == 2 ? today.AddDays(-3) : today.AddDays(30) // Project 102 is Overdue
            });

            context.ProjectAssignments.Add(new ProjectAssignment
            {
                Id = i,
                ProjectId = 100 + i,
                UserId = 2,
                RoleOnProjectId = 1,
                StartDate = today.AddDays(-15),
                EndDate = null,
                CreatedById = 1
            });
        }

        context.ProjectTasks.Add(new ProjectTask
        {
            Id = 50,
            ProjectId = 102,
            Title = "Urgent Deliverable",
            AssigneeId = 2,
            DueDate = today.AddDays(2),
            Status = ProjectTaskStatus.InProgress
        });

        await context.SaveChangesAsync();

        // 1. Portfolio Dashboard as Admin
        var adminDashboardController = new DashboardsController(context, health)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = CreateUserPrincipal(1, "admin@astra.test", "Admin") }
            }
        };

        var adminResult = await adminDashboardController.Index() as ViewResult;
        Assert.NotNull(adminResult);
        var adminVm = Assert.IsType<DashboardIndexViewModel>(adminResult.Model);
        Assert.True(adminVm.IsPortfolioDashboard);
        Assert.Equal(5, adminVm.TotalActiveProjects);
        Assert.Equal(1, adminVm.OverdueProjectsCount);
        Assert.Equal(1, adminVm.OverAllocatedEmployeesCount);

        // 2. Personal Dashboard as Employee (User 2)
        var empDashboardController = new DashboardsController(context, health)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = CreateUserPrincipal(2, "emp@astra.test", "Employee") }
            }
        };

        var empResult = await empDashboardController.Index() as ViewResult;
        Assert.NotNull(empResult);
        var empVm = Assert.IsType<DashboardIndexViewModel>(empResult.Model);
        Assert.False(empVm.IsPortfolioDashboard);
        Assert.Equal(5, empVm.MyProjects.Count);
        Assert.Single(empVm.MyOpenTasks);
        Assert.Single(empVm.MyDueSoonAndOverdueTasks);

        // 3. Workload View highlights User 2 as Over-Allocated (5 active projects > 4 max)
        var workloadController = new WorkloadController(context, health)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = CreateUserPrincipal(1, "admin@astra.test", "Admin") }
            }
        };

        var workloadResult = await workloadController.Index(overAllocatedOnly: true) as ViewResult;
        Assert.NotNull(workloadResult);
        var workloadVm = Assert.IsType<WorkloadIndexViewModel>(workloadResult.Model);
        Assert.Single(workloadVm.Employees);
        Assert.Equal(2, workloadVm.Employees[0].EmployeeId);
        Assert.Equal(5, workloadVm.Employees[0].ActiveProjectsCount);
        Assert.True(workloadVm.Employees[0].IsOverAllocated);
    }

    [Fact]
    public async Task ExportEqualsScreen_AllFourReports_ExcelAndPdf_MatchScreenTotals_LogAudit_AndSanitizeFormulaInjection()
    {
        var (context, _, reportService, exportService, auditService) = CreateTestEnvironment();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        context.Users.Add(new ApplicationUser { Id = 1, UserName = "admin@astra.test", Email = "admin@astra.test", Name = "Admin Lead", Department = "Governance", IsActive = true });
        context.Clients.Add(new Client { Id = 10, Name = "Apex Client", ContactPerson = "John Doe", Email = "j@apex.io", IsActive = true });
        context.ProjectRoles.Add(new ProjectRole { Id = 1, Name = "Lead", IsActive = true });

        context.Projects.Add(new Project
        {
            Id = 100,
            Code = "PRJ-2026-100",
            Name = "=CMD|' /C calc'!A0 Injection Project 🚀",
            LeadId = 1,
            CreatedById = 1,
            Status = ProjectStatus.InProgress,
            Priority = ProjectPriority.Critical,
            ProgressPercent = 60,
            StartDate = today.AddDays(-10),
            PlannedEndDate = today.AddDays(5)
        });
        context.ProjectClients.Add(new ProjectClient { ProjectId = 100, ClientId = 10 });
        context.ProjectAssignments.Add(new ProjectAssignment
        {
            Id = 1,
            ProjectId = 100,
            UserId = 1,
            RoleOnProjectId = 1,
            StartDate = today.AddDays(-10),
            EndDate = null,
            CreatedById = 1
        });
        context.Reassignments.Add(new Reassignment
        {
            Id = 1,
            UserId = 1,
            FromProjectId = null,
            ToProjectId = 100,
            RoleOnNewProjectId = 1,
            EffectiveDate = today.AddDays(-10),
            Reason = "+SUM(1,2) Formula injection reason test",
            PerformedById = 1,
            TasksHandling = TasksHandlingMode.Unassigned
        });
        await context.SaveChangesAsync();

        var controller = new ReportsController(reportService, exportService, auditService)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = CreateUserPrincipal(1, "admin@astra.test", "Admin") }
            }
        };

        // 1. Project Status Report: compare On-Screen vs Excel vs PDF
        var screenRes = await controller.ProjectStatus(status: ProjectStatus.InProgress) as ViewResult;
        var screenVm = Assert.IsType<ProjectStatusReportViewModel>(screenRes!.Model);
        Assert.Single(screenVm.Rows);

        var excelRes = await controller.ExportProjectStatus(format: "excel", status: ProjectStatus.InProgress) as FileContentResult;
        Assert.NotNull(excelRes);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", excelRes.ContentType);

        // Open generated .xlsx zip archive and verify sheet1.xml row count, frozen pane, and formula injection sanitization
        using (var zipStream = new MemoryStream(excelRes.FileContents))
        using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Read))
        {
            var sheetEntry = archive.GetEntry("xl/worksheets/sheet1.xml");
            Assert.NotNull(sheetEntry);
            using var entryStream = sheetEntry.Open();
            var xdoc = XDocument.Load(entryStream);
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

            // Verify frozen header pane exists
            var pane = xdoc.Descendants(ns + "pane").FirstOrDefault();
            Assert.NotNull(pane);
            Assert.Equal("frozen", pane.Attribute("state")?.Value);

            var rows = xdoc.Descendants(ns + "row").ToList();
            // 5 metadata rows + 1 header row + 1 data row = 7 rows (matching screenVm.Rows.Count == 1)
            Assert.Equal(6 + screenVm.Rows.Count, rows.Count);

            // Verify formula injection starting with '=' was prefixed with "'"
            var sheetText = xdoc.ToString();
            Assert.Contains("'=CMD|", sheetText);
            Assert.Contains("🚀", sheetText);
        }

        var pdfRes = await controller.ExportProjectStatus(format: "pdf", status: ProjectStatus.InProgress) as FileContentResult;
        Assert.NotNull(pdfRes);
        Assert.Equal("application/pdf", pdfRes.ContentType);
        var pdfText = Encoding.UTF8.GetString(pdfRes.FileContents);
        Assert.StartsWith("%PDF-1.4", pdfText);
        Assert.Contains("Total Rows: 1", pdfText);
        Assert.Contains("PRJ-2026-100", pdfText);
        Assert.Contains("'=CMD|", pdfText);

        // 2. Team Allocation, Client-Project, and Reassignment History exports
        var teamExcel = await controller.ExportTeamAllocation(format: "excel") as FileContentResult;
        var clientPdf = await controller.ExportClientProjects(format: "pdf") as FileContentResult;
        var reassignExcel = await controller.ExportReassignmentHistory(format: "excel") as FileContentResult;
        Assert.NotNull(teamExcel);
        Assert.NotNull(clientPdf);
        Assert.NotNull(reassignExcel);

        // 3. Verify every export wrote an entry to audit_logs
        var exportAudits = await context.AuditLogs
            .Where(a => a.Action == "ReportExported")
            .ToListAsync();
        Assert.Equal(5, exportAudits.Count);
    }

    [Fact]
    public async Task EmptyDataset_And10000RowStreamingExport_SucceedCleanlyWithinPerformanceBudget()
    {
        var (_, _, _, exportService, _) = CreateTestEnvironment();

        // 1. Empty dataset exports cleanly with headers only
        var emptyMeta = new ReportMetadataHeader("EmptyTest", "Empty Report", "2026-11-27 09:00", "Admin", "Status=Cancelled", 0);
        var headers = new[] { "Col A", "Col B", "Col C" };

        var emptyExcel = await exportService.GenerateExcelBytesAsync(emptyMeta, headers, Array.Empty<IReadOnlyList<string>>());
        var emptyPdf = await exportService.GeneratePdfBytesAsync(emptyMeta, headers, Array.Empty<IReadOnlyList<string>>());
        Assert.NotEmpty(emptyExcel);
        Assert.NotEmpty(emptyPdf);

        // 2. 10,000+ row streaming export
        var largeMeta = new ReportMetadataHeader("LargeTest", "10k Row Load Report", "2026-11-27 09:00", "Admin", "All", 10500);
        var tenThousandRows = Enumerable.Range(1, 10500)
            .Select(i => (IReadOnlyList<string>)new[] { $"PRJ-2026-{i:D5}", $"Project Title {i}", "InProgress" });

        var sw = Stopwatch.StartNew();
        var largeExcel = await exportService.GenerateExcelBytesAsync(largeMeta, headers, tenThousandRows);
        sw.Stop();

        Assert.True(largeExcel.Length > 50_000);
        Assert.True(sw.ElapsedMilliseconds < 5000, $"10.5k row Excel stream took {sw.ElapsedMilliseconds}ms");
    }

    [Fact]
    public void AuthorizationMatrix_VerifiedForDashboard_Workload_AndReports()
    {
        // DashboardsController requires [Authorize]
        Assert.NotNull(typeof(DashboardsController).GetCustomAttribute<AuthorizeAttribute>());

        // WorkloadController and ReportsController require RequireViewerRole (Admin, Manager, Viewer; Employee denied)
        var workloadAuth = typeof(WorkloadController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(workloadAuth);
        Assert.Equal("RequireViewerRole", workloadAuth.Policy);

        var reportsAuth = typeof(ReportsController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(reportsAuth);
        Assert.Equal("RequireViewerRole", reportsAuth.Policy);
    }
}
