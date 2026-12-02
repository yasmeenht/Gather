namespace MasterpieceMVC.Services.Email;

/// <summary>Sends one HTML email.</summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default);
}
