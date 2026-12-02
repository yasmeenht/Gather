using System.Net;

namespace MasterpieceMVC.Services.Email;

/// <summary>
/// Development only: saves each email as an HTML file in App_Data/mail (git-ignored)
/// instead of sending it. Open the newest file to read a verification code or reset link.
/// </summary>
public sealed class FileEmailSender(IWebHostEnvironment environment, ILogger<FileEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        var folder = Path.Combine(environment.ContentRootPath, "App_Data", "mail");
        Directory.CreateDirectory(folder);

        var safeRecipient = string.Concat(to.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' or '@' ? c : '_'));
        var path = Path.Combine(folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{safeRecipient}.html");
        var header = $"<!doctype html><meta charset=\"utf-8\"><title>{WebUtility.HtmlEncode(subject)}</title>" + Environment.NewLine +
                     $"<!-- To: {WebUtility.HtmlEncode(to)} | Subject: {WebUtility.HtmlEncode(subject)} | Saved: {DateTime.UtcNow:O} -->";

        await File.WriteAllTextAsync(path, header + Environment.NewLine + htmlBody, cancellationToken);
        logger.LogInformation("Development email \"{Subject}\" saved to {Path}", subject, path);
    }
}

/// <summary>Used outside Development until a real mail provider is configured. Fails loudly instead of losing mail.</summary>
public sealed class UnconfiguredEmailSender : IEmailSender
{
    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("No email provider is configured for this environment.");
}
