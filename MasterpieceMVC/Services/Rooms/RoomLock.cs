using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Rooms;

internal static class RoomLock
{
    // Every planning write takes the room lock before reading membership or submission state.
    public static async Task<Room?> TakeAsync(GatherDbContext db, int roomId, CancellationToken token = default)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A room lock requires a transaction.");

        return (await db.Rooms.FromSql($"SELECT * FROM rooms WITH (UPDLOCK, ROWLOCK) WHERE id = {roomId}")
            .ToListAsync(token)).SingleOrDefault();
    }
}
