using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AspnetCoreMvcFull.Entities;

public enum ProjectTaskStatus
{
    ToDo = 0,
    InProgress = 1,
    Blocked = 2,
    Done = 3,
    Cancelled = 4
}

public class Milestone
{
    public int Id { get; set; }

    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    public DateOnly DueDate { get; set; }

    public bool Completed { get; set; } = false;

    public DateOnly? CompletedOn { get; set; }

    public int DisplayOrder { get; set; } = 0;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [NotMapped]
    public bool IsOverdue => !Completed && DueDate < DateOnly.FromDateTime(DateTime.UtcNow);
}

public class ProjectTask
{
    public int Id { get; set; }

    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Description { get; set; }

    public int? AssigneeId { get; set; }
    public ApplicationUser? Assignee { get; set; }

    public DateOnly DueDate { get; set; }

    public ProjectTaskStatus Status { get; set; } = ProjectTaskStatus.ToDo;

    /// <summary>
    /// Set to true when an employee is reassigned off a project with TasksHandlingMode.Kept
    /// so the project lead can see which open tasks remain assigned to a former team member.
    /// </summary>
    public bool IsFlaggedFromReassignment { get; set; } = false;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [Timestamp]
    public byte[] RowVersion { get; set; } = [];

    [NotMapped]
    public bool IsOpen => Status != ProjectTaskStatus.Done && Status != ProjectTaskStatus.Cancelled;

    [NotMapped]
    public bool IsOverdue => IsOpen && DueDate < DateOnly.FromDateTime(DateTime.UtcNow);
}

/// <summary>
/// Spec Section 4.5 &amp; Section 5:
/// Append-only log of project progress and status updates.
/// </summary>
public class ProgressUpdate
{
    public int Id { get; set; }

    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    [Required]
    [MinLength(3)]
    [MaxLength(1000)]
    public string Note { get; set; } = string.Empty;

    [Range(0, 100)]
    public int ProgressPercent { get; set; }

    public ProjectStatus StatusAtTime { get; set; }

    public ProgressMode ProgressModeAtTime { get; set; } = ProgressMode.Manual;

    public bool IsAutomated { get; set; } = false;

    public DateOnly EffectiveDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    public int CreatedById { get; set; }
    public ApplicationUser CreatedBy { get; set; } = null!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
