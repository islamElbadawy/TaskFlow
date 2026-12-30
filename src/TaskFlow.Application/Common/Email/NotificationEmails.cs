using System.Globalization;
using System.Net;
using TaskFlow.Domain.Enums;

namespace TaskFlow.Application.Common.Email;

/// <summary>
/// Which notifications are also sent by email by default, and what those emails say.
/// <see cref="NotificationType.SystemAnnouncement"/> can opt into email per broadcast.
/// </summary>
public static class NotificationEmails
{
    public const string BrandLogoContentId = "taskaty-logo";

    public static bool IsEmailed(NotificationType type) =>
        type is NotificationType.TaskAssigned or NotificationType.DeadlineApproaching;

    public static EmailMessage Create(NotificationType type, string toEmail, string toName, string notificationMessage,
        string? taskTitle, DateTime? dueDate)
    {
        if (type is NotificationType.SystemAnnouncement or NotificationType.TeamSuspended or NotificationType.TeamReactivated)
        {
            var (annSubject, badgeText, badgeBg, badgeColor, heading) = type switch
            {
                NotificationType.TeamSuspended => (
                    "Taskaty: Team suspended",
                    "Team Suspended",
                    "#fbe8ef",
                    "#be2558",
                    "Team access paused"),
                NotificationType.TeamReactivated => (
                    "Taskaty: Team reactivated",
                    "Team Reactivated",
                    "#dff0ee",
                    "#0d7a72",
                    "Team access restored"),
                _ => (
                    "Taskaty Announcement",
                    "Announcement",
                    "#dff0ee",
                    "#0d7a72",
                    "Update from Taskaty")
            };

            var annText = $"Hi {toName},\r\n\r\n{notificationMessage}\r\n\r\nOpen Taskaty for details.\r\n";
            var annBody =
                $"<h1 style=\"margin:0 0 12px;font-size:20px;line-height:1.35;font-weight:700;color:#17201f;\">{Encode(heading)}</h1>" +
                $"<p style=\"margin:0 0 14px;font-size:15px;line-height:1.6;color:#17201f;\">Hi {Encode(toName)},</p>" +
                $"<p style=\"margin:0 0 20px;font-size:15px;line-height:1.65;color:#33403f;\">{Encode(notificationMessage)}</p>" +
                "<p style=\"margin:0;font-size:13px;line-height:1.5;color:#586463;\">Open Taskaty for details.</p>";

            return new EmailMessage(toEmail, toName, annSubject, annText, BuildBrandedHtml(badgeText, badgeBg, badgeColor, annBody));
        }

        var title = taskTitle ?? "a task";
        var (subject, taskBadge, taskBadgeBg, taskBadgeColor, taskHeading) = type switch
        {
            NotificationType.DeadlineApproaching => (
                $"Reminder: \"{title}\" is due {FormatDue(dueDate)}",
                "Deadline Reminder",
                "#fef3c7",
                "#a86a12",
                "Deadline approaching"),
            NotificationType.TaskAssigned => (
                $"New task: {title}",
                "New Task",
                "#dff0ee",
                "#0d7a72",
                "You have a new task"),
            _ => (
                notificationMessage,
                "Notification",
                "#dff0ee",
                "#0d7a72",
                "Task update")
        };

        var due = dueDate is null ? "no due date" : FormatDue(dueDate);
        var text =
            $"Hi {toName},\r\n\r\n" +
            $"{notificationMessage}.\r\n\r\n" +
            $"Task: {title}\r\n" +
            $"Due: {due}\r\n\r\n" +
            "Open Taskaty to see the task.\r\n";

        var htmlBody =
            $"<h1 style=\"margin:0 0 12px;font-size:20px;line-height:1.35;font-weight:700;color:#17201f;\">{Encode(taskHeading)}</h1>" +
            $"<p style=\"margin:0 0 10px;font-size:15px;line-height:1.6;color:#17201f;\">Hi {Encode(toName)},</p>" +
            $"<p style=\"margin:0 0 20px;font-size:15px;line-height:1.6;color:#33403f;\">{Encode(notificationMessage)}.</p>" +
            "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 20px;background-color:#f4f6f6;border:1px solid #e2e8e7;border-radius:12px;\">" +
            "<tr>" +
            "<td style=\"padding:12px 16px;border-bottom:1px solid #e2e8e7;width:90px;font-size:13px;color:#586463;vertical-align:top;\"><strong>Task</strong></td>" +
            $"<td style=\"padding:12px 16px;border-bottom:1px solid #e2e8e7;font-size:14px;font-weight:600;color:#17201f;\">{Encode(title)}</td>" +
            "</tr>" +
            "<tr>" +
            "<td style=\"padding:12px 16px;width:90px;font-size:13px;color:#586463;vertical-align:top;\"><strong>Due</strong></td>" +
            $"<td style=\"padding:12px 16px;font-size:14px;color:#17201f;\">{Encode(due)}</td>" +
            "</tr>" +
            "</table>" +
            "<p style=\"margin:0;font-size:13px;line-height:1.5;color:#586463;\">Open Taskaty to see the task.</p>";

        return new EmailMessage(toEmail, toName, subject, text, BuildBrandedHtml(taskBadge, taskBadgeBg, taskBadgeColor, htmlBody));
    }

