using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Accounts;
using System.Text.Json;
using MasterpieceMVC.Data;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>
/// A member's own preferences for a room. The caller passes the signed-in user's id (from the cookie);
/// only joined members get anything, everyone else gets NotFound.
/// </summary>
public class PreferenceService(GatherDbContext db)
{
    private static readonly string[] OpenStages = ["setup", "prefs", "recs"];
    private static readonly string[] DistanceUnits = ["km", "minutes"];

    private const string SuspendedMessage = "This room is suspended while an admin reviews it, so it can’t be changed right now.";
    private const string ClosedMessage = "Preferences are closed for this room.";

    /// <summary>The questions, my answers and the group's progress. Null when I'm not a joined member.</summary>
    public async Task<PreferencesPayloadDto?> GetAsync(int roomId, int userId, CancellationToken cancellationToken = default)
    {
        var me = await JoinedMemberAsync(roomId, userId, cancellationToken);
        if (me is null || me.GatherType == "other") return null;

        var options = await db.PreferenceOptions
            .AsNoTracking()
            .Where(o => o.GatherType == me.GatherType)
            .OrderBy(o => o.Question).ThenBy(o => o.SortOrder)
            .Select(o => new { o.Question, Option = new PreferenceOptionDto(o.Id, o.Label, o.AllowsMany, o.SortOrder) })
            .ToListAsync(cancellationToken);

        var saved = await db.Preferences
            .AsNoTracking()
            .Where(p => p.MemberId == me.MemberId)
            .Select(p => new
            {
                p.Budget, p.Area, p.MaxDistance, p.OriginLatitude, p.OriginLongitude, p.DistanceUnit, p.Details, p.Limits, p.WantsGuide, p.NeedsStepFree, p.SubmittedAt, p.Wishes, p.WishFocus,
                Traits = p.PreferenceWishes.Select(w => new { w.TagId, w.Wanted, w.FromText }).ToList(),
                Slots = p.PreferenceSlots.OrderBy(s => s.AvailableOn).Select(s => new { s.AvailableOn, s.FromHour, s.ToHour }).ToList(),
                Choices = p.PreferenceChoices.OrderBy(c => c.Option.SortOrder).Select(c => new { c.Option.Question, c.Option.Label }).ToList()
            })
            .AsSplitQuery()
            .FirstOrDefaultAsync(cancellationToken);

        var joined = await db.RoomMembers.CountAsync(m => m.RoomId == roomId && m.Status == "joined", cancellationToken);
        var submitted = await db.RoomMembers.CountAsync(
            m => m.RoomId == roomId && m.Status == "joined" && m.Preference != null && m.Preference.SubmittedAt != null, cancellationToken);

        var pendingInvites = await db.RoomMembers.CountAsync(m => m.RoomId == roomId && m.Status == "invited", cancellationToken);
        var mine = saved is null ? null : new MyPreferencesDto(
            // Full dates keep selections in different months distinct.
            Av: saved.Slots.ToDictionary(s => s.AvailableOn.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), s => new[] { (int)s.FromHour, (int)s.ToHour }),
            Budget: saved.Budget,
            Sel: saved.Choices.GroupBy(c => c.Question)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(c => c.Label).ToList()),
            Area: saved.Area,
            Radius: saved.MaxDistance,
            Text: saved.Details,
            Cons: ReadLimits(saved.Limits),
            Guide: saved.WantsGuide,
            Submitted: saved.SubmittedAt is not null,
            Wish: saved.Wishes, Matters: WishLabels.Priorities(saved.WishFocus),
            Wants: saved.Traits.Where(t => t.Wanted).Select(t => t.TagId).ToList(), Avoids: saved.Traits.Where(t => !t.Wanted).Select(t => t.TagId).ToList(),
            FromText: saved.Traits.Where(t => t.FromText).Select(t => t.TagId).ToList(), NeedsStepFree: saved.NeedsStepFree, OriginLatitude: saved.OriginLatitude, OriginLongitude: saved.OriginLongitude, DistanceUnit: saved.DistanceUnit);

        var catalogue = WishCatalogue.All(me.GatherType).ToList();
        var tagIds = await WishService.TagIdsAsync(db, catalogue, cancellationToken);

        return new PreferencesPayloadDto(
            options.GroupBy(o => o.Question)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<PreferenceOptionDto>)g.Select(o => o.Option).ToList()),
            mine,
            new PreferenceProgressDto(joined, submitted, pendingInvites),
            catalogue.Where(tagIds.ContainsKey).Select(trait => new WishTraitDto(tagIds[trait], trait.Kind, trait.Name)).ToList());
    }

    /// <summary>
    /// Saves the current member's answers (a draft, or submitted when model.Submit).
    /// Slots and choices are replaced in one transaction; the first save moves the room from setup to prefs.
    /// </summary>
    public async Task<RoomResult> SaveAsync(int roomId, int userId, PreferencesViewModel model, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await RoomLock.TakeAsync(db, roomId, cancellationToken) is null) return RoomResult.NotFound;
        var me = await JoinedMemberAsync(roomId, userId, cancellationToken);
        if (me is null || me.GatherType == "other") return RoomResult.NotFound;
        if (me.Moderation != "active") return RoomResult.Invalid(SuspendedMessage);
        if (!OpenStages.Contains(me.Stage) ||
            await db.Recommendations.AnyAsync(r => r.RoomId == roomId, cancellationToken))
            return RoomResult.Invalid(ClosedMessage);
        if (await db.Preferences.AnyAsync(p => p.MemberId == me.MemberId && p.SubmittedAt != null, cancellationToken))
            return RoomResult.Conflict("Your submitted preferences are locked.");

        if (model.ValidateRoomDates(me.StartDate, me.EndDate).FirstOrDefault() is { } dateError)
            return RoomResult.Invalid(dateError.ErrorMessage ?? "Those days are outside the room’s dates.");

        // CK_preferences_budget: budget > 0, even in a draft.
        if (model.Budget <= 0) return RoomResult.Invalid("Set your budget first.");

        var optionIds = model.OptionIds.Distinct().ToList();
        var validIds = await db.PreferenceOptions
            .Where(o => optionIds.Contains(o.Id) && o.GatherType == me.GatherType)
            .Select(o => o.Id)
            .ToListAsync(cancellationToken);
        if (validIds.Count != optionIds.Count)
            return RoomResult.Invalid("Some of your choices don’t belong to this kind of Gather. Reload the page and try again.");

        // Only attributes of this kind of Gather. On both sides at once, "avoid" is the safer reading.
        var avoids = model.AvoidIds.Distinct().ToList();
        var wants = model.WantIds.Distinct().Except(avoids).ToList();
        if (wants.Count + avoids.Count > 0)
        {
            var known = (await WishService.TagIdsAsync(db, WishCatalogue.All(me.GatherType), cancellationToken))
                .Where(row => WishCatalogue.All(me.GatherType).Contains(row.Key)).Select(row => row.Value).ToHashSet();
            if (!wants.Concat(avoids).All(known.Contains))
                return RoomResult.Invalid("Some of your wishes don’t belong to this kind of Gather. Reload the page and try again.");
        }

        var limits = (model.Limits ?? []).Select(l => l.Trim()).Where(l => l.Length > 0).Distinct().ToList();
        var limitsJson = limits.Count == 0 ? null : JsonSerializer.Serialize(limits);
        if (limitsJson?.Length > 1000) return RoomResult.Invalid("Keep your limits shorter.");

        var preference = await db.Preferences
            .Include(p => p.PreferenceSlots)
            .Include(p => p.PreferenceChoices)
            .Include(p => p.PreferenceWishes)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.MemberId == me.MemberId, cancellationToken);

        if (preference is null)
        {
            preference = new Preference { MemberId = me.MemberId };
            db.Preferences.Add(preference);
        }

        var origin = MasterpieceMVC.Services.Matching.Geography.Point(model.OriginLatitude, model.OriginLongitude);
        if ((model.OriginLatitude.HasValue || model.OriginLongitude.HasValue) && origin is null)
            return RoomResult.Invalid("Provide both valid coordinates for your starting point.");

        var now = DateTime.UtcNow;
        preference.OriginLatitude = origin?.Latitude;
        preference.OriginLongitude = origin?.Longitude;
        preference.Budget = model.Budget;
        preference.Area = string.IsNullOrWhiteSpace(model.Area) ? null : model.Area.Trim();
        // Only values the CHECK constraints allow; anything else is stored as "not given".
        preference.Region = me.GatherType == "tourism" ? Geography.RegionKey(model.Region) ?? Geography.RegionKey(model.Area) : null;
        preference.MaxDistance = model.MaxDistance > 0 ? model.MaxDistance : null;
        preference.DistanceUnit = DistanceUnits.Contains(model.DistanceUnit) ? model.DistanceUnit! : "km";
        // Q6: the page stopped sending details and limits; left out means keep what is saved.
        if (model.Details is not null) preference.Details = string.IsNullOrWhiteSpace(model.Details) ? null : model.Details.Trim();
        if (model.Limits is not null) preference.Limits = limitsJson;
        preference.WantsGuide = model.WantsGuide;
        var wishes = string.IsNullOrWhiteSpace(model.Wishes) ? null : model.Wishes.Trim();
        // A new text was not read yet, so the page reads it before the member can submit.
        if (preference.Wishes != wishes) preference.WishChecked = false;
        var textRemoved = wishes is null && preference.Wishes is not null;
        preference.Wishes = wishes;
        preference.WishFocus = WishLabels.Save(model.Matters);
        preference.NeedsStepFree = model.NeedsStepFree;
        preference.SubmittedAt = model.Submit ? now : null;
        preference.UpdatedAt = now;

        // Replace slots: keep the days still chosen (updated), drop the others, add the new ones.
        var slotsByDate = model.Slots.GroupBy(s => s.Date).ToDictionary(g => g.Key, g => g.Last());
        foreach (var slot in preference.PreferenceSlots.ToList())
        {
            if (slotsByDate.Remove(slot.AvailableOn, out var input))
            {
                slot.FromHour = input.FromHour;
                slot.ToHour = input.ToHour;
            }
            else db.PreferenceSlots.Remove(slot);
        }
        foreach (var input in slotsByDate.Values)
            preference.PreferenceSlots.Add(new PreferenceSlot { AvailableOn = input.Date, FromHour = input.FromHour, ToHour = input.ToHour });

        // Replace choices the same way (the key is preference + option).
        foreach (var choice in preference.PreferenceChoices.Where(c => !optionIds.Contains(c.OptionId)).ToList())
            db.PreferenceChoices.Remove(choice);
        foreach (var id in optionIds.Where(id => preference.PreferenceChoices.All(c => c.OptionId != id)))
            preference.PreferenceChoices.Add(new PreferenceChoice { OptionId = id });

        var removedWithText = preference.PreferenceWishes.Where(wish => wish.FromText).Select(wish => wish.TagId).ToHashSet();
        // Wishes too. What the AI read keeps that mark until the member changes it; without the text it goes.
        foreach (var wish in preference.PreferenceWishes.ToList())
        {
            var wanted = wants.Contains(wish.TagId);
            if (!wanted && !avoids.Contains(wish.TagId) || textRemoved && wish.FromText) preference.PreferenceWishes.Remove(wish);
            else if (wish.Wanted != wanted) (wish.Wanted, wish.FromText) = (wanted, false);
        }
        foreach (var id in wants.Concat(avoids).Where(id => preference.PreferenceWishes.All(w => w.TagId != id)))
            if (!textRemoved || !removedWithText.Contains(id))
                preference.PreferenceWishes.Add(new PreferenceWish { TagId = id, Wanted = wants.Contains(id) });

        // The first answer opens the preferences stage.
        if (RoomStageGuard.CanMove(me.Stage, "prefs"))
            await db.Rooms.Where(r => r.Id == roomId && r.Stage == "setup")
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Stage, "prefs"), cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return RoomResult.Ok;
    }

    private Task<MemberContext?> JoinedMemberAsync(int roomId, int userId, CancellationToken cancellationToken)
    {
        var admins = AccountRoles.AdministratorIds(db);
        return db.RoomMembers
            .AsNoTracking()
            .Where(m => m.RoomId == roomId && m.UserId == userId && m.Status == "joined" && !admins.Contains(userId))
            .Select(m => new MemberContext(m.Id, m.Room.GatherType, m.Room.Stage, m.Room.Moderation, m.Room.StartDate, m.Room.EndDate))
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static IReadOnlyList<string> ReadLimits(string? json)
    {
        if (string.IsNullOrEmpty(json)) return [];
        try { return JsonSerializer.Deserialize<List<string>>(json) ?? []; }
        catch (JsonException) { return []; }
    }

    private sealed record MemberContext(int MemberId, string GatherType, string Stage, string Moderation, DateOnly StartDate, DateOnly EndDate);
}
