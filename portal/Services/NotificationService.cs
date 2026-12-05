using AspnetCoreMvcFull.Data;
using AspnetCoreMvcFull.Entities;
using Microsoft.EntityFrameworkCore;

namespace AspnetCoreMvcFull.Services;

public interface INotificationService
{
    /// <summary>
    /// Stages in-app notifications and email outbox records for a reassignment operation
    /// (recipients: the employee, the old project lead, and the new project lead).
    /// Does not call SaveChangesAsync so it participates in the caller's atomic transaction.
    /// </summary>
    List<EmailOutboxItem> StageReassignmentNotifications(
        Reassignment reassignment,
        ApplicationUser employee,
        Project? fromProject,
        ApplicationUser? fromLead,
        Project? toProject,
        ApplicationUser? toLead,
        ProjectRole? newRole,
        ApplicationUser performedBy);

    /// <summary>
    /// Attempts to deliver pending or failed email outbox items via IEmailSender.
    /// Catches and records any transport errors in EmailOutboxItem (Attempts, LastError, Status=Failed)
    /// so that email failures NEVER fail or roll back business operations.
    /// </summary>
    Task<int> ProcessEmailOutboxAsync(IEnumerable<int>? specificOutboxIds = null, CancellationToken cancellationToken = default);

    Task<bool> RetryOutboxItemAsync(int outboxId, CancellationToken cancellationToken = default);

    Task<int> GetUnreadCountAsync(int userId, CancellationToken cancellationToken = default);

    Task<List<Notification>> GetUserNotificationsAsync(int userId, int take = 50, bool unreadOnly = false, CancellationToken cancellationToken = default);

    Task<List<EmailOutboxItem>> GetEmailOutboxItemsAsync(OutboxStatus? statusFilter = null, int take = 100, CancellationToken cancellationToken = default);

    Task<List<EmailOutboxItem>> GetRetryableEmailOutboxItemsAsync(int take = 100, CancellationToken cancellationToken = default);

    Task MarkAsReadAsync(int notificationId, int userId, CancellationToken cancellationToken = default);

    Task MarkAllAsReadAsync(int userId, CancellationToken cancellationToken = default);
}

