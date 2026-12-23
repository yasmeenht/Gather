using System.Globalization;
using System.Net;
using System.Text;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Email;

public sealed class WeeklyDigest(GatherDbContext db, RoomQueryService rooms, IEmailSender email, PublicLinks links,
    IConfiguration config, ILogger<WeeklyDigest> logger)
{
    private static readonly TimeZoneInfo Amman = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");

    internal static DateOnly? DueWeek(DateTimeOffset now, DayOfWeek day, TimeOnly time)
    {
        var local = TimeZoneInfo.ConvertTime(now, Amman).DateTime;
        var sunday = DateOnly.FromDateTime(local).AddDays(-(int)local.DayOfWeek);
        var scheduled = sunday.AddDays((int)day).ToDateTime(time);
        if (local < scheduled)
        {
            sunday = sunday.AddDays(-7);
            scheduled = scheduled.AddDays(-7);
        }
        // Catch a missed start within one day, without mailing old summaries after extended downtime.
        return local < scheduled.AddDays(1) ? sunday : null;
    }

    public async Task DeliverDueAsync(DateTimeOffset now, CancellationToken token)
    {
        if (!config.GetValue<bool>("Digest:Run")) return;
        if (!Enum.TryParse<DayOfWeek>(config["Digest:Day"] ?? "Sunday", true, out var day) || !Enum.IsDefined(day) ||
            !TimeOnly.TryParseExact(config["Digest:Time"] ?? "09:00", "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            logger.LogError("Digest requires a weekday name and a time formatted HH:mm in Asia/Amman.");
            return;
        }

        if (DueWeek(now, day, time) is not { } week || !await Enabled().AnyAsync(token)) return;
        var users = db.Users.Where(user => user.Status == "active" && user.EmailConfirmed &&
            user.Email != null && user.WeeklyDigestOptIn &&
            (user.LastDigestWeek == null || user.LastDigestWeek < week) &&
            !db.UserRoles.Any(role => role.UserId == user.Id &&
                db.Roles.Any(candidate => candidate.Id == role.RoleId && candidate.NormalizedName == "ADMIN")));
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Amman).DateTime);
        int lastId = 0;
        while (true)
        {
            var recipients = await users.AsNoTracking().Where(user => user.Id > lastId).OrderBy(user => user.Id)
                .Select(user => new { user.Id, Email = user.Email!, user.FullName, user.EmailMyTurn }).Take(50).ToListAsync(token);
            if (recipients.Count == 0) return;
            foreach (var recipient in recipients)
            {
                lastId = recipient.Id;
                var dashboard = await rooms.GetForUserAsync(recipient.Id, recipient.FullName, token);
                var body = BuildBody(dashboard.Rooms, today, recipient.EmailMyTurn);
                if (body is null) continue;

                // One SQL statement wins across workers. Claim before SMTP to avoid retrying an
                // ambiguous delivery (the server might accept mail before the connection drops).
                var claimed = await users.Where(user => user.Id == recipient.Id && user.Email == recipient.Email &&
                    user.EmailMyTurn == recipient.EmailMyTurn && Enabled().Any())
                    .ExecuteUpdateAsync(set => set.SetProperty(user => user.LastDigestWeek, (DateOnly?)week), token);
                if (claimed == 0) continue;
                try
                {
                    await email.SendAsync(recipient.Email, "Your weekly Gather summary", body, token);
                }
                catch (Exception) when (!token.IsCancellationRequested)
                {
                    logger.LogWarning("Weekly digest delivery failed or was unconfirmed. The weekly claim will not be retried.");
                }
            }
        }
    }

    private IQueryable<Models.Entities.SiteSetting> Enabled() =>
        db.SiteSettings.Where(settings => settings.SettingsId == 1 && settings.WeeklyDigest && !settings.MaintenanceMode);

    private string? BuildBody(IReadOnlyList<RoomListItem> rooms, DateOnly today, bool includeActions)
    {
        var items = new List<(string Id, string Name, string Detail)>();
        foreach (var room in rooms)
        {
            if (room is PendingRoomDto && includeActions)
                items.Add((room.Id, room.Name, "Invitation awaiting your response"));
            if (room is not RoomDto { AdminStatus: null } joined || joined.Stage == "done") continue;
            var me = joined.Members.SingleOrDefault(member => member.Id == "me");
            if (joined.PlannedDate is { } date && date >= today)
                items.Add((room.Id, room.Name, "Upcoming gathering on " + date.ToString("ddd, d MMM", CultureInfo.InvariantCulture)));
            if (!includeActions || me is null) continue;
            string? action = joined.Voting?.NextAction == "vote" && !me.Guest ? "Vote on the options"
                : joined.Voting?.NextAction is "lockPlan" or "startRevote" or "chooseWinner" ? "Review the voting results"
                : joined.Stage == "prefs" && !me.Prefs && !me.Guest && joined.Type != "other" ? "Submit your preferences"
                : joined.Stage == "recs" && me.Host ? "Review recommendations"
                : joined.Type == "other" && joined.Stage == "final" && me.Guest && joined.MyRsvp is null ? "Respond to the event"
                : joined.Stage == "setup" && me.Host ? "Review your room setup"
                : null;
            if (action is not null) items.Add((room.Id, room.Name, action));
        }

        if (items.Count == 0) return null;
        var body = new StringBuilder("<h1>Your weekly Gather summary</h1><ul>");
        foreach (var item in items.Take(20))
        {
            var href = new Uri(links.Origin, "/pages/room/room.html?room=" + Uri.EscapeDataString(item.Id));
            body.Append($"<li><a href=\"{WebUtility.HtmlEncode(href.AbsoluteUri)}\">{WebUtility.HtmlEncode(item.Name)}</a> — {WebUtility.HtmlEncode(item.Detail)}</li>");
        }
        if (items.Count > 20) body.Append("<li>Open Gather to see your remaining rooms.</li>");
        var profile = new Uri(links.Origin, "/pages/profile/profile.html").AbsoluteUri;
        return body.Append($"</ul><p><a href=\"{WebUtility.HtmlEncode(profile)}\">Manage email preferences in your profile</a></p>").ToString();
    }
}

internal sealed class WeeklyDigestWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<WeeklyDigestWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue<bool>("Digest:Run")) return;
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<WeeklyDigest>().DeliverDueAsync(DateTimeOffset.UtcNow, stoppingToken);
            }
            catch (Exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError("Weekly digest could not finish this scheduling pass.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
