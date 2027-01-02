using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;
using TaskFlow.Application.Common.Email;

namespace TaskFlow.Infrastructure.Services.Email;

public sealed record EmailSendResult(bool Succeeded, string? ErrorMessage = null);

/// <summary>Delivers messages over SMTP with MailKit. Throws on failure for single sends.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);

    async Task<IReadOnlyList<EmailSendResult>> SendBatchAsync(
        IReadOnlyList<EmailMessage> messages,
        CancellationToken cancellationToken)
    {
        var results = new List<EmailSendResult>(messages.Count);
        foreach (var message in messages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await SendAsync(message, cancellationToken);
                results.Add(new EmailSendResult(true));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                results.Add(new EmailSendResult(false, ex.Message));
            }
        }
        return results;
    }
}

/// <summary>MailKit SMTP sender supporting reused connections for outbox batch delivery.</summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly IOptions<SmtpSettings> _options;

    public SmtpEmailSender(IOptions<SmtpSettings> options)
    {
        _options = options;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var settings = _options.Value;
        var mime = BuildMimeMessage(settings, message);

        using var client = new SmtpClient { Timeout = settings.TimeoutSeconds * 1000 };
        await ConnectAndAuthenticateAsync(client, settings, cancellationToken);
        await client.SendAsync(mime, cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }

    public async Task<IReadOnlyList<EmailSendResult>> SendBatchAsync(
        IReadOnlyList<EmailMessage> messages,
        CancellationToken cancellationToken)
    {
        if (messages.Count == 0)
            return [];

        var settings = _options.Value;
        var results = new EmailSendResult[messages.Count];
        using var client = new SmtpClient { Timeout = settings.TimeoutSeconds * 1000 };

        try
        {
            await ConnectAndAuthenticateAsync(client, settings, cancellationToken);

            for (var i = 0; i < messages.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    if (!client.IsConnected)
                        await ConnectAndAuthenticateAsync(client, settings, cancellationToken);

                    var mime = BuildMimeMessage(settings, messages[i]);
                    await client.SendAsync(mime, cancellationToken);
                    results[i] = new EmailSendResult(true);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Retry once if the server dropped the connection mid-batch.
                    if (!client.IsConnected)
                    {
                        try
                        {
                            await ConnectAndAuthenticateAsync(client, settings, cancellationToken);
                            var mime = BuildMimeMessage(settings, messages[i]);
                            await client.SendAsync(mime, cancellationToken);
                            results[i] = new EmailSendResult(true);
                            continue;
                        }
                        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception retryEx)
                        {
                            results[i] = new EmailSendResult(false, retryEx.Message);
                            continue;
                        }
                    }

                    results[i] = new EmailSendResult(false, ex.Message);
                }
            }
        }
        finally
        {
            if (client.IsConnected)
            {
                try
                {
                    await client.DisconnectAsync(quit: true, CancellationToken.None);
                }
                catch
                {
                    // Best-effort disconnect.
                }
            }
        }

        return results;
    }

    private static async Task ConnectAndAuthenticateAsync(
        SmtpClient client, SmtpSettings settings, CancellationToken cancellationToken)
    {
        await client.ConnectAsync(settings.Host, settings.Port, settings.Security, cancellationToken);
        if (!string.IsNullOrEmpty(settings.Username))
            await client.AuthenticateAsync(settings.Username, settings.Password ?? string.Empty, cancellationToken);
    }

    private static MimeMessage BuildMimeMessage(SmtpSettings settings, EmailMessage message)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        mime.To.Add(new MailboxAddress(message.ToName, message.ToEmail));
        mime.Subject = message.Subject;
        var bodyBuilder = new BodyBuilder { TextBody = message.TextBody, HtmlBody = message.HtmlBody };
        if (message.HtmlBody.Contains($"cid:{NotificationEmails.BrandLogoContentId}", StringComparison.Ordinal))
        {
            var logo = bodyBuilder.LinkedResources.Add(
                "taskaty-logo.png",
                TaskatyBrandLogo.GetPngBytes(),
                ContentType.Parse("image/png"));
            logo.ContentId = NotificationEmails.BrandLogoContentId;
            logo.ContentDisposition = new ContentDisposition(ContentDisposition.Inline);
        }
        mime.Body = bodyBuilder.ToMessageBody();
        return mime;
    }
}