    public static EmailMessage CreateAnnouncement(string toEmail, string toName, string title, string message,
        string appUrl)
    {
        var cleanTitle = title.Trim();
        var cleanBody = message.Trim();
        var cleanUrl = appUrl.Trim();
        var subject = $"Taskaty — {cleanTitle}";

        var text =
            $"Hi {toName},\r\n\r\n" +
            $"{cleanTitle}\r\n\r\n" +
            $"{cleanBody}\r\n\r\n" +
            $"Open Taskaty: {cleanUrl}\r\n";

        var encodedUrl = Encode(cleanUrl);
        var htmlBody =
            $"<h1 dir=\"auto\" style=\"margin:0 0 12px;font-size:20px;line-height:1.35;font-weight:700;color:#17201f;\">{Encode(cleanTitle)}</h1>" +
            $"<p style=\"margin:0 0 16px;font-size:15px;line-height:1.6;color:#17201f;\">Hi {Encode(toName)},</p>" +
            FormatAnnouncementBodyHtml(cleanBody) +
            "<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:8px 0 6px;\"><tr>" +
            $"<td style=\"border-radius:10px;background-color:#0d7a72;\"><a href=\"{encodedUrl}\" style=\"display:inline-block;padding:12px 24px;font-size:15px;font-weight:700;color:#ffffff;text-decoration:none;border-radius:10px;\">Open Taskaty</a></td>" +
            "</tr></table>";

        return new EmailMessage(
            toEmail,
            toName,
            subject,
            text,
            BuildBrandedHtml("What's New", "#dff0ee", "#0d7a72", htmlBody));
    }

    private static string FormatAnnouncementBodyHtml(string message)
    {
        var lines = message.Split(["\r\n", "\n"], StringSplitOptions.None);
        var sb = new System.Text.StringBuilder();
        var bullets = new List<string>();

        void FlushBullets()
        {
            if (bullets.Count == 0)
                return;

            sb.Append("<ul dir=\"auto\" style=\"margin:0 0 18px;padding:14px 22px;background-color:#f4f6f6;border:1px solid #e2e8e7;border-radius:12px;color:#17201f;font-size:14px;line-height:1.65;\">");
            for (var i = 0; i < bullets.Count; i++)
            {
                var margin = i == bullets.Count - 1 ? "0" : "0 0 8px";
                sb.Append($"<li style=\"margin:{margin};\">{Encode(bullets[i])}</li>");
            }
            sb.Append("</ul>");
            bullets.Clear();
        }

        foreach (var rawLine in lines)
        {
            var trimmed = rawLine.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                FlushBullets();
                continue;
            }

            if (trimmed.StartsWith("- ", StringComparison.Ordinal)
                || trimmed.StartsWith("* ", StringComparison.Ordinal)
                || trimmed.StartsWith("• ", StringComparison.Ordinal))
            {
                bullets.Add(trimmed[2..].Trim());
                continue;
            }

            FlushBullets();
            sb.Append($"<p dir=\"auto\" style=\"margin:0 0 14px;font-size:15px;line-height:1.65;color:#33403f;\">{Encode(trimmed)}</p>");
        }

