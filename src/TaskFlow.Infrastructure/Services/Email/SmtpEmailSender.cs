using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;
using TaskFlow.Application.Common.Email;

namespace TaskFlow.Infrastructure.Services.Email;

/// <summary>Delivers one or more messages over SMTP with MailKit. Throws on failure.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);

    /// <summary>
    /// Opens a reusable delivery session for sending a batch of messages over a single connection where supported.
    /// Defaults to a single-shot wrapper around <see cref="SendAsync"/> for fakes and simple implementations.
    /// </summary>
    Task<IEmailSendSession> OpenSessionAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IEmailSendSession>(new SingleShotEmailSession(this));
}

/// <summary>Reusable email send session (e.g., one pooled MailKit SMTP connection across a batch).</summary>
public interface IEmailSendSession : IAsyncDisposable
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

internal sealed class SingleShotEmailSession(IEmailSender sender) : IEmailSendSession
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken) =>
        sender.SendAsync(message, cancellationToken);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

/// <summary>MailKit SMTP sender supporting both single-message sends and connection-reusing batch sessions.</summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly IOptions<SmtpSettings> _options;

    public SmtpEmailSender(IOptions<SmtpSettings> options)
    {
        _options = options;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        await using var session = await OpenSessionAsync(cancellationToken);
        await session.SendAsync(message, cancellationToken);
    }

    public Task<IEmailSendSession> OpenSessionAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IEmailSendSession>(new ReusableSmtpSession(_options.Value));

    private static MimeMessage BuildMimeMessage(EmailMessage message, SmtpSettings settings)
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

    private sealed class ReusableSmtpSession(SmtpSettings settings) : IEmailSendSession
    {
        private SmtpClient? _client;

        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            var mime = BuildMimeMessage(message, settings);
            var client = await EnsureConnectedAsync(cancellationToken);
            try
            {
                await client.SendAsync(mime, cancellationToken);
            }
            catch
            {
                if (!client.IsConnected)
                {
                    client.Dispose();
                    _client = null;
                }
                throw;
            }
        }

        private async Task<SmtpClient> EnsureConnectedAsync(CancellationToken cancellationToken)
        {
            if (_client is { IsConnected: true })
                return _client;

            _client?.Dispose();
            var client = new SmtpClient { Timeout = settings.TimeoutSeconds * 1000 };
            try
            {
                await client.ConnectAsync(settings.Host, settings.Port, settings.Security, cancellationToken);
                if (!string.IsNullOrEmpty(settings.Username))
                    await client.AuthenticateAsync(settings.Username, settings.Password ?? string.Empty, cancellationToken);
                _client = client;
                return client;
            }
            catch
            {
                client.Dispose();
                throw;
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (_client is null)
                return;

            var client = _client;
            _client = null;
            try
            {
                if (client.IsConnected)
                    await client.DisconnectAsync(quit: true, CancellationToken.None);
            }
            catch
            {
                // Best-effort SMTP quit on teardown.
            }
            finally
            {
                client.Dispose();
            }
        }
    }
}
