using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Tests;

/// <summary>A Gather needs two people before it gets a top 3. This one joins and gives the same answers as the manager.</summary>
internal static class SecondPerson
{
    public static async Task<int> AddUserAsync(GatherDbContext db)
    {
        var email = $"friend-{Guid.NewGuid():N}@example.test";
        var user = new ApplicationUser { FullName = "Second person", UserName = email, Email = email, EmailConfirmed = true };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return user.Id;
    }

    public static async Task JoinAsync(GatherDbContext db, int roomId)
    {
        var user = await AddUserAsync(db);
        var answer = await db.Preferences.AsNoTracking().Include(row => row.PreferenceSlots).Include(row => row.PreferenceChoices)
            .SingleAsync(row => row.Member.RoomId == roomId && row.Member.Role == "manager");
        db.RoomMembers.Add(new RoomMember
        {
            RoomId = roomId, UserId = user, Status = "joined", JoinedAt = DateTime.UtcNow,
            Preference = new Preference
            {
                Budget = answer.Budget, SubmittedAt = answer.SubmittedAt,
                PreferenceSlots = answer.PreferenceSlots.Select(row => new PreferenceSlot { AvailableOn = row.AvailableOn, FromHour = row.FromHour, ToHour = row.ToHour }).ToList(),
                PreferenceChoices = answer.PreferenceChoices.Select(row => new PreferenceChoice { OptionId = row.OptionId }).ToList()
            }
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }
}
