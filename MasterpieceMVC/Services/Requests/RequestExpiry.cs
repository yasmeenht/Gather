using System.Linq.Expressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Partners;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Requests;

/// <summary>
/// A request nobody answered before its own date and time is over. Pages and changes ask IsOver, so the answer is right at every moment.
/// The worker below only writes it down later and tells both sides.
/// </summary>
public sealed class RequestExpiry(GatherDbContext db)
{
    public static bool IsOver(string status, DateOnly date, TimeOnly? time, DateTime ammanNow) =>
        RequestStatus.IsPending(status) && date.ToDateTime(time ?? TimeOnly.MaxValue) < ammanNow;

    /// <summary>The same rule for a query.</summary>
    public static Expression<Func<PartnerRequest, bool>> Over(DateTime ammanNow)
    {
        var (today, clock) = (DateOnly.FromDateTime(ammanNow), TimeOnly.FromDateTime(ammanNow));
        return row => (row.Status == RequestStatus.New || row.Status == RequestStatus.InProgress) &&
            (row.RequestedDate < today || row.RequestedDate == today && row.RequestedTime != null && row.RequestedTime < clock);
    }

    /// <summary>Still waiting for an answer: the opposite of Over among open requests.</summary>
    public static Expression<Func<PartnerRequest, bool>> Waiting(DateTime ammanNow)
    {
        var (today, clock) = (DateOnly.FromDateTime(ammanNow), TimeOnly.FromDateTime(ammanNow));
        return row => (row.Status == RequestStatus.New || row.Status == RequestStatus.InProgress) &&
            (row.RequestedDate > today || row.RequestedDate == today && (row.RequestedTime == null || row.RequestedTime >= clock));
    }

    /// <summary>Marks what is over as expired. Each request has its own transaction and lock, so an answer at the same moment wins or loses cleanly.</summary>
    public async Task<int> TidyAsync(DateTime ammanNow, CancellationToken token)
    {
        var ids = await db.PartnerRequests.Where(Over(ammanNow)).OrderBy(row => row.Id).Select(row => row.Id).Take(200).ToListAsync(token);
        var done = 0;
        foreach (var id in ids)
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var request = await db.PartnerRequests.FromSql($"SELECT * FROM partner_requests WITH (UPDLOCK) WHERE id = {id}")
                .Include(row => row.Partner).Include(row => row.Room).SingleOrDefaultAsync(token);
            if (request is null || !IsOver(request.Status, request.RequestedDate, request.RequestedTime, ammanNow)) continue;

            request.MoveTo(RequestStatus.Expired, null, "system", DateTime.UtcNow);
            db.Notifications.Add(new Notification
            {
                UserId = request.Partner.OwnerId, PartnerId = request.PartnerId, RoomId = request.RoomId, RequestId = id,
                Kind = "request_status", Title = "A request expired without an answer", Detail = request.Room.Name
            });
            db.Notifications.Add(new Notification
            {
                UserId = request.RequestedBy, RoomId = request.RoomId, RequestId = id,
                Kind = "request_status", Title = "Your request expired without an answer", Detail = request.Partner.Name
            });
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            done++;
        }
        return done;
    }
}

internal sealed class RequestExpiryWorker(IServiceScopeFactory scopes, ILogger<RequestExpiryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(10));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var closed = await scope.ServiceProvider.GetRequiredService<RequestExpiry>().TidyAsync(PartnerVisibility.AmmanNow(), stoppingToken);
                if (closed > 0) logger.LogInformation("{Count} request(s) expired without an answer.", closed);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(error, "Expired requests could not be marked in this pass.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
