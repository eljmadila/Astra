using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AspnetCoreMvcFull.Entities;

public enum TasksHandlingMode
{
    Unassigned = 0,
    Kept = 1
}

public enum ReassignmentOperationType
{
    Move = 0,
    Add = 1,
    Remove = 2
}

/// <summary>
/// Spec Section 4.6 &amp; Section 5:
/// Append-only reassignment record tracking every move (A -> B), addition (null -> B), or removal (A -> null).
/// </summary>
public class Reassignment
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;

    public int? FromProjectId { get; set; }
    public Project? FromProject { get; set; }

    public int? ToProjectId { get; set; }
    public Project? ToProject { get; set; }

    public int? RoleOnNewProjectId { get; set; }
    public ProjectRole? RoleOnNewProject { get; set; }

    public DateOnly EffectiveDate { get; set; }

    [Required]
    [MinLength(10)]
    [MaxLength(1000)]
    public string Reason { get; set; } = string.Empty;

    public int PerformedById { get; set; }
    public ApplicationUser PerformedBy { get; set; } = null!;

    public TasksHandlingMode TasksHandling { get; set; } = TasksHandlingMode.Unassigned;

    public int OpenTasksAffectedCount { get; set; } = 0;

    [MaxLength(500)]
    public string? AdminOverrideReason { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [NotMapped]
    public ReassignmentOperationType OperationType =>
        (FromProjectId.HasValue, ToProjectId.HasValue) switch
        {
            (true, true) => ReassignmentOperationType.Move,
            (false, true) => ReassignmentOperationType.Add,
            _ => ReassignmentOperationType.Remove
        };
}

