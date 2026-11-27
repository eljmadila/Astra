using System.ComponentModel.DataAnnotations;
using AspnetCoreMvcFull.Entities;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace AspnetCoreMvcFull.ViewModels.Reassignments;

public class ReassignmentHistoryItemViewModel
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeDepartment { get; set; } = string.Empty;
    public bool IsEmployeeActive { get; set; }
    public ReassignmentOperationType OperationType { get; set; }
    public int? FromProjectId { get; set; }
    public string? FromProjectCode { get; set; }
    public string? FromProjectName { get; set; }
    public int? ToProjectId { get; set; }
    public string? ToProjectCode { get; set; }
    public string? ToProjectName { get; set; }
    public string? NewRoleName { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public string Reason { get; set; } = string.Empty;
    public TasksHandlingMode TasksHandling { get; set; }
    public int OpenTasksAffectedCount { get; set; }
    public string? AdminOverrideReason { get; set; }
    public int PerformedById { get; set; }
    public string PerformedByName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class ReassignmentHistoryIndexViewModel
{
    public List<ReassignmentHistoryItemViewModel> Items { get; set; } = new();

    // Filters
    public string? Search { get; set; }
    public int? EmployeeId { get; set; }
    public int? ProjectId { get; set; }
    public int? PerformedById { get; set; }
    public string? OperationType { get; set; }
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
    public string SortBy { get; set; } = "date";
    public string SortDir { get; set; } = "desc";

    // Pagination
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public int TotalCount { get; set; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);

    // Filter Options
    public List<SelectListItem> Employees { get; set; } = new();
    public List<SelectListItem> Projects { get; set; } = new();
    public List<SelectListItem> Operators { get; set; } = new();

    // Permissions
    public bool CanReassign { get; set; }
}

public class EmployeeCurrentAssignmentOptionViewModel
{
    public int AssignmentId { get; set; }
    public int ProjectId { get; set; }
    public string ProjectCode { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public bool IsProjectLead { get; set; }
    public bool CallerCanMoveOut { get; set; }
    public int OpenTasksCount { get; set; }
}

public class DestinationProjectOptionViewModel
{
    public int ProjectId { get; set; }
    public string ProjectCode { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public ProjectStatus Status { get; set; }
    public bool IsArchived { get; set; }
    public bool CallerCanAssignInto { get; set; }
    public bool RequiresAdminOverride => IsArchived || Status == ProjectStatus.Completed || Status == ProjectStatus.Cancelled;
}

public class ReassignmentWizardViewModel
{
    [Required(ErrorMessage = "Please select an active employee.")]
    public int? EmployeeId { get; set; }

    [Required]
    public string OperationType { get; set; } = "Move"; // Move, Add, Remove

    public int? FromProjectId { get; set; }

    public int? ToProjectId { get; set; }

    public int? RoleOnNewProjectId { get; set; }

    [Required(ErrorMessage = "Effective date is required.")]
    public DateOnly EffectiveDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    [Required(ErrorMessage = "A detailed reassignment reason (at least 10 characters) is required.")]
    [MinLength(10, ErrorMessage = "Reason must be at least 10 characters long.")]
    [MaxLength(1000, ErrorMessage = "Reason cannot exceed 1000 characters.")]
    public string Reason { get; set; } = string.Empty;

    public TasksHandlingMode TasksHandling { get; set; } = TasksHandlingMode.Unassigned;

    public bool SendNotifications { get; set; } = true;

    [MaxLength(500)]
    public string? AdminOverrideReason { get; set; }

    // Reference data for Guided UI
    public bool IsAdmin { get; set; }
    public int ManagerMaxBackdateDays { get; set; } = 30;
    public List<SelectListItem> ActiveEmployees { get; set; } = new();
    public List<SelectListItem> ActiveRoles { get; set; } = new();
    public List<DestinationProjectOptionViewModel> DestinationProjects { get; set; } = new();
    public Dictionary<int, List<EmployeeCurrentAssignmentOptionViewModel>> EmployeeAssignmentsMap { get; set; } = new();
}

