using AspnetCoreMvcFull.Entities;

namespace AspnetCoreMvcFull.ViewModels.Tasks;

public class MyTaskItemViewModel
{
    public int TaskId { get; set; }
    public int ProjectId { get; set; }
    public string ProjectCode { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateOnly DueDate { get; set; }
    public ProjectTaskStatus Status { get; set; }
    public bool IsOverdue { get; set; }
    public int DaysFromToday { get; set; }
    public bool IsFlaggedFromReassignment { get; set; }
    public string DueBucket { get; set; } = string.Empty; // Overdue, Due Today, Due This Week, Upcoming
}

public class MyTasksIndexViewModel
{
    public string UserName { get; set; } = string.Empty;
    public string? StatusFilter { get; set; }
    public bool IncludeCompleted { get; set; } = false;
    public int TotalOpenCount { get; set; }
    public int OverdueCount { get; set; }
    public int DueSoonCount { get; set; }
    public int BlockedCount { get; set; }
    public List<MyTaskItemViewModel> Tasks { get; set; } = new();
    public Dictionary<string, List<MyTaskItemViewModel>> GroupedByDueBucket { get; set; } = new();
}
