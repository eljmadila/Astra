using System.Security.Claims;
using AspnetCoreMvcFull.Data;
using AspnetCoreMvcFull.Entities;
using AspnetCoreMvcFull.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AspnetCoreMvcFull.Controllers;

[Authorize]
public class AccountController : Controller
{
    private const int MaxAvatarSizeBytes = 2 * 1024 * 1024;
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];

    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAuditService _auditService;

    public AccountController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IAuditService auditService)
    {
        _context = context;
        _userManager = userManager;
        _auditService = auditService;
    }

    [HttpGet]
    public async Task<IActionResult> Avatar(CancellationToken cancellationToken = default)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var avatar = await _context.UserAvatars
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.UserId == user.Id, cancellationToken);

        if (avatar is null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "private, no-store";
        return File(avatar.Image, avatar.ContentType);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadAvatar(IFormFile? avatar, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        if (avatar is null || avatar.Length == 0)
        {
            TempData["ErrorMessage"] = "Select a photo to upload.";
            return RedirectToAction("AccountSettings", "Pages");
        }

        if (avatar.Length > MaxAvatarSizeBytes)
        {
            TempData["ErrorMessage"] = "The photo must be 2 MB or smaller.";
            return RedirectToAction("AccountSettings", "Pages");
        }

        await using var stream = new MemoryStream((int)avatar.Length);
        await avatar.CopyToAsync(stream, cancellationToken);
        var image = stream.ToArray();
        var contentType = DetectImageContentType(image);

        if (contentType is null)
        {
            TempData["ErrorMessage"] = "Upload a valid JPG, PNG, or WebP image.";
            return RedirectToAction("AccountSettings", "Pages");
        }

        var userAvatar = await _context.UserAvatars
            .FirstOrDefaultAsync(a => a.UserId == user.Id, cancellationToken);

        if (userAvatar is null)
        {
            userAvatar = new UserAvatar { UserId = user.Id };
            _context.UserAvatars.Add(userAvatar);
        }

        userAvatar.Image = image;
        userAvatar.ContentType = contentType;
        await _context.SaveChangesAsync(cancellationToken);

        TempData["SuccessMessage"] = "Your profile photo has been updated.";
        return RedirectToAction("AccountSettings", "Pages");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveAvatar(CancellationToken cancellationToken = default)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var avatar = await _context.UserAvatars
            .FirstOrDefaultAsync(a => a.UserId == user.Id, cancellationToken);

        if (avatar is not null)
        {
            _context.UserAvatars.Remove(avatar);
            await _context.SaveChangesAsync(cancellationToken);
        }

        TempData["SuccessMessage"] = "Your profile photo has been removed. Your initials will be shown instead.";
        return RedirectToAction("AccountSettings", "Pages");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(
        string? firstName,
        string? lastName,
        string? organization,
        string? phoneNumber,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var combinedName = string.Join(" ", new[] { firstName?.Trim(), lastName?.Trim() }.Where(s => !string.IsNullOrWhiteSpace(s)));
        if (string.IsNullOrWhiteSpace(combinedName) || combinedName.Length > 150)
        {
            TempData["ErrorMessage"] = "Please provide a valid name (1 to 150 characters).";
            return RedirectToAction("AccountSettings", "Pages");
        }

        var department = organization?.Trim();
        if (!string.IsNullOrWhiteSpace(department) && department.Length > 100)
        {
            TempData["ErrorMessage"] = "Organization / Department must be 100 characters or fewer.";
            return RedirectToAction("AccountSettings", "Pages");
        }

        var previousName = user.Name;
        var previousDept = user.Department;
        var previousPhone = user.PhoneNumber;

        user.Name = combinedName;
        if (!string.IsNullOrWhiteSpace(department))
        {
            user.Department = department;
        }
        user.PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            TempData["ErrorMessage"] = string.Join(" ", updateResult.Errors.Select(e => e.Description));
            return RedirectToAction("AccountSettings", "Pages");
        }

        await _auditService.LogAsync(
            "ProfileUpdated",
            "ApplicationUser",
            user.Id.ToString(),
            new
            {
                Before = new { Name = previousName, Department = previousDept, PhoneNumber = previousPhone },
                After = new { user.Name, user.Department, user.PhoneNumber }
            },
            user.Id,
            cancellationToken);

        TempData["SuccessMessage"] = "Your account profile has been updated.";
        return RedirectToAction("AccountSettings", "Pages");
    }

    private static string? DetectImageContentType(ReadOnlySpan<byte> image)
    {
        if (image.Length >= PngSignature.Length && image[..PngSignature.Length].SequenceEqual(PngSignature))
        {
            return "image/png";
        }

        if (image.Length >= 3 && image[0] == 0xff && image[1] == 0xd8 && image[2] == 0xff)
        {
            return "image/jpeg";
        }

        if (image.Length >= 12 &&
            image[..4].SequenceEqual("RIFF"u8) &&
            image[8..12].SequenceEqual("WEBP"u8))
        {
            return "image/webp";
        }

        return null;
    }
}
