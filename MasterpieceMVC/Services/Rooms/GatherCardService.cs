using MasterpieceMVC.Data;
using MasterpieceMVC.Models.ViewModels.Rooms;
using MasterpieceMVC.Models.ViewModels.Shared;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>The card the host made on the Create page. Every page of a Gather shows it again in a smaller form.
/// It has no dates, place or people. The page that shows it has already checked who is asking.</summary>
public class GatherCardService(GatherDbContext db, DesignCatalog design)
{
    public async Task<GatherCardViewModel?> FindAsync(string roomId, CancellationToken token)
    {
        if (!int.TryParse(roomId, out var id)) return null;
        var room = await db.Rooms.AsNoTracking().Where(row => row.Id == id)
            .Select(row => new { row.Name, row.CoverColor, row.GatherType }).SingleOrDefaultAsync(token);
        if (room is null) return null;
        var type = design.Type(room.GatherType);
        return new GatherCardViewModel(roomId, room.Name, type, CreateRoomOptions.CardStyle(room.CoverColor, type.Color));
    }
}