public class NotificationService : INotificationService
{
    private readonly ApplicationDbContext _context;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        ApplicationDbContext context,
        IEmailSender emailSender,
        ILogger<NotificationService> logger)
    {
        _context = context;
        _emailSender = emailSender;
        _logger = logger;
    }

    public List<EmailOutboxItem> StageReassignmentNotifications(
        Reassignment reassignment,
        ApplicationUser employee,
        Project? fromProject,
        ApplicationUser? fromLead,
        Project? toProject,
        ApplicationUser? toLead,
        ProjectRole? newRole,
        ApplicationUser performedBy)
    {
        var now = DateTime.UtcNow;
        var stagedOutbox = new List<EmailOutboxItem>();

        string movementSummary = (fromProject, toProject) switch
        {
            (not null, not null) => $"moved from {fromProject.Code} ({fromProject.Name}) to {toProject.Code} ({toProject.Name}) as {newRole?.Name ?? "Team Member"}",
            (null, not null) => $"assigned to {toProject.Code} ({toProject.Name}) as {newRole?.Name ?? "Team Member"}",
            (not null, null) => $"removed from {fromProject.Code} ({fromProject.Name})",
            _ => "reassigned"
        };

        string title = (fromProject, toProject) switch
        {
            (not null, not null) => $"Project Transfer: {fromProject.Code} → {toProject.Code}",
            (null, not null) => $"New Project Assignment: {toProject.Code}",
            (not null, null) => $"Project Assignment Ended: {fromProject.Code}",
            _ => "Staffing Reassignment Notice"
        };

        string targetLink = toProject is not null
            ? $"/Projects/Details/{toProject.Id}?tab=reassignments"
            : fromProject is not null
                ? $"/Projects/Details/{fromProject.Id}?tab=reassignments"
                : $"/Employees/Details/{employee.Id}";

        // Collect unique recipients: employee, old project lead, new project lead
        var recipients = new Dictionary<int, (ApplicationUser User, string RoleContext)>();

        recipients[employee.Id] = (employee, "You have been");

        if (fromLead is not null && !recipients.ContainsKey(fromLead.Id))
        {
            recipients[fromLead.Id] = (fromLead, $"Team member {employee.Name} has been");
        }

        if (toLead is not null && !recipients.ContainsKey(toLead.Id))
        {
            recipients[toLead.Id] = (toLead, $"Team member {employee.Name} has been");
        }

        foreach (var (_, (recipient, prefix)) in recipients)
        {
            var bodyText = $"{prefix} {movementSummary} effective {reassignment.EffectiveDate:MMM dd, yyyy} by {performedBy.Name}. Reason: {reassignment.Reason}";
            if (bodyText.Length > 990)
            {
                bodyText = bodyText[..990] + "...";
            }

            var inAppNotification = new Notification
            {
                UserId = recipient.Id,
                Type = "Reassignment",
                Title = title,
                Body = bodyText,
                Link = targetLink,
                IsRead = false,
                CreatedAt = now
            };

            _context.Notifications.Add(inAppNotification);

            if (!string.IsNullOrWhiteSpace(recipient.Email))
            {
                var categoryLabel = (fromProject, toProject) switch
                {
                    (not null, not null) => "Project Transfer",
                    (null, not null) => "New Assignment",
                    (not null, null) => "Assignment Ended",
                    _ => "Staffing Notice"
                };

                var emailBody = EmailTemplateBuilder.BuildReassignmentEmail(
                    recipientName: recipient.Name,
                    categoryLabel: categoryLabel,
                    title: title,
                    introSentence: $"{prefix} {movementSummary}.",
                    employeeName: employee.Name,
                    employeeDepartment: employee.Department,
                    fromProjectLabel: fromProject is not null ? $"{fromProject.Code} — {fromProject.Name}" : "None (Unassigned)",
                    toProjectLabel: toProject is not null ? $"{toProject.Code} — {toProject.Name}" : "None (Removed)",
                    newRoleName: newRole?.Name,
                    effectiveDate: reassignment.EffectiveDate,
                    performedByName: performedBy.Name,
                    reason: reassignment.Reason);

                var outboxItem = new EmailOutboxItem
                {
                    ToAddress = recipient.Email,
                    Subject = $"[Astra Staffing] {title}",
                    Body = emailBody,
                    Status = OutboxStatus.Pending,
                    Attempts = 0,
                    CreatedAt = now
                };

                _context.EmailOutbox.Add(outboxItem);
                stagedOutbox.Add(outboxItem);
            }
        }

        return stagedOutbox;
    }

    public async Task<int> ProcessEmailOutboxAsync(IEnumerable<int>? specificOutboxIds = null, CancellationToken cancellationToken = default)
    {
        var query = _context.EmailOutbox.AsQueryable();

        if (specificOutboxIds is not null)
        {
            var ids = specificOutboxIds.ToList();
            query = query.Where(e => ids.Contains(e.Id));
        }
        else
        {
            query = query.Where(e => e.Status == OutboxStatus.Pending || (e.Status == OutboxStatus.Failed && e.Attempts < 3));
        }

        var items = await query.OrderBy(e => e.CreatedAt).ToListAsync(cancellationToken);
        int sentCount = 0;

        foreach (var item in items)
        {
            item.Attempts += 1;
            try
            {
                await _emailSender.SendEmailAsync(item.ToAddress, item.Subject, item.Body, cancellationToken);
                item.Status = OutboxStatus.Sent;
                item.SentAt = DateTime.UtcNow;
                item.LastError = null;
                sentCount++;
            }
            catch (Exception ex)
            {
                item.Status = OutboxStatus.Failed;
                item.LastError = ex.Message.Length > 1900 ? ex.Message[..1900] : ex.Message;
                _logger.LogWarning(ex, "Email dispatch failed for outbox item #{OutboxId} to {ToAddress} (Attempt {Attempts}). Stored in outbox for retry.",
                    item.Id, item.ToAddress, item.Attempts);
            }
        }

        if (items.Count > 0)
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        return sentCount;
    }

    public async Task<bool> RetryOutboxItemAsync(int outboxId, CancellationToken cancellationToken = default)
    {
        var item = await _context.EmailOutbox.FirstOrDefaultAsync(e => e.Id == outboxId, cancellationToken);
        if (item is null)
        {
            return false;
        }

        item.Attempts += 1;
        try
        {
            await _emailSender.SendEmailAsync(item.ToAddress, item.Subject, item.Body, cancellationToken);
            item.Status = OutboxStatus.Sent;
            item.SentAt = DateTime.UtcNow;
            item.LastError = null;
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (Exception ex)
        {
            item.Status = OutboxStatus.Failed;
            item.LastError = ex.Message.Length > 1900 ? ex.Message[..1900] : ex.Message;
            await _context.SaveChangesAsync(cancellationToken);
            _logger.LogWarning(ex, "Email outbox retry failed for item #{OutboxId} (Attempt {Attempts}).", item.Id, item.Attempts);
            return false;
        }
    }

    public async Task<int> GetUnreadCountAsync(int userId, CancellationToken cancellationToken = default)
    {
        return await _context.Notifications
            .CountAsync(n => n.UserId == userId && !n.IsRead, cancellationToken);
    }

    public async Task<List<Notification>> GetUserNotificationsAsync(int userId, int take = 50, bool unreadOnly = false, CancellationToken cancellationToken = default)
    {
        var query = _context.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId);

        if (unreadOnly)
        {
            query = query.Where(n => !n.IsRead);
        }

        return await query
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<EmailOutboxItem>> GetEmailOutboxItemsAsync(OutboxStatus? statusFilter = null, int take = 100, CancellationToken cancellationToken = default)
    {
        var query = _context.EmailOutbox.AsNoTracking().AsQueryable();
        if (statusFilter.HasValue)
        {
            query = query.Where(e => e.Status == statusFilter.Value);
        }

        return await query
            .OrderByDescending(e => e.CreatedAt)
            .ThenByDescending(e => e.Id)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<EmailOutboxItem>> GetRetryableEmailOutboxItemsAsync(int take = 100, CancellationToken cancellationToken = default)
    {
        return await _context.EmailOutbox
            .AsNoTracking()
            .Where(e => e.Status == OutboxStatus.Failed && e.Attempts < 3)
            .OrderBy(e => e.CreatedAt)
            .ThenBy(e => e.Id)
            .Take(Math.Clamp(take, 1, 100))
            .ToListAsync(cancellationToken);
    }

    public async Task MarkAsReadAsync(int notificationId, int userId, CancellationToken cancellationToken = default)
    {
        var notification = await _context.Notifications
            .FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId, cancellationToken);

        if (notification is not null && !notification.IsRead)
        {
            notification.IsRead = true;
            await _context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task MarkAllAsReadAsync(int userId, CancellationToken cancellationToken = default)
    {
        var unread = await _context.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ToListAsync(cancellationToken);

        if (unread.Count > 0)
        {
            foreach (var n in unread)
            {
                n.IsRead = true;
            }
            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}

