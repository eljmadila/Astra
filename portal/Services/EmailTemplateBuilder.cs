using System.Net;
using System.Text;

namespace AspnetCoreMvcFull.Services;

/// <summary>
/// Builds clean, responsive, table-based executive HTML emails aligned with the
/// Astra Core Governance Portal visual identity (compatible with Gmail, Outlook,
/// Apple Mail, and Mailpit).
/// </summary>
public static class EmailTemplateBuilder
{
    public static string BuildReassignmentEmail(
        string recipientName,
        string categoryLabel,
        string title,
        string introSentence,
        string employeeName,
        string employeeDepartment,
        string fromProjectLabel,
        string toProjectLabel,
        string? newRoleName,
        DateOnly effectiveDate,
        string performedByName,
        string reason)
    {
        var details = new List<(string Label, string Value)>
        {
            ("Employee", $"{employeeName} ({employeeDepartment})"),
            ("From Project", fromProjectLabel),
            ("To Project", toProjectLabel)
        };

        if (!string.IsNullOrWhiteSpace(newRoleName))
        {
            details.Add(("New Role", newRoleName));
        }

        details.Add(("Effective Date", effectiveDate.ToString("dddd, dd MMMM yyyy")));
        details.Add(("Performed By", performedByName));

        var bodyHtml = new StringBuilder();
        bodyHtml.Append($@"
          <p style=""margin:0 0 14px 0;font-size:15px;line-height:1.6;color:#334155;"">
            Hello <strong style=""color:#0f172a;"">{Encode(recipientName)}</strong>,
          </p>
          <p style=""margin:0 0 22px 0;font-size:15px;line-height:1.6;color:#475569;"">
            {Encode(introSentence)}
          </p>");

        bodyHtml.Append(BuildDetailsTable(details));

        if (!string.IsNullOrWhiteSpace(reason))
        {
            bodyHtml.Append($@"
          <div style=""margin:20px 0 0 0;padding:14px 16px;background-color:#f8fafc;border-left:4px solid #696cff;border-radius:0 8px 8px 0;"">
            <div style=""font-size:11px;font-weight:700;letter-spacing:0.08em;text-transform:uppercase;color:#64748b;margin-bottom:4px;"">
              Governance Reason
            </div>
            <div style=""font-size:14px;line-height:1.55;color:#1e293b;"">
              {Encode(reason)}
            </div>
          </div>");
        }

        return WrapLayout(
            categoryLabel: categoryLabel,
            headline: title,
            preheader: introSentence,
            innerBodyHtml: bodyHtml.ToString());
    }

    public static string BuildPasswordResetEmail(string recipientName, string resetUrl, int expiryHours = 2)
    {
        var intro = "We received a request to reset the password for your Astra Core account.";

        var bodyHtml = new StringBuilder();
        bodyHtml.Append($@"
          <p style=""margin:0 0 14px 0;font-size:15px;line-height:1.6;color:#334155;"">
            Hello <strong style=""color:#0f172a;"">{Encode(recipientName)}</strong>,
          </p>
          <p style=""margin:0 0 22px 0;font-size:15px;line-height:1.6;color:#475569;"">
            {Encode(intro)} Use the button below to choose a new password.
          </p>
          {BuildPrimaryButton("Reset My Password", resetUrl)}
          <div style=""margin:22px 0 0 0;padding:12px 14px;background-color:#fffbeb;border:1px solid #fde68a;border-radius:8px;font-size:13px;line-height:1.5;color:#92400e;"">
            This secure link expires in <strong>{expiryHours} hours</strong>. If you did not request a password reset, you can safely ignore this message.
          </div>
          {BuildFallbackLink(resetUrl)}");

        return WrapLayout(
            categoryLabel: "Account Security",
            headline: "Reset Your Astra Password",
            preheader: intro,
            innerBodyHtml: bodyHtml.ToString());
    }

    public static string BuildAccountWelcomeEmail(
        string recipientName,
        string email,
        string department,
        string role,
        string setupUrl)
    {
        var intro = "Your Astra Core corporate account has been provisioned and is ready for activation.";

        var details = new List<(string Label, string Value)>
        {
            ("Email", email),
            ("Department", department),
            ("Assigned Role", role)
        };

        var bodyHtml = new StringBuilder();
        bodyHtml.Append($@"
          <p style=""margin:0 0 14px 0;font-size:15px;line-height:1.6;color:#334155;"">
            Hello <strong style=""color:#0f172a;"">{Encode(recipientName)}</strong>,
          </p>
          <p style=""margin:0 0 20px 0;font-size:15px;line-height:1.6;color:#475569;"">
            {Encode(intro)}
          </p>
          {BuildDetailsTable(details)}
          {BuildPrimaryButton("Set My Password & Sign In", setupUrl)}
          {BuildFallbackLink(setupUrl)}");

        return WrapLayout(
            categoryLabel: "Account Onboarding",
            headline: "Welcome to Astra Core",
            preheader: intro,
            innerBodyHtml: bodyHtml.ToString());
    }

    private static string BuildDetailsTable(IEnumerable<(string Label, string Value)> rows)
    {
        var sb = new StringBuilder();
        sb.Append(@"
          <table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""border-collapse:collapse;border:1px solid #e2e8f0;border-radius:8px;overflow:hidden;"">");

        var list = rows.ToList();
        for (int i = 0; i < list.Count; i++)
        {
            var (label, value) = list[i];
            var borderBottom = i < list.Count - 1 ? "border-bottom:1px solid #e2e8f0;" : string.Empty;
            var rowBg = i % 2 == 0 ? "#ffffff" : "#f8fafc";

            sb.Append($@"
            <tr style=""background-color:{rowBg};"">
              <td style=""width:36%;padding:11px 14px;{borderBottom}font-size:12px;font-weight:700;letter-spacing:0.05em;text-transform:uppercase;color:#64748b;vertical-align:top;"">
                {Encode(label)}
              </td>
              <td style=""padding:11px 14px;{borderBottom}font-size:14px;font-weight:500;color:#0f172a;vertical-align:top;"">
                {Encode(value)}
              </td>
            </tr>");
        }

        sb.Append(@"
          </table>");
        return sb.ToString();
    }

    private static string BuildPrimaryButton(string label, string url)
    {
        return $@"
          <table role=""presentation"" cellpadding=""0"" cellspacing=""0"" style=""margin:24px 0 8px 0;"">
            <tr>
              <td align=""center"" style=""border-radius:8px;background-color:#696cff;"">
                <a href=""{Encode(url)}"" target=""_blank"" style=""display:inline-block;padding:12px 26px;font-size:14px;font-weight:600;color:#ffffff;text-decoration:none;border-radius:8px;"">
                  {Encode(label)}
                </a>
              </td>
            </tr>
          </table>";
    }

    private static string BuildFallbackLink(string url)
    {
        return $@"
          <p style=""margin:18px 0 0 0;font-size:12px;line-height:1.5;color:#64748b;word-break:break-all;"">
            If the button does not work, copy and paste this link into your browser:<br />
            <a href=""{Encode(url)}"" style=""color:#696cff;text-decoration:underline;"">{Encode(url)}</a>
          </p>";
    }

    private static string WrapLayout(string categoryLabel, string headline, string preheader, string innerBodyHtml)
    {
        var year = DateTime.UtcNow.Year;
        var timestamp = DateTime.UtcNow.ToString("dd MMM yyyy, HH:mm 'UTC'");

        return $@"<!DOCTYPE html>
<html lang=""en"">
<head>
  <meta charset=""utf-8"" />
  <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"" />
  <title>{Encode(headline)}</title>
</head>
<body style=""margin:0;padding:0;background-color:#f4f5f9;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Inter,Helvetica,Arial,sans-serif;-webkit-font-smoothing:antialiased;"">
  <div style=""display:none;max-height:0;overflow:hidden;opacity:0;color:transparent;"">{Encode(preheader)}</div>
  <table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""background-color:#f4f5f9;padding:32px 16px;"">
    <tr>
      <td align=""center"">
        <table role=""presentation"" width=""600"" cellpadding=""0"" cellspacing=""0"" style=""max-width:600px;width:100%;background-color:#ffffff;border:1px solid #e2e8f0;border-radius:12px;overflow:hidden;box-shadow:0 4px 16px rgba(15,23,42,0.06);"">
          <!-- Brand Header -->
          <tr>
            <td style=""background:linear-gradient(135deg,#1e1b4b 0%,#312e81 55%,#4f46e5 100%);padding:26px 32px;"">
              <table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"">
                <tr>
                  <td>
                    <span style=""font-size:20px;font-weight:800;letter-spacing:0.14em;color:#ffffff;vertical-align:middle;"">ASTRA</span>
                    <span style=""display:inline-block;margin-left:8px;padding:2px 8px;font-size:10px;font-weight:700;letter-spacing:0.12em;color:#e0e7ff;background-color:rgba(255,255,255,0.16);border:1px solid rgba(255,255,255,0.28);border-radius:999px;vertical-align:middle;"">CORE</span>
                    <div style=""margin-top:4px;font-size:10px;font-weight:600;letter-spacing:0.2em;text-transform:uppercase;color:#c7d2fe;"">
                      Governance Portal
                    </div>
                  </td>
                  <td align=""right"" style=""vertical-align:top;"">
                    <span style=""display:inline-block;padding:4px 10px;font-size:10px;font-weight:700;letter-spacing:0.08em;text-transform:uppercase;color:#ffffff;background-color:rgba(15,23,42,0.28);border-radius:6px;"">
                      {Encode(categoryLabel)}
                    </span>
                  </td>
                </tr>
              </table>
              <h1 style=""margin:18px 0 0 0;font-size:21px;font-weight:700;line-height:1.3;color:#ffffff;"">
                {Encode(headline)}
              </h1>
            </td>
          </tr>

          <!-- Content Body -->
          <tr>
            <td style=""padding:28px 32px 30px 32px;"">
              {innerBodyHtml}
            </td>
          </tr>

          <!-- Footer -->
          <tr>
            <td style=""padding:18px 32px;background-color:#f8fafc;border-top:1px solid #e2e8f0;"">
              <table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"">
                <tr>
                  <td style=""font-size:12px;color:#64748b;"">
                    &copy; {year} Astra Core Governance Portal &middot; Automated System Notification
                  </td>
                  <td align=""right"" style=""font-size:11px;color:#94a3b8;white-space:nowrap;"">
                    {Encode(timestamp)}
                  </td>
                </tr>
              </table>
            </td>
          </tr>
        </table>
      </td>
    </tr>
  </table>
</body>
</html>";
    }

    private static string Encode(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
