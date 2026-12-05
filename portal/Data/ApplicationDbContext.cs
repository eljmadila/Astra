using AspnetCoreMvcFull.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AspnetCoreMvcFull.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, int>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<UserAvatar> UserAvatars => Set<UserAvatar>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<EmailOutboxItem> EmailOutbox => Set<EmailOutboxItem>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectClient> ProjectClients => Set<ProjectClient>();
    public DbSet<ProjectRole> ProjectRoles => Set<ProjectRole>();
    public DbSet<ProjectAssignment> ProjectAssignments => Set<ProjectAssignment>();
    public DbSet<Reassignment> Reassignments => Set<Reassignment>();
    public DbSet<Milestone> Milestones => Set<Milestone>();
    public DbSet<ProjectTask> ProjectTasks => Set<ProjectTask>();
    public DbSet<ProgressUpdate> ProgressUpdates => Set<ProgressUpdate>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Customize Identity Table Names
        builder.Entity<ApplicationUser>(entity =>
        {
            entity.ToTable("users");
            entity.Property(u => u.Name).HasMaxLength(150).IsRequired();
            entity.Property(u => u.Department).HasMaxLength(100).IsRequired();
            entity.HasIndex(u => u.Email).IsUnique();
        });

        builder.Entity<ApplicationRole>(entity =>
        {
            entity.ToTable("roles");
        });

        builder.Entity<UserAvatar>(entity =>
        {
            entity.ToTable("user_avatars");
            entity.HasKey(a => a.UserId);
            entity.Property(a => a.Image).HasColumnType("varbinary(max)").IsRequired();
            entity.Property(a => a.ContentType).HasMaxLength(50).IsRequired();

            entity.HasOne(a => a.User)
                  .WithOne()
                  .HasForeignKey<UserAvatar>(a => a.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<IdentityUserRole<int>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<int>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<int>>().ToTable("user_logins");
        builder.Entity<IdentityRoleClaim<int>>().ToTable("role_claims");
        builder.Entity<IdentityUserToken<int>>().ToTable("user_tokens");

        // Audit Logs
        builder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("audit_logs");
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Action).HasMaxLength(100).IsRequired();
            entity.Property(a => a.Entity).HasMaxLength(100).IsRequired();
            entity.Property(a => a.EntityId).HasMaxLength(100);
            entity.Property(a => a.IpAddress).HasMaxLength(45);
            entity.Property(a => a.Details).HasColumnType("nvarchar(max)");
            entity.Property(a => a.CreatedAt).IsRequired();

            entity.HasIndex(a => a.CreatedAt);
            entity.HasIndex(a => new { a.Entity, a.EntityId });

            entity.HasOne(a => a.User)
                  .WithMany()
                  .HasForeignKey(a => a.UserId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        // Notifications
        builder.Entity<Notification>(entity =>
        {
            entity.ToTable("notifications");
            entity.HasKey(n => n.Id);
            entity.Property(n => n.Type).HasMaxLength(50).IsRequired();
            entity.Property(n => n.Title).HasMaxLength(200).IsRequired();
            entity.Property(n => n.Body).HasMaxLength(1000).IsRequired();
            entity.Property(n => n.Link).HasMaxLength(500);

            entity.HasIndex(n => new { n.UserId, n.IsRead });

            entity.HasOne(n => n.User)
                  .WithMany()
                  .HasForeignKey(n => n.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // Email Outbox
        builder.Entity<EmailOutboxItem>(entity =>
        {
            entity.ToTable("email_outbox");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ToAddress).HasMaxLength(256).IsRequired();
            entity.Property(e => e.Subject).HasMaxLength(256).IsRequired();
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(e => e.LastError).HasMaxLength(2000);

            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.CreatedAt);
        });

        // Clients
        builder.Entity<Client>(entity =>
        {
            entity.ToTable("clients");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Name).HasMaxLength(200).IsRequired();
            entity.Property(c => c.ContactPerson).HasMaxLength(150);
            entity.Property(c => c.Email).HasMaxLength(256);
            entity.Property(c => c.Phone).HasMaxLength(50);
            entity.Property(c => c.Notes).HasColumnType("nvarchar(max)");
            entity.Property(c => c.RowVersion).IsRowVersion();

            entity.HasIndex(c => c.Name).IsUnique();
            entity.HasIndex(c => c.IsActive);
        });

        // Project Roles
        builder.Entity<ProjectRole>(entity =>
        {
            entity.ToTable("project_roles");
            entity.HasKey(pr => pr.Id);
            entity.Property(pr => pr.Name).HasMaxLength(100).IsRequired();
            entity.HasIndex(pr => pr.Name).IsUnique();
        });

        // Projects
        builder.Entity<Project>(entity =>
        {
            entity.ToTable("projects", t =>
            {
                t.HasCheckConstraint("CK_projects_planned_end", "[PlannedEndDate] >= [StartDate]");
                t.HasCheckConstraint("CK_projects_actual_end", "[ActualEndDate] IS NULL OR [ActualEndDate] >= [StartDate]");
                t.HasCheckConstraint("CK_projects_progress", "[ProgressPercent] >= 0 AND [ProgressPercent] <= 100");
            });

            entity.HasKey(p => p.Id);
            entity.Property(p => p.Code).HasMaxLength(50).IsRequired();
            entity.Property(p => p.Name).HasMaxLength(200).IsRequired();
            entity.Property(p => p.Description).HasColumnType("nvarchar(max)");
            entity.Property(p => p.Status).HasConversion<int>().IsRequired();
            entity.Property(p => p.Priority).HasConversion<int>().IsRequired();
            entity.Property(p => p.ProgressMode).HasConversion<int>().IsRequired();
            entity.Property(p => p.RowVersion).IsRowVersion();

            entity.HasIndex(p => p.Code).IsUnique();
            entity.HasIndex(p => new { p.Status, p.IsArchived });
            entity.HasIndex(p => p.LeadId);
            entity.HasIndex(p => p.PlannedEndDate);

            entity.HasOne(p => p.Lead)
                  .WithMany()
                  .HasForeignKey(p => p.LeadId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.CreatedBy)
                  .WithMany()
                  .HasForeignKey(p => p.CreatedById)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // Project-Clients (Many-to-Many Join)
        builder.Entity<ProjectClient>(entity =>
        {
            entity.ToTable("project_clients");
            entity.HasKey(pc => new { pc.ProjectId, pc.ClientId });

            entity.HasOne(pc => pc.Project)
                  .WithMany(p => p.ProjectClients)
                  .HasForeignKey(pc => pc.ProjectId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(pc => pc.Client)
                  .WithMany(c => c.ProjectClients)
                  .HasForeignKey(pc => pc.ClientId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // Project Assignments (Week 3)
        builder.Entity<ProjectAssignment>(entity =>
        {
            entity.ToTable("project_assignments", t =>
            {
                t.HasCheckConstraint("CK_project_assignments_dates", "[EndDate] IS NULL OR [EndDate] >= [StartDate]");
            });

            entity.HasKey(pa => pa.Id);
            entity.Property(pa => pa.RemovalReason).HasMaxLength(500);
            entity.Property(pa => pa.CreatedAt).IsRequired();
            entity.Property(pa => pa.RowVersion).IsRowVersion();

            // Filtered unique index: nobody holds two active assignments on one project
            entity.HasIndex(pa => new { pa.ProjectId, pa.UserId })
                  .HasDatabaseName("IX_project_assignments_ProjectId_UserId_Active")
                  .HasFilter("[EndDate] IS NULL")
                  .IsUnique();

            // Performance index for employee profile and point-in-time queries
            entity.HasIndex(pa => new { pa.UserId, pa.EndDate })
                  .HasDatabaseName("IX_project_assignments_UserId_EndDate");

            entity.HasOne(pa => pa.Project)
                  .WithMany(p => p.ProjectAssignments)
                  .HasForeignKey(pa => pa.ProjectId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(pa => pa.User)
                  .WithMany()
                  .HasForeignKey(pa => pa.UserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(pa => pa.RoleOnProject)
                  .WithMany()
                  .HasForeignKey(pa => pa.RoleOnProjectId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(pa => pa.CreatedBy)
                  .WithMany()
                  .HasForeignKey(pa => pa.CreatedById)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // Reassignments (Week 4 - Append-Only)
        builder.Entity<Reassignment>(entity =>
        {
            entity.ToTable("reassignments", t =>
            {
                t.HasCheckConstraint(
                    "CK_reassignments_from_or_to",
                    "[FromProjectId] IS NOT NULL OR [ToProjectId] IS NOT NULL");
                t.HasCheckConstraint(
                    "CK_reassignments_from_ne_to",
                    "[FromProjectId] IS NULL OR [ToProjectId] IS NULL OR [FromProjectId] <> [ToProjectId]");
            });

            entity.HasKey(r => r.Id);
            entity.Property(r => r.Reason).HasMaxLength(1000).IsRequired();
            entity.Property(r => r.TasksHandling).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(r => r.AdminOverrideReason).HasMaxLength(500);
            entity.Property(r => r.CreatedAt).IsRequired();

            entity.HasIndex(r => new { r.UserId, r.EffectiveDate })
                  .HasDatabaseName("IX_reassignments_UserId_EffectiveDate");
            entity.HasIndex(r => r.FromProjectId);
            entity.HasIndex(r => r.ToProjectId);
            entity.HasIndex(r => r.PerformedById);

            entity.HasOne(r => r.User)
                  .WithMany()
                  .HasForeignKey(r => r.UserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.FromProject)
                  .WithMany()
                  .HasForeignKey(r => r.FromProjectId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.ToProject)
                  .WithMany()
                  .HasForeignKey(r => r.ToProjectId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.RoleOnNewProject)
                  .WithMany()
                  .HasForeignKey(r => r.RoleOnNewProjectId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.PerformedBy)
                  .WithMany()
                  .HasForeignKey(r => r.PerformedById)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // Milestones (Week 5)
        builder.Entity<Milestone>(entity =>
        {
            entity.ToTable("milestones");
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Title).HasMaxLength(200).IsRequired();
            entity.Property(m => m.CreatedAt).IsRequired();
            entity.Property(m => m.UpdatedAt).IsRequired();

            entity.HasIndex(m => m.ProjectId)
                  .HasDatabaseName("IX_milestones_ProjectId");

            entity.HasOne(m => m.Project)
                  .WithMany(p => p.Milestones)
                  .HasForeignKey(m => m.ProjectId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // Tasks (Week 5)
        builder.Entity<ProjectTask>(entity =>
        {
            entity.ToTable("tasks");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Title).HasMaxLength(200).IsRequired();
            entity.Property(t => t.Description).HasMaxLength(2000);
            entity.Property(t => t.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(t => t.CreatedAt).IsRequired();
            entity.Property(t => t.UpdatedAt).IsRequired();
            entity.Property(t => t.RowVersion).IsRowVersion();

            entity.HasIndex(t => t.ProjectId)
                  .HasDatabaseName("IX_tasks_ProjectId");

            entity.HasIndex(t => new { t.AssigneeId, t.Status })
                  .HasDatabaseName("IX_tasks_AssigneeId_Status");

            entity.HasOne(t => t.Project)
                  .WithMany(p => p.Tasks)
                  .HasForeignKey(t => t.ProjectId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.Assignee)
                  .WithMany()
                  .HasForeignKey(t => t.AssigneeId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // Progress Updates (Week 5 - Append-Only)
        builder.Entity<ProgressUpdate>(entity =>
        {
            entity.ToTable("progress_updates", t =>
            {
                t.HasCheckConstraint(
                    "CK_progress_updates_percent",
                    "[ProgressPercent] >= 0 AND [ProgressPercent] <= 100");
            });

            entity.HasKey(pu => pu.Id);
            entity.Property(pu => pu.Note).HasMaxLength(1000).IsRequired();
            entity.Property(pu => pu.StatusAtTime).HasConversion<int>().IsRequired();
            entity.Property(pu => pu.ProgressModeAtTime).HasConversion<int>().IsRequired();
            entity.Property(pu => pu.CreatedAt).IsRequired();

            entity.HasIndex(pu => new { pu.ProjectId, pu.CreatedAt })
                  .HasDatabaseName("IX_progress_updates_ProjectId_CreatedAt");

            entity.HasOne(pu => pu.Project)
                  .WithMany(p => p.ProgressUpdates)
                  .HasForeignKey(pu => pu.ProjectId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(pu => pu.CreatedBy)
                  .WithMany()
                  .HasForeignKey(pu => pu.CreatedById)
                  .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
