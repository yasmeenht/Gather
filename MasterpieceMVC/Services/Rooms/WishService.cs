using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>What happened when a member's text was read. The page tells the member in words.</summary>
public enum WishReadingResult { Found, NothingFound, Unavailable }

/// <summary>
/// Reads a member's text once, before they submit, and puts the result in their draft. The member then confirms it,
/// corrects it or picks attributes by hand. Nothing here is ever sent to other members.
/// </summary>
public class WishService(GatherDbContext db, WishReader reader, AiQuota quota)
{
    private const string Limit = "wish-reading";

    /// <summary>The parts of the last read text that Gather cannot compare. They are shown once and never saved.</summary>
    public IReadOnlyList<string> Unmatched { get; private set; } = [];

    /// <summary>True when this text was not read yet, so the member has not seen what Gather makes of it.</summary>
    public async Task<bool> IsUnreadAsync(int roomId, int userId, string? text, CancellationToken token)
    {
        var wish = text?.Trim();
        if (string.IsNullOrEmpty(wish)) return false;
        var saved = await Mine(roomId, userId).AsNoTracking().Select(p => new { p.Wishes, p.WishChecked }).FirstOrDefaultAsync(token);
        return saved is null || !saved.WishChecked || saved.Wishes != wish;
    }

    /// <summary>Reads the saved draft text. After any result the member can continue: a failing AI never blocks anyone.</summary>
    public async Task<WishReadingResult> ReadAsync(int roomId, int userId, CancellationToken token)
    {
        var draft = await Mine(roomId, userId).AsNoTracking()
            .Select(p => new { p.Wishes, p.Member.Room.GatherType }).FirstOrDefaultAsync(token);
        if (draft?.Wishes is not { } wish) return WishReadingResult.NothingFound;

        // The call can take seconds, so it runs outside the transaction.
        var reading = quota.TryTake(userId, Limit, AiQuota.WishReadingPerHour)
            ? await reader.ReadAsync(wish, draft.GatherType, token) : null;

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        if (await RoomLock.TakeAsync(db, roomId, token) is null) return WishReadingResult.Unavailable;
        db.ChangeTracker.Clear();
        var preference = await Mine(roomId, userId).Include(p => p.PreferenceWishes).FirstOrDefaultAsync(token);
        // Submitted or changed in another tab meanwhile: that newer answer stays as it is.
        if (preference is null || preference.SubmittedAt is not null || preference.Wishes != wish) return WishReadingResult.Unavailable;

        Unmatched = reading?.Unmatched ?? [];
        preference.WishChecked = true;
        if (reading is not null) await StoreAsync(preference, reading, token);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return reading is null ? WishReadingResult.Unavailable : reading.IsEmpty ? WishReadingResult.NothingFound : WishReadingResult.Found;
    }

    // A new reading replaces what an earlier text said. What the member picked by hand always stays.
    private async Task StoreAsync(Preference preference, WishReading reading, CancellationToken token)
    {
        var found = reading.Want.Select(trait => (Trait: trait, Wanted: true)).Concat(reading.Avoid.Select(trait => (Trait: trait, Wanted: false))).ToList();
        var ids = await TagIdsAsync(db, found.Select(item => item.Trait), token);
        foreach (var old in preference.PreferenceWishes.Where(wish => wish.FromText && found.All(item => ids.GetValueOrDefault(item.Trait) != wish.TagId)).ToList())
            preference.PreferenceWishes.Remove(old);
        foreach (var (trait, wanted) in found)
        {
            if (!ids.TryGetValue(trait, out var tagId)) continue;
            var existing = preference.PreferenceWishes.FirstOrDefault(wish => wish.TagId == tagId);
            if (existing is null) preference.PreferenceWishes.Add(new PreferenceWish { TagId = tagId, Wanted = wanted, FromText = true });
            else if (existing.FromText) existing.Wanted = wanted;
        }
        preference.WishFocus = WishLabels.Save(WishLabels.Priorities(preference.WishFocus).Concat(reading.Matters));
    }

    private IQueryable<Preference> Mine(int roomId, int userId) => db.Preferences
        .Where(p => p.Member.RoomId == roomId && p.Member.UserId == userId && p.Member.Status == "joined");

    /// <summary>The tags table row of each attribute. Only Gather's own tags count, never one a provider typed.</summary>
    internal static async Task<Dictionary<Trait, int>> TagIdsAsync(GatherDbContext db, IEnumerable<Trait> traits, CancellationToken token)
    {
        var names = traits.Select(trait => trait.Name).Distinct().ToList();
        return (await db.Tags.AsNoTracking().Where(tag => tag.IsSystem && names.Contains(tag.Name))
            .Select(tag => new { tag.Id, tag.Kind, tag.Name }).ToListAsync(token)).ToDictionary(tag => new Trait(tag.Kind, tag.Name), tag => tag.Id);
    }
}
