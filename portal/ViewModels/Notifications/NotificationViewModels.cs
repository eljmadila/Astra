using AspnetCoreMvcFull.Entities;

namespace AspnetCoreMvcFull.ViewModels.Notifications;

public class NotificationsIndexViewModel
{
    public List<Notification> Notifications { get; set; } = new();
    public int UnreadCount { get; set; }
    public bool UnreadOnly { get; set; }
    public string ActiveTab { get; set; } = "notifications"; // notifications | outbox
    public bool CanViewOutbox { get; set; }
    public List<EmailOutboxItem> EmailOutboxItems { get; set; } = new();
    public OutboxStatus? OutboxStatusFilter { get; set; }
}

