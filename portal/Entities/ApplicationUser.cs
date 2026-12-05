using Microsoft.AspNetCore.Identity;

namespace AspnetCoreMvcFull.Entities;

public class ApplicationUser : IdentityUser<int>
{
    public string Name { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
}

public class ApplicationRole : IdentityRole<int>
{
    public ApplicationRole() : base() { }
    public ApplicationRole(string roleName) : base(roleName) { }
}

public class UserAvatar
{
    public int UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public byte[] Image { get; set; } = [];
    public string ContentType { get; set; } = string.Empty;
}