        FlushBullets();
        return sb.ToString();
    }

    public static EmailMessage CreatePasswordReset(string toEmail, string toName, string resetUrl, int expiryMinutes)
    {
        const string subject = "Reset your Taskaty password";
        var text =
            $"Hi {toName},\r\n\r\n" +
            "We received a request to reset your Taskaty password.\r\n\r\n" +
            $"Reset link (expires in {expiryMinutes} minutes):\r\n" +
            $"{resetUrl}\r\n\r\n" +
            "This link can only be used once. If you did not request a password reset, you can safely ignore this email.\r\n";

        var encodedUrl = Encode(resetUrl);
        var htmlBody =
            "<h1 style=\"margin:0 0 12px;font-size:20px;line-height:1.35;font-weight:700;color:#17201f;\">Reset your password</h1>" +
            $"<p style=\"margin:0 0 12px;font-size:15px;line-height:1.6;color:#17201f;\">Hi {Encode(toName)},</p>" +
            "<p style=\"margin:0 0 22px;font-size:15px;line-height:1.6;color:#33403f;\">We received a request to reset your Taskaty password. Click the button below to choose a new password.</p>" +
            "<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 22px;\"><tr>" +
            $"<td style=\"border-radius:10px;background-color:#0d7a72;\"><a href=\"{encodedUrl}\" style=\"display:inline-block;padding:12px 24px;font-size:15px;font-weight:700;color:#ffffff;text-decoration:none;border-radius:10px;\">Reset Password</a></td>" +
            "</tr></table>" +
            $"<p style=\"margin:0 0 12px;font-size:13px;line-height:1.6;color:#586463;\">This link expires in <strong>{expiryMinutes} minutes</strong> and can only be used once.</p>" +
            "<p style=\"margin:0 0 14px;font-size:12px;line-height:1.5;color:#586463;word-break:break-all;\">" +
            "Or copy this link into your browser:<br>" +
            $"<a href=\"{encodedUrl}\" style=\"color:#0d7a72;text-decoration:underline;\">{encodedUrl}</a></p>" +
            "<p style=\"margin:0;font-size:13px;line-height:1.5;color:#586463;\">If you did not request a password reset, you can safely ignore this email.</p>";

        return new EmailMessage(
            toEmail,
            toName,
            subject,
            text,
            BuildBrandedHtml("Password Reset", "#dff0ee", "#0d7a72", htmlBody));
    }

    private static string BuildBrandedHtml(string badgeText, string badgeBg, string badgeColor, string bodyHtml) =>
        "<!DOCTYPE html>" +
        "<html lang=\"en\">" +
        "<head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"></head>" +
        "<body style=\"margin:0;padding:0;background-color:#f4f6f6;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,sans-serif;\">" +
        "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"background-color:#f4f6f6;padding:32px 16px;\">" +
        "<tr><td align=\"center\">" +
        "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"max-width:560px;background-color:#ffffff;border:1px solid #e2e8e7;border-radius:16px;overflow:hidden;\">" +
        // Top accent bar
        "<tr><td style=\"height:4px;background-color:#0d7a72;font-size:0;line-height:0;\">&nbsp;</td></tr>" +
        // Header with inline Taskaty logo + badge
        "<tr><td style=\"padding:24px 28px 18px;border-bottom:1px solid #eaeeee;\">" +
        "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\"><tr>" +
        "<td style=\"vertical-align:middle;\">" +
        "<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\"><tr>" +
        $"<td style=\"vertical-align:middle;padding-right:10px;\"><img src=\"cid:{BrandLogoContentId}\" width=\"32\" height=\"32\" alt=\"Taskaty\" style=\"display:block;border:0;border-radius:9px;\" /></td>" +
        "<td style=\"vertical-align:middle;font-size:19px;font-weight:800;letter-spacing:-0.02em;color:#17201f;\">Taskaty</td>" +
        "</tr></table>" +
        "</td>" +
        $"<td align=\"right\" style=\"vertical-align:middle;\"><span style=\"display:inline-block;padding:4px 10px;border-radius:999px;background-color:{badgeBg};color:{badgeColor};font-size:11px;font-weight:700;letter-spacing:0.01em;\">{Encode(badgeText)}</span></td>" +
        "</tr></table>" +
        "</td></tr>" +
        // Body content
        $"<tr><td style=\"padding:26px 28px 28px;\">{bodyHtml}</td></tr>" +
        // Footer
        "<tr><td style=\"padding:16px 28px;background-color:#f8fafa;border-top:1px solid #eaeeee;font-size:12px;line-height:1.5;color:#586463;text-align:center;\">" +
        "Sent by <strong style=\"color:#17201f;\">Taskaty</strong> &middot; Team task management" +
        "</td></tr>" +
        "</table>" +
        "</td></tr></table>" +
        "</body></html>";

    private static string FormatDue(DateTime? dueDate) =>
        dueDate is { } d ? d.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC" : "soon";

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
