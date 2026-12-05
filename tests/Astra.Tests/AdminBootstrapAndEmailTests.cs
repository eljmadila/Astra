using System.Net;
using System.Net.Sockets;
using System.Text;
using AspnetCoreMvcFull.Data;
using AspnetCoreMvcFull.Entities;
using AspnetCoreMvcFull.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Astra.Tests;

public class AdminBootstrapAndEmailTests
{
    private sealed class NoopAuditService : IAuditService
    {
        public Task LogAsync(
            string action,
            string entity,
            string? entityId = null,
            object? details = null,
            int? userId = null,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    [Fact]
    public async Task InitializeAsync_PreservesExistingAdminPasswordAndAccountState()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection();
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        using var provider = services.BuildServiceProvider();
        var context = provider.GetRequiredService<ApplicationDbContext>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = provider.GetRequiredService<RoleManager<ApplicationRole>>();

        await roleManager.CreateAsync(new ApplicationRole("Admin"));

        var admin = new ApplicationUser
        {
            UserName = "admin@astra.internal",
            Email = "admin@astra.internal",
            Name = "Existing Admin",
            Department = "Governance",
            EmailConfirmed = true,
            IsActive = true,
            MustChangePassword = true,
            CreatedAt = DateTime.UtcNow
        };
        const string existingPassword = "ExistingAdmin!2026";
        Assert.True((await userManager.CreateAsync(admin, existingPassword)).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(admin, "Admin")).Succeeded);

        admin.AccessFailedCount = 2;
        admin.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(10);
        Assert.True((await userManager.UpdateAsync(admin)).Succeeded);
        var existingPasswordHash = admin.PasswordHash;
        var existingLockoutEnd = admin.LockoutEnd;

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Astra:Admin:Email"] = admin.Email,
                ["Astra:Admin:Password"] = "ReplacementAdmin!2026"
            })
            .Build();

        await DbInitializer.InitializeAsync(
            context,
            userManager,
            roleManager,
            configuration,
            new NoopAuditService(),
            NullLogger.Instance);

        var persistedAdmin = await userManager.FindByEmailAsync(admin.Email!);
        Assert.NotNull(persistedAdmin);
        Assert.Equal(existingPasswordHash, persistedAdmin.PasswordHash);
        Assert.True(await userManager.CheckPasswordAsync(persistedAdmin, existingPassword));
        Assert.False(await userManager.CheckPasswordAsync(persistedAdmin, "ReplacementAdmin!2026"));
        Assert.True(persistedAdmin.MustChangePassword);
        Assert.Equal(2, persistedAdmin.AccessFailedCount);
        Assert.Equal(existingLockoutEnd, persistedAdmin.LockoutEnd);
    }

    [Fact]
    public async Task SmtpEmailSender_ReportsMissingSmtpHost()
    {
        var sender = new SmtpEmailSender(Options.Create(new EmailSettings
        {
            FromEmail = "noreply@astra.internal"
        }));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => sender.SendEmailAsync("user@example.com", "Subject", "<p>Message</p>"));

        Assert.Contains("SmtpHost", error.Message);
    }

    [Fact]
    public async Task SmtpEmailSender_DeliversHtmlMessageToConfiguredSmtpServer()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var smtpMessageTask = ReceiveSmtpMessageAsync(listener);
        var sender = new SmtpEmailSender(Options.Create(new EmailSettings
        {
            SmtpHost = IPAddress.Loopback.ToString(),
            SmtpPort = port,
            FromEmail = "noreply@astra.internal",
            FromName = "Astra Portal",
            TimeoutSeconds = 5
        }));

        await sender.SendEmailAsync("recipient@example.com", "SMTP delivery test", "<p>Reset link</p>");

        var smtpMessage = await smtpMessageTask.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Contains("To: recipient@example.com", smtpMessage);
        Assert.Contains("Subject: SMTP delivery test", smtpMessage);
        Assert.Contains("Content-Type: text/html", smtpMessage);
    }

    private static async Task<string> ReceiveSmtpMessageAsync(TcpListener listener)
    {
        using var client = await listener.AcceptTcpClientAsync();
        using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
        using var writer = new StreamWriter(stream, Encoding.ASCII, leaveOpen: true) { NewLine = "\r\n", AutoFlush = true };
        var message = new StringBuilder();

        await writer.WriteLineAsync("220 localhost ESMTP");
        while (await reader.ReadLineAsync() is { } line)
        {
            if (line.Equals("DATA", StringComparison.OrdinalIgnoreCase))
            {
                await writer.WriteLineAsync("354 Start mail input");
                while (await reader.ReadLineAsync() is { } dataLine && dataLine != ".")
                {
                    message.AppendLine(dataLine);
                }

                await writer.WriteLineAsync("250 Message accepted");
            }
            else if (line.StartsWith("EHLO", StringComparison.OrdinalIgnoreCase))
            {
                await writer.WriteLineAsync("250-localhost");
                await writer.WriteLineAsync("250 SIZE 1000000");
            }
            else if (line.StartsWith("QUIT", StringComparison.OrdinalIgnoreCase))
            {
                await writer.WriteLineAsync("221 Bye");
                break;
            }
            else
            {
                await writer.WriteLineAsync("250 OK");
            }
        }

        return message.ToString();
    }
}
