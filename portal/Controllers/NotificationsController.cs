using System.Security.Claims;
using AspnetCoreMvcFull.Entities;
using AspnetCoreMvcFull.Services;
using AspnetCoreMvcFull.ViewModels.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AspnetCoreMvcFull.Controllers;

[Authorize]
public class NotificationsController : Controller
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    // GET: /Notifications
    [HttpGet]
    public async Task<IActionResult> Index(
        bool unreadOnly = false,
        string tab = "notifications",
        OutboxStatus? outboxStatus = null,
        CancellationToken cancellationToken = default)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        var canViewOutbox = User.IsInRole("Admin") || User.IsInRole("Manager");
        var activeTab = (tab == "outbox" && canViewOutbox) ? "outbox" : "notifications";

        var notifications = await _notificationService.GetUserNotificationsAsync(
            userId.Value,
            take: 100,
            unreadOnly: unreadOnly,
            cancellationToken: cancellationToken);

        var unreadCount = await _notificationService.GetUnreadCountAsync(userId.Value, cancellationToken);

        var outboxItems = canViewOutbox
            ? await _notificationService.GetEmailOutboxItemsAsync(outboxStatus, take: 100, cancellationToken)
            : new List<EmailOutboxItem>();

        var viewModel = new NotificationsIndexViewModel
        {
            Notifications = notifications,
            UnreadCount = unreadCount,
            UnreadOnly = unreadOnly,
            ActiveTab = activeTab,
            CanViewOutbox = canViewOutbox,
            EmailOutboxItems = outboxItems,
            OutboxStatusFilter = outboxStatus
        };

        return View(viewModel);
    }

    // POST: /Notifications/MarkRead
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int id, string? returnUrl = null, CancellationToken cancellationToken = default)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        await _notificationService.MarkAsReadAsync(id, userId.Value, cancellationToken);

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction(nameof(Index));
    }

    // POST: /Notifications/MarkAllRead
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken = default)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        await _notificationService.MarkAllAsReadAsync(userId.Value, cancellationToken);
        TempData["SuccessMessage"] = "All notifications marked as read.";
        return RedirectToAction(nameof(Index));
    }

    // POST: /Notifications/RetryOutbox
    [HttpPost]
    [Authorize(Policy = "RequireManagerRole")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RetryOutbox(int id, CancellationToken cancellationToken = default)
    {
        var succeeded = await _notificationService.RetryOutboxItemAsync(id, cancellationToken);
        if (succeeded)
        {
            TempData["SuccessMessage"] = $"Email outbox item #{id} dispatched successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = $"Email outbox item #{id} retry failed. Check error details.";
        }

        return RedirectToAction(nameof(Index), new { tab = "outbox" });
    }

    private int? GetCurrentUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var id) ? id : null;
    }
}

