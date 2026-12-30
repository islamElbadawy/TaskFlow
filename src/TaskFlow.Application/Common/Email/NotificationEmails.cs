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
    public static bool IsEmailed(NotificationType type) =>
        type is NotificationType.TaskAssigned or NotificationType.DeadlineApproaching;

    public static EmailMessage Create(NotificationType type, string toEmail, string toName, string notificationMessage,
        string? taskTitle, DateTime? dueDate)
    {
        if (type is NotificationType.SystemAnnouncement or NotificationType.TeamSuspended or NotificationType.TeamReactivated)
        {
            var annSubject = type switch
            {
                NotificationType.TeamSuspended => "Taskaty: Team suspended",
                NotificationType.TeamReactivated => "Taskaty: Team reactivated",
                _ => "Taskaty Announcement"
            };
            var annText = $"Hi {toName},\r\n\r\n{notificationMessage}\r\n\r\nOpen Taskaty for details.\r\n";
            var annHtml =
                $"<p>Hi {Encode(toName)},</p>" +
                $"<p>{Encode(notificationMessage)}</p>" +
                "<p>Open Taskaty for details.</p>";
            return new EmailMessage(toEmail, toName, annSubject, annText, annHtml);
        }

        var title = taskTitle ?? "a task";
        var subject = type switch
        {
            NotificationType.DeadlineApproaching => $"Reminder: \"{title}\" is due {FormatDue(dueDate)}",
            NotificationType.TaskAssigned => $"New task: {title}",
            _ => notificationMessage
        };

        var due = dueDate is null ? "no due date" : FormatDue(dueDate);
        var text =
            $"Hi {toName},\r\n\r\n" +
            $"{notificationMessage}.\r\n\r\n" +
            $"Task: {title}\r\n" +
            $"Due: {due}\r\n\r\n" +
            "Open Taskaty to see the task.\r\n";

        var html =
            $"<p>Hi {Encode(toName)},</p>" +
            $"<p>{Encode(notificationMessage)}.</p>" +
            "<table cellpadding=\"4\">" +
            $"<tr><td><strong>Task</strong></td><td>{Encode(title)}</td></tr>" +
            $"<tr><td><strong>Due</strong></td><td>{Encode(due)}</td></tr>" +
            "</table>" +
            "<p>Open Taskaty to see the task.</p>";

        return new EmailMessage(toEmail, toName, subject, text, html);
    }

    private static string FormatDue(DateTime? dueDate) =>
        dueDate is { } d ? d.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC" : "soon";

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
