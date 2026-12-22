namespace MasterpieceMVC.Models.Entities;

public sealed class MailQuotaBucket
{
    public string Key { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public int Used { get; set; }
}
