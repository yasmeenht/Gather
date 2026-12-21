using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("MasterpieceMVC.Tests")]

namespace MasterpieceMVC.Services.Email;

public sealed class SmtpEmailSender : IEmailSender
{
    private readonly Func<SmtpClient> createClient = () => new SmtpClient();

    // A loopback test server uses an ephemeral port and its own pinned certificate.
    internal SmtpEmailSender(IConfiguration configuration, Func<SmtpClient> factory, int loopbackPort)
        : this(configuration)
    {
        if (host != "localhost" || port != 465) throw new InvalidOperationException();
        createClient = factory;
        port = loopbackPort;
    }

    private readonly string host;
    private readonly int port;
    private readonly SecureSocketOptions security;
    private readonly string username;
    private readonly string password;
    private readonly string from;

    public SmtpEmailSender(IConfiguration configuration)
    {
        var smtp = configuration.GetSection("Smtp");
        string Required(string key) => !string.IsNullOrWhiteSpace(smtp[key])
            ? smtp[key]!
            : throw new InvalidOperationException($"Smtp:{key} is required.");

        host = Required("Host");
        if (Uri.CheckHostName(host) != UriHostNameType.Dns)
            throw new InvalidOperationException("Smtp:Host must be a DNS host name.");
        port = smtp.GetValue<int>("Port");
        if (port is not (465 or 587))
            throw new InvalidOperationException("Smtp:Port must be 465 (TLS) or 587 (required STARTTLS).");
        security = port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        username = Required("Username");
        password = Required("Password");
        from = Required("From");
        _ = Mailbox(from);
    }

    private static MailboxAddress Mailbox(string value)
    {
        if (value.Contains('\r') || value.Contains('\n') ||
            !MailboxAddress.TryParse(value, out var address) || address.Address != value)
            throw new InvalidOperationException("Expected one plain email address.");
        return address;
    }

    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var token = timeout.Token;
        try
        {
            using var message = new MimeMessage();
            message.From.Add(Mailbox(from));
            message.To.Add(Mailbox(to));
            message.Subject = subject;
            message.Body = new TextPart("html") { Text = htmlBody };

            using var client = createClient();
            await client.ConnectAsync(host, port, security, token);
            await client.AuthenticateAsync(username, password, token);
            await client.SendAsync(new SmtpSendRequest(message), token);
            // An accepted message must not be retried because the server failed to acknowledge QUIT.
            try { await client.DisconnectAsync(true, token); }
            catch (Exception) { /* Disposal closes the connection. */ }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Provider errors may echo addresses or SMTP commands. Keep them out of application logs.
            throw new InvalidOperationException("Secure email delivery failed.");
        }
    }
}
