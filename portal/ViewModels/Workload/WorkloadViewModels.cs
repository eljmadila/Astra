using Microsoft.AspNetCore.Mvc.Rendering;

namespace AspnetCoreMvcFull.ViewModels.Workload;

public class EmployeeWorkloadRowViewModel
{
    public int EmployeeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string SystemRole { get; set; } = string.Empty;
    public int ActiveProjectsCount { get; set; }
    public List<string> ActiveProjectCodes { get; set; } = new();
    public int OpenTasksCount { get; set; }
    public int OverdueTasksCount { get; set; }
    public int BlockedTasksCount { get; set; }
    public bool IsOverAllocated { get; set; }
    public int AllocationBarPercent { get; set; }
}

public class WorkloadIndexViewModel
{
    public List<EmployeeWorkloadRowViewModel> Employees { get; set; } = new();
    public int OverAllocationThreshold { get; set; } = 4;
    public int TotalActiveStaffCount { get; set; }
    public int OverAllocatedStaffCount { get; set; }
    public int AvailableStaffCount { get; set; }

    // Filters & Sorting
    public string? Search { get; set; }
    public string? Department { get; set; }
    public bool OverAllocatedOnly { get; set; }
    public string SortBy { get; set; } = "projects";
    public string SortDir { get; set; } = "desc";
    public List<SelectListItem> DepartmentOptions { get; set; } = new();
}
