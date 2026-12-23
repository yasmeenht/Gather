using System.Net;
using System.Security.Cryptography;
using System.Text;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Email;

public sealed class MailQuota(GatherDbContext db, IConfiguration config)
{
    public async Task<bool> TakeAsync(string purpose, int? senderId, string? recipient, IPAddress? address,
        CancellationToken token = default)
    {
        if (!config.GetValue<bool>("MailQuota:Enabled")) return true;
        var limits = config.GetSection("MailQuota:" + purpose);
        int minutes = limits.GetValue<int>("WindowMinutes");
        if (minutes is < 1 or > 1440) return false;

        var dimensions = new List<(string Key, int Limit, bool Recipient)>();
        void Add(string kind, string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(purpose + ":" + kind + ":" + value.Trim().ToUpperInvariant()));
            dimensions.Add((Convert.ToHexString(hash), limits.GetValue<int>(kind), kind is "Recipient" or "RecipientIp"));
        }

        Add("Sender", senderId?.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Add("Recipient", recipient);
        var ip = address?.IsIPv4MappedToIPv6 == true ? address.MapToIPv4().ToString() : address?.ToString();
        Add("Ip", ip);
        if (ip is not null && !string.IsNullOrWhiteSpace(recipient) && limits.GetValue<int>("RecipientIp") > 0)
            Add("RecipientIp", recipient.Trim() + "|" + ip);
        if (dimensions.Count == 0 || dimensions.Any(rule => rule.Limit <= 0)) return false;

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        try
        {
            // One short transaction per attempt across app instances. No SMTP or app writes while holding the lock.
            await db.Database.ExecuteSqlRawAsync("""
                DECLARE @rc int;
                EXEC @rc = sp_getapplock @Resource = 'Gather.MailQuota', @LockMode = 'Exclusive',
                    @LockOwner = 'Transaction', @LockTimeout = 3000;
                IF @rc < 0 THROW 51016, 'Mail quota busy.', 1;
                """, token);
        }
        catch (SqlException ex) when (ex.Number == 51016) { return false; }

        var now = DateTime.UtcNow;
        var keys = dimensions.Select(rule => rule.Key).ToArray();
        // Keep the tracking context reusable even when the same scoped service is called twice.
        var existing = await db.MailQuotaBuckets.Where(row => keys.Contains(row.Key)).ToDictionaryAsync(row => row.Key, token);
        bool AtLimit((string Key, int Limit, bool Recipient) rule) =>
            existing.TryGetValue(rule.Key, out var row) && row.ExpiresAt > now && row.Used >= rule.Limit;

        if (dimensions.Any(rule => !rule.Recipient && AtLimit(rule)))
        {
            foreach (var row in existing.Values) db.Entry(row).State = EntityState.Detached;
            return false;
        }

        bool recipientBlocked = dimensions.Any(rule => rule.Recipient && AtLimit(rule));
        // An exhausted address must not let callers evade their own limit with repeated attempts.
        foreach (var rule in dimensions.Where(rule => !recipientBlocked || !rule.Recipient))
        {
            if (!existing.TryGetValue(rule.Key, out var row))
            {
                row = new MailQuotaBucket { Key = rule.Key };
                db.MailQuotaBuckets.Add(row);
                existing.Add(rule.Key, row);
            }
            if (row.ExpiresAt <= now)
            {
                row.ExpiresAt = now.AddMinutes(minutes);
                row.Used = 0;
            }
            row.Used++;
        }
        await db.SaveChangesAsync(token);
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE TOP (64) FROM mail_quota_buckets WHERE expires_at <= {now}", token);
        await transaction.CommitAsync(token);
        foreach (var row in existing.Values) db.Entry(row).State = EntityState.Detached;
        return !recipientBlocked;
    }

    public async Task<bool> TakeInvitationAsync(int sender, int target, IPAddress? ip, CancellationToken token)
    {
        if (!config.GetValue<bool>("MailQuota:Enabled")) return true;
        var recipient = await db.Users.Where(user => user.Id == target).Select(user => user.Email).SingleOrDefaultAsync(token);
        return await TakeAsync("Invitation", sender, recipient ?? $"account:{target}", ip, token);
    }
}
