using AspnetCoreMvcFull.Entities;
using Microsoft.Extensions.Options;

namespace AspnetCoreMvcFull.Services;

public class AstraThresholdOptions
{
    public int AtRiskWindowDays { get; set; } = 14;
    public int AtRiskMinProgressPercent { get; set; } = 80;
    public int AtRiskBlockedOrOverdueTaskSharePercent { get; set; } = 30;
    public int AtRiskOnHoldDays { get; set; } = 14;
    public int OverAllocationMaxActiveProjects { get; set; } = 4;
    public string DisplayTimeZone { get; set; } = "Africa/Nairobi";
}

public record ProjectHealthEvaluation(
    bool IsOverdue,
    int DaysOverdue,
    bool IsAtRisk,
    List<string> AtRiskReasons)
{
    public string SummaryBadgeText =>
        IsOverdue && IsAtRisk ? "Overdue & At Risk"
        : IsOverdue ? $"Overdue ({DaysOverdue}d)"
        : IsAtRisk ? "At Risk"
        : "On Track";
}

public interface IProjectHealthService
{
    AstraThresholdOptions Options { get; }

    string GetAtRiskRuleExplanation();

    ProjectHealthEvaluation EvaluateProjectHealth(
        Project project,
        DateOnly? todayOverride = null,
        DateTime? utcNowOverride = null);

    bool IsEmployeeOverAllocated(int activeProjectsCount);

    DateTime ConvertUtcToDisplayTime(DateTime utcDateTime);
}

public class ProjectHealthService : IProjectHealthService
{
    private readonly AstraThresholdOptions _options;

    public ProjectHealthService(IOptions<AstraThresholdOptions>? options = null)
    {
        _options = options?.Value ?? new AstraThresholdOptions();
    }

    public AstraThresholdOptions Options => _options;

    public string GetAtRiskRuleExplanation()
    {
        return $"A project is flagged At Risk if it is In Progress and any of: " +
               $"(1) planned end date is within {_options.AtRiskWindowDays} days with progress below {_options.AtRiskMinProgressPercent}%; " +
               $"(2) it has one or more overdue milestones; " +
               $"(3) at least {_options.AtRiskBlockedOrOverdueTaskSharePercent}% of active tasks are Blocked or overdue; " +
               $"OR if the project has been On Hold for more than {_options.AtRiskOnHoldDays} days.";
    }

    public ProjectHealthEvaluation EvaluateProjectHealth(
        Project project,
        DateOnly? todayOverride = null,
        DateTime? utcNowOverride = null)
    {
        var utcNow = utcNowOverride ?? DateTime.UtcNow;
        var today = todayOverride ?? DateOnly.FromDateTime(utcNow);

        bool isClosed = project.Status == ProjectStatus.Completed || project.Status == ProjectStatus.Cancelled;
        bool isOverdue = !isClosed && project.PlannedEndDate < today;
        int daysOverdue = isOverdue ? (today.DayNumber - project.PlannedEndDate.DayNumber) : 0;

        var reasons = new List<string>();

        if (project.Status == ProjectStatus.InProgress)
        {
            // (a) Planned end is within 14 days (including today up to +14 days) and progress < 80%
            int daysUntilEnd = project.PlannedEndDate.DayNumber - today.DayNumber;
            if (daysUntilEnd >= 0 && daysUntilEnd <= _options.AtRiskWindowDays &&
                project.ProgressPercent < _options.AtRiskMinProgressPercent)
            {
                reasons.Add($"Planned end within {_options.AtRiskWindowDays} days ({daysUntilEnd}d left) with progress below {_options.AtRiskMinProgressPercent}% ({project.ProgressPercent}%)");
            }

            // (b) Has overdue milestones
            if (project.Milestones is { Count: > 0 })
            {
                int overdueMilestones = project.Milestones.Count(m => !m.Completed && m.DueDate < today);
                if (overdueMilestones > 0)
                {
                    reasons.Add($"{overdueMilestones} overdue milestone(s)");
                }
            }

            // (c) >= 30% of non-cancelled tasks are Blocked or overdue
            if (project.Tasks is { Count: > 0 })
            {
                var nonCancelled = project.Tasks.Where(t => t.Status != ProjectTaskStatus.Cancelled).ToList();
                if (nonCancelled.Count > 0)
                {
                    int blockedOrOverdue = nonCancelled.Count(t =>
                        t.Status == ProjectTaskStatus.Blocked ||
                        (t.Status != ProjectTaskStatus.Done && t.DueDate < today));

                    double sharePercent = (blockedOrOverdue * 100.0) / nonCancelled.Count;
                    if (sharePercent >= _options.AtRiskBlockedOrOverdueTaskSharePercent)
                    {
                        reasons.Add($"{Math.Round(sharePercent)}% of tasks Blocked or overdue ({blockedOrOverdue}/{nonCancelled.Count})");
                    }
                }
            }
        }
        else if (project.Status == ProjectStatus.OnHold)
        {
            // (d) Status is On Hold for > 14 days
            double daysOnHold = (utcNow - project.UpdatedAt).TotalDays;
            if (daysOnHold > _options.AtRiskOnHoldDays)
            {
                reasons.Add($"On Hold for {(int)Math.Floor(daysOnHold)} days (> {_options.AtRiskOnHoldDays} days threshold)");
            }
        }

        return new ProjectHealthEvaluation(
            IsOverdue: isOverdue,
            DaysOverdue: daysOverdue,
            IsAtRisk: reasons.Count > 0,
            AtRiskReasons: reasons);
    }

    public bool IsEmployeeOverAllocated(int activeProjectsCount)
    {
        return activeProjectsCount > _options.OverAllocationMaxActiveProjects;
    }

    public DateTime ConvertUtcToDisplayTime(DateTime utcDateTime)
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(_options.DisplayTimeZone);
            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc), tz);
        }
        catch
        {
            // Fallback to EAT (UTC+3) for Africa/Nairobi on Windows if IANA ID resolution fails
            return utcDateTime.AddHours(3);
        }
    }
}
